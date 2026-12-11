using Dernek.Business.Services;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Tests;

public sealed class CampaignEvidenceReviewTests
{
    internal static async Task RunAsync(DernekDbContext db,TenantContext tenant,CurrentUserContext actor,Guid tenantId)
    {
        var creator=new AppUser{TenantId=tenantId,Role=UserRole.TenantAdmin,Code="CER-C",Email=$"{Guid.NewGuid():N}@test.invalid"};
        var reviewer=new AppUser{TenantId=tenantId,Role=UserRole.TenantAdmin,Code="CER-R",Email=$"{Guid.NewGuid():N}@test.invalid"};
        var evidence=new EvidenceDocument{TenantId=tenantId,Code="CER-E",Title="Synthetic archive document"};
        db.AddRange(creator,reviewer,evidence);await db.SaveChangesAsync();
        tenant.Set(tenantId,null,null);actor.Set("Creator",null,creator.Id);
        var operations=new CampaignOperationService(db,tenant,actor);
        var today=DateTime.UtcNow.Date;
        var operation=await operations.CreateAsync(new(Guid.NewGuid(),null,"Archive test",CampaignAidKind.Other,today,today.AddDays(2),"TR",null,100,null));
        var service=new CampaignEvidenceReviewService(db,tenant,actor);
        var input=new CampaignEvidenceInput(Guid.NewGuid(),operation,evidence.Id,"ARCHIVE-1");
        var key=await service.CreateAsync(input);Assert.Equal(key,await service.CreateAsync(input));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.CreateAsync(input with{Reference="Changed"}));
        var row=(await service.ListAsync()).Single(x=>x.Id==key);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.ReviewAsync(key,new(row.Revision,evidence.Id,true)));
        actor.Set("Reviewer",null,reviewer.Id);
        await service.ReviewAsync(key,new(row.Revision,evidence.Id,true));
        Assert.Equal(CampaignEvidenceReviewStatus.Reviewed,(await service.ListAsync()).Single(x=>x.Id==key).Status);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.ReviewAsync(key,new(row.Revision,evidence.Id,false)));
        tenant.Set(null,null,null);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ListAsync());
        tenant.Set(tenantId,null,null);
    }
    [Fact]
    public async Task EvidenceReviewIsIndependentAndScoped()
    {
        await using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
        var tenant=new TenantContext();var actor=new CurrentUserContext();
        await using var db=new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>().UseSqlite(connection).Options,tenant);
        await db.Database.EnsureCreatedAsync();var t=new Tenant{Code="CER",Slug="cer"};db.Add(t);await db.SaveChangesAsync();
        await RunAsync(db,tenant,actor,t.Id);
    }
}
