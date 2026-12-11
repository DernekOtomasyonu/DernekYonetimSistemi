using System.Security.Claims;
using Microsoft.Extensions.Configuration;
using Dernek.Business.Dtos;
using Dernek.Business.Services;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Tests;

public sealed class DonorPhaseTests
{
    private static DonorProfileDto Profile(string name,string identity)=>new(null,name,DonorProfileRules.Individual,identity,
        "05321112233","test@example.invalid","Türkiye","","","","","","Düzenli",null,false,
        true,"notice","Yazılı",false,false,"","");

    [Fact]
    public async Task ProfileReplayVersionAndRelationshipEvidenceAreTenantScoped()
    {
        await using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
        var tenant=new TenantContext();var user=new CurrentUserContext();
        await using var db=new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>().UseSqlite(connection).Options,tenant);
        await db.Database.EnsureCreatedAsync();
        var a=new Tenant{Code="A",Slug="a"};var b=new Tenant{Code="B",Slug="b"};
        var admin=new AppUser{TenantId=a.Id,Role=UserRole.TenantAdmin,Code="A",Email="a@example.invalid"};
        var other=new AppUser{TenantId=b.Id,Role=UserRole.TenantAdmin,Code="B",Email="b@example.invalid"};
        var proof=new EvidenceDocument{TenantId=a.Id,Code="PROOF",Title="Synthetic record"};
        var foreignProof=new EvidenceDocument{TenantId=b.Id,Code="OTHER",Title="Synthetic record"};
        var crm=new CrmContact{TenantId=a.Id,Code="CRM",ContactName="Test contact"};
        db.AddRange(a,b,admin,other,proof,foreignProof,crm);await db.SaveChangesAsync();
        var service=new MemberService(db,tenant,user);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.SearchDonorsAsync(null,null,0,50));
        tenant.Set(a.Id,null,null);user.Set("Admin",null,admin.Id);
        var command=Guid.NewGuid();var dto=Profile("Same name","12345678901");
        var id=await service.SaveDonorProfileAsync(null,dto,commandId:command);
        Assert.Equal(id,await service.SaveDonorProfileAsync(null,dto,commandId:command));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.SaveDonorProfileAsync(null,dto with{Name="Changed"},commandId:command));
        var second=await service.SaveDonorProfileAsync(null,Profile("Same name","12345678902"));
        Assert.NotEqual(id,second);
        Assert.Equal(2,(await service.SearchDonorsAsync("Same name",null,0,50)).Count);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.SaveDonorProfileAsync(null,Profile("Another","12345678901")));
        var donor=await service.GetDonorAsync(id);
        var relationships=new DonorRelationshipService(db,tenant,user);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>relationships.PrepareAsync(id,new(Guid.NewGuid(),DonorAccessChannel.Email,foreignProof.Id)));
        var requestInput=new DonorAccessInput(Guid.NewGuid(),DonorAccessChannel.Email,proof.Id);
        var request=await relationships.PrepareAsync(id,requestInput);
        Assert.Equal(request,await relationships.PrepareAsync(id,requestInput));
        var prepared=Assert.Single((await relationships.ListAsync(id)).Access);
        Assert.False(prepared.ContactChanged);
        await service.SaveDonorProfileAsync(id,dto with{Email="updated@example.invalid"},expectedRevision:donor.Revision);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.SaveDonorProfileAsync(id,dto,expectedRevision:donor.Revision));
        Assert.True(Assert.Single((await relationships.ListAsync(id)).Access).ContactChanged);
        await relationships.RevokeAsync(id,request,prepared.Revision);
        Assert.Equal(DonorAccessRequestStatus.Revoked,Assert.Single((await relationships.ListAsync(id)).Access).Status);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>relationships.PrepareAsync(id,requestInput));
        var link=await relationships.LinkCrmAsync(id,new(Guid.NewGuid(),crm.Id,proof.Id));
        var linked=Assert.Single((await relationships.ListAsync(id)).Crm);
        Assert.Equal(link,linked.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>relationships.LinkCrmAsync(second,new(Guid.NewGuid(),crm.Id,proof.Id)));
        await relationships.RevokeCrmAsync(id,link,linked.Revision);
        Assert.NotNull(Assert.Single((await relationships.ListAsync(id)).Crm).RevokedAtUtc);
        await relationships.LinkCrmAsync(second,new(Guid.NewGuid(),crm.Id,proof.Id));
        tenant.Set(b.Id,null,null);user.Set("Other",null,other.Id);
        Assert.Empty(await service.SearchDonorsAsync(null,null,0,50));
        await Assert.ThrowsAsync<KeyNotFoundException>(()=>service.GetDonorAsync(id));
        await Assert.ThrowsAsync<KeyNotFoundException>(()=>relationships.ListAsync(id));
        var own=await service.SaveDonorProfileAsync(null,dto);
        Assert.NotEqual(id,own);
        tenant.Clear();await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ListDonorsAsync());
    }

    [Fact]
    public async Task DonorInvitationRequiresConfigurationAndSessionIsSingleUseAndRevocable()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var tenant = new TenantContext();
        var user = new CurrentUserContext();
        await using var db = new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>().UseSqlite(connection).Options, tenant);
        await db.Database.EnsureCreatedAsync();
        var organization = new Tenant { Code = "DONOR", Slug = "donor-test", Status = TenantStatus.Active };
        var admin = new AppUser { TenantId = organization.Id, Role = UserRole.TenantAdmin, Code = "ADMIN", Email = "admin@example.invalid" };
        var donor = new Donor { TenantId = organization.Id, Code = "DONOR-1", Name = "Test donor", ContactEmail = "donor@example.invalid", EmailCommunicationConsent = true };
        var proof = new EvidenceDocument { TenantId = organization.Id, Code = "PROOF", Title = "Synthetic proof" };
        db.AddRange(organization, admin, donor, proof);
        await db.SaveChangesAsync();
        tenant.Set(organization.Id, null, null);
        user.Set("Admin", null, admin.Id);
        var relationships = new DonorRelationshipService(db, tenant, user);
        var request = await relationships.PrepareAsync(donor.Id, new(Guid.NewGuid(), DonorAccessChannel.Email, proof.Id));
        var prepared = Assert.Single((await relationships.ListAsync(donor.Id)).Access);
        var delivery = new DonorInvitationDelivery(db, relationships, new ConfigurationBuilder().Build());
        await Assert.ThrowsAsync<InvalidOperationException>(() => delivery.QueueAsync(donor.Id, request, prepared.Revision));
        Assert.False(await db.OperationEvents.AnyAsync(x => x.Kind == OperationEventKind.DonorInvitationQueued));
        var activity = new DonorActivityService(db);
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity());
        var invitation = await relationships.IssueAccessAsync(donor.Id, request, prepared.Revision);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => activity.RedeemAsync("other-tenant", invitation, default));
        var session = await activity.RedeemAsync(organization.Slug, invitation, default);
        Assert.Empty((await activity.ReadAsync(anonymous, session)).Orders);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => activity.RedeemAsync(organization.Slug, invitation, default));
        var current = Assert.Single((await relationships.ListAsync(donor.Id)).Access);
        await relationships.RevokeAsync(donor.Id, request, current.Revision);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => activity.ReadAsync(anonymous, session));
    }

}
