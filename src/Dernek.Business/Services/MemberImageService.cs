using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed class MemberImageService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user)
{
    private async Task<Guid> AuthorizeAsync(Guid memberId, CancellationToken ct)
    {
        var id = tenant.TenantId ?? throw new UnauthorizedAccessException();
        var actor = user.UserId ?? throw new UnauthorizedAccessException();
        if (!await db.Users.AnyAsync(x => x.Id == actor && x.TenantId == id && x.MemberId == memberId && x.Role == UserRole.Member && x.IsActive, ct)
            || !await db.Members.AnyAsync(x => x.Id == memberId && x.TenantId == id && x.MembershipStatus == MembershipStatus.Active, ct))
            throw new UnauthorizedAccessException();
        return id;
    }
    public async Task<List<MemberImageKind>> ListAsync(Guid memberId, CancellationToken ct = default)
    {
        var id = await AuthorizeAsync(memberId, ct);
        return await db.MemberProfileImages.AsNoTracking().Where(x => x.TenantId == id && x.MemberId == memberId).Select(x=>x.Kind).ToListAsync(ct);
    }
    public async Task<MemberProfileImage?> ReadAsync(Guid memberId, MemberImageKind kind, CancellationToken ct = default)
    {
        var id = await AuthorizeAsync(memberId, ct);
        return await db.MemberProfileImages.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id&&x.MemberId==memberId&&x.Kind==kind,ct);
    }
    public async Task SaveAsync(Guid memberId, MemberImageKind kind, byte[]? content, CancellationToken ct = default)
    {
        var id = await AuthorizeAsync(memberId, ct);
        if (!Enum.IsDefined(kind)) throw new InvalidOperationException("Görsel türü geçersiz.");
        var mime = content is null ? null : TeamService.DetectPhotoType(content);
        var row = await db.MemberProfileImages.SingleOrDefaultAsync(x=>x.TenantId==id&&x.MemberId==memberId&&x.Kind==kind,ct);
        if(content is null) { if(row is null)return;db.MemberProfileImages.Remove(row); }
        else
        {
            if(row is null){row=new MemberProfileImage{TenantId=id,MemberId=memberId,Kind=kind,Code=$"IMG-{Guid.NewGuid():N}"}; db.MemberProfileImages.Add(row);}
            row.Content=content;row.ContentType=mime!;
        }
        AuditHelper.Append(db,tenant,user,"Üye profil görseli güncellendi","Üye Profili");
        await db.SaveChangesAsync(ct);
    }
}
