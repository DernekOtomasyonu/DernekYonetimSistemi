using Dernek.Common.Enums;
using Dernek.Common.Security;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

internal static class PermissionPolicy
{
    internal static async Task RequirePlatformAsync(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user, CancellationToken ct)
    {
        if (!tenant.IsPlatformAdmin || user.UserId is not Guid actor ||
            !await db.Users.AsNoTracking().AnyAsync(u => u.Id == actor && u.Role == UserRole.PlatformAdmin && u.IsActive, ct))
            throw new UnauthorizedAccessException("Etkin platform yöneticisi oturumu gereklidir.");
    }

    internal static IQueryable<Member> MemberAccount(DernekDbContext db, Guid tenant, Guid actor) =>
        from u in db.Users.AsNoTracking()
        join m in db.Members.AsNoTracking() on new { u.TenantId, Id = u.MemberId }
            equals new { TenantId = (Guid?)m.TenantId, Id = (Guid?)m.Id }
        where u.TenantId == tenant && u.Id == actor && u.IsActive && u.Role == UserRole.Member &&
              m.TenantId == tenant && m.MembershipStatus == MembershipStatus.Active &&
              db.Tenants.Any(t => t.Id == tenant && t.Status == TenantStatus.Active)
        select m;

    internal static async Task<Guid> MemberOwnerAsync(DernekDbContext db, ITenantContext tenant,
        ICurrentUserContext user, Guid memberId, CancellationToken ct)
    {
        var id = tenant.TenantId ?? throw new UnauthorizedAccessException();
        var actor = user.UserId ?? throw new UnauthorizedAccessException();
        if (!await MemberAccount(db, id, actor).AnyAsync(m => m.Id == memberId, ct))
            throw new UnauthorizedAccessException();
        return id;
    }

    internal static async Task<(Guid Tenant, Guid Actor)> ScopeAsync(DernekDbContext db, ITenantContext tenant,
        ICurrentUserContext user, PermissionArea area, CancellationToken ct)
    {
        var id = tenant.TenantId ?? throw new UnauthorizedAccessException();
        var actor = user.UserId ?? throw new UnauthorizedAccessException();
        await EnsureAsync(db, id, actor, area, ct);
        if (!await db.Tenants.AnyAsync(t => t.Id == id && t.Status == TenantStatus.Active, ct))
            throw new UnauthorizedAccessException();
        return (id, actor);
    }

    internal static async Task<(Guid Tenant, Guid Actor)> FinanceScopeAsync(DernekDbContext db, ITenantContext tenant,
        ICurrentUserContext user, CancellationToken ct, bool compliance = false)
    {
        var (id, actor) = await ScopeAsync(db, tenant, user, PermissionArea.Finance, ct);
        if (compliance) await EnsureAsync(db, id, actor, PermissionArea.Compliance, ct);
        return (id, actor);
    }

    public static async Task EnsureAsync(DernekDbContext db, Guid tenantId, Guid actor, PermissionArea area, CancellationToken ct)
    {
        var login=await db.Users.AsNoTracking().SingleOrDefaultAsync(u=>u.Id==actor&&u.IsActive,ct);
        if(login?.Role==UserRole.PlatformAdmin)return;
        if(login?.Role!=UserRole.TenantAdmin||login.TenantId!=tenantId)throw new UnauthorizedAccessException("Yetkili dernek oturumu gereklidir.");
        var profile=await db.TenantAccessProfiles.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==tenantId&&x.UserId==actor,ct);
        // Mevcut yönetici hesapları profil tanımlanana kadar eski yetkilerini korur.
        if(profile is null)return;
        var allowed=area switch{PermissionArea.Finance=>profile.Finance,PermissionArea.Accounting=>profile.Accounting,PermissionArea.Compliance=>profile.Compliance,PermissionArea.Privacy=>profile.Privacy,PermissionArea.Archive=>profile.Archive,PermissionArea.Membership=>profile.Membership,PermissionArea.AccessManagement=>profile.AccessManagement,_=>false};
        if(!allowed)throw new UnauthorizedAccessException("Bu işlem için gerekli yetki tanımlanmamış.");
    }
}

public sealed class AccessManagementService(DernekDbContext db,ITenantContext tenant,ICurrentUserContext user)
{
    private async Task<(Guid Tenant,Guid Actor)> AuthorizeAsync(CancellationToken ct)
    {
        var id=tenant.TenantId??throw new InvalidOperationException("Dernek seçilmelidir.");var actor=user.UserId??throw new UnauthorizedAccessException();
        await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.AccessManagement,ct);return(id,actor);
    }
    public sealed record AccessRow(Guid UserId,string Name,bool Finance,bool Accounting,bool Compliance,bool Privacy,bool Archive,bool Membership,bool AccessManagement,bool Customized, Guid? AnimalReviewMandateId = null, Guid? RegistryRegionId = null);
    public async Task<TenantAccessProfile?> MyProfileAsync(CancellationToken ct=default)
    {
        if(!tenant.TenantId.HasValue||!user.UserId.HasValue)return null;
        return await db.TenantAccessProfiles.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==tenant.TenantId&&x.UserId==user.UserId,ct);
    }
    public async Task<List<AccessRow>> ListAsync(CancellationToken ct=default)
    {
        var(id,_)=await AuthorizeAsync(ct);
        var accounts=await db.Users.AsNoTracking().Where(x=>x.TenantId==id&&x.IsActive&&x.Role==UserRole.TenantAdmin).OrderBy(x=>x.FullName).ToListAsync(ct);
        var profiles=await db.TenantAccessProfiles.AsNoTracking().Where(x=>x.TenantId==id).ToDictionaryAsync(x=>x.UserId,ct);
        return accounts.Select(a=>{var p=profiles.GetValueOrDefault(a.Id);return new AccessRow(a.Id,a.FullName,p?.Finance??true,p?.Accounting??true,p?.Compliance??true,p?.Privacy??true,p?.Archive??true,p?.Membership??true,p?.AccessManagement??true,p!=null,p?.AnimalReviewMandateId,p?.RegistryRegionId);}).ToList();
    }
    public async Task CreateManagerAsync(string name,string email,string password,AccessRow permissions,CancellationToken ct=default)
    {
        var(id,actor)=await AuthorizeAsync(ct);
        name=name.Trim();email=email.Trim().ToLowerInvariant();
        if(name.Length is <2 or >200||email.Length>254||!System.Net.Mail.MailAddress.TryCreate(email,out var parsed)||parsed.Address!=email||
            password.Length is <12 or >128||!password.Any(char.IsLetter)||!password.Any(char.IsDigit))
            throw new InvalidOperationException("Geçerli ad, e-posta ve en az 12 karakterli harf/rakam içeren parola zorunludur.");
        if(await db.Users.AnyAsync(x=>x.TenantId==id&&x.Email==email,ct))throw new InvalidOperationException("Bu e-posta kayıtlı.");
        await ValidateMandateAsync(id, permissions.AnimalReviewMandateId, permissions.RegistryRegionId, ct);
        var login=new AppUser{TenantId=id,Code=$"USR-{Guid.NewGuid():N}",FullName=name,Email=email,Role=UserRole.TenantAdmin,IsActive=true,PasswordHash=PasswordHasher.Hash(password)};
        db.Users.Add(login);
        db.TenantAccessProfiles.Add(new TenantAccessProfile{TenantId=id,UserId=login.Id,Code=$"ACL-{Guid.NewGuid():N}",RegistryRegionId=permissions.RegistryRegionId,AnimalReviewMandateId=permissions.AnimalReviewMandateId,Finance=permissions.Finance,Accounting=permissions.Accounting,Compliance=permissions.Compliance,Privacy=permissions.Privacy,Archive=permissions.Archive,Membership=permissions.Membership,AccessManagement=permissions.AccessManagement,ChangedByUserId=actor});
        AuditHelper.Append(db,tenant,user,$"{login.Id} yönetici hesabı ve yetki profili oluşturuldu","Yetki Yönetimi");await db.SaveChangesAsync(ct);
    }
    public async Task SaveAsync(AccessRow row,CancellationToken ct=default)
    {
        var(id,actor)=await AuthorizeAsync(ct);
        if(row.UserId==actor)throw new InvalidOperationException("Kendi yetkilerinizi değiştiremezsiniz.");
        if(!await db.Users.AnyAsync(x=>x.TenantId==id&&x.Id==row.UserId&&x.IsActive&&x.Role==UserRole.TenantAdmin,ct))throw new InvalidOperationException("Yönetici hesabı bulunamadı.");
        await ValidateMandateAsync(id, row.AnimalReviewMandateId, row.RegistryRegionId, ct);
        var profile=await db.TenantAccessProfiles.SingleOrDefaultAsync(x=>x.TenantId==id&&x.UserId==row.UserId,ct);
        if(profile==null){profile=new TenantAccessProfile{TenantId=id,UserId=row.UserId,Code=$"ACL-{Guid.NewGuid():N}"};db.TenantAccessProfiles.Add(profile);}
        profile.RegistryRegionId=row.RegistryRegionId;
        profile.AnimalReviewMandateId=row.AnimalReviewMandateId;
        profile.Finance=row.Finance;profile.Accounting=row.Accounting;profile.Compliance=row.Compliance;profile.Privacy=row.Privacy;profile.Archive=row.Archive;profile.Membership=row.Membership;profile.AccessManagement=row.AccessManagement;profile.ChangedByUserId=actor;
        AuditHelper.Append(db,tenant,user,$"{row.UserId} yetki profili güncellendi","Yetki Yönetimi");await db.SaveChangesAsync(ct);
    }
    public async Task<List<OperationRegion>> RegistryRegionsAsync(CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        return await db.OperationRegions.AsNoTracking().Where(x => x.TenantId == id).OrderBy(x => x.NormalizedPath).ToListAsync(ct);
    }
    private async Task ValidateMandateAsync(Guid tenantId, Guid? evidence, Guid? region, CancellationToken ct)
    {
        if (region.HasValue && !await db.OperationRegions.AnyAsync(x => x.TenantId == tenantId && x.Id == region, ct))
            throw new InvalidOperationException("Yetki bölgesi bulunamadı.");
        if (evidence.HasValue && !await db.EvidenceDocuments.AnyAsync(x => x.TenantId == tenantId && x.Id == evidence, ct))
            throw new InvalidOperationException("Yetkilendirme belgesi bulunamadı.");
    }
    public async Task<List<AuditLogEntry>> ListAuditAsync(CancellationToken ct=default)
    {
        var(id,_)=await AuthorizeAsync(ct);return await db.AuditLogs.AsNoTracking().Where(x=>x.TenantId==id).OrderByDescending(x=>x.CreatedAtUtc).Take(2000).ToListAsync(ct);
    }
}
