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
    public MemberPortalService(DernekDbContext db) => _db = db;

    public async Task<Member?> GetMyMemberAsync(Guid memberId, CancellationToken ct = default)
    {
        var db = _db;
        return await db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.Id == memberId && m.MembershipStatus == MembershipStatus.Active, ct);
    }

    public async Task<List<Donation>> MyDonationsAsync(Guid memberId, CancellationToken ct = default)
    {
        var db = _db;
        return await db.Donations.AsNoTracking().Where(d => d.MemberId == memberId).OrderByDescending(d => d.Date).ToListAsync(ct);
    }

    public async Task<List<QurbaniRecord>> MyQurbaniAsync(Guid memberId, string donorName, CancellationToken ct = default)
    {
        var db = _db;
        return await db.QurbaniRecords.AsNoTracking().Where(q => q.MemberId == memberId || q.DonorName == donorName).OrderByDescending(q => q.SlaughterDate).ToListAsync(ct);
    }
}
