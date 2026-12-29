using Dernek.Business.Dtos;
using Dernek.Business.Services;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Tests;

/// <summary>Is kurallari: bagis -&gt; makbuz+nakit+kampanya; aidat tahsilati -&gt; nakit; kurban -&gt; bagis kaydi.</summary>
public class ServiceFlowTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly TenantContext _tenant = new();
    private readonly CurrentUserContext _user = new();
    private readonly Tenant _t1 = new() { Code = "ASSOC-01", Name = "DernekOtomasyonu", Slug = "dernekotomasyonu", City = "İstanbul" };

    public ServiceFlowTests()
    {
        _connection.Open();
        _tenant.Set(_t1.Id, "dernekotomasyonu", "DernekOtomasyonu");
        _user.Set("Test Kullanıcı", "test@dernekotomasyonu.org", null);
        using var db = Create();
        db.Database.EnsureCreated();
        db.Tenants.Add(_t1);
        db.Branches.Add(new Branch { TenantId = _t1.Id, Code = "SUB-1", Name = "İstanbul Genel Merkez", City = "İstanbul", Type = BranchType.Headquarters, Manager = "Müdür", MemberCount = 1, MonthlyBudgetTry = 100000 });
        db.Campaigns.Add(new Campaign { TenantId = _t1.Id, Code = "KMP-1", Title = "Kış Fonu", Category = "Acil", TargetTry = 100000, RaisedTry = 10000, FixedRaisedTry = 4000, FlexibleRaisedTry = 6000, Supporters = 2, DaysLeft = 10, Status = CampaignStatus.Live });
        db.Members.Add(new Member { TenantId = _t1.Id, Code = "UYE-1", FullName = "Borçlu Üye", Email = "borclu@ornek.org", Phone = "05320000000", Branch = "İstanbul Genel Merkez", DuesStatus = DuesStatus.Overdue, AnnualDuesAmount = 2400, Currency = CurrencyCode.TRY, JoinedDate = DateTime.UtcNow, LastPaymentDate = DateTime.UtcNow.AddYears(-1), TcOrTaxId = "12345678901", City = "İstanbul", Address = "Adres", KvkkConsent = true, BylawConsent = true });
        db.SaveChanges();
    }

    private DernekDbContext Create()
    {
        var options = new DbContextOptionsBuilder<DernekDbContext>().UseSqlite(_connection).Options;
        return new DernekDbContext(options, _tenant);
    }

    private async Task<(string Account, Guid Evidence)> PaymentProofAsync(DernekDbContext db)
    {
        var finance = new FinanceService(db, _tenant, _user);
        var compliance = new ComplianceService(db, _tenant, _user);
        await finance.CreateAccountAsync("Test kasa", FinanceAccountKind.Cash, "", "", CurrencyCode.TRY);
        await compliance.AddEvidenceAsync("Ödeme kanıtı", "payment.pdf", System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 test payment"));
        return ((await finance.ListAccountsAsync()).Single().Id.ToString(), (await compliance.ListEvidenceAsync()).First(x => x.Title == "Ödeme kanıtı").Id);
    }

    [Fact]
    public async Task TelegramUpload_CreatesCrmContactAndDeduplicatesVideo()
    {
        using var db=Create();
        var service=new TelegramService(db,_tenant,_user,new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider());
        var identity=new TelegramService.TelegramIdentity(10001,"Test Gönderen","testuser");
        var video=new byte[24]; System.Text.Encoding.ASCII.GetBytes("ftyp").CopyTo(video,4);
        var first=await service.StoreVideoAsync(_t1.Id,identity,"video.mp4",video,"Test açıklaması",default);
        var duplicate=await service.StoreVideoAsync(_t1.Id,identity,"video.mp4",video,"Test açıklaması",default);
        Assert.Equal(first,duplicate);
        var contact=Assert.Single(await db.CrmContacts.ToListAsync());
        var record=Assert.Single(await db.TelegramVideos.ToListAsync());
        Assert.Equal(contact.Id,record.CrmContactId);Assert.Equal(identity.Id,contact.TelegramUserId);
        Assert.Equal(TelegramVideoStatus.PendingReview,record.Status);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.StoreVideoAsync(_t1.Id,identity,"bad.exe",new byte[24],"",default));
    }

    [Fact]
    public void TelegramInitData_ValidatesSyntheticSignedIdentity()
    {
        const string token = "synthetic-unit-test-token";
        var now=DateTimeOffset.UtcNow;
        var userJson = "{\"id\":10001,\"first_name\":\"Test\",\"username\":\"tester\"}";
        var date=now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);
        var material=$"auth_date={date}\nuser={userJson}";
        var key=System.Security.Cryptography.HMACSHA256.HashData(System.Text.Encoding.UTF8.GetBytes("WebAppData"),System.Text.Encoding.UTF8.GetBytes(token));
        var hash=Convert.ToHexString(System.Security.Cryptography.HMACSHA256.HashData(key,System.Text.Encoding.UTF8.GetBytes(material)));
        var data=$"auth_date={date}&user={Uri.EscapeDataString(userJson)}&hash={hash}";
        var identity=TelegramService.ValidateInitData(token,data,now);
        Assert.Equal(10001L,identity.Id);Assert.Equal("Test",identity.Name);
        Assert.Throws<UnauthorizedAccessException>(()=>TelegramService.ValidateInitData(token,data,now.AddHours(1)));
    }

    [Fact]
    public void TelegramInitData_RejectsMissingOrExpiredSession()
    {
        Assert.Throws<UnauthorizedAccessException>(()=>TelegramService.ValidateInitData("synthetic-test-token","",DateTimeOffset.UtcNow));
        Assert.Throws<UnauthorizedAccessException>(()=>TelegramService.ValidateInitData("synthetic-test-token","auth_date=0&user=%7B%7D&hash="+new string('0',64),DateTimeOffset.UtcNow));
    }

    [Fact]
    public async Task BankReconciliation_MatchesExactMovementAndLocksPeriod()
    {
        using var db=Create();
        var first=new AppUser{TenantId=_t1.Id,Role=UserRole.TenantAdmin,Email="bank-first@test.org",FullName="First"};
        var second=new AppUser{TenantId=_t1.Id,Role=UserRole.TenantAdmin,Email="bank-second@test.org",FullName="Second"};
        db.Users.AddRange(first,second);await db.SaveChangesAsync();_user.Set(first.FullName,first.Email,first.Id);
        var finance=new FinanceService(db,_tenant,_user);var compliance=new ComplianceService(db,_tenant,_user);var accounting=new AccountingService(db,_tenant,_user);
        await compliance.AddEvidenceAsync("Ekstre","statement.pdf",System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 test"));
        var evidence=Assert.Single(await compliance.ListEvidenceAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            finance.CreateAccountAsync("Test banka", FinanceAccountKind.Bank, "Banka", "Hesap referansı", CurrencyCode.TRY));
        db.Banks.Add(new BankDefinition { Name = "Banka", NameKey = "BANKA", CountryCode = "TR" });
        await db.SaveChangesAsync();
        await finance.CreateAccountAsync("Test banka",FinanceAccountKind.Bank,"Banka","Hesap referansı",CurrencyCode.TRY);
        var account=Assert.Single(await finance.ListAccountsAsync());
        await accounting.ConfigurePostingAccountAsync(PostingPurpose.Bank,"102","Bankalar",evidence.Id);
        await accounting.ConfigurePostingAccountAsync(PostingPurpose.OtherIncome,"600","Gelir",evidence.Id);
        var day=new DateTime(DateTime.UtcNow.Year-1,12,1,0,0,0,DateTimeKind.Utc);
        var entry=new CashflowEntry{TenantId=_t1.Id,Code="BANK-1",Date=day,Description="Test gelir",Category=CashflowCategory.Grant,Direction=FlowDirection.In,Amount=200,Currency=CurrencyCode.TRY,Status=MovementStatus.Pending};
        db.CashflowEntries.Add(entry);await db.SaveChangesAsync();
        await finance.ConfirmOtherIncomeAsync(entry.Id,account.Id.ToString(),"R-1",paymentEvidenceId:evidence.Id);
        Assert.Contains(await db.LedgerEntries.ToListAsync(),x=>x.AccountCode=="102"&&x.DebitTry==200);
        await accounting.OpenPeriodAsync(day.Year);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>accounting.ClosePeriodAsync(day.Year,evidence.Id));
        await accounting.ImportStatementAsync(account.Id,evidence.Id,day,day,100,300,$"date;reference;amount;description\n{day:yyyy-MM-dd};R-1;200;Gelir");
        var statement=Assert.Single(await accounting.ListStatementsAsync());
        var line=Assert.Single(await accounting.ListStatementLinesAsync(statement.Id));
        await accounting.MatchAsync(line.Id,entry.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>accounting.FinalizeStatementAsync(statement.Id));
        _user.Set(second.FullName,second.Email,second.Id);
        using var other = Create();
        var movement = other.CashflowEntries.Where(x => x.Id == entry.Id);
        await movement.ExecuteUpdateAsync(q => q.SetProperty(x => x.PaymentReference, "CHANGED"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => accounting.FinalizeStatementAsync(statement.Id));
        Assert.Null(Assert.Single(await accounting.ListStatementsAsync()).ReconciledAtUtc);
        await movement.ExecuteUpdateAsync(q => q.SetProperty(x => x.PaymentReference, "R-1"));
        await accounting.FinalizeStatementAsync(statement.Id);
        await movement.ExecuteUpdateAsync(q => q.SetProperty(x => x.PaymentReference, "CHANGED"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => accounting.ClosePeriodAsync(day.Year, evidence.Id));
        await movement.ExecuteUpdateAsync(q => q.SetProperty(x => x.PaymentReference, "R-1"));
        await accounting.ClosePeriodAsync(day.Year,evidence.Id);
        Assert.NotNull((await accounting.ListPeriodsAsync()).Single().ClosedAtUtc);
        var another=new CashflowEntry{TenantId=_t1.Id,Code="BANK-2",Date=day,Description="Yeni",Direction=FlowDirection.In,Category=CashflowCategory.Grant,Amount=100,Currency=CurrencyCode.TRY,Status=MovementStatus.Pending};
        db.CashflowEntries.Add(another);await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(()=>finance.ConfirmOtherIncomeAsync(another.Id,account.Id.ToString(),"R-2",paymentEvidenceId:evidence.Id));
    }

    [Fact]
    public async Task BalancedOrphanLedgerDoesNotAllowClosingPeriod()
    {
        using var db = Create();
        await SetRecorderAsync(db);
        var accounting = new AccountingService(db, _tenant, _user);
        var proof = await PaymentProofAsync(db);
        var day = DateTime.UtcNow.Date.AddYears(-1);
        await accounting.OpenPeriodAsync(day.Year);
        var orphan = new LedgerEntry { TenantId = _t1.Id, Code = "J-1", CashflowEntryId = Guid.NewGuid(), Date = day, DebitTry = 1 };
        var offset = new LedgerEntry { TenantId = _t1.Id, Code = "J-2", CashflowEntryId = orphan.CashflowEntryId, Date = day, CreditTry = 1 };
        db.AddRange(orphan, offset);
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => accounting.ClosePeriodAsync(day.Year, proof.Evidence));
        Assert.Null(Assert.Single(await accounting.ListPeriodsAsync()).ClosedAtUtc);
    }

    [Fact]
    public async Task PrivacyOperations_TracksDeadlineAndOnlyRemovesApprovedOptionalFields()
    {
        using var db=Create();
        var first=new AppUser{TenantId=_t1.Id,Role=UserRole.TenantAdmin,Email="privacy-first@test.org",FullName="First"};
        var second=new AppUser{TenantId=_t1.Id,Role=UserRole.TenantAdmin,Email="privacy-second@test.org",FullName="Second"};
        var donor=new Donor{TenantId=_t1.Id,Name="Bağışçı",IdentityNumber="12345678901",ContactEmail="contact@test.org",ContactPhone="05320000000",LastDonationDate=DateTime.UtcNow.AddYears(-1),EmailCommunicationConsent=true};
        db.AddRange(first,second,donor);await db.SaveChangesAsync();_user.Set(first.FullName,first.Email,first.Id);
        var service=new PrivacyOperationsService(db,_tenant,_user);var compliance=new ComplianceService(db,_tenant,_user);
        await compliance.AddEvidenceAsync("Başvuru ve işlem kanıtı","proof.pdf",System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 test"));
        var proof=Assert.Single(await compliance.ListEvidenceAsync());
        var received=DateTime.UtcNow.AddDays(-3).Date;
        await service.CreateRequestAsync(PrivacyRequestKind.Erasure,null,donor.Id,"","Talep",received,proof.Id);
        var request=Assert.Single(await service.ListRequestsAsync());
        Assert.Equal(received.AddDays(30),request.DueDateUtc);
        await service.VerifyRequestAsync(request.Id,proof.Id);
        await service.ReplyAsync(request.Id,true,"İnceleme","Written",DateTime.UtcNow,proof.Id);
        Assert.Equal(PrivacyRequestStatus.Replied,(await service.ListRequestsAsync()).Single().Status);
        await service.PublishRuleAsync(RetentionScope.DonorContact,"İletişim","İşleme amacı sona erdi",0,6,proof.Id);
        var rule=Assert.Single(await service.ListRulesAsync());
        await service.CreateCaseAsync(rule.Id,donor.Id,DateTime.UtcNow.AddDays(-1),proof.Id);
        var item=Assert.Single(await service.ListCasesAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.ReviewCaseAsync(item.Id,true,"İncelendi",proof.Id));
        _user.Set(second.FullName,second.Email,second.Id);
        await service.ReviewCaseAsync(item.Id,true,"İncelendi",proof.Id);
        await service.ExecuteContactRemovalAsync(item.Id);
        Assert.Null(donor.ContactEmail);Assert.Null(donor.ContactPhone);Assert.Equal("12345678901",donor.IdentityNumber);Assert.False(donor.EmailCommunicationConsent);
        Assert.Equal(DisposalStatus.Executed,(await service.ListCasesAsync()).Single().Status);
    }

    [Fact]
    public async Task RegulatoryForms_RequiresEvidenceAndIndependentReview()
    {
        using var db=Create();
        var first=new AppUser{TenantId=_t1.Id,Role=UserRole.TenantAdmin,Email="form-first@test.org",FullName="First"};
        var second=new AppUser{TenantId=_t1.Id,Role=UserRole.TenantAdmin,Email="form-second@test.org",FullName="Second"};
        db.Users.AddRange(first,second);await db.SaveChangesAsync();_user.Set(first.FullName,first.Email,first.Id);
        var service=new RegulatoryFormService(db,_tenant,_user);var compliance=new ComplianceService(db,_tenant,_user);
        await compliance.AddEvidenceAsync("Form kanıtı","proof.pdf",System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 test"));
        var proof=Assert.Single(await compliance.ListEvidenceAsync());
        await service.CreateAsync(RegulatoryFormKind.AnnualDeclaration,DateTime.UtcNow.Year-1,"");
        var form=Assert.Single(await service.ListAsync());var fields=await service.FieldsAsync(form.Id);
        Assert.Contains(fields,f=>f.Label.Contains("Belgeli dönem gelir")&&f.Value=="0.00");
        await Assert.ThrowsAsync<InvalidOperationException>(()=>service.ReviewAsync(form.Id,proof.Id));
        foreach(var field in fields.Where(f=>f.IsManual))await service.SetManualFieldAsync(field.Id,ArticleContent.Marker+"<p>Belge incelendi.</p>",proof.Id);
        _user.Set(second.FullName,second.Email,second.Id);await service.ReviewAsync(form.Id,proof.Id);
        await service.RecordSubmissionAsync(form.Id,"HARICI-01",DateTime.UtcNow,proof.Id);
        Assert.Equal(RegulatoryFormStatus.SubmittedExternally,(await service.ListAsync()).Single().Status);
    }

    [Fact]
    public async Task AccessProfiles_RestrictCriticalOperationsAndAllowIndependentManager()
    {
        using var db=Create();
        var actor=new AppUser{TenantId=_t1.Id,Role=UserRole.TenantAdmin,Email="admin@test.org",FullName="Admin"};
        db.Users.Add(actor);await db.SaveChangesAsync();_user.Set(actor.FullName,actor.Email,actor.Id);
        var access=new AccessManagementService(db,_tenant,_user);
        await access.CreateManagerAsync("Kısıtlı Yönetici","limited@test.org","TestPassword123!",new AccessManagementService.AccessRow(Guid.Empty,"",false,true,false,false,false,false,false,true));
        var target=(await access.ListAsync()).Single(x=>x.Name=="Kısıtlı Yönetici");
        Assert.True(target.Accounting);Assert.False(target.Finance);
        var user=await db.Users.SingleAsync(x=>x.Id==target.UserId);
        _user.Set(user.FullName,user.Email,user.Id);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>new FinanceService(db,_tenant,_user).ListAccountsAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>new PrivacyOperationsService(db,_tenant,_user).ListRequestsAsync());
        Assert.Empty(await new AccountingService(db,_tenant,_user).ListPeriodsAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>access.ListAuditAsync());
    }

    private async Task SetPlatformAdminAsync(DernekDbContext db)
    {
        _tenant.Set(null, null, null, isPlatformAdmin: true);
        var admin = new AppUser { Code = "PLATFORM", Role = UserRole.PlatformAdmin, Email = "platform@test.invalid" };
        db.Users.Add(admin);
        await db.SaveChangesAsync();
        _user.Set("Platform", null, admin.Id);
    }

    [Fact]
    public async Task PlatformViewsAndStatusRequireActivePlatformActor()
    {
        using var db = Create();
        var admin = new AdminService(db, _tenant, _user);
        var automation = new AutomationService(db, _tenant, _user);
        await SetRecorderAsync(db);
        _tenant.Set(null, null, null, isPlatformAdmin: true);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => admin.GetDashboardAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => admin.ListTenantsAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => admin.SetTenantStatusAsync(_t1.Id, TenantStatus.UnderReview));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => automation.RecentAuditAsync());
        await SetPlatformAdminAsync(db);
        await admin.SetTenantStatusAsync(_t1.Id, TenantStatus.UnderReview);
        await admin.SetTenantStatusAsync(_t1.Id, TenantStatus.UnderReview);
        Assert.Single(await automation.RecentAuditAsync());
        Assert.Equal(0, (await admin.GetDashboardAsync()).ActiveTenants);
        await admin.SetTenantStatusAsync(_t1.Id, TenantStatus.Active);
        Assert.Equal(1, (await admin.GetDashboardAsync()).ActiveTenants);
        await db.Users.Where(x => x.Id == _user.UserId).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => admin.ListGlobalMovementsAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => admin.ListGlobalDonorsAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => admin.ListGlobalDonationsAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => admin.SetTenantStatusAsync(_t1.Id, TenantStatus.UnderReview));
    }

    [Fact]
    public async Task MonthlyPlatformTotalIncludesOnlyDocumentedIncomeInConfirmedTry()
    {
        using var db = Create();
        await SetPlatformAdminAsync(db);
        var proof = new EvidenceDocument { Code = "PROOF", TenantId = _t1.Id };
        var today = DateTime.UtcNow.Date;
        var first = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        CashflowEntry Entry(string code, decimal amount, decimal? confirmed) => new()
        {
            TenantId = _t1.Id, Code = code, Amount = amount, Currency = CurrencyCode.USD, Date = today,
            PaymentEvidenceDocumentId = proof.Id, ConfirmedAmountTry = confirmed, Status = MovementStatus.Approved
        };
        var prior = Entry("OLD", 8, 240); prior.Date = first.AddDays(-1);
        var pending = Entry("PENDING", 4, null); pending.Status = MovementStatus.Pending;
        var expense = Entry("EXPENSE", 3, 90); expense.Direction = FlowDirection.Out;
        var missing = Entry("NO-PROOF", 5, 150); missing.PaymentEvidenceDocumentId = Guid.NewGuid();
        db.AddRange(proof, prior, pending, expense, missing, Entry("NO-TRY", 10, null), Entry("CURRENT", 2, 61.75m));
        await db.SaveChangesAsync();
        var admin = new AdminService(db, _tenant, _user);
        var dashboard = await admin.GetDashboardAsync();
        Assert.Equal(61.75m, dashboard.MonthlyVolumeTry);
        Assert.Equal(1, dashboard.PendingMovements);
        Assert.Equal(61.75m, Assert.Single(await admin.ListTenantsAsync()).MonthlyVolumeTry);
    }

    [Fact]
    public async Task TenantCashReportsUseDocumentedAmountsAndFlagUnverifiedRows()
    {
        using var db = Create();
        await SetRecorderAsync(db);
        var proof = new EvidenceDocument { Code = "DOC", TenantId = _t1.Id };
        CashflowEntry Entry(string code, CurrencyCode currency, decimal amount, decimal? confirmed) => new()
        {
            TenantId = _t1.Id, Code = code, Currency = currency, Amount = amount, Date = DateTime.UtcNow.Date,
            PaymentEvidenceDocumentId = proof.Id, ConfirmedAmountTry = confirmed, Status = MovementStatus.Approved
        };
        var missing = Entry("MISSING", CurrencyCode.USD, 8, null);
        var wrong = Entry("WRONG", CurrencyCode.TRY, 10, 120);
        var unknown = Entry("NO-DOC", CurrencyCode.USD, 7, 220);
        unknown.PaymentEvidenceDocumentId = Guid.NewGuid();
        var expense = Entry("OUT", CurrencyCode.TRY, 10, 10);
        expense.Direction = FlowDirection.Out;
        db.AddRange(proof, missing, wrong, unknown, expense, Entry("USD", CurrencyCode.USD, 2, 61.75m));
        await db.SaveChangesAsync();
        var finance = new FinanceService(db, _tenant, _user);
        var summary = await finance.CashflowSummaryAsync(CurrencyCode.TRY);
        Assert.True(summary.ReviewIds.SetEquals([missing.Id, wrong.Id, unknown.Id]));
        Assert.Equal(51.75m, summary.Net);
        var dashboard = await finance.GetDashboardAsync();
        Assert.Equal(summary.Net, dashboard.NetTry);
        Assert.Equal(3, dashboard.CashflowReviewCount);
        var usd = await finance.CashflowSummaryAsync(CurrencyCode.USD);
        Assert.Equal(2m, usd.Net);
        Assert.True(usd.ReviewIds.SetEquals([missing.Id, unknown.Id]));
    }

    private async Task SetRecorderAsync(DernekDbContext db)
    {
        var actor = new AppUser { TenantId = _t1.Id, Code = "RECORDER", Role = UserRole.TenantAdmin, Email = "recorder@test.invalid" };
        db.Add(actor);
        await db.SaveChangesAsync();
        _user.Set("Kayıt", actor.Email, actor.Id);
    }

    private async Task<Guid> CreateDonorAndRecorderAsync(DernekDbContext db)
    {
        var donor = new Donor { TenantId = _t1.Id, Code = "BGC-A", Name = "Bağışçı Ali", Type = "Bireysel" };
        db.Add(donor);
        await SetRecorderAsync(db);
        return donor.Id;
    }

    [Fact]
    public async Task DonationConfirmationRejectsChangedOrCancelledCashflowEvenAfterOpeningIt()
    {
        using var db = Create();
        var donor = await CreateDonorAndRecorderAsync(db);
        var finance = new FinanceService(db, _tenant, _user);
        await finance.AddDonationAsync(new("", "Bağış", 100, CurrencyCode.TRY, DonationRestriction.Unrestricted,
            FundingMode.Flexible, donor));
        var admin = new AppUser { TenantId = _t1.Id, Code = "PAY-ADMIN", Role = UserRole.TenantAdmin, Email = "pay@test.invalid" };
        db.Add(admin);
        await db.SaveChangesAsync();
        _user.Set("Admin", null, admin.Id);
        var payment = await PaymentProofAsync(db);
        var movement = await db.CashflowEntries.SingleAsync();
        var id = movement.DonationId!.Value;
        Task Confirm(decimal? total = null) => finance.ConfirmDonationAsync(id, payment.Account, "PAY-01", total,
            payment.Evidence, "Türkiye");
        await Assert.ThrowsAsync<InvalidOperationException>(() => Confirm(99));
        using var other = Create();
        var tracked = await db.CashflowEntries.SingleAsync();
        var live = other.CashflowEntries.Where(c => c.Id == movement.Id);
        await live.ExecuteUpdateAsync(q => q.SetProperty(c => c.Amount, 99m));
        Assert.Equal(100m, tracked.Amount);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Confirm());
        await live.ExecuteUpdateAsync(q => q.SetProperty(c => c.Amount, 100m).SetProperty(c => c.Status, MovementStatus.Cancelled));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Confirm());
        Assert.Equal(DonationStatus.PendingReconciliation, (await other.Donations.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(MovementStatus.Cancelled, (await live.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(0m, (await other.Donors.AsNoTracking().SingleAsync(d => d.Id == donor)).TotalDonatedTry);
    }

    [Fact]
    public async Task AddDonation_CreatesReceiptCashflowAndUpdatesCampaign()
    {
        using var db = Create();
        var finance = new FinanceService(db, _tenant, _user);
        var dto = new NewDonationDto("", "", 5000, CurrencyCode.TRY, DonationRestriction.Restricted,
            FundingMode.Fixed, CampaignId: (await db.Campaigns.SingleAsync()).Id, Channel: DonationChannel.Cash, CommandId: Guid.NewGuid());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => finance.AddDonationAsync(dto));
        var donorId = await CreateDonorAndRecorderAsync(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() => finance.AddDonationAsync(dto));
        dto = dto with { DonorId = donorId };
        await finance.AddDonationAsync(dto);
        await finance.AddDonationAsync(dto);
        await Assert.ThrowsAsync<InvalidOperationException>(() => finance.AddDonationAsync(dto with { Amount = 5001 }));
        Assert.Equal(dto.CommandId, (await db.Donations.SingleAsync()).Id);

        db.ChangeTracker.Clear();
        var donation = await db.Donations.AsNoTracking().SingleAsync();
        Assert.StartsWith("TXN-", donation.ReceiptNo);
        Assert.Equal(DonationStatus.PendingReconciliation, donation.Status);
        Assert.Equal(0, (await finance.CashflowSummaryAsync(CurrencyCode.TRY)).TotalIn);
        var manager = new AppUser { TenantId = _t1.Id, Code = "USR-ADMIN", Role = UserRole.TenantAdmin, Email = "manager@test.org", FullName = "Manager" };
        db.Users.Add(manager); await db.SaveChangesAsync();
        _user.Set(manager.FullName, manager.Email, manager.Id);
        var payment = await PaymentProofAsync(db);
        await finance.ConfirmDonationAsync(donation.Id, payment.Account, "DEKONT-1", paymentEvidenceId: payment.Evidence, sourceCountry: "Türkiye");
        await Assert.ThrowsAsync<InvalidOperationException>(() => finance.ConfirmDonationAsync(donation.Id, payment.Account, "DEKONT-1", paymentEvidenceId: payment.Evidence, sourceCountry: "Türkiye"));
        var compliance = new ComplianceService(db, _tenant, _user);
        await compliance.AddEvidenceAsync("Karar ve belge test kaydı", "test.pdf", System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 test"));
        var evidence = (await compliance.ListEvidenceAsync()).Single(x => x.Title == "Karar ve belge test kaydı");
        await compliance.GrantAuthorityAsync(manager.Id, "YK-1", DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(1), evidence.Id);
        var authority = Assert.Single(await compliance.AuthoritiesAsync());
        var movement = await db.CashflowEntries.AsNoTracking().SingleAsync();
        Assert.Null(await compliance.ReceiptEvidenceForDonationAsync(donation.Id));
        await compliance.RecordReceiptAsync(authority.Id, evidence.Id, "DERBIS-TEST", DateTime.UtcNow, [movement.Id]);
        Assert.Equal("DERBIS-TEST", (await db.Donations.AsNoTracking().SingleAsync()).OfficialReceiptNumber);
        Assert.Single(await compliance.ReceiptsAsync());
        Assert.Equal(evidence.Id, await compliance.ReceiptEvidenceForDonationAsync(donation.Id));
        Assert.Equal(5000, (await finance.CashflowSummaryAsync(CurrencyCode.TRY)).TotalIn);
        var ledger = await db.LedgerEntries.AsNoTracking().ToListAsync();
        Assert.Equal(2, ledger.Count);
        Assert.Equal(5000, ledger.Sum(l => l.DebitTry));
        Assert.Equal(5000, ledger.Sum(l => l.CreditTry));
        Assert.Equal(5000, donation.Amount);
        Assert.Equal(1, await db.CashflowEntries.AsNoTracking().CountAsync(c => c.Category == CashflowCategory.DonationIncome));
        var campaign = await db.Campaigns.AsNoTracking().SingleAsync();
        Assert.Equal(15000, campaign.RaisedTry);
        Assert.Equal(9000, campaign.FixedRaisedTry);
        Assert.Equal(3, campaign.Supporters);
        _tenant.Set(Guid.NewGuid(), "other", "Other Association");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => compliance.ReceiptEvidenceForDonationAsync(donation.Id));
    }

    [Fact]
    public async Task Compliance_SeparateDocumentsAndIndependentReview()
    {
        using var db = Create();
        var member = await db.Members.SingleAsync();
        var first = new AppUser { TenantId = _t1.Id, Role = UserRole.TenantAdmin, Email = "first@test.org", FullName = "First" };
        var second = new AppUser { TenantId = _t1.Id, Role = UserRole.TenantAdmin, Email = "second@test.org", FullName = "Second" };
        db.Users.AddRange(first, second); await db.SaveChangesAsync();
        _user.Set(first.FullName, first.Email, first.Id);
        var service = new ComplianceService(db, _tenant, _user);
        await service.PublishAsync(PrivacyDocumentKind.Notice, "Üye aydınlatma", "1", "Üyelik", "Kanuni yükümlülük", "Bilgilendirme", "Dernek", "Yazılı", "Kimlik", "Yetkili kurumlar", "Başvuru adresi");
        await service.PublishAsync(PrivacyDocumentKind.Consent, "İletişim", "1", "SMS", "Açık rıza", "İsteğe bağlı SMS izni", "Dernek", "Yazılı", "Telefon", scope: PrivacyConsentScope.Sms);
        await service.AddEvidenceAsync("İzin belgesi", "test.pdf", System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 test"));
        var proof = Assert.Single(await service.ListEvidenceAsync());
        var docs = await service.ListDocumentsAsync();
        var notice = docs.Single(x => x.Kind == PrivacyDocumentKind.Notice);
        var consent = docs.Single(x => x.Kind == PrivacyDocumentKind.Consent);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RecordPrivacyEventAsync(notice.Id, member.Id, null, true, "Yazılı", "Belge"));
        await service.RecordPrivacyEventAsync(notice.Id, member.Id, null, null, "Yazılı", "Belge-1", proof.Id);
        await service.RecordPrivacyEventAsync(consent.Id, member.Id, null, true, "Yazılı", "Belge-2", proof.Id);
        await service.RecordPrivacyEventAsync(consent.Id, member.Id, null, false, "Yazılı", "Belge-3", proof.Id);
        Assert.Equal(3, (await service.ListEventsAsync()).Count);
        await service.CreateAsync(ComplianceKind.AuditFinding, "Bulgu", "2026", "Sorumlu", "Kontrol", DateTime.UtcNow.AddDays(3));
        var record = (await service.ListAsync()).Single();
        await service.AdvanceAsync(record.Id, "");
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.AdvanceAsync(record.Id, "Kanıt"));
        _user.Set(second.FullName, second.Email, second.Id);
        await service.AdvanceAsync(record.Id, "Kanıt");
        Assert.Equal(ComplianceStatus.Completed, (await service.ListAsync()).Single().Status);
    }

    [Fact]
    public async Task ExpiredLotOrInvalidReservationCannotBeDispatched()
    {
        using var db = Create();
        await SetRecorderAsync(db);
        var aid = new AidService(db, _tenant, _user, new FinanceService(db, _tenant, _user));
        var today = DateTime.UtcNow.Date;
        await aid.AddInventoryAsync(new("Gıda", "Merkez", InventoryCategory.FoodParcel, 10, "adet", "LOT", today));
        var item = Assert.Single(await aid.ListInventoryAsync());
        using var other = Create();
        await other.InKindInventory.ExecuteUpdateAsync(q => q.SetProperty(x => x.ExpiryDate, today.AddDays(-1)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => aid.DispatchStockAsync(item.Id, 2, "Merkez"));
        await other.InKindInventory.ExecuteUpdateAsync(q => q.SetProperty(x => x.ExpiryDate, today).SetProperty(x => x.ReservedQty, -1));
        await Assert.ThrowsAsync<InvalidOperationException>(() => aid.DispatchStockAsync(item.Id, 1, "Merkez"));
        Assert.Single(await aid.ListInventoryMovementsAsync());
        await other.InKindInventory.ExecuteUpdateAsync(q => q.SetProperty(x => x.ReservedQty, 3));
        await aid.DispatchStockAsync(item.Id, 7, "Merkez");
        Assert.Equal(3, Assert.Single(await aid.ListInventoryAsync()).StockQty);
    }

    [Fact]
    public async Task DeliveryRechecksStaffAndAuditsOnlyOnceWithoutBeneficiaryOrReceipt()
    {
        using var db = Create();
        await SetRecorderAsync(db);
        var aid = new AidService(db, _tenant, _user, new FinanceService(db, _tenant, _user));
        var staff = new HrStaff { TenantId = _t1.Id, Code = "P1", FullName = "Test" };
        db.Add(staff);
        await db.SaveChangesAsync();
        await aid.AddSocialAidAsync(new(AidKind.InKindAid, "Test Grup", "Gıda", "Türkiye", "Ankara", "1 koli",
            100, DateTime.UtcNow.Date, staff.Id, "TEST-REF"));
        var row = Assert.Single(await aid.ListSocialAidAsync());
        using var other = Create();
        await other.HrStaff.ExecuteUpdateAsync(q => q.SetProperty(x => x.Status, HrStatus.OnLeave));
        await Assert.ThrowsAsync<InvalidOperationException>(() => aid.ConfirmSocialAidAsync(row.Id));
        Assert.Equal(ProofStatus.PendingApproval, Assert.Single(await aid.ListSocialAidAsync()).ProofStatus);
        var replacement = new HrStaff { TenantId = _t1.Id, Code = "P2", FullName = "Test 2" };
        other.Add(replacement);
        await other.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => aid.AssignCaseworkerAsync(row.Id, null, replacement.Id));
        await aid.AssignCaseworkerAsync(row.Id, row.CaseworkerStaffId, replacement.Id);
        await aid.ConfirmSocialAidAsync(row.Id);
        await aid.ConfirmSocialAidAsync(row.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => aid.AssignCaseworkerAsync(row.Id, replacement.Id, staff.Id));
        Assert.Equal(ProofStatus.Delivered, Assert.Single(await aid.ListSocialAidAsync()).ProofStatus);
        var actions = await db.AuditLogs.Select(x => x.Action).ToListAsync();
        Assert.Equal(3, actions.Count);
        Assert.All(actions, action => {
            Assert.Contains(row.Code, action);
            Assert.DoesNotContain(row.BeneficiaryOrGroup, action);
            Assert.DoesNotContain(row.ReceiptNo, action);
        });
    }

    [Theory]
    [InlineData(DonationChannel.BankTransfer)]
    [InlineData(DonationChannel.StandingOrder)]
    public async Task BankDonationCannotBePostedToCash(DonationChannel channel)
    {
        using var db = Create();
        var donorId = await CreateDonorAndRecorderAsync(db);
        var finance = new FinanceService(db, _tenant, _user);
        var proof = await PaymentProofAsync(db);
        await finance.AddDonationAsync(new("", "Destek", 250, CurrencyCode.TRY, DonationRestriction.Unrestricted,
            FundingMode.Flexible, donorId, Channel: channel));
        var id = (await db.Donations.SingleAsync()).Id;
        await Assert.ThrowsAsync<InvalidOperationException>(() => finance.ConfirmDonationAsync(id, proof.Account,
            "PAY", paymentEvidenceId: proof.Evidence, sourceCountry: "Türkiye"));
        Assert.Equal(DonationStatus.PendingReconciliation, (await db.Donations.AsNoTracking().SingleAsync()).Status);
        Assert.Empty(await db.LedgerEntries.ToListAsync());
    }

    [Theory]
    [InlineData("amount")]
    [InlineData("status")]
    [InlineData("duplicate")]
    [InlineData("orphan")]
    [InlineData("category")]
    [InlineData("recorder")]
    [InlineData("posted")]
    [InlineData("total")]
    public async Task CashAidPaymentRequiresSingleLiveMatchingFile(string problem)
    {
        using var db = Create();
        await SetRecorderAsync(db);
        var finance = new FinanceService(db, _tenant, _user);
        var proof = await PaymentProofAsync(db);
        var aid = new AidService(db, _tenant, _user, finance);
        await aid.AddCashAidAsync(new("Test", 2, CashAidProgram.RentAndHousing, "Ankara", 200));
        var file = Assert.Single(await aid.ListCashAidsAsync());
        await aid.ApproveCashAidAsync(file.Id, proof.Evidence);
        var movement = Assert.Single(await finance.ListCashflowAsync());
        var reviewer = new AppUser { TenantId = _t1.Id, Code = "SECOND", Role = UserRole.TenantAdmin, Email = "second@test.invalid" };
        db.Add(reviewer);
        await db.SaveChangesAsync();
        _user.Set("Test", null, reviewer.Id);
        using var other = Create();
        var cash = await other.CashflowEntries.SingleAsync();
        switch (problem)
        {
            case "amount": (await other.CashAids.SingleAsync()).AmountTry++; break;
            case "status": (await other.CashAids.SingleAsync()).Status = CashAidStatus.Paid; break;
            case "duplicate": other.Add(new CashflowEntry { TenantId = _t1.Id, CashAidId = file.Id, Amount = 200,
                Category = CashflowCategory.CashAid, Direction = FlowDirection.Out, Code = "SECOND" }); break;
            case "orphan": cash.CashAidId = null; break;
            case "category": cash.Category = CashflowCategory.OperatingExpense; break;
            case "recorder": cash.RecordedByUserId = null; break;
            case "posted": cash.PaymentReference = "OTHER"; break;
        }
        await other.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => finance.ConfirmExpenseAsync(movement.Id,
            proof.Account, "PAY", problem == "total" ? 201 : null, proof.Evidence));
        Assert.Equal(MovementStatus.Pending, (await other.CashflowEntries.AsNoTracking().SingleAsync(x => x.Id == movement.Id)).Status);
        Assert.Empty(await db.LedgerEntries.ToListAsync());
        Assert.False(db.ChangeTracker.HasChanges());
    }

    [Fact]
    public async Task CashAidRequiresIndependentApprovalAndPostsOnlyOneVoucher()
    {
        using var db = Create();
        await SetRecorderAsync(db);
        var finance = new FinanceService(db, _tenant, _user);
        var proof = await PaymentProofAsync(db);
        var aid = new AidService(db, _tenant, _user, finance);
        await aid.AddCashAidAsync(new("Test", 2, CashAidProgram.RentAndHousing, "Ankara", 200));
        var file = Assert.Single(await aid.ListCashAidsAsync());
        await aid.ApproveCashAidAsync(file.Id, proof.Evidence);
        var movement = Assert.Single(await finance.ListCashflowAsync());
        Task Confirm() => finance.ConfirmExpenseAsync(movement.Id, proof.Account, "PAY", paymentEvidenceId: proof.Evidence);
        await Assert.ThrowsAsync<InvalidOperationException>(Confirm);
        Assert.Equal(CashAidStatus.UnderReview, Assert.Single(await aid.ListCashAidsAsync()).Status);
        var reviewer = new AppUser { TenantId = _t1.Id, Code = "REVIEWER", Role = UserRole.TenantAdmin, Email = "review@test.invalid" };
        db.Add(reviewer);
        await db.SaveChangesAsync();
        _user.Set("Test", null, reviewer.Id);
        await Confirm();
        await Assert.ThrowsAsync<InvalidOperationException>(Confirm);
        Assert.Equal(CashAidStatus.Paid, Assert.Single(await aid.ListCashAidsAsync()).Status);
        var ledger = await db.LedgerEntries.Where(x => x.CashflowEntryId == movement.Id).ToListAsync();
        Assert.Equal(2, ledger.Count);
        Assert.Equal(200, ledger.Sum(x => x.DebitTry));
        Assert.Equal(200, ledger.Sum(x => x.CreditTry));
    }

    [Fact]
    public async Task EnterpriseOperationsRequireActiveScopedAdmin()
    {
        using var db = Create();
        var service = new DigitalEnterpriseService(db, _tenant, _user);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AddTaskAsync("Test", "Görev"));
        await SetRecorderAsync(db);
        await service.AddTaskAsync("Test", "Görev");
        var task = Assert.Single(await service.ListTasksAsync());
        await service.SetTaskCompletedAsync(task.Id, true);
        await service.SetTaskCompletedAsync(task.Id, true);
        Assert.True(Assert.Single(await service.ListTasksAsync()).Completed);
        Assert.Equal(2, await db.AuditLogs.CountAsync(x => x.ModuleLabel == "Verimlilik Araçları"));
        await service.SetTaskCompletedAsync(task.Id, false);
        Assert.False(Assert.Single(await service.ListTasksAsync()).Completed);
        await service.AddArticleAsync("İçerik", ArticleChannel.WebBlog, ArticleLanguage.TR);
        var draft = Assert.Single(await service.ListArticlesAsync());
        Assert.Equal(ArticleStatus.Draft, draft.Status);
        Assert.Equal(0, draft.Views);
        Assert.Equal(0, draft.SeoScore);
        _tenant.Clear();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ListTasksAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ListCrmAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ListHrAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ListIntegrationsAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ListArticlesAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ListChannelsAsync());
        _tenant.Set(_t1.Id, null, null);
        var profile = new TenantAccessProfile { TenantId = _t1.Id, UserId = _user.UserId!.Value, Finance = true };
        db.Add(profile);
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ListCrmAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SetTaskCompletedAsync(task.Id, true));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new TeamService(db, _tenant, _user).GetPhotoAsync(Guid.NewGuid()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new OrganizationProfileService(db, _tenant, _user).GetAsync());
        Assert.False((await db.ProductivityTasks.AsNoTracking().SingleAsync()).Completed);
        await db.TenantAccessProfiles.ExecuteUpdateAsync(q => q.SetProperty(x => x.AccessManagement, true));
        await db.Users.ExecuteUpdateAsync(q => q.SetProperty(x => x.IsActive, false));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ListTasksAsync());
    }

    [Fact]
    public async Task Expense_RequiresArchiveAndIndependentApproval()
    {
        using var db = Create();
        var first = new AppUser { TenantId = _t1.Id, Role = UserRole.TenantAdmin, Email = "expense-first@test.org", FullName = "First" };
        var second = new AppUser { TenantId = _t1.Id, Role = UserRole.TenantAdmin, Email = "expense-second@test.org", FullName = "Second" };
        db.Users.AddRange(first, second); await db.SaveChangesAsync();
        _user.Set(first.FullName, first.Email, first.Id);
        var compliance = new ComplianceService(db, _tenant, _user);
        var finance = new FinanceService(db, _tenant, _user);
        var pdf = System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 test document");
        await compliance.AddEvidenceAsync("Test belge", "test.pdf", pdf);
        var info = Assert.Single(await compliance.ListEvidenceAsync());
        Assert.Equal(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(pdf)), info.Sha256);
        Assert.Equal(pdf, (await compliance.GetEvidenceAsync(info.Id)).Content);
        var project = new ProjectEvent { TenantId = _t1.Id, Title = "Proje", BudgetTry = 1000 };
        db.ProjectEvents.Add(project); await db.SaveChangesAsync();
        await finance.CreateExpenseAsync("Malzeme", 200, CurrencyCode.TRY, project.Id, info.Id);
        var entry = Assert.Single(await db.CashflowEntries.AsNoTracking().ToListAsync());
        Assert.Equal(0, (await finance.CashflowSummaryAsync(CurrencyCode.TRY)).TotalOut);
        var payment = await PaymentProofAsync(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() => finance.ConfirmExpenseAsync(entry.Id, payment.Account, "Ödeme1", paymentEvidenceId: payment.Evidence));
        _user.Set(second.FullName, second.Email, second.Id);
        await finance.ConfirmExpenseAsync(entry.Id, payment.Account, "Ödeme1", paymentEvidenceId: payment.Evidence);
        Assert.Equal(200, (await finance.CashflowSummaryAsync(CurrencyCode.TRY)).TotalOut);
        Assert.Equal(200, (await db.ProjectEvents.AsNoTracking().SingleAsync(x => x.Id == project.Id)).SpentTry);
        var rows = await db.LedgerEntries.ToListAsync();
        Assert.Equal(200, rows.Sum(x => x.DebitTry));
        Assert.Equal(200, rows.Sum(x => x.CreditTry));
    }

    [Fact]
    public async Task MembershipLifecycle_AcceptsNotifiesAndTerminatesWithEvidence()
    {
        using var db = Create();
        var first = new AppUser { TenantId = _t1.Id, Role = UserRole.TenantAdmin, Email = "life-first@test.org", FullName = "First" };
        var second = new AppUser { TenantId = _t1.Id, Role = UserRole.TenantAdmin, Email = "life-second@test.org", FullName = "Second" };
        db.Users.AddRange(first, second); await db.SaveChangesAsync();
        _user.Set(first.FullName, first.Email, first.Id);
        var compliance = new ComplianceService(db, _tenant, _user);
        await compliance.AddEvidenceAsync("Başvuru", "proof.pdf", System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 test"));
        var evidence = Assert.Single(await compliance.ListEvidenceAsync());
        var service = new MemberService(db, _tenant, _user);
        await service.AddAsync(new NewMemberDto("Başvuran", "application@test.org", "05320000002", MemberType.Individual, "İstanbul Genel Merkez", 100, CurrencyCode.TRY,
            "12345678905", null, "T.C.", "", "İstanbul", "Kadıköy", "Adres", "", DuesPeriod.Annual, false, "", null, "", false, true, false, true, evidence.Id, DateTime.UtcNow.Date));
        var candidate = (await service.ListLifecycleAsync()).Single(x => x.FullName == "Başvuran");
        Assert.Equal(MembershipStatus.PendingApplication, candidate.MembershipStatus);
        Assert.DoesNotContain(await service.ListAsync(), x => x.Id == candidate.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DecideApplicationAsync(candidate.Id, true, "YK-3", DateTime.UtcNow, evidence.Id, ""));
        _user.Set(second.FullName, second.Email, second.Id);
        await service.DecideApplicationAsync(candidate.Id, true, "YK-3", DateTime.UtcNow, evidence.Id, "");
        Assert.Contains(await service.ListAsync(), x => x.Id == candidate.Id);
        await service.RecordMembershipNoticeAsync(candidate.Id, DateTime.UtcNow, evidence.Id);
        await service.TerminateMembershipAsync(candidate.Id, DateTime.UtcNow, "İstifa", evidence.Id);
        Assert.DoesNotContain(await service.ListAsync(), x => x.Id == candidate.Id);
        Assert.Equal(MembershipStatus.Terminated, (await service.ListLifecycleAsync()).Single(x => x.Id == candidate.Id).MembershipStatus);
    }

    [Fact]
    public async Task RegisterAndGovernance_RequireEvidenceAndPreserveSequence()
    {
        using var db = Create();
        var manager = new AppUser { TenantId = _t1.Id, Role = UserRole.TenantAdmin, Email = "board@test.org", FullName = "Manager" };
        db.Users.Add(manager); await db.SaveChangesAsync(); _user.Set(manager.FullName, manager.Email, manager.Id);
        var service = new ComplianceService(db, _tenant, _user);
        await service.AddEvidenceAsync("Dayanak", "proof.pdf", System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 test"));
        var evidence = Assert.Single(await service.ListEvidenceAsync());
        await service.CreateBookAsync(RegisterKind.Decisions, "Karar", DateTime.UtcNow.Year, "T-1", DateTime.UtcNow, evidence.Id);
        var book = Assert.Single(await service.BooksAsync());
        await service.AppendRegisterEntryAsync(book.Id, DateTime.UtcNow, "1", "Karar", evidence.Id);
        await service.AppendRegisterEntryAsync(book.Id, DateTime.UtcNow, "2", "Karar", evidence.Id);
        Assert.Equal(new[] { 1, 2 }, (await service.RegisterEntriesAsync(book.Id)).Select(x => x.Sequence));
        await service.CloseBookAsync(book.Id, evidence.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.AppendRegisterEntryAsync(book.Id, DateTime.UtcNow, "3", "Karar", evidence.Id));
        await service.ScheduleMeetingAsync(GovernanceMeetingKind.GeneralAssembly, "Genel kurul", DateTime.UtcNow, DateTime.UtcNow.AddDays(-10), "Merkez", "Gündem", 20, 10, evidence.Id);
        var meeting = Assert.Single(await service.MeetingsAsync());
        await service.RecordMeetingMinutesAsync(meeting.Id, 15, "Divan", evidence.Id, evidence.Id);
        await service.RecordDecisionAsync(meeting.Id, "K-1", "Karar", 12, 2, 1, true, evidence.Id);
        Assert.Single(await service.DecisionsAsync(meeting.Id));
        await service.RecordMeetingNoticeAsync(meeting.Id, DateTime.UtcNow, evidence.Id);
        await service.CreateAuditChecklistAsync(DateTime.UtcNow.Year, "Denetçi", DateTime.UtcNow.AddMonths(1));
        Assert.Equal(18, (await service.ListAsync()).Count);
    }

    [Fact]
    public async Task DonorProfile_ValidatesMemberScopeIdentityAndConsentEvidence()
    {
        using var db = Create();
        var member = await db.Members.AsNoTracking().SingleAsync();
        var actor=new AppUser{TenantId=_t1.Id,Role=UserRole.TenantAdmin,Code="DONOR-ADMIN",Email="admin@test.invalid"};
        db.Add(actor);await db.SaveChangesAsync();_user.Set("Test Admin",null,actor.Id);
        var service = new MemberService(db, _tenant, _user);
        var dto = new DonorProfileDto(member.Id, "Yanlış ad", DonorProfileRules.Organization, member.TcOrTaxId!, member.Phone, member.Email, "Türkiye",
            "İstanbul", "Kadıköy", "", "", "", "Düzenli", "", true,
            true, "Aydınlatma v1", "Yazılı", false, false, "", "");
        await service.SaveDonorProfileAsync(null, dto);
        var donor = await db.Donors.AsNoTracking().SingleAsync();
        Assert.Equal(member.FullName, donor.Name);
        Assert.Equal(DonorProfileRules.Individual, donor.Type);
        Assert.Equal(member.Id, donor.MemberId);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveDonorProfileAsync(null, dto));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveDonorProfileAsync(null, dto with { MemberId = Guid.NewGuid() }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveDonorProfileAsync(donor.Id, dto with { EmailCommunicationConsent = true }, expectedRevision: donor.Revision));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveDonorProfileAsync(donor.Id, dto with { IdentityNumber = "11111111111" }, expectedRevision: donor.Revision));
        await service.SaveDonorProfileAsync(null, dto with { MemberId = null, Name = "Test Şirket A.Ş.", Type = DonorProfileRules.Organization, IdentityNumber = "1234567890", TaxOffice = "Kadıköy", ContactPerson = "Yetkili", EmailCommunicationConsent = false });
        var corporate = await db.Donors.AsNoTracking().SingleAsync(d => d.Name == "Test Şirket A.Ş.");
        Assert.Equal("Kadıköy", corporate.TaxOffice);
        Assert.Equal("Yetkili", corporate.ContactPerson);
        Assert.Equal(0, corporate.DonationCount);
        Assert.True(DonorProfileRules.HasReceiptDetails(corporate));
    }

    [Fact]
    public async Task MemberDonation_UsesAuthenticatedMemberInsteadOfSelectedDonor()
    {
        using var db = Create();
        var member = await db.Members.SingleAsync();
        var login = new AppUser { TenantId = _t1.Id, Code = "USR-MEMBER", FullName = member.FullName, Email = member.Email, MemberId = member.Id, Role = UserRole.Member };
        var unrelated = new Donor { TenantId = _t1.Id, Code = "D-OTHER", Name = "Farklı Bağışçı", Type = "Kurumsal" };
        db.AddRange(login, unrelated);
        await db.SaveChangesAsync();
        _user.Set(member.FullName, member.Email, login.Id);
        var finance = new FinanceService(db, _tenant, _user);
        var dto = new NewDonationDto("Farklı Bağışçı", "Genel Bağış", 75, CurrencyCode.TRY, DonationRestriction.Unrestricted, FundingMode.Flexible, unrelated.Id,
            Channel: DonationChannel.BankTransfer, CommandId: Guid.NewGuid());
        await finance.AddMemberDonationAsync(member.Id, dto);
        await finance.AddMemberDonationAsync(member.Id, dto);
        var donation = await db.Donations.AsNoTracking().SingleAsync();
        Assert.Equal(member.Id, donation.MemberId);
        Assert.Equal(member.FullName, donation.DonorName);
        Assert.NotEqual(unrelated.Id, donation.DonorId);
        Assert.Equal(login.Id, donation.RecordedByUserId);
        Assert.Equal(0, unrelated.DonationCount);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => finance.AddMemberDonationAsync(Guid.NewGuid(), dto));
    }

    [Fact]
    public async Task CrowdfundingChecksPermitDatesOnPaymentAndExcludesClosedCampaigns()
    {
        using var db = Create();
        var donor = await CreateDonorAndRecorderAsync(db);
        var finance = new FinanceService(db, _tenant, _user);
        var proof = await PaymentProofAsync(db);
        var campaign = await db.Campaigns.SingleAsync();
        var today = DateTime.UtcNow.Date;
        await finance.SetCampaignPermitAsync(campaign.Id, true, "TEST", today, today.AddDays(1), proof.Evidence);
        Assert.Equal(campaign.Id, Assert.Single(await finance.ListFundingTargetsAsync()).Id);
        await finance.BoostCampaignAsync(campaign.Id, 100, FundingMode.Flexible, donor, DonationChannel.Cash);
        await Assert.ThrowsAsync<InvalidOperationException>(() => finance.CloseCampaignAsync(campaign.Id, proof.Evidence));
        var donation = Assert.Single(await finance.ListDonationsAsync());
        Task Confirm(DateTime date) => finance.ConfirmDonationAsync(donation.Id, proof.Account, "PAY",
            paymentEvidenceId: proof.Evidence, sourceCountry: "Türkiye", paymentDate: date);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Confirm(today.AddDays(-1)));
        Assert.Empty(await db.LedgerEntries.ToListAsync());
        await Confirm(today);
        await finance.CloseCampaignAsync(campaign.Id, proof.Evidence);
        Assert.Empty(await finance.ListFundingTargetsAsync());
        Assert.Equal(0, (await finance.GetDashboardAsync()).ActiveCampaigns);
        Assert.NotNull(Assert.Single(await finance.ListCampaignsAsync()).ClosedAtUtc);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            finance.BoostCampaignAsync(campaign.Id, 100, FundingMode.Flexible, donor, DonationChannel.Cash));
        Assert.Single(await finance.ListDonationsAsync());
    }

    [Fact]
    public async Task MemberFunding_ShowsOpenCampaignAndRecordsPendingDonationForOwner()
    {
        using var db = Create();
        var member = await db.Members.SingleAsync();
        var campaign = await db.Campaigns.SingleAsync();
        var closed = new Campaign { TenantId = _t1.Id, Code = "KMP-2", Title = "Kapalı Fon", ClosedAtUtc = DateTime.UtcNow };
        var otherTenant = new Tenant { Code = "ASSOC-02", Slug = "other", Name = "Başka Dernek" };
        var other = new Campaign { TenantId = otherTenant.Id, Code = "KMP-3", Title = "Başka Dernek Fonu" };
        var login = new AppUser { TenantId = _t1.Id, Code = "MEMBER-CAMPAIGN", Email = member.Email, MemberId = member.Id, Role = UserRole.Member };
        db.AddRange(login, closed, otherTenant, other);
        await db.SaveChangesAsync();
        _user.Set(member.FullName, member.Email, login.Id);
        var finance = new FinanceService(db, _tenant, _user);

        Assert.Equal(campaign.Id, Assert.Single(await finance.ListMemberFundingCampaignsAsync(member.Id)).Id);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => finance.ListMemberFundingCampaignsAsync(Guid.NewGuid()));
        var donation = new NewDonationDto("", campaign.Title, 75, CurrencyCode.TRY, DonationRestriction.Restricted,
            FundingMode.Flexible, CampaignId: campaign.Id, Channel: DonationChannel.BankTransfer);
        await Assert.ThrowsAsync<InvalidOperationException>(() => finance.AddMemberDonationAsync(member.Id, donation with { CampaignId = closed.Id }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => finance.AddMemberDonationAsync(member.Id, donation with { CampaignId = other.Id }));
        await finance.AddMemberDonationAsync(member.Id, donation);

        var saved = Assert.Single(await db.Donations.AsNoTracking().ToListAsync());
        Assert.Equal(campaign.Id, saved.CampaignId);
        Assert.Equal(member.Id, saved.MemberId);
        Assert.Equal(DonationStatus.PendingReconciliation, saved.Status);
    }

    [Fact]
    public async Task PendingDonationCorrection_ReplacesRecordWithoutPostingIncome()
    {
        using var db = Create();
        var actor = new AppUser { TenantId = _t1.Id, Code = "FIN-1", Email = "finance@example.test", Role = UserRole.TenantAdmin };
        var donor = new Donor { TenantId = _t1.Id, Code = "DONOR-1", Name = "Test Bağışçısı", Type = "Bireysel" };
        db.AddRange(actor, donor);
        await db.SaveChangesAsync();
        _user.Set("Finans Yetkilisi", actor.Email, actor.Id);
        var finance = new FinanceService(db, _tenant, _user);
        await finance.AddDonationAsync(new NewDonationDto("", "Genel Bağış", 500m, CurrencyCode.TRY,
            DonationRestriction.Unrestricted, FundingMode.Flexible, donor.Id, Channel: DonationChannel.Cash));
        var original = await db.Donations.SingleAsync();

        Assert.Contains(original.Id, await finance.ListCorrectableDonationIdsAsync());
        await finance.CorrectPendingDonationAsync(original.Id, 725m, DonationChannel.BankTransfer, "Ödeme kaydı kontrol edildi");
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            finance.CorrectPendingDonationAsync(original.Id, 725m, DonationChannel.BankTransfer, "Tekrar"));

        var donations = await db.Donations.AsNoTracking().ToListAsync();
        var replacement = Assert.Single(donations, donation => donation.Id != original.Id);
        Assert.Equal(DonationStatus.Cancelled, donations.Single(donation => donation.Id == original.Id).Status);
        Assert.Equal(500m, donations.Single(donation => donation.Id == original.Id).Amount);
        Assert.Equal(725m, replacement.Amount);
        Assert.Equal(DonationStatus.PendingReconciliation, replacement.Status);
        Assert.Equal(donor.Id, replacement.DonorId);
        Assert.Equal(MovementStatus.Cancelled, (await db.CashflowEntries.SingleAsync(entry => entry.DonationId == original.Id)).Status);
        Assert.Equal(MovementStatus.Pending, (await db.CashflowEntries.SingleAsync(entry => entry.DonationId == replacement.Id)).Status);
        Assert.Empty(await db.LedgerEntries.ToListAsync());
    }

    [Fact]
    public async Task ProjectAndCampaignDonations_UseRegisteredIdentityActorAndReceiptLinks()
    {
        using var db = Create();
        var actorId = Guid.NewGuid();
        _user.Set("Kaydeden Personel", "personel@dernekotomasyonu.org", actorId);
        var donor = new Donor { TenantId = _t1.Id, Code = "BGC-COMPANY", Name = "Örnek A.Ş.", Type = "Kurumsal" };
        var otherDonor = new Donor { TenantId = _t1.Id, Code = "BGC-PERSON", Name = "Örnek A.Ş.", Type = "Bireysel" };
        var project = new ProjectEvent { TenantId = _t1.Id, Code = "P-1", Title = "Kış Fonu", BudgetTry = 100000, SpentTry = 1000, FixedRaisedTry = 500, FlexibleRaisedTry = 500 };
        db.AddRange(donor, otherDonor, project, new AppUser { Id = actorId, TenantId = _t1.Id, Code = "PROJ",
            Role = UserRole.TenantAdmin, Email = "project@test.invalid" });
        await db.SaveChangesAsync();
        var finance = new FinanceService(db, _tenant, _user);
        var projects = new ProjectService(db, _tenant, _user, finance);
        var command = Guid.NewGuid();
        for (var retry = 0; retry < 2; retry++)
            await projects.ContributeAsync(project.Id, 1250.50m, FundingMode.Fixed, donor.Id, commandId: command);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            projects.ContributeAsync(project.Id, 1250.50m, FundingMode.Flexible, donor.Id, commandId: command));
        var campaign = await db.Campaigns.SingleAsync();
        await finance.BoostCampaignAsync(campaign.Id, 250m, FundingMode.Flexible, otherDonor.Id, DonationChannel.StandingOrder);
        db.ChangeTracker.Clear();
        var donations = await db.Donations.AsNoTracking().ToListAsync();
        var projectDonation = Assert.Single(donations, d => d.ProjectId == project.Id);
        Assert.Equal(donor.Id, projectDonation.DonorId);
        Assert.Equal("Kurumsal", projectDonation.DonorType);
        Assert.Equal(actorId, projectDonation.RecordedByUserId);
        Assert.Equal("Kaydeden Personel", projectDonation.RecordedByName);
        Assert.Equal(1250.50m, projectDonation.Amount);
        Assert.Null(projectDonation.CampaignId);
        Assert.Equal(DonationChannel.BankTransfer, projectDonation.Channel);
        var campaignDonation = Assert.Single(donations, d => d.CampaignId == campaign.Id);
        Assert.Equal(otherDonor.Id, campaignDonation.DonorId);
        Assert.Equal("Bireysel", campaignDonation.DonorType);
        Assert.Equal(DonationChannel.StandingOrder, campaignDonation.Channel);
        Assert.Equal(2, donations.Select(d => d.ReceiptNo).Distinct().Count());
        Assert.Equal(2, await db.CashflowEntries.CountAsync(c => c.DonationId != null));
        Assert.Equal(0m, (await db.Donors.FindAsync(donor.Id))!.TotalDonatedTry);
        Assert.Equal(0m, (await db.Donors.FindAsync(otherDonor.Id))!.TotalDonatedTry);
        Assert.Equal(1000m, (await db.ProjectEvents.FindAsync(project.Id))!.SpentTry);
        Assert.Equal(10000m, (await db.Campaigns.FindAsync(campaign.Id))!.RaisedTry);
        await SetPlatformAdminAsync(db);
        var global = await new AdminService(db, _tenant, _user).ListGlobalDonorsAsync();
        Assert.Equal(2, global.Count(i => i.Name == donor.Name));
        Assert.Single(global.Single(i => i.RegisteredDonor?.Id == donor.Id).Donations);
        Assert.Single(global.Single(i => i.RegisteredDonor?.Id == otherDonor.Id).Donations);
    }

    [Fact]
    public async Task ProjectDonation_ForeignDonorAndInvalidAmountDoNotWriteAnything()
    {
        using var db = Create();
        var otherTenant = new Tenant { Code = "T-2", Name = "Other", Slug = "other" };
        var donor = new Donor { TenantId = otherTenant.Id, Name = "Other", Code = "BGC-X" };
        var project = new ProjectEvent { TenantId = _t1.Id, Code = "P-2", Title = "Project", BudgetTry = 10000, SpentTry = 100 };
        var actor = new AppUser { TenantId = _t1.Id, Code = "PROJ", Role = UserRole.TenantAdmin, Email = "project@test.invalid" };
        _user.Set("Admin", null, actor.Id);
        db.AddRange(otherTenant, donor, project, actor);
        await db.SaveChangesAsync();
        var finance = new FinanceService(db, _tenant, _user);
        var projects = new ProjectService(db, _tenant, _user, finance);
        await Assert.ThrowsAsync<InvalidOperationException>(() => projects.ContributeAsync(project.Id, 1000, FundingMode.Fixed, donor.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => projects.ContributeAsync(project.Id, 0, FundingMode.Fixed, donor.Id));
        Assert.Empty(await db.Donations.ToListAsync());
        Assert.Empty(await db.CashflowEntries.ToListAsync());
        Assert.Equal(100, project.SpentTry);
    }

    [Fact]
    public async Task AddDonation_InvalidAmountThrows()
    {
        using var db = Create();
        var finance = new FinanceService(db, _tenant, _user);
        var donorId = await CreateDonorAndRecorderAsync(db);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            finance.AddDonationAsync(new NewDonationDto("", "Genel Bağış", 0, CurrencyCode.TRY,
                DonationRestriction.Unrestricted, FundingMode.Flexible, donorId)));
        Assert.Contains("tutar", error.Message);
        Assert.Empty(await db.Donations.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task CollectDues_RequiresPaymentConfirmation()
    {
        using var db = Create();
        var members = new MemberService(db, _tenant, _user);
        var member = await db.Members.AsNoTracking().SingleAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => members.CollectDuesAsync(member.Id));
        var owner = new AppUser { TenantId = _t1.Id, MemberId = member.Id, Code = "USR-OWNER", Role = UserRole.Member, Email = "owner@test.invalid" };
        db.Add(owner);
        await db.SaveChangesAsync();
        _user.Set("Owner", owner.Email, owner.Id);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => members.CollectDuesAsync(Guid.NewGuid()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => members.ListAsync());
        var requestId = await members.CollectDuesAsync(member.Id);
        Assert.NotNull(requestId);
        Assert.Equal(requestId, await members.CollectDuesAsync(member.Id));

        db.ChangeTracker.Clear();
        var request = await db.CashflowEntries.AsNoTracking().SingleAsync();
        Assert.Equal(request.Id, requestId);
        Assert.Equal(owner.Id, request.RecordedByUserId);
        Assert.Equal(MovementStatus.Pending, request.Status);
        Assert.Equal(DuesStatus.Overdue, (await db.Members.AsNoTracking().SingleAsync()).DuesStatus);
        var manager = new AppUser { TenantId = _t1.Id, Code = "USR-DUES", Role = UserRole.TenantAdmin, Email = "dues@test.org", FullName = "Manager" };
        db.Users.Add(manager); await db.SaveChangesAsync();
        _user.Set(manager.FullName, manager.Email, manager.Id);
        var payment = await PaymentProofAsync(db);
        var duplicate = new CashflowEntry { TenantId = _t1.Id, Code = "LEGACY-DUP", MemberId = member.Id,
            Category = CashflowCategory.DuesIncome, Amount = request.Amount, Currency = request.Currency, Date = request.Date };
        db.Add(duplicate);
        await db.SaveChangesAsync();
        var finance = new FinanceService(db, _tenant, _user);
        Task Confirm() => finance.ConfirmDuesAsync(request.Id, payment.Account, "AIDAT-1", paymentEvidenceId: payment.Evidence);
        await Assert.ThrowsAsync<InvalidOperationException>(() => members.CollectDuesAsync(member.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(Confirm);
        Assert.Equal(DuesStatus.Overdue, (await db.Members.AsNoTracking().SingleAsync()).DuesStatus);
        await db.CashflowEntries.Where(x => x.Id == duplicate.Id).ExecuteUpdateAsync(q => q.SetProperty(x => x.Status, MovementStatus.Cancelled));
        await Confirm();
        db.ChangeTracker.Clear();
        var updated = await db.Members.AsNoTracking().SingleAsync();
        Assert.Equal(DuesStatus.Paid, updated.DuesStatus);
        Assert.True(updated.VotingEligible);
        Assert.Equal(1, await db.CashflowEntries.AsNoTracking().CountAsync(c => c.Category == CashflowCategory.DuesIncome &&
            c.Status == MovementStatus.Approved && c.Amount == 2400));
        // Ikinci tahsilat odendi oldugu icin tekrar etmez
        Assert.Null(await members.CollectDuesAsync(member.Id));
        Assert.Equal(2, await db.CashflowEntries.AsNoTracking().CountAsync(c => c.Category == CashflowCategory.DuesIncome));
        Assert.Equal(MovementStatus.Cancelled, (await db.CashflowEntries.AsNoTracking().SingleAsync(x => x.Id == duplicate.Id)).Status);
    }

    [Fact]
    public async Task AddQurbani_CreatesDonationAndCertificate()
    {
        using var db = Create();
        var finance = new FinanceService(db, _tenant, _user);
        var aid = new AidService(db, _tenant, _user, finance);
        var actor = new AppUser { TenantId = _t1.Id, Role = UserRole.TenantAdmin, Code = "ADM", Email = "admin@test.invalid" };
        var donor = new Donor { TenantId = _t1.Id, Name = "Hacı Veli", Code = "K1" };
        db.AddRange(actor, donor);
        await db.SaveChangesAsync();
        var input = new NewQurbaniDto("", "", QurbaniPeriod.EidAlAdha, QurbaniType.Votive, "Tanzanya", "Arusha", 2, 22000, donor.Id, CommandId: Guid.NewGuid());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => aid.AddQurbaniAsync(input));
        _user.Set("Admin", null, actor.Id);
        var id = await aid.AddQurbaniAsync(input);
        Assert.Equal(id, await aid.AddQurbaniAsync(input));
        await Assert.ThrowsAsync<InvalidOperationException>(() => aid.AddQurbaniAsync(input with { Shares = 3 }));
        Assert.Single(await db.CashflowEntries.ToListAsync());
        Assert.Single(await db.Donations.ToListAsync());

        db.ChangeTracker.Clear();
        var q = await db.QurbaniRecords.AsNoTracking().SingleAsync();
        Assert.StartsWith($"KRB-{q.CreatedAtUtc.Year}-", q.CertificateNo);
        Assert.Equal(MediaStatus.Awaiting, q.MediaStatus);
        Assert.Contains(await db.Donations.AsNoTracking().Select(d => d.DonorName).ToListAsync(), n => n == "Hacı Veli");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RegisterMember_UpdatesMemberListDuesAndBranch(bool collectNow)
    {
        using var db = Create();
        var service = new MemberService(db, _tenant, _user);
        await SetRecorderAsync(db);
        var branchName = (await service.ListBranchesAsync()).Single().Name;
        await service.AddAsync(new NewMemberDto(
            "Yeni Test Üyesi", "new-member@example.test", "05320000001", MemberType.Individual,
            branchName, 2500.50m, CurrencyCode.TRY, "12345678902", null, "T.C.", "",
            "İstanbul", "Kadıköy", "Test Adresi", "", DuesPeriod.Annual, collectNow, "TEST-1",
            null, "", true, true, false));

        db.ChangeTracker.Clear();
        var member = Assert.Single(await service.ListAsync(), m => m.Email == "new-member@example.test");
        Assert.Equal(_t1.Id, member.TenantId);
        Assert.Equal(2500.50m, member.AnnualDuesAmount);
        Assert.Equal(DuesStatus.Pending, member.DuesStatus);
        Assert.False(member.VotingEligible);
        Assert.Equal(2, (await service.ComplianceAsync()).Total);
        Assert.Equal(2, (await service.ListBranchesAsync()).Single().MemberCount);
        Assert.Equal(collectNow ? 1 : 0, await db.CashflowEntries.CountAsync(c =>
            c.Category == CashflowCategory.DuesIncome && c.Amount == 2500.50m));
    }

    [Fact]
    public async Task GlobalDonors_IncludeUnregisteredAndKeepTenantHistoriesSeparate()
    {
        using var db = Create();
        var secondTenant = new Tenant { Code = "ASSOC-02", Name = "Second", Slug = "second" };
        db.Tenants.Add(secondTenant);
        db.Donors.Add(new Donor { TenantId = _t1.Id, Code = "D-1", Name = "Shared Name" });
        db.Donations.AddRange(
            new Donation { TenantId = _t1.Id, Code = "DON-1", DonorName = "Shared Name", Status = DonationStatus.Approved, Amount = 100, Date = DateTime.UtcNow },
            new Donation { TenantId = secondTenant.Id, Code = "DON-2", DonorName = "Shared Name", Status = DonationStatus.Approved, Amount = 200, Date = DateTime.UtcNow },
            new Donation { TenantId = secondTenant.Id, Code = "DON-3", DonorName = "Unregistered Donor", Status = DonationStatus.Approved, Amount = 50, Date = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var admin = new AdminService(db, _tenant, _user);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => admin.ListGlobalDonorsAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => admin.ListGlobalDonationsAsync());

        await SetPlatformAdminAsync(db);
        var donors = await admin.ListGlobalDonorsAsync();
        Assert.Equal(3, donors.Count);
        Assert.Equal(100, Assert.Single(donors, d => d.TenantId == _t1.Id).RecordedDonationTotalTry);
        var other = Assert.Single(donors, d => d.TenantId == secondTenant.Id && d.Name == "Shared Name");
        Assert.Equal(200, other.RecordedDonationTotalTry);
        Assert.Null(other.RegisteredDonor);
        Assert.Equal(3, (await admin.ListGlobalDonationsAsync()).Count);
    }

    [Fact]
    public async Task DigitalSettings_UpdatesOnlyCurrentAssociationChannel()
    {
        using var db = Create();
        await SetRecorderAsync(db);
        var other = new Tenant { Code = "ASSOC-02", Name = "Other", Slug = "other" };
        db.Tenants.Add(other);
        var ownChannel = new DigitalChannelMetric { TenantId = _t1.Id, ChannelName = "Mobile", Platform = DigitalPlatform.MobileApp, Enabled = true };
        var otherChannel = new DigitalChannelMetric { TenantId = other.Id, ChannelName = "Other Mobile", Platform = DigitalPlatform.MobileApp, Enabled = true };
        db.DigitalChannels.AddRange(ownChannel, otherChannel);
        await db.SaveChangesAsync();
        var service = new DigitalEnterpriseService(db, _tenant, _user);
        Assert.Single(await service.ListChannelsAsync());
        await service.SetChannelEnabledAsync(ownChannel.Id, false);
        await service.SetChannelEnabledAsync(ownChannel.Id, false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SetChannelEnabledAsync(otherChannel.Id, false));
        db.ChangeTracker.Clear();
        Assert.False((await db.DigitalChannels.IgnoreQueryFilters().SingleAsync(c => c.Id == ownChannel.Id)).Enabled);
        Assert.True((await db.DigitalChannels.IgnoreQueryFilters().SingleAsync(c => c.Id == otherChannel.Id)).Enabled);
    }

    [Fact]
    public async Task OrganizationProfile_SavesDetailsAndSocialSeparatelyAndKeepsTenantIsolation()
    {
        using var db = Create();
        await SetRecorderAsync(db);
        var other = new Tenant { Code = "ASSOC-02", Name = "Other", Slug = "other" };
        db.Tenants.Add(other);
        await db.SaveChangesAsync();
        var service = new OrganizationProfileService(db, _tenant, _user);
        var profile = await service.GetAsync();
        profile.Details.Name = "Updated association";
        profile.Details.LegalTitle = "Updated legal title";
        profile.Details.ContactEmail = "info@example.test";
        profile.Details.Address = "Test address";
        await service.SaveDetailsAsync(profile.Details);
        profile.Social.WebsiteUrl = "example.test";
        profile.Social.InstagramUrl = "https://instagram.com/example";
        profile.Social.ResearchCaveUrl = "https://researchcave.example/profile";
        profile.Social.WhatsAppNumber = "+90 555 111 22 33";
        await service.SaveSocialAsync(profile.Social);
        db.ChangeTracker.Clear();
        var saved = await service.GetAsync();
        Assert.Equal("Updated association", saved.Details.Name);
        Assert.Equal("Test address", saved.Details.Address);
        Assert.Equal("https://example.test", saved.Social.WebsiteUrl);
        Assert.Equal("https://instagram.com/example", saved.Social.InstagramUrl);
        Assert.Equal("https://researchcave.example/profile", saved.Social.ResearchCaveUrl);
        Assert.Equal("+90 555 111 22 33", saved.Social.WhatsAppNumber);
        Assert.Equal(_t1.Slug, saved.Slug);
        Assert.Equal("Other", (await db.Tenants.SingleAsync(t => t.Id == other.Id)).Name);
        Assert.Empty((await db.Tenants.SingleAsync(t => t.Id == other.Id)).InstagramUrl);
        saved.Social.WebsiteUrl = "ftp://example.test";
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveSocialAsync(saved.Social));
        saved.Details.ContactEmail = "invalid";
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveDetailsAsync(saved.Details));
        Assert.Equal("https://example.test", (await service.GetAsync()).Social.WebsiteUrl);
        _tenant.Clear();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync());
    }

    [Fact]
    public async Task TeamManagement_CreatesMovesEditsAndDeletesPersonnelWithPhotos()
    {
        using var db = Create();
        await SetRecorderAsync(db);
        var service = new TeamService(db, _tenant, _user);
        var teams = await service.ListTeamsAsync();
        Assert.Equal(6, teams.Count);
        var board = Assert.Single(teams, t => t.Name == "Yönetim Kurulu");
        var field = Assert.Single(teams, t => t.Name == "Saha Ekibi");
        Assert.Contains(teams, t => t.Name == "Kadın Kolları");
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jf2QAAAAASUVORK5CYII=");
        var dto = new StaffEditDto { TeamId = board.Id, FullName = "Test Personel", Role = "Üye", NewPhoto = png,
            Email = "staff@example.test", ContractType = HrContractType.BoardMember };
        await service.SaveStaffAsync(null, dto);
        var staff = Assert.Single(await service.ListStaffAsync());
        Assert.True(staff.HasPhoto);
        Assert.Equal(board.Id, staff.TeamId);
        Assert.Equal("image/png", (await db.HrStaff.AsNoTracking().SingleAsync()).PhotoContentType);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteTeamAsync(board.Id));
        dto.TeamId = field.Id; dto.NewPhoto = null; dto.RemovePhoto = true; dto.Role = "Saha Koordinatörü"; dto.Status = HrStatus.Inactive;
        await service.SaveStaffAsync(staff.Id, dto);
        var updated = Assert.Single(await service.ListStaffAsync());
        Assert.Equal(field.Id, updated.TeamId); Assert.False(updated.HasPhoto); Assert.Equal(HrStatus.Inactive, updated.Status);
        await service.SaveTeamAsync(null, new TeamEditDto { Name = "Eğitim Ekibi", SortOrder = 10 });
        var createdTeam = Assert.Single(await service.ListTeamsAsync(), t => t.Name == "Eğitim Ekibi");
        await service.SaveTeamAsync(createdTeam.Id, new TeamEditDto { Name = "Eğitim Kurulu", SortOrder = 1 });
        Assert.Contains(await service.ListTeamsAsync(), t => t.Name == "Eğitim Kurulu");
        await service.DeleteTeamAsync(createdTeam.Id);
        dto.NewPhoto = System.Text.Encoding.UTF8.GetBytes("<svg></svg>"); dto.RemovePhoto = false;
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveStaffAsync(staff.Id, dto));
        await service.DeleteStaffAsync(staff.Id);
        Assert.Empty(await service.ListStaffAsync());
    }

    [Fact]
    public async Task TeamManagement_BlocksCrossTenantStaffAndTeamChanges()
    {
        using var db = Create();
        await SetRecorderAsync(db);
        var service = new TeamService(db, _tenant, _user);
        var other = new Tenant { Code = "ASSOC-02", Name = "Other", Slug = "other" };
        db.Tenants.Add(other);
        await db.SaveChangesAsync();
        var own = (await service.ListTeamsAsync())[0];
        await service.SaveStaffAsync(null, new StaffEditDto { TeamId = own.Id, FullName = "Own", Role = "Board member" });
        var staff = Assert.Single(await service.ListStaffAsync());
        _tenant.Set(other.Id, other.Slug, other.Name);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ListTeamsAsync());
        var otherAdmin = new AppUser { TenantId = other.Id, Code = "ADMIN", Role = UserRole.TenantAdmin, Email = "admin2@test.invalid" };
        db.Add(otherAdmin);
        await db.SaveChangesAsync();
        _user.Set("Test", null, otherAdmin.Id);
        var otherTeam = (await service.ListTeamsAsync())[0];
        Assert.Empty(await service.ListStaffAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveStaffAsync(staff.Id, new StaffEditDto { TeamId = otherTeam.Id, FullName = "Unauthorized", Role = "Editor" }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteStaffAsync(staff.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveStaffAsync(null, new StaffEditDto { TeamId = own.Id, FullName = "Other", Role = "Editor" }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteTeamAsync(own.Id));
    }

    [Fact]
    public async Task ArticleContent_PersistsFormattedDescriptionsAndBiographies()
    {
        using var db = Create();
        await SetRecorderAsync(db);
        var teams = new TeamService(db, _tenant, _user);
        var group = (await teams.ListTeamsAsync())[0];
        var article = ArticleContent.Marker + "<h2>Başlık</h2><p><strong>Deneyim</strong></p><ul><li>Görev</li></ul>";
        await teams.SaveTeamAsync(group.Id, new TeamEditDto { Name = group.Name, Description = article, SortOrder = 1 });
        await teams.SaveStaffAsync(null, new StaffEditDto { TeamId = group.Id, FullName = "Test", Role = "Başkan", Bio = article });
        var profiles = new OrganizationProfileService(db, _tenant, _user);
        var profile = await profiles.GetAsync();
        profile.Details.LegalTitle = "Test Derneği";
        profile.Details.Description = article;
        await profiles.SaveDetailsAsync(profile.Details);
        db.ChangeTracker.Clear();
        Assert.Contains("<strong>Deneyim</strong>", ArticleContent.ToHtml((await teams.ListStaffAsync()).Single().Bio));
        Assert.Contains("<h2>Başlık</h2>", ArticleContent.ToHtml((await teams.ListTeamsAsync()).Single(t => t.Id == group.Id).Description));
        Assert.Contains("<li>Görev</li>", ArticleContent.ToHtml((await profiles.GetAsync()).Details.Description));
        Assert.Equal("&lt;example&gt;", ArticleContent.ToHtml("<example>").Replace("<p>", "").Replace("</p>", ""));
    }

    public void Dispose() => _connection.Dispose();
}
