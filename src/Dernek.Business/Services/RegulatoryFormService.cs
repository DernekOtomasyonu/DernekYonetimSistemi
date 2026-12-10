using System.Globalization;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

/// <summary>Resmî formların yerine geçmeyen, kaynak ve eksik alanları açık çalışma föyleri.</summary>
public sealed class RegulatoryFormService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user)
{
    private async Task<(Guid Tenant, Guid Actor)> AuthorizeAsync(CancellationToken ct)
    {
        var id=tenant.TenantId??throw new InvalidOperationException("Dernek seçilmelidir.");
        var actor=user.UserId??throw new UnauthorizedAccessException();
        if(!await db.Users.AnyAsync(x=>x.Id==actor&&x.IsActive&&(x.Role==UserRole.PlatformAdmin||x.Role==UserRole.TenantAdmin&&x.TenantId==id),ct))throw new UnauthorizedAccessException();
        await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.Compliance,ct);
        return(id,actor);
    }
    private async Task EvidenceAsync(Guid id,Guid evidence,CancellationToken ct)
    {
        if(!await db.EvidenceDocuments.AnyAsync(x=>x.TenantId==id&&x.Id==evidence,ct))throw new InvalidOperationException("Kanıt belgesi bulunamadı.");
    }
    public async Task<List<RegulatoryForm>> ListAsync(CancellationToken ct=default)
    {
        var(id,_)=await AuthorizeAsync(ct);return await db.RegulatoryForms.AsNoTracking().Where(x=>x.TenantId==id).OrderByDescending(x=>x.CreatedAtUtc).ToListAsync(ct);
    }
    public async Task<List<RegulatoryFormField>> FieldsAsync(Guid formId,CancellationToken ct=default)
    {
        var(id,_)=await AuthorizeAsync(ct);return await db.RegulatoryFormFields.AsNoTracking().Where(x=>x.TenantId==id&&x.FormId==formId).OrderBy(x=>x.Order).ToListAsync(ct);
    }
    public async Task CreateAsync(RegulatoryFormKind kind,int year,string reference,CancellationToken ct=default)
    {
        var(id,actor)=await AuthorizeAsync(ct);
        if(!Enum.IsDefined(kind)||year<1900||year>DateTime.UtcNow.Year||reference.Length>256)throw new InvalidOperationException("Geçerli tür ve dönem seçiniz.");
        var association=await db.Tenants.AsNoTracking().SingleAsync(x=>x.Id==id,ct);
        var form=new RegulatoryForm{TenantId=id,Code=$"FRM-{Guid.NewGuid():N}",Kind=kind,Year=year,SubjectReference=reference.Trim(),CreatedByUserId=actor,
            SourceUrl=kind==RegulatoryFormKind.AnnualDeclaration?"https://www.siviltoplum.gov.tr/kurumlar/siviltoplum.gov.tr/IcSite/kocaeli/ekler/Beyanname.pdf":"https://siviltoplum.gov.tr/bildirim-ve-ekler"};
        var fields=new List<RegulatoryFormField>();
        void Add(string label,string? value,string source,bool manual=false)=>fields.Add(new RegulatoryFormField{TenantId=id,FormId=form.Id,Order=fields.Count+1,Code=$"FLD-{Guid.NewGuid():N}",Label=label,Value=value,Provenance=source,IsManual=manual});
        void Manual(string label)=>Add(label,null,"Yetkili tarafından belgeye dayanarak doldurulacak",true);
        string Money(decimal x)=>x.ToString("0.00",CultureInfo.InvariantCulture);
        Add("Dernek adı",association.LegalTitle.Length>0?association.LegalTitle:association.Name,"Dernek profili");
        Add("Kütük numarası",association.DerbisCode,"Dernek profili");
        Add("Vergi numarası",association.TaxId,"Dernek profili");
        Add("Dönem",year.ToString(CultureInfo.InvariantCulture),"Seçilen dönem");
        Add("Kapsam","HAZIRLIK FÖYÜ — RESMÎ FORM DEĞİLDİR","Uygulama");
        if(kind is RegulatoryFormKind.AnnualDeclaration or RegulatoryFormKind.OperatingAccounts)
        {
            var start=new DateTime(year,1,1,0,0,0,DateTimeKind.Utc);var end=start.AddYears(1);
            var rows=await db.CashflowEntries.AsNoTracking().Where(c=>c.TenantId==id&&c.Date>=start&&c.Date<end).ToListAsync(ct);
            var verified=rows.Where(x=>x.Status==MovementStatus.Approved&&x.ConfirmedAmountTry.HasValue&&x.PaymentEvidenceDocumentId.HasValue).ToList();
            var donations=await db.Donations.AsNoTracking().Where(x=>x.TenantId==id&&x.Date>=start&&x.Date<end&&x.Status==DonationStatus.Approved&&x.ConfirmedAmountTry.HasValue).ToListAsync(ct);
            var foreignIds=donations.Where(x=>!string.IsNullOrEmpty(x.SourceCountry)&&!DonorProfileRules.IsTurkey(x.SourceCountry)).Select(x=>x.Id).ToHashSet();
            Add("Belgeli dönem gelir toplamı (TL)",Money(verified.Where(x=>x.Direction==FlowDirection.In).Sum(x=>x.ConfirmedAmountTry!.Value)),"Mutabakatlı nakit hareketleri");
            Add("Belgeli dönem gider toplamı (TL)",Money(verified.Where(x=>x.Direction==FlowDirection.Out).Sum(x=>x.ConfirmedAmountTry!.Value)),"Mutabakatlı nakit hareketleri");
            Add("Üye ödentileri (TL)",Money(verified.Where(x=>x.Direction==FlowDirection.In&&x.Category==CashflowCategory.DuesIncome).Sum(x=>x.ConfirmedAmountTry!.Value)),"Mutabakatlı aidat");
            Add("Yurt dışı kaynaklı belgeli bağış (TL)",Money(verified.Where(x=>x.DonationId.HasValue&&foreignIds.Contains(x.DonationId.Value)).Sum(x=>x.ConfirmedAmountTry!.Value)),"Kaynak ülkesi doğrulanan bağış");
            Add("Diğer bağış ve yardım toplama gelirleri toplamı (TL)",Money(verified.Where(x=>x.Direction==FlowDirection.In&&x.Category==CashflowCategory.DonationIncome&&(!x.DonationId.HasValue||!foreignIds.Contains(x.DonationId.Value))).Sum(x=>x.ConfirmedAmountTry!.Value)),"Mutabakatlı bağış; ayrım yetkili incelemesi gerektirir");
            Add("Diğer belgeli gelir (TL)",Money(verified.Where(x=>x.Direction==FlowDirection.In&&x.Category!=CashflowCategory.DonationIncome&&x.Category!=CashflowCategory.DuesIncome).Sum(x=>x.ConfirmedAmountTry!.Value)),"Hibe vb. ayrım yapılmamıştır");
            Add("Belgeli amaç ve nakdi yardım giderleri (TL)",Money(verified.Where(x=>x.Direction==FlowDirection.Out&&x.Category==CashflowCategory.CashAid).Sum(x=>x.ConfirmedAmountTry!.Value)),"Onaylı yardım giderleri");
            Add("İncelenecek hareket sayısı",(rows.Count-verified.Count).ToString(CultureInfo.InvariantCulture),"Bekleyen veya eski kanıtsız kayıtlar");
            Manual("Önceki dönem kasa/banka/alacak/borç devirleri ve dayanakları");
            Manual("Gelir ve gider alt sınıfları, alacak/borç ve dönem sonu kasa/banka doğrulaması");
            if(kind==RegulatoryFormKind.AnnualDeclaration)
            {
                Add("Mevcut aktif üye sayısı (dönem sonu değildir)",(await db.Members.CountAsync(x=>x.TenantId==id&&x.MembershipStatus==MembershipStatus.Active,ct)).ToString(CultureInfo.InvariantCulture),"Anlık üye sicili");
                Add("Mevcut şube sayısı (dönem sonu değildir)",(await db.Branches.CountAsync(x=>x.TenantId==id,ct)).ToString(CultureInfo.InvariantCulture),"Anlık şube sicili");
                Manual("Dönem sonu teşkilat, üye ve personel istatistikleri");Manual("Faaliyetler, yayınlar, taşınmazlar, iktisadi işletmeler ve sandık bilgileri");Manual("Yurt içi/yurt dışı yardımlar, projeler ve diğer beyanname bölümleri");
            }
        }
        else if(kind==RegulatoryFormKind.MembershipChange)
        {
            var m=await db.Members.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id&&x.Code==form.SubjectReference,ct)??throw new InvalidOperationException("Üye sicil kodu bulunamadı.");
            Add("Üye sicil kodu",m.Code,"Üye sicili");Add("Üye adı",m.FullName,"Üye sicili");Add("Üyelik durumu",m.MembershipStatus.ToString(),"Üye sicili");Add("Karar numarası",m.BoardDecisionNo,"Kurul kaydı");Add("Katılma tarihi",m.JoinedDate.ToString("yyyy-MM-dd"),"Üye sicili");Add("Sona erme tarihi",m.EndedAtUtc?.ToString("yyyy-MM-dd"),"Üye sicili");
            Manual("Resmî formda gerekli kimlik ve değişiklik bilgileri ile dayanak belge");
        }
        else if(kind==RegulatoryFormKind.GovernanceChange)
        {
            var m=await db.GovernanceMeetings.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id&&x.Code==form.SubjectReference,ct)??throw new InvalidOperationException("Toplantı kodu bulunamadı.");
            Add("Toplantı",m.Title,"Kurul kaydı");Add("Toplantı tarihi",m.MeetingDateUtc.ToString("yyyy-MM-dd"),"Kurul kaydı");Add("Katılım sayısı",m.AttendeeCount.ToString(CultureInfo.InvariantCulture),"Kurul kaydı");Manual("Seçilen organlar, görev süreleri ve karar/tutanak bilgileri");
        }
        else
        {
            var d=await db.Donations.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id&&x.Code==form.SubjectReference,ct)??throw new InvalidOperationException("Bağış işlem kodu bulunamadı.");
            Add("Bağış referansı",d.Code,"Bağış kaydı");Add("Kaynak ülke",d.SourceCountry,"Doğrulanmış ödeme kaydı");Add("Tutar",Money(d.Amount)+" "+d.Currency,"Bağış kaydı");Manual("Yardımın kaynağı, aktarım ve kullanılacağı amaç, resmî bildirim bilgileri");
        }
        db.RegulatoryForms.Add(form);db.RegulatoryFormFields.AddRange(fields);AuditHelper.Append(db,tenant,user,$"{form.Code} hazırlık föyü oluşturuldu","Mevzuat Formları");await db.SaveChangesAsync(ct);
    }
    public async Task SetManualFieldAsync(Guid fieldId,string value,Guid evidenceId,CancellationToken ct=default)
    {
        var(id,_)=await AuthorizeAsync(ct);await EvidenceAsync(id,evidenceId,ct);
        var field=await db.RegulatoryFormFields.SingleAsync(x=>x.TenantId==id&&x.Id==fieldId,ct);
        var form=await db.RegulatoryForms.SingleAsync(x=>x.TenantId==id&&x.Id==field.FormId,ct);
        if(!field.IsManual||form.Status!=RegulatoryFormStatus.Draft)throw new InvalidOperationException("Yalnız taslak manuel alanlar düzenlenebilir.");
        var normalized=ArticleContent.Normalize(value,"Alan");if(string.IsNullOrWhiteSpace(normalized))throw new InvalidOperationException("Alan zorunludur.");
        field.Value=normalized;field.EvidenceDocumentId=evidenceId;
        AuditHelper.Append(db,tenant,user,$"{form.Code} manuel alanı güncellendi","Mevzuat Formları");await db.SaveChangesAsync(ct);
    }
    public async Task ReviewAsync(Guid formId,Guid evidenceId,CancellationToken ct=default)
    {
        var(id,actor)=await AuthorizeAsync(ct);await EvidenceAsync(id,evidenceId,ct);
        var form=await db.RegulatoryForms.SingleAsync(x=>x.TenantId==id&&x.Id==formId,ct);
        if(form.Status!=RegulatoryFormStatus.Draft||form.CreatedByUserId==actor||await db.RegulatoryFormFields.AnyAsync(x=>x.TenantId==id&&x.FormId==formId&&x.IsManual&&(!x.EvidenceDocumentId.HasValue||x.Value==null),ct))
            throw new InvalidOperationException("Manuel alanların belgeli doldurulması ve farklı yönetici incelemesi gerekir.");
        form.Status=RegulatoryFormStatus.Reviewed;form.ReviewedByUserId=actor;form.ReviewEvidenceId=evidenceId;AuditHelper.Append(db,tenant,user,$"{form.Code} hazırlık incelemesi tamamlandı","Mevzuat Formları");await db.SaveChangesAsync(ct);
    }
    public async Task RecordSubmissionAsync(Guid formId,string reference,DateTime date,Guid evidenceId,CancellationToken ct=default)
    {
        var(id,_)=await AuthorizeAsync(ct);await EvidenceAsync(id,evidenceId,ct);
        var form=await db.RegulatoryForms.SingleAsync(x=>x.TenantId==id&&x.Id==formId,ct);
        if(form.Status!=RegulatoryFormStatus.Reviewed||string.IsNullOrWhiteSpace(reference)||reference.Length>256||date==default||date.Date>DateTime.UtcNow.Date)throw new InvalidOperationException("İncelenmiş föy ve geçerli dış gönderim kanıtı gerekir.");
        form.Status=RegulatoryFormStatus.SubmittedExternally;form.ExternalSubmissionReference=reference.Trim();form.SubmissionEvidenceId=evidenceId;form.SubmittedAtUtc=DateTime.SpecifyKind(date.Date,DateTimeKind.Utc);AuditHelper.Append(db,tenant,user,$"{form.Code} harici gönderim kanıtı kaydedildi","Mevzuat Formları");await db.SaveChangesAsync(ct);
    }
}
