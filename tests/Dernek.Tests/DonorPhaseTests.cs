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
    public void SimilarProfilesRespectNamesCountriesTenantsAndDistinctIdentities()
    {
        var tenant = Guid.NewGuid();
        Donor Person(string name, string? number = null) => new()
        {
            TenantId = tenant, Name = name, Country = "Türkiye", ContactPhone = number
        };
        var a = Person("  Işık  İNCİ", "0 (532) 111 22 33");
        var b = Person("ışık inci", "+90 532 111 22 33");
        b.Country = "TR";
        var sameHouse = Person("Başka İsim", b.ContactPhone);
        var other = Person(b.Name, b.ContactPhone);
        other.TenantId = Guid.NewGuid();
        var unrelated = Person(b.Name);
        var matches = DonorProfileRules.FindMatches([a, b, sameHouse, other, unrelated]);
        Assert.Equal(2, matches.Count);
        Assert.Equal(new DonorMatch(b.Id, DonorMatchReason.Phone), matches[a.Id]);
        Assert.Equal(new DonorMatch(a.Id, DonorMatchReason.Phone), matches[b.Id]);

        b.ContactPhone = null;
        a.ContactEmail = "abc@test.invalid";
        b.ContactEmail = "  ABC@test.invalid";
        Assert.Equal(DonorMatchReason.Email, DonorProfileRules.FindMatches([a,b])[a.Id].Reason);
        b.Type = DonorProfileRules.Organization;
        Assert.Empty(DonorProfileRules.FindMatches([a,b]));
        b.Type = a.Type;
        a.IdentityNumber = "12345678901";
        b.IdentityNumber = "12345678902";
        Assert.Empty(DonorProfileRules.FindMatches([a,b]));
        b.IdentityNumber = "12345 678901";
        b.Country = "DE";
        Assert.Empty(DonorProfileRules.FindMatches([a,b]));
        b.Country = "Turkey";
        Assert.Equal(DonorMatchReason.Identity, DonorProfileRules.FindMatches([a,b])[b.Id].Reason);
        a.MemberId = b.MemberId = Guid.NewGuid();
        Assert.Equal(DonorMatchReason.Member, DonorProfileRules.FindMatches([a,b])[b.Id].Reason);
    }

    [Fact]
    public async Task RegistryWarnsForLegacyContactsWithoutChangingTransactionsOrDisclosingMatchesToFinanceOnly()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var tenant = new TenantContext();
        var user = new CurrentUserContext();
        await using var db = new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>().UseSqlite(connection).Options, tenant);
        await db.Database.EnsureCreatedAsync();
        var a = new Tenant { Code = "R", Slug = "registry" };
        tenant.Set(a.Id, null, null);
        var admin = new AppUser { TenantId = a.Id, Role = UserRole.TenantAdmin, Code = "A", Email = "admin@test.invalid" };
        db.AddRange(a,admin);
        await db.SaveChangesAsync();
        user.Set("Admin", null, admin.Id);
        var service = new MemberService(db, tenant, user);
        var existing = await service.SaveDonorProfileAsync(null, Profile("  Işık  İNCİ", ""));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveDonorProfileAsync(null, Profile("ışık inci","")));
        var legacy = new Donor { TenantId = a.Id, Name = "ışık inci", Code = "OLD", Country = "TR", ContactPhone = "+90 532 111 22 33" };
        db.AddRange(legacy, new Donation { TenantId = a.Id, Code = "TX", DonorId = legacy.Id, Amount = 99 });
        await db.SaveChangesAsync();
        var report = await service.GetDonorRegistryAsync();
        Assert.True(report.CanEdit);
        Assert.Equal(2, report.Matches.Count);
        Assert.Equal(legacy.Id, report.Matches[existing].OtherId);
        Assert.Equal(legacy.Id, (await db.Donations.SingleAsync()).DonorId);
        Assert.Equal(2, await db.Donors.CountAsync());
        db.Add(new TenantAccessProfile { TenantId = a.Id, UserId = admin.Id, ChangedByUserId = admin.Id, Finance = true });
        await db.SaveChangesAsync();
        var financial = await service.GetDonorRegistryAsync();
        Assert.True(financial.CanReadHistory);
        Assert.False(financial.CanEdit);
        Assert.Empty(financial.Matches);
        Assert.All(financial.Donors, d => { Assert.Null(d.ContactPhone); Assert.Null(d.ContactEmail); Assert.Null(d.IdentityNumber); });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetDonorAsync(existing));
    }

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
        var key = $"DonorDelivery:{organization.Id}:Email:";
        foreach (var invalid in new[] { ("Port", "0"), ("Port", "test"), ("Username", "sender") })
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                [key + "From"] = "test@example.invalid", [key + "Host"] = "smtp.example.invalid",
                [key + invalid.Item1] = invalid.Item2
            }).Build();
            var incomplete = new DonorInvitationDelivery(db, relationships, configuration);
            await Assert.ThrowsAsync<InvalidOperationException>(() => incomplete.QueueAsync(donor.Id, request, prepared.Revision));
        }
        Assert.False(await db.OperationEvents.AnyAsync(x => x.Kind == OperationEventKind.DonorInvitationQueued));
        var activity = new DonorActivityService(db);
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity());
        var invitation = await relationships.IssueAccessAsync(donor.Id, request, prepared.Revision);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => activity.RedeemAsync("other-tenant", invitation, default));
        var session = await activity.RedeemAsync(organization.Slug, invitation, default);
        Assert.Empty((await activity.ReadAsync(anonymous, session)).Orders);
        var anotherLogin = new ClaimsPrincipal(new ClaimsIdentity([], "portal"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => activity.ReadAsync(anotherLogin, session));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => activity.RedeemAsync(organization.Slug, invitation, default));
        var current = Assert.Single((await relationships.ListAsync(donor.Id)).Access);
        await relationships.RevokeAsync(donor.Id, request, current.Revision);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => activity.ReadAsync(anonymous, session));
    }

}
