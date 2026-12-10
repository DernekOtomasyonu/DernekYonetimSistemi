using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed class PrivacyOperationsService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user)
{
    private async Task<(Guid Tenant, Guid Actor)> AuthorizeAsync(CancellationToken ct)
    {
        var id = tenant.TenantId ?? throw new InvalidOperationException("Dernek seçilmelidir.");
        var actor = user.UserId ?? throw new UnauthorizedAccessException();
        if (!await db.Users.AnyAsync(x => x.Id == actor && x.IsActive && (x.Role == UserRole.PlatformAdmin || x.Role == UserRole.TenantAdmin && x.TenantId == id), ct)) throw new UnauthorizedAccessException("KVKK yönetim yetkisi gereklidir.");
        await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.Privacy,ct);
        return (id,actor);
    }
    private static string RequiredArticle(string value, string label)
    {
        var normalized = ArticleContent.Normalize(value, label);
        if (string.IsNullOrWhiteSpace(normalized)) throw new InvalidOperationException($"{label} zorunludur.");
        return normalized;
    }
    private static string Required(string text, int max = 2000) => !string.IsNullOrWhiteSpace(text) && text.Trim().Length <= max ? text.Trim() : throw new InvalidOperationException("Zorunlu alanları kontrol ediniz.");
    private async Task EvidenceAsync(Guid tenantId, Guid docId, CancellationToken ct)
    {
        if (!await db.EvidenceDocuments.AnyAsync(x => x.TenantId == tenantId && x.Id == docId, ct)) throw new InvalidOperationException("Kanıt belgesi bulunamadı.");
    }
    public async Task<List<PrivacyRequest>> ListRequestsAsync(CancellationToken ct = default)
    {
        var (id,_) = await AuthorizeAsync(ct);
        return await db.PrivacyRequests.AsNoTracking().Where(x => x.TenantId == id).OrderBy(x=>x.DueDateUtc).ToListAsync(ct);
    }
    public async Task CreateRequestAsync(PrivacyRequestKind kind, Guid? memberId, Guid? donorId, string externalRef, string summary, DateTime received, Guid evidenceId, CancellationToken ct = default)
    {
        var (id,actor) = await AuthorizeAsync(ct);
        if (!Enum.IsDefined(kind) || received == default || received.Date > DateTime.UtcNow.Date || (memberId.HasValue && donorId.HasValue) ||
            (memberId.HasValue && !await db.Members.AnyAsync(x=>x.TenantId==id && x.Id==memberId,ct)) ||
            (donorId.HasValue && !await db.Donors.AnyAsync(x=>x.TenantId==id && x.Id==donorId,ct)))
            throw new InvalidOperationException("Başvuru tarihi veya ilgili kişi geçersiz.");
        await EvidenceAsync(id,evidenceId,ct);
        var date = DateTime.SpecifyKind(received.Date,DateTimeKind.Utc);
        db.PrivacyRequests.Add(new PrivacyRequest {TenantId=id,Code=$"PRQ-{Guid.NewGuid():N}",Kind=kind,Status=PrivacyRequestStatus.Received,
            MemberId=memberId,DonorId=donorId,ExternalSubjectReference=memberId.HasValue||donorId.HasValue?null:Required(externalRef,256),
            RequestSummary=RequiredArticle(summary,"Talep özeti"),ReceivedDateUtc=date,DueDateUtc=date.AddDays(30),RequestEvidenceId=evidenceId,RecordedByUserId=actor});
        AuditHelper.Append(db,tenant,user,"KVKK ilgili kişi başvurusu kaydedildi","KVKK Başvuruları");
        await db.SaveChangesAsync(ct);
    }
    public async Task VerifyRequestAsync(Guid requestId, Guid verificationEvidenceId, CancellationToken ct = default)
    {
        var (id,actor) = await AuthorizeAsync(ct);
        await EvidenceAsync(id,verificationEvidenceId,ct);
        var req=await db.PrivacyRequests.SingleAsync(x=>x.TenantId==id&&x.Id==requestId,ct);
        if(req.Status!=PrivacyRequestStatus.Received) throw new InvalidOperationException("Başvuru doğrulama aşamasında değil.");
        req.Status=PrivacyRequestStatus.Verified;req.VerifiedByUserId=actor;req.IdentityVerificationEvidenceId=verificationEvidenceId;
        AuditHelper.Append(db,tenant,user,$"{req.Code} ilgili kişi doğrulaması kaydedildi","KVKK Başvuruları");
        await db.SaveChangesAsync(ct);
    }
    public async Task ReplyAsync(Guid requestId,bool accepted,string reason,string method,DateTime replied,Guid responseEvidenceId,CancellationToken ct=default)
    {
        var(id,_) = await AuthorizeAsync(ct); await EvidenceAsync(id,responseEvidenceId,ct);
        var req=await db.PrivacyRequests.SingleAsync(x=>x.TenantId==id&&x.Id==requestId,ct);
        if(req.Status!=PrivacyRequestStatus.Verified||replied.Date<req.ReceivedDateUtc.Date||replied.Date>DateTime.UtcNow.Date||method is not ("Written" or "Electronic"))
            throw new InvalidOperationException("Doğrulanmış başvuru, yazılı/elektronik cevap ve tarih zorunludur.");
        req.Accepted=accepted;req.DecisionReason=RequiredArticle(reason,"Cevap gerekçesi");req.ResponseMethod=method;req.RepliedDateUtc=DateTime.SpecifyKind(replied.Date,DateTimeKind.Utc);req.ResponseEvidenceId=responseEvidenceId;req.Status=PrivacyRequestStatus.Replied;
        AuditHelper.Append(db,tenant,user,$"{req.Code} cevap kanıtı kaydedildi","KVKK Başvuruları");
        await db.SaveChangesAsync(ct);
    }
    public async Task<List<RetentionRule>> ListRulesAsync(CancellationToken ct=default)
    {
        var(id,_)=await AuthorizeAsync(ct); return await db.RetentionRules.AsNoTracking().Where(x=>x.TenantId==id).OrderByDescending(x=>x.CreatedAtUtc).ToListAsync(ct);
    }
    public async Task PublishRuleAsync(RetentionScope scope,string title,string legalBasis,int months,int reviewMonths,Guid evidenceId,CancellationToken ct=default)
    {
        var(id,actor)=await AuthorizeAsync(ct); await EvidenceAsync(id,evidenceId,ct);
        if(!Enum.IsDefined(scope)||months<0||months>1200||reviewMonths<1||reviewMonths>6)throw new InvalidOperationException("Saklama süresi ve en fazla 6 aylık inceleme aralığı geçerli olmalıdır.");
        db.RetentionRules.Add(new RetentionRule{TenantId=id,Code=$"RET-{Guid.NewGuid():N}",Scope=scope,Title=Required(title,200),LegalBasis=RequiredArticle(legalBasis,"Hukuki dayanak"),RetainMonths=months,ReviewIntervalMonths=reviewMonths,PolicyEvidenceId=evidenceId,PublishedByUserId=actor});
        AuditHelper.Append(db,tenant,user,"Saklama kuralı yayımlandı","KVKK Saklama");
        await db.SaveChangesAsync(ct);
    }
    public async Task<List<DisposalCase>> ListCasesAsync(CancellationToken ct=default)
    {
        var(id,_)=await AuthorizeAsync(ct);return await db.DisposalCases.AsNoTracking().Where(x=>x.TenantId==id).OrderBy(x=>x.EligibleDateUtc).ToListAsync(ct);
    }
    public async Task CreateCaseAsync(Guid ruleId,Guid subjectId,DateTime ended,Guid proofId,CancellationToken ct=default)
    {
        var(id,actor)=await AuthorizeAsync(ct);await EvidenceAsync(id,proofId,ct);
        var rule=await db.RetentionRules.SingleAsync(x=>x.TenantId==id&&x.Id==ruleId,ct);
        if(ended==default||ended.Date>DateTime.UtcNow.Date||ended.Year<1900)throw new InvalidOperationException("İşleme sebebinin sona erme tarihi geçersiz.");
        Guid? member=rule.Scope==RetentionScope.MemberContact?subjectId:null; Guid? donor=rule.Scope==RetentionScope.DonorContact?subjectId:null;
        await CheckSubjectAsync(id,member,donor,ended.Date,ct);
        if(await db.DisposalCases.AnyAsync(x=>x.TenantId==id&&x.MemberId==member&&x.DonorId==donor&&x.Status!=DisposalStatus.Blocked,ct))throw new InvalidOperationException("İlgili kişi için mevcut imha incelemesi var.");
        db.DisposalCases.Add(new DisposalCase{TenantId=id,Code=$"DSP-{Guid.NewGuid():N}",RuleId=ruleId,MemberId=member,DonorId=donor,TriggerDateUtc=DateTime.SpecifyKind(ended.Date,DateTimeKind.Utc),EligibleDateUtc=DateTime.SpecifyKind(ended.Date.AddMonths(rule.RetainMonths),DateTimeKind.Utc),BasisEndedEvidenceId=proofId,CreatedByUserId=actor,Status=DisposalStatus.Pending});
        AuditHelper.Append(db,tenant,user,"Saklama süresi incelemesi oluşturuldu","KVKK Saklama");
        await db.SaveChangesAsync(ct);
    }
    private async Task CheckSubjectAsync(Guid id,Guid? memberId,Guid? donorId,DateTime ended,CancellationToken ct)
    {
        if(memberId.HasValue)
        {
            var m=await db.Members.AsNoTracking().SingleAsync(x=>x.TenantId==id&&x.Id==memberId,ct);
            if(m.MembershipStatus!=MembershipStatus.Terminated||!m.EndedAtUtc.HasValue||m.EndedAtUtc.Value.Date>ended.Date||await db.Users.AnyAsync(x=>x.TenantId==id&&x.MemberId==m.Id&&x.IsActive,ct))
                throw new InvalidOperationException("Aktif veya sona erme tarihi doğrulanmamış üyelikte silme işlemi yapılamaz.");
        }
        else if(donorId.HasValue)
        {
            var d=await db.Donors.AsNoTracking().SingleAsync(x=>x.TenantId==id&&x.Id==donorId,ct);
            if(d.LastDonationDate.Date>ended.Date||await db.Donations.AnyAsync(x=>x.TenantId==id&&x.DonorId==d.Id&&x.Status==DonationStatus.PendingReconciliation,ct)||
               (d.MemberId.HasValue&&await db.Members.AnyAsync(x=>x.TenantId==id&&x.Id==d.MemberId&&x.MembershipStatus==MembershipStatus.Active,ct)))
                throw new InvalidOperationException("Aktif üye ilişkisi, yeni bağış veya bekleyen mutabakat mevcut.");
        }
        else throw new InvalidOperationException("İlgili kişi seçilmelidir.");
    }
    public async Task ReviewCaseAsync(Guid caseId,bool approve,string reason,Guid evidenceId,CancellationToken ct=default)
    {
        var(id,actor)=await AuthorizeAsync(ct);await EvidenceAsync(id,evidenceId,ct);
        var item=await db.DisposalCases.SingleAsync(x=>x.TenantId==id&&x.Id==caseId,ct);
        if(item.Status!=DisposalStatus.Pending||item.CreatedByUserId==actor)throw new InvalidOperationException("Farklı yönetici incelemesi gereklidir.");
        if(approve){if(item.EligibleDateUtc>DateTime.UtcNow.Date)throw new InvalidOperationException("Saklama süresi henüz dolmamış.");await CheckSubjectAsync(id,item.MemberId,item.DonorId,item.TriggerDateUtc,ct);}
        item.ReviewReason=RequiredArticle(reason,"İnceleme gerekçesi");item.ReviewEvidenceId=evidenceId;item.ReviewedByUserId=actor;item.Status=approve?DisposalStatus.Approved:DisposalStatus.Blocked;
        AuditHelper.Append(db,tenant,user,$"{item.Code} imha incelemesi kaydedildi","KVKK Saklama");
        await db.SaveChangesAsync(ct);
    }
    public async Task ExecuteContactRemovalAsync(Guid caseId,CancellationToken ct=default)
    {
        var(id,actor)=await AuthorizeAsync(ct);
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        var item=await db.DisposalCases.SingleAsync(x=>x.TenantId==id&&x.Id==caseId,ct);
        if(item.Status!=DisposalStatus.Approved||item.EligibleDateUtc>DateTime.UtcNow.Date||!item.ReviewEvidenceId.HasValue)throw new InvalidOperationException("Onaylı ve süresi dolmuş işlem gerekir.");
        await CheckSubjectAsync(id,item.MemberId,item.DonorId,item.TriggerDateUtc,ct);
        if(item.MemberId.HasValue)
        {
            var m=await db.Members.SingleAsync(x=>x.TenantId==id&&x.Id==item.MemberId,ct);
            // Üye sicilindeki kimlik/ad/adres, kararlar, mali kayıtlar ve kanıtlar bu işlemde korunur.
            m.Phone="";m.Email="";m.DigitalNoticeConsent=false;
            foreach(var login in await db.Users.Where(x=>x.TenantId==id&&x.MemberId==m.Id&&!x.IsActive).ToListAsync(ct)){login.Email=$"disabled-{login.Id:N}@invalid.example";login.PasswordHash="";}
            item.RemovedFieldNames="Phone, Email, DigitalNoticeConsent, inactive login contact credentials";
        }
        else
        {
            var d=await db.Donors.SingleAsync(x=>x.TenantId==id&&x.Id==item.DonorId,ct);
            d.ContactPhone=null;d.ContactEmail=null;d.ContactPerson=null;d.EmailCommunicationConsent=false;d.SmsCommunicationConsent=false;d.EmailConsentUpdatedAtUtc=DateTime.UtcNow;d.SmsConsentUpdatedAtUtc=DateTime.UtcNow;
            item.RemovedFieldNames="ContactPhone, ContactEmail, ContactPerson, EmailCommunicationConsent, SmsCommunicationConsent";
        }
        item.Status=DisposalStatus.Executed;item.ExecutedAtUtc=DateTime.UtcNow;item.ExecutedByUserId=actor;
        AuditHelper.Append(db,tenant,user,$"{item.Code} belirlenen iletişim alanları temizlendi; mali kayıtlar korundu","KVKK Saklama");
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
}
