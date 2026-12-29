using Dernek.Common.Enums;
using Dernek.Common.Logic;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record DonorAccessInput(Guid CommandId, DonorAccessChannel Channel, Guid EvidenceId);
public sealed record DonorCrmInput(Guid CommandId, Guid CrmContactId, Guid EvidenceId);
public sealed record RelationshipChoice(Guid Id, string Name);
public sealed record DonorAccessRow(Guid Id, DonorAccessChannel Channel, DonorAccessRequestStatus Status, DateTime CreatedAtUtc, Guid Revision, bool ContactChanged, DateTime? InvitationExpiresUtc = null, DateTime? RedeemedAtUtc = null, string? DeliveryState = null);
public sealed record DonorCrmRow(Guid Id, Guid CrmContactId, string Name, DateTime CreatedAtUtc, DateTime? RevokedAtUtc, Guid Revision);
public sealed record DonorRelationships(List<DonorAccessRow> Access, List<DonorCrmRow> Crm, List<RelationshipChoice> Contacts, List<RelationshipChoice> Evidence);

public sealed class DonorRelationshipService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user)
{
    internal async Task<(Guid Tenant, Guid Actor, Donor Donor)> ScopeAsync(Guid donorId, CancellationToken ct)
    {
        var (id, actor) = await PermissionPolicy.ScopeAsync(db, tenant, user, PermissionArea.Membership, ct);
        await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.Privacy,ct);
        await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.AccessManagement,ct);
        await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.Archive,ct);
        var donor=await db.Donors.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==donorId,ct)??throw new KeyNotFoundException();
        if(Donor.IsLegacyPlaceholder(donor.Name))throw new InvalidOperationException("Gerçek bağışçı sicili gereklidir.");
        return(id,actor,donor);
    }

    public async Task<DonorRelationships> ListAsync(Guid donorId,CancellationToken ct=default)
    {
        var (id,_,donor)=await ScopeAsync(donorId,ct);
        return new(
            await db.DonorAccessRequests.AsNoTracking().Where(x=>x.TenantId==id&&x.DonorId==donorId).OrderByDescending(x=>x.CreatedAtUtc)
                .Select(x=>new DonorAccessRow(x.Id,x.Channel,x.Status,x.CreatedAtUtc,x.Revision,x.ContactRevision!=donor.Revision,x.InvitationExpiresUtc,x.RedeemedAtUtc,db.OperationEvents.Where(e=>e.TenantId==id && e.AggregateId==x.Id && e.Kind==OperationEventKind.DonorInvitationQueued).OrderByDescending(e=>e.CreatedAtUtc).Select(e=>e.DeliveryStatus??"Queued").FirstOrDefault())).ToListAsync(ct),
            await db.DonorCrmLinks.AsNoTracking().Where(x=>x.TenantId==id&&x.DonorId==donorId).Select(x=>new DonorCrmRow(x.Id,x.CrmContactId,x.CrmContact.ContactName,x.CreatedAtUtc,x.RevokedAtUtc,x.Revision)).ToListAsync(ct),
            await db.CrmContacts.AsNoTracking().Where(x=>x.TenantId==id&&!db.DonorCrmLinks.Any(l=>l.TenantId==id&&l.CrmContactId==x.Id&&l.RevokedAtUtc==null))
                .OrderBy(x=>x.ContactName).Select(x=>new RelationshipChoice(x.Id,x.ContactName)).ToListAsync(ct),
            await db.EvidenceDocuments.AsNoTracking().Where(x=>x.TenantId==id).OrderByDescending(x=>x.CreatedAtUtc)
                .Select(x=>new RelationshipChoice(x.Id,x.Title)).ToListAsync(ct));
    }

    public async Task<Guid> PrepareAsync(Guid donorId,DonorAccessInput input,CancellationToken ct=default)
    {
        var(id,actor,donor)=await ScopeAsync(donorId,ct);
        if(input.CommandId==Guid.Empty||!Enum.IsDefined(input.Channel))throw new InvalidOperationException("Geçerli işlem ve kanal seçiniz.");
        var previous=await db.DonorAccessRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==input.CommandId,ct);
        if(previous is not null)
        {
            if(previous.DonorId!=donorId||previous.PreparedBy!=actor||previous.Channel!=input.Channel||previous.EvidenceId!=input.EvidenceId)
                throw new InvalidOperationException("İşlem referansı başka bir kayıt için kullanılmış.");
            if(previous.Status==DonorAccessRequestStatus.Revoked||previous.ContactRevision!=donor.Revision)throw new InvalidOperationException("Talep iptal edilmiş veya iletişim bilgileri değişmiş.");
            return previous.Id;
        }
        if(input.Channel==DonorAccessChannel.Email && !System.Net.Mail.MailAddress.TryCreate(donor.ContactEmail,out _) ||
           input.Channel==DonorAccessChannel.Sms && !DonorProfileRules.IsPhoneValid(donor.ContactPhone))
            throw new InvalidOperationException("Seçilen iletişim kanalında geçerli bilgi yok.");
        if(!await db.EvidenceDocuments.AnyAsync(x=>x.TenantId==id&&x.Id==input.EvidenceId,ct))
            throw new InvalidOperationException("İletişim doğrulama belgesi zorunludur.");
        if(await db.DonorAccessRequests.AnyAsync(x=>x.TenantId==id&&x.DonorId==donorId&&x.Channel==input.Channel&&x.Status==DonorAccessRequestStatus.Prepared,ct))
            throw new InvalidOperationException("Bu kanal için açık erişim talebi mevcut.");
        var row=new DonorAccessRequest{Id=input.CommandId,TenantId=id,Code=$"DAR-{input.CommandId:N}",DonorId=donorId,Channel=input.Channel,
            EvidenceId=input.EvidenceId,PreparedBy=actor,ContactRevision=donor.Revision,Status=DonorAccessRequestStatus.Prepared};
        db.DonorAccessRequests.Add(row);
        await SaveAsync($"{row.Id} erişim talebi hazırlandı",ct);
        return row.Id;
    }

    private async Task<DonorAccessRequest> CurrentRequestAsync(Guid id, Guid donorId, Guid requestId, CancellationToken ct)
    {
        // Kod başka bir HTTP isteğinde kullanılmış olabilir. Listede görülen sürümü veritabanıyla karşılaştır.
        var cached = db.DonorAccessRequests.Local.FirstOrDefault(x => x.Id == requestId && x.TenantId == id && x.DonorId == donorId);
        if (cached != null && db.Entry(cached).State == EntityState.Unchanged)
            db.Entry(cached).State = EntityState.Detached;
        return await db.DonorAccessRequests.SingleOrDefaultAsync(x => x.TenantId == id && x.Id == requestId &&
            x.DonorId == donorId, ct) ?? throw new KeyNotFoundException();
    }

    public async Task RevokeAsync(Guid donorId, Guid requestId, Guid revision, CancellationToken ct = default)
    {
        var (id, actor, _) = await ScopeAsync(donorId, ct);
        var row = await CurrentRequestAsync(id, donorId, requestId, ct);
        if (row.Status == DonorAccessRequestStatus.Revoked) return;
        if (row.Revision != revision) throw new InvalidOperationException("Erişim talebi değişmiş.");
        row.Status = DonorAccessRequestStatus.Revoked;
        row.InvitationHash = null;
        row.SessionHash = null;
        row.RevokedAtUtc = DateTime.UtcNow;
        row.RevokedBy = actor;
        row.Revision = Guid.NewGuid();
        await SaveAsync($"{row.Id} erişim talebi iptal edildi", ct);
    }

    public async Task<string> IssueAccessAsync(Guid donorId, Guid requestId, Guid revision, CancellationToken ct = default)
    {
        var (id, _, donor) = await ScopeAsync(donorId, ct);
        var row = await CurrentRequestAsync(id, donorId, requestId, ct);
        if (row.Revision != revision || row.ContactRevision != donor.Revision || row.Status != DonorAccessRequestStatus.Prepared)
            throw new InvalidOperationException("Güncel, belgeli iletişim doğrulaması gereklidir.");
        var value = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24));
        row.InvitationHash = DonorActivityService.Hash(value);
        row.InvitationExpiresUtc = DateTime.UtcNow.AddHours(1);
        row.SessionHash = null; row.SessionExpiresUtc = null; row.RedeemedAtUtc = null; row.Revision = Guid.NewGuid();
        await SaveAsync($"Bağışçı erişim kodu hazırlandı ({requestId})", ct);
        return value;
    }

    public async Task<Guid> LinkCrmAsync(Guid donorId,DonorCrmInput input,CancellationToken ct=default)
    {
        var(id,actor,_)=await ScopeAsync(donorId,ct);
        if(input.CommandId==Guid.Empty)throw new InvalidOperationException("İşlem referansı zorunludur.");
        var previous=await db.DonorCrmLinks.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==input.CommandId,ct);
        if(previous is not null)
        {
            if(previous.DonorId!=donorId||previous.LinkedBy!=actor||previous.CrmContactId!=input.CrmContactId||previous.EvidenceId!=input.EvidenceId)
                throw new InvalidOperationException("İşlem referansı başka bir kayıt için kullanılmış.");
            if(previous.RevokedAtUtc.HasValue)throw new InvalidOperationException("CRM bağlantısı iptal edilmiş.");
            return previous.Id;
        }
        if(!await db.CrmContacts.AnyAsync(x=>x.TenantId==id&&x.Id==input.CrmContactId,ct)||
           !await db.EvidenceDocuments.AnyAsync(x=>x.TenantId==id&&x.Id==input.EvidenceId,ct))
            throw new InvalidOperationException("Aynı derneğe ait CRM kaydı ve eşleştirme belgesi gereklidir.");
        if(await db.DonorCrmLinks.AnyAsync(x=>x.TenantId==id&&x.CrmContactId==input.CrmContactId&&x.RevokedAtUtc==null,ct))
            throw new InvalidOperationException("CRM kaydı zaten bir bağışçıya bağlı.");
        var row=new DonorCrmLink{Id=input.CommandId,TenantId=id,Code=$"DCL-{input.CommandId:N}",DonorId=donorId,
            CrmContactId=input.CrmContactId,EvidenceId=input.EvidenceId,LinkedBy=actor};
        db.DonorCrmLinks.Add(row);await SaveAsync($"{row.Id} CRM bağı kaydedildi",ct);return row.Id;
    }

    public async Task RevokeCrmAsync(Guid donorId,Guid linkId,Guid revision,CancellationToken ct=default)
    {
        var(id,actor,_)=await ScopeAsync(donorId,ct);
        var row=await db.DonorCrmLinks.SingleOrDefaultAsync(x=>x.TenantId==id&&x.DonorId==donorId&&x.Id==linkId,ct)??throw new KeyNotFoundException();
        if(row.RevokedAtUtc.HasValue)return;
        if(row.Revision!=revision)throw new InvalidOperationException("CRM bağlantısı değişmiş.");
        row.RevokedAtUtc=DateTime.UtcNow;row.RevokedBy=actor;row.Revision=Guid.NewGuid();
        await SaveAsync($"{row.Id} CRM bağlantısı iptal edildi",ct);
    }

    private async Task SaveAsync(string action,CancellationToken ct)
    {
        AuditHelper.Append(db,tenant,user,action,"Bağışçılar");
        try{await db.SaveChangesAsync(ct);}catch(DbUpdateException){db.ChangeTracker.Clear();throw;}
    }
}
