using Dernek.Business.Services;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Tests;

public sealed class MemberImageTests
{
    [Fact]
    public async Task MemberCanUploadReplaceAndRemoveOwnImagesButNotAccessOtherMembers()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var tenant = new TenantContext();
        var member = new Member { TenantId=Guid.NewGuid(),Code="M1",FullName="Same Name" };
        var other = new Member { TenantId=member.TenantId,Code="M2",FullName="Same Name" };
        tenant.Set(member.TenantId,null,null);
        var user = new CurrentUserContext();
        var actor = new AppUser { TenantId=member.TenantId,MemberId=member.Id,Role=UserRole.Member,Code="U1",Email="member@test.invalid" };
        user.Set("Member",null,actor.Id);
        await using var db = new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>().UseSqlite(connection).Options,tenant);
        await db.Database.EnsureCreatedAsync();
        var association = new Tenant { Id = member.TenantId, Code = "M", Slug = "member" };
        db.AddRange(association,member,other,actor,new QurbaniRecord{TenantId=member.TenantId,MemberId=other.Id,DonorName=member.FullName,Code="Q1"});
        await db.SaveChangesAsync();
        var service = new MemberImageService(db,tenant,user);
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jqXkAAAAASUVORK5CYII=");
        await service.SaveAsync(member.Id,MemberImageKind.Avatar,png);
        await service.SaveAsync(member.Id,MemberImageKind.Cover,png);
        Assert.Equal(2,(await service.ListAsync(member.Id)).Count);
        Assert.Equal(png,(await service.ReadAsync(member.Id,MemberImageKind.Avatar))!.Content);
        await service.SaveAsync(member.Id,MemberImageKind.Avatar,png);
        Assert.Equal(2,await db.MemberProfileImages.CountAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ReadAsync(other.Id,MemberImageKind.Avatar));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.SaveAsync(other.Id,MemberImageKind.Cover,png));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.SaveAsync(member.Id,MemberImageKind.Cover,[1,2,3]));
        await service.SaveAsync(member.Id,MemberImageKind.Avatar,null);
        Assert.Null(await service.ReadAsync(member.Id,MemberImageKind.Avatar));
        var portal = new MemberPortalService(db,tenant,user);
        Assert.Empty(await portal.MyUnlinkedQurbaniAsync(member.Id));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>portal.GetMyMemberAsync(other.Id));
        var members = new MemberService(db,tenant,user);
        Task Edit(Guid id, string phone = "5551234567") => members.UpdateProfileAsync(id, phone,
            " test@example.invalid ", " Ankara ", "Çankaya", "Adres", "", false, true);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Edit(other.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Edit(member.Id, "abcdefghi"));
        await Edit(member.Id);
        Assert.Equal("test@example.invalid", (await portal.GetMyMemberAsync(member.Id))!.Email);
        Assert.NotEqual("test@example.invalid", (await db.Members.AsNoTracking().SingleAsync(m => m.Id == other.Id)).Email);
        Assert.Equal("member@test.invalid", (await db.Users.AsNoTracking().SingleAsync()).Email);
        member.MembershipStatus = MembershipStatus.Terminated;
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => portal.MyUnlinkedQurbaniAsync(member.Id));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Edit(member.Id));
        member.MembershipStatus = MembershipStatus.Active;
        association.Status = TenantStatus.UnderReview;
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ListAsync(member.Id));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => portal.MyDonationsAsync(member.Id));
    }
}
