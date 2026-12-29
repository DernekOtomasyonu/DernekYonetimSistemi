using Dernek.Business.Services;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Tests;

public sealed class OperationalRegistrationTests
{
    [Fact]
    public async Task OperationalRecordsPersistUnderTenantAndAudit()
    {
        await using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
        var tenant=new TenantContext();var id=Guid.NewGuid();tenant.Set(id,null,null);
        var user=new CurrentUserContext();var actor=new AppUser{TenantId=id,Code="U",Role=UserRole.TenantAdmin,Email="admin@test.invalid"};user.Set("Admin",null,actor.Id);
        await using var db=new DernekDbContext(new DbContextOptionsBuilder<DernekDbContext>().UseSqlite(connection).Options,tenant);
        var staff = new HrStaff { TenantId = id, FullName = "Görevli", Code = "P1" };
        await db.Database.EnsureCreatedAsync();db.AddRange(new Tenant { Id=id, Code="OPS", Slug="ops" },staff,actor,new Branch{TenantId=id,Code="B",Name="Merkez"});await db.SaveChangesAsync();
        var finance=new FinanceService(db,tenant,user);var aid=new AidService(db,tenant,user,finance);var project=new ProjectService(db,tenant,user,finance);var crm=new DigitalEnterpriseService(db,tenant,user);
        var date=DateTime.UtcNow.Date;
        await aid.AddSocialAidAsync(new(AidKind.InKindAid,"Aile","Gıda","Türkiye","İstanbul","1 koli",500,date,staff.Id,"REF-1"));
        var social=Assert.Single(await aid.ListSocialAidAsync());Assert.Equal(ProofStatus.PendingApproval,social.ProofStatus);
        await aid.ConfirmSocialAidAsync(social.Id);Assert.Equal(ProofStatus.Delivered,(await aid.ListSocialAidAsync()).Single().ProofStatus);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>aid.AddSocialAidAsync(new(AidKind.InKindAid,"Aile","Gıda","Türkiye","İstanbul","1 koli",500,date,staff.Id,"REF-1")));
        await aid.AddInventoryAsync(new("Gıda","Merkez",InventoryCategory.FoodParcel,10,"adet","LOT-1",date.AddDays(30)));
        await aid.AddSustainableAsync(new("Altyapı",SustainableModel.WaterWellAndInfrastructure,"Türkiye","İstanbul",10,1000));
        await project.AddAsync(new("Proje",ProjectKind.Project,"Merkez","Türkiye","İstanbul","Görevli",10000,20,date,date.AddDays(7),FundingModel.Flexible,null,null));
        await crm.AddCrmAsync(new("Partner","Kurum",CrmStage.InitialContact,"Görevli",1000,date));
        Assert.Equal(10,(await db.InKindInventory.SingleAsync()).StockQty);
        var program = await db.SustainablePrograms.SingleAsync();
        Assert.Equal(SustainableStatus.SeekingFunding, (await aid.FindSustainableAsync(program.Id))!.Status);
        Assert.Null(await aid.FindSustainableAsync(Guid.NewGuid()));
        Assert.Equal(ProjectStatus.Planned,(await db.ProjectEvents.SingleAsync()).Status);Assert.Equal("Partner",(await db.CrmContacts.SingleAsync()).ContactName);
        var stock=await db.InKindInventory.AsNoTracking().SingleAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(()=>aid.DispatchStockAsync(stock.Id,11,"Test dağıtım"));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>aid.DispatchStockAsync(stock.Id,-1,"Test dağıtım"));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>aid.DispatchStockAsync(stock.Id,3,""));
        await aid.DispatchStockAsync(stock.Id,3,"Test dağıtım");
        Assert.Equal(7,(await db.InKindInventory.AsNoTracking().SingleAsync()).StockQty);
        var movements = await aid.ListInventoryMovementsAsync();
        Assert.Equal(2, movements.Count);
        var dispatch = Assert.Single(movements, x => x.Kind == InventoryMovementKind.Dispatch);
        Assert.Equal(10, dispatch.PreviousStock); Assert.Equal(7, dispatch.RemainingStock); Assert.Equal(3, dispatch.Quantity);
        Assert.Equal("Test dağıtım", dispatch.Destination); Assert.Equal(actor.Id, dispatch.ActorUserId);
        var receipt = Assert.Single(movements, x => x.Kind == InventoryMovementKind.Receipt);
        Assert.Equal(10, receipt.RemainingStock); Assert.Equal(0, receipt.PreviousStock);
        Assert.Equal(7,await db.AuditLogs.CountAsync(x=>x.TenantId==id));Assert.Empty(await db.Donations.ToListAsync());
        tenant.Set(Guid.NewGuid(),null,null);await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>aid.ListSocialAidAsync());
    }
}
