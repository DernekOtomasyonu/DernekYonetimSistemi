using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

/// <summary>Üye portalı: yalnizca kendi kayitlari. Islemler ortak servis mantigini yeniden kullanir (DRY).</summary>
public interface IMemberPortalService
{
    Task<List<MemberSocialLink>> SocialLinksAsync(Guid memberId, CancellationToken ct = default);
    Task SaveSocialLinkAsync(Guid memberId, Guid? id, Guid? revision, string platform, string address, CancellationToken ct = default);
    Task RemoveSocialLinkAsync(Guid memberId, Guid id, Guid revision, CancellationToken ct = default);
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

    private async Task<IQueryable<MemberSocialLink>> OwnedLinksAsync(Guid memberId, CancellationToken ct)
    {
        var tenantId = await RequireOwnerAsync(memberId, ct);
        if (!await _db.Members.AnyAsync(x => x.Id == memberId && x.TenantId == tenantId && x.MembershipStatus == MembershipStatus.Active, ct))
            throw new UnauthorizedAccessException();
        return _db.Set<MemberSocialLink>().Where(x => x.TenantId == tenantId && x.MemberId == memberId);
    }

    public async Task<List<MemberSocialLink>> SocialLinksAsync(Guid memberId, CancellationToken ct = default) =>
        await (await OwnedLinksAsync(memberId, ct)).AsNoTracking().OrderBy(x => x.Platform).ThenBy(x => x.CreatedAtUtc).ToListAsync(ct);

    public async Task SaveSocialLinkAsync(Guid memberId, Guid? id, Guid? revision, string platform, string address, CancellationToken ct = default)
    {
        var links = await OwnedLinksAsync(memberId, ct);
        platform = platform.Trim();
        address = address.Trim();
        if (platform == "WhatsApp" && address.All(c => char.IsAsciiDigit(c) || "+ -()".Contains(c)))
        {
            var digits = string.Concat(address.Where(char.IsAsciiDigit));
            if (digits.Length is < 7 or > 15) throw new InvalidOperationException("WhatsApp numarasını ülke koduyla girin.");
            address = $"https://wa.me/{digits}";
        }
        if (platform == "Telegram" && address.StartsWith('@') && address.Length > 1 && address.Skip(1).All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
            address = $"https://t.me/{address[1..]}";
        if (platform.Length is < 1 or > 60 || !Uri.TryCreate(address, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0 || uri.Host.Length == 0 || uri.AbsoluteUri.Length > 500)
            throw new InvalidOperationException("Platform adını ve https:// ile başlayan profil adresini girin.");
        var url = uri.AbsoluteUri;
        if (await links.AnyAsync(x => x.Id != id && x.Url == url, ct))
            throw new InvalidOperationException("Bu profil bağlantısı zaten kayıtlı.");
        MemberSocialLink row;
        if (id.HasValue)
        {
            row = await links.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new InvalidOperationException("Bağlantı kaldırılmış.");
            await _db.Entry(row).ReloadAsync(ct);
            if (revision != row.Revision) throw new InvalidOperationException("Bağlantı değişti. Profili yeniden açın.");
        }
        else
        {
            row = new MemberSocialLink { TenantId = _tenant.TenantId!.Value, MemberId = memberId, Code = $"SOC-{Guid.NewGuid():N}" };
            _db.Add(row);
        }
        row.Platform = platform;
        row.Url = url;
        row.Revision = Guid.NewGuid();
        AuditHelper.Append(_db, _tenant, _user, "Üye sosyal profil bağlantısı kaydedildi", "Üye Profili");
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { _db.ChangeTracker.Clear(); throw new InvalidOperationException("Bağlantı kaydedilemedi. Listeyi yenileyin."); }
    }

    public async Task RemoveSocialLinkAsync(Guid memberId, Guid id, Guid revision, CancellationToken ct = default)
    {
        var links = await OwnedLinksAsync(memberId, ct);
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        if (await links.Where(x => x.Id == id && x.Revision == revision).ExecuteDeleteAsync(ct) == 0)
            throw new InvalidOperationException("Bağlantı değişti. Listeyi yenileyin.");
        AuditHelper.Append(_db, _tenant, _user, "Üye sosyal profil bağlantısı kaldırıldı", "Üye Profili");
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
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
