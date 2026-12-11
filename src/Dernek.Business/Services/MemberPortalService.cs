using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

/// <summary>Üye portalı: yalnizca kendi kayitlari. Islemler ortak servis mantigini yeniden kullanir (DRY).</summary>
public interface IMemberPortalService
{
    Task<Member?> GetMyMemberAsync(Guid memberId, CancellationToken ct = default);
    Task<List<Donation>> MyDonationsAsync(Guid memberId, CancellationToken ct = default);
    Task<List<QurbaniRecord>> MyQurbaniAsync(Guid memberId, string donorName, CancellationToken ct = default);
}

public sealed class MemberPortalService : IMemberPortalService
{
    private readonly DernekDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ICurrentUserContext _user;
    public MemberPortalService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user)
    { _db = db; _tenant = tenant; _user = user; }

    private async Task<Guid> RequireOwnerAsync(Guid memberId, CancellationToken ct)
    {
        var tenantId = _tenant.TenantId ?? throw new UnauthorizedAccessException();
        var actor = _user.UserId ?? throw new UnauthorizedAccessException();
        if (!await _db.Users.AnyAsync(x => x.Id == actor && x.TenantId == tenantId &&
            x.MemberId == memberId && x.Role == UserRole.Member && x.IsActive, ct))
            throw new UnauthorizedAccessException();
        return tenantId;
    }

    public async Task<Member?> GetMyMemberAsync(Guid memberId, CancellationToken ct = default)
    {
        var tenantId = await RequireOwnerAsync(memberId, ct);
        var db = _db;
        return await db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.TenantId == tenantId && m.Id == memberId && m.MembershipStatus == MembershipStatus.Active, ct);
    }

    public async Task<List<Donation>> MyDonationsAsync(Guid memberId, CancellationToken ct = default)
    {
        var tenantId = await RequireOwnerAsync(memberId, ct);
        var db = _db;
        return await db.Donations.AsNoTracking().Where(d => d.TenantId == tenantId && d.MemberId == memberId).OrderByDescending(d => d.Date).ToListAsync(ct);
    }

    public async Task<List<QurbaniRecord>> MyQurbaniAsync(Guid memberId, string donorName, CancellationToken ct = default)
    {
        var tenantId = await RequireOwnerAsync(memberId, ct);
        var db = _db;
        // Aynı adlı üyelerin kayıtları birbirine karışmamalı.
        return await db.QurbaniRecords.AsNoTracking().Where(q => q.TenantId == tenantId && q.MemberId == memberId).OrderByDescending(q => q.SlaughterDate).ToListAsync(ct);
    }
}
