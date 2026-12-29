using System.Text.Json;
using Dernek.Common.Constants;
using Dernek.Common.Enums;
using Dernek.Common.Logic;
using Dernek.Data.Persistence;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Data.Seed;

/// <summary>
/// Seed kaynagi: sample/src/data/erpDummyData.json (proje icine gomulu kopya).
/// Ilk tenant tum operasyonel veriyi alir; diger tenantlar App.tsx'deki gibi
/// uretilmis minimal veri alir. Global hareketler CashflowEntry olarak ilgili kiracıya yazilir
/// (ayri GlobalMovement tablosu yok - Admin onlari tum kiracilarin cashflow'undan okur).
/// </summary>
public static class DernekDbSeeder
{

    // Parola özeti değildir. Yalnız yerel geliştirme girişinde ayrılmış örnek hesapları işaretler.
    public const string DevelopmentOnly = "!development-seed";

    public static Task<bool> ContainsDemoAccountsAsync(DernekDbContext db, CancellationToken ct = default) =>
        db.Users.IgnoreQueryFilters().AnyAsync(u => u.PasswordHash == DevelopmentOnly ||
            (u.Code == "USR-ADMIN" && u.Email == "superadmin@dernekotomasyonu.org.tr") ||
            (u.Code == "USR-ASSOC-01" && u.Email == "kerem.basar@dernekotomasyonu.org.tr") ||
            (u.Code == "USR-MEMBER-01" && u.Email == "ahmet.karahan@dernekotomasyonu.org.tr") ||
            (u.Code == "USR-ASSOC-02" && u.Email == "baskan@assoc-02.org.tr") ||
            (u.Code == "USR-ASSOC-03" && u.Email == "baskan@assoc-03.org.tr") ||
            (u.Code == "USR-ASSOC-04" && u.Email == "baskan@assoc-04.org.tr"), ct);

    private static readonly Dictionary<string, string> Slugs = new()
    {
        ["ASSOC-01"] = "dernekotomasyonu", ["ASSOC-02"] = "anadolu", ["ASSOC-03"] = "marmara", ["ASSOC-04"] = "ege"
    };

    public static async Task SeedIfEmptyAsync(DernekDbContext db, CancellationToken ct = default)
    {
        if (await db.Tenants.AnyAsync(ct)) return;

        using var stream = typeof(DernekDbSeeder).Assembly.GetManifestResourceStream("Dernek.Seed.erpDummyData.json")
            ?? throw new InvalidOperationException("Seed JSON bulunamadi.");
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;
        var org = root.GetProperty("organization");

        string S(JsonElement e, string p) => e.TryGetProperty(p, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetString() ?? "" : "";
        decimal D(JsonElement e, string p) => e.TryGetProperty(p, out var v) ? v.GetDecimal() : 0;
        int I(JsonElement e, string p) => e.TryGetProperty(p, out var v) ? v.GetInt32() : 0;
        bool B(JsonElement e, string p) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.True;
        DateTime Dt(JsonElement e, string p) => DateTime.TryParse(S(e, p), out var d) ? DateTime.SpecifyKind(d, DateTimeKind.Utc) : DateTime.UtcNow;
        DateTime? DtN(JsonElement e, string p) => string.IsNullOrWhiteSpace(S(e, p)) ? null : Dt(e, p);
        T En<T>(JsonElement e, string p) where T : struct, Enum => DisplayNames.Parse<T>(S(e, p));
        JsonElement Arr(string p) => root.GetProperty(p);

        var tenants = new Dictionary<string, Tenant>();
        foreach (var a in Arr("associations").EnumerateArray())
        {
            var code = S(a, "id");
            var tenant = new Tenant
            {
                Code = code, Name = S(a, "name"), LegalTitle = S(a, "name"), Slug = Slugs.GetValueOrDefault(code, code.ToLowerInvariant()),
                DerbisCode = S(a, "derbisCode"), City = S(a, "city"), President = S(a, "president"),
                Plan = En<TenantPlan>(a, "plan"), Status = En<TenantStatus>(a, "status"),
                TaxId = code == "ASSOC-01" ? S(org, "taxId") : "", FunctionalCurrency = CurrencyCode.TRY
            };
            if (code == "ASSOC-01") tenant.LegalTitle = S(org, "legalTitle");
            tenants[code] = tenant;
            db.Tenants.Add(tenant);
        }
        await db.SaveChangesAsync(ct);
        var t1 = tenants["ASSOC-01"];

        // ---- Tenant 1: JSON'daki tum operasyonel veri ----
        foreach (var m in Arr("members").EnumerateArray())
            db.Members.Add(new Member
            {
                TenantId = t1.Id, Code = S(m, "id"), FullName = S(m, "fullName"), Email = S(m, "email"), Phone = S(m, "phone"),
                MemberType = En<MemberType>(m, "memberType"), Branch = S(m, "branch"), DuesStatus = En<DuesStatus>(m, "duesStatus"),
                AnnualDuesAmount = D(m, "annualDuesAmount"), Currency = En<CurrencyCode>(m, "currency"),
                JoinedDate = Dt(m, "joinedDate"), LastPaymentDate = Dt(m, "lastPaymentDate"), VotingEligible = B(m, "votingEligible"),
                TcOrTaxId = S(m, "tcOrTaxId"), BirthDate = DtN(m, "birthDate"), Nationality = S(m, "nationality"), Profession = S(m, "profession"),
                City = S(m, "city"), District = S(m, "district"), Address = S(m, "address"), Commission = S(m, "commission"),
                DuesPeriod = En<DuesPeriod>(m, "duesPeriod"), BoardDecisionNo = S(m, "boardDecisionNo"), BoardDecisionDate = DtN(m, "boardDecisionDate"),
                ReferenceMember = S(m, "referenceMember"), KvkkConsent = B(m, "kvkkConsent"), BylawConsent = B(m, "bylawConsent"), DigitalNoticeConsent = B(m, "digitalNoticeConsent")
            });
        foreach (var d in Arr("donors").EnumerateArray())
            db.Donors.Add(new Donor { TenantId = t1.Id, Code = S(d, "id"), Name = S(d, "name"), Type = S(d, "type"), Tier = S(d, "tier"), TotalDonatedTry = D(d, "totalDonatedTRY"), DonationCount = I(d, "donationCount"), LastDonationDate = Dt(d, "lastDonationDate"), PreferredCampaign = S(d, "preferredCampaign"), ConsentKvkk = B(d, "consentKvkk") });
        foreach (var b in Arr("branches").EnumerateArray())
            db.Branches.Add(new Branch { TenantId = t1.Id, Code = S(b, "id"), Name = S(b, "name"), City = S(b, "city"), Country = S(b, "country"), Type = En<BranchType>(b, "type"), Manager = S(b, "manager"), MemberCount = I(b, "memberCount"), MonthlyBudgetTry = D(b, "monthlyBudgetTRY"), Status = En<BranchStatus>(b, "status") });
        foreach (var c in Arr("cashflow").EnumerateArray())
            db.CashflowEntries.Add(new CashflowEntry { TenantId = t1.Id, Code = S(c, "id"), Date = Dt(c, "date"), Description = S(c, "description"), Category = En<CashflowCategory>(c, "category"), Direction = S(c, "direction") == "out" ? FlowDirection.Out : FlowDirection.In, Amount = D(c, "amount"), Currency = En<CurrencyCode>(c, "currency"), Branch = S(c, "branch"), Status = En<MovementStatus>(c, "status") });
        foreach (var p in Arr("projectsEvents").EnumerateArray())
            db.ProjectEvents.Add(new ProjectEvent { TenantId = t1.Id, Code = S(p, "id"), Title = S(p, "title"), Kind = En<ProjectKind>(p, "kind"), Branch = S(p, "branch"), Country = S(p, "country"), Region = S(p, "region"), Lead = S(p, "lead"), BudgetTry = D(p, "budgetTRY"), SpentTry = D(p, "spentTRY"), FundingModel = p.TryGetProperty("fundingModel", out _) && !string.IsNullOrEmpty(S(p, "fundingModel")) ? En<FundingModel>(p, "fundingModel") : null, FixedPackageLabel = S(p, "fixedPackageLabel"), FixedPackageTry = D(p, "fixedPackageTRY") == 0 ? null : D(p, "fixedPackageTRY"), FixedRaisedTry = D(p, "fixedRaisedTRY") == 0 ? null : D(p, "fixedRaisedTRY"), FlexibleRaisedTry = D(p, "flexibleRaisedTRY") == 0 ? null : D(p, "flexibleRaisedTRY"), Supporters = I(p, "supporters"), ProgressPct = I(p, "progressPct"), DateRange = S(p, "dateRange"), Capacity = I(p, "capacity"), Status = En<ProjectStatus>(p, "status") });
        foreach (var q in Arr("qurbaniRecords").EnumerateArray())
            db.QurbaniRecords.Add(new QurbaniRecord { TenantId = t1.Id, Code = S(q, "id"), DonorName = S(q, "donorName"), DonorPhone = S(q, "donorPhone"), Period = En<QurbaniPeriod>(q, "period"), QurbaniType = En<QurbaniType>(q, "qurbaniType"), Country = S(q, "country"), Region = S(q, "region"), Shares = I(q, "shares"), AmountTry = D(q, "amountTRY"), Currency = En<CurrencyCode>(q, "currency"), SlaughterDate = Dt(q, "slaughterDate"), SlaughterStatus = En<SlaughterStatus>(q, "slaughterStatus"), MediaStatus = En<MediaStatus>(q, "mediaStatus"), MediaTitle = S(q, "mediaTitle"), MediaVideoDuration = S(q, "mediaVideoDuration"), MediaPhotoCount = I(q, "mediaPhotoCount"), MediaSentAtLabel = S(q, "mediaSentAt"), FieldTeam = S(q, "fieldTeam"), CertificateNo = S(q, "certificateNo") });
        foreach (var s in Arr("socialAidTrackings").EnumerateArray())
            db.SocialAidTrackings.Add(new SocialAidTracking { TenantId = t1.Id, Code = S(s, "id"), AidKind = En<AidKind>(s, "aidKind"), BeneficiaryOrGroup = S(s, "beneficiaryOrGroup"), ProgramName = S(s, "programName"), Country = S(s, "country"), Region = S(s, "region"), QuantityOrAmountLabel = S(s, "quantityOrAmountLabel"), AmountTry = D(s, "amountTRY"), DeliveredDate = Dt(s, "deliveredDate"), Caseworker = S(s, "caseworker"), ReceiptNo = S(s, "receiptNo"), ProofStatus = En<ProofStatus>(s, "proofStatus") });
        foreach (var x in Arr("donations").EnumerateArray())
            db.Donations.Add(new Donation { TenantId = t1.Id, Code = S(x, "id"), DonorName = S(x, "donorName"), Campaign = S(x, "campaign"), Channel = En<DonationChannel>(x, "channel"), Restriction = En<DonationRestriction>(x, "restriction"), FundingMode = string.IsNullOrEmpty(S(x, "fundingMode")) ? null : En<FundingMode>(x, "fundingMode"), Country = S(x, "country"), Region = S(x, "region"), Amount = D(x, "amount"), Currency = En<CurrencyCode>(x, "currency"), Date = Dt(x, "date"), ReceiptNo = S(x, "receiptNo"), Status = En<DonationStatus>(x, "status") });
        foreach (var x in Arr("cashAids").EnumerateArray())
            db.CashAids.Add(new CashAid { TenantId = t1.Id, Code = S(x, "id"), BeneficiaryName = S(x, "beneficiaryName"), HouseholdSize = I(x, "householdSize"), AidProgram = En<CashAidProgram>(x, "aidProgram"), City = S(x, "city"), Country = S(x, "country"), Region = S(x, "region"), AmountTry = D(x, "amountTRY"), Frequency = En<CashAidFrequency>(x, "frequency"), Caseworker = S(x, "caseworker"), Status = En<CashAidStatus>(x, "status") });
        foreach (var x in Arr("inKindInventory").EnumerateArray())
        {
            var row = new InKindInventory { TenantId = t1.Id, Code = S(x, "id"), ItemName = S(x, "itemName"), Warehouse = S(x, "warehouse"), Country = S(x, "country"), Region = S(x, "region"), Category = En<InventoryCategory>(x, "category"), StockQty = I(x, "stockQty"), Unit = S(x, "unit"), ReservedQty = I(x, "reservedQty"), LotCode = S(x, "lotCode"), ExpiryDate = Dt(x, "expiryDate"), Status = En<InventoryStatus>(x, "status") };
            db.InKindInventory.Add(row);
            db.InventoryMovements.Add(new InventoryMovement { TenantId = row.TenantId, InventoryId = row.Id, Code = $"STM-{Guid.NewGuid():N}", Kind = InventoryMovementKind.OpeningBalance, ItemName = row.ItemName, Warehouse = row.Warehouse, LotCode = row.LotCode, Unit = row.Unit, Quantity = row.StockQty, RemainingStock = row.StockQty, Destination = row.Warehouse });
        }
        foreach (var x in Arr("sustainablePrograms").EnumerateArray())
            db.SustainablePrograms.Add(new SustainableProgram { TenantId = t1.Id, Code = S(x, "id"), Title = S(x, "title"), Country = S(x, "country"), Region = S(x, "region"), Model = En<SustainableModel>(x, "model"), BeneficiaryCount = I(x, "beneficiaryCount"), MonthlyCommitmentTry = D(x, "monthlyCommitmentTRY"), FundedPct = I(x, "fundedPct"), Status = En<SustainableStatus>(x, "status") });
        foreach (var x in Arr("campaigns").EnumerateArray())
            db.Campaigns.Add(new Campaign { TenantId = t1.Id, Code = S(x, "id"), Title = S(x, "title"), Category = S(x, "category"), Country = S(x, "country"), Region = S(x, "region"), FundingModel = string.IsNullOrEmpty(S(x, "fundingModel")) ? null : En<FundingModel>(x, "fundingModel"), FixedPackageLabel = S(x, "fixedPackageLabel"), FixedPackageTry = D(x, "fixedPackageTRY"), FixedRaisedTry = D(x, "fixedRaisedTRY"), FlexibleRaisedTry = D(x, "flexibleRaisedTRY"), TargetTry = D(x, "targetTRY"), RaisedTry = D(x, "raisedTRY"), Supporters = I(x, "supporters"), DaysLeft = I(x, "daysLeft"), IsFeatured = B(x, "isFeatured"), Status = En<CampaignStatus>(x, "status") });
        foreach (var x in Arr("articles").EnumerateArray())
            db.Articles.Add(new ContentArticle { TenantId = t1.Id, Code = S(x, "id"), Title = S(x, "title"), Channel = En<ArticleChannel>(x, "channel"), Author = S(x, "author"), Language = En<ArticleLanguage>(x, "language"), PublishedDate = Dt(x, "publishedDate"), Views = I(x, "views"), SeoScore = I(x, "seoScore"), Status = En<ArticleStatus>(x, "status") });
        foreach (var x in Arr("digitalChannels").EnumerateArray())
            db.DigitalChannels.Add(new DigitalChannelMetric { TenantId = t1.Id, Code = S(x, "id"), ChannelName = S(x, "channelName"), Platform = En<DigitalPlatform>(x, "platform"), ActiveUsers = I(x, "activeUsers"), ConversionRatePct = D(x, "conversionRatePct"), UptimePct = D(x, "uptimePct"), PrimaryFeature = S(x, "primaryFeature"), Enabled = B(x, "enabled") });
        foreach (var x in Arr("ledgerEntries").EnumerateArray())
            db.LedgerEntries.Add(new LedgerEntry { TenantId = t1.Id, Code = S(x, "id"), VoucherNo = S(x, "voucherNo"), Date = Dt(x, "date"), AccountCode = S(x, "accountCode"), AccountName = S(x, "accountName"), FundType = En<LedgerFundType>(x, "fundType"), DebitTry = D(x, "debitTRY"), CreditTry = D(x, "creditTRY"), DerbisSync = En<DerbisSyncStatus>(x, "derbisSync") });
        foreach (var x in Arr("crmContacts").EnumerateArray())
            db.CrmContacts.Add(new CrmContact { TenantId = t1.Id, Code = S(x, "id"), ContactName = S(x, "contactName"), Organization = S(x, "organization"), Stage = En<CrmStage>(x, "stage"), Owner = S(x, "owner"), EstimatedValueTry = D(x, "estimatedValueTRY"), NextFollowUp = Dt(x, "nextFollowUp") });
        foreach (var x in Arr("hrStaff").EnumerateArray())
            db.HrStaff.Add(new HrStaff { TenantId = t1.Id, Code = S(x, "id"), FullName = S(x, "fullName"), Role = S(x, "role"), Department = S(x, "department"), Branch = S(x, "branch"), ContractType = En<HrContractType>(x, "contractType"), LeaveBalanceDays = I(x, "leaveBalanceDays"), Status = En<HrStatus>(x, "status") });
        foreach (var x in Arr("integrations").EnumerateArray())
            db.Integrations.Add(new IntegrationItem { TenantId = t1.Id, Code = S(x, "id"), Name = S(x, "name"), Category = En<IntegrationCategory>(x, "category"), Description = S(x, "description"), Connected = B(x, "connected"), LastSync = S(x, "lastSync"), EndpointHint = S(x, "endpointHint") });
        foreach (var x in Arr("productivityTasks").EnumerateArray())
            db.ProductivityTasks.Add(new ProductivityTask { TenantId = t1.Id, Code = S(x, "id"), Title = S(x, "title"), Workflow = S(x, "workflow"), Assignee = S(x, "assignee"), DueDate = Dt(x, "dueDate"), Priority = En<TaskPriority>(x, "priority"), Completed = B(x, "completed") });

        // ---- Diger tenantlar: App.tsx uretim mantiginin sade karsiligi ----
        foreach (var (code, tenant) in tenants.Where(kv => kv.Key != "ASSOC-01"))
        {
            var idx = int.Parse(code[^1].ToString());
            var branchName = $"{tenant.City} Genel Merkez";
            db.Branches.Add(new Branch { TenantId = tenant.Id, Code = $"{code}-SUB-01", Name = branchName, City = tenant.City, Country = "Türkiye", Type = BranchType.Headquarters, Manager = tenant.President, MemberCount = 2, MonthlyBudgetTry = 400000, Status = BranchStatus.Active });
            db.Members.Add(new Member { TenantId = tenant.Id, Code = $"{code}-UYE-101", FullName = tenant.President, Email = $"baskan@{code.ToLowerInvariant()}.org.tr", Phone = $"+90 532 700 10 0{idx}", MemberType = MemberType.Individual, Branch = branchName, DuesStatus = DuesStatus.Paid, AnnualDuesAmount = 2400, Currency = CurrencyCode.TRY, JoinedDate = new DateTime(2022, 4, 12, 0, 0, 0, DateTimeKind.Utc), LastPaymentDate = new DateTime(2026, 1, 18, 0, 0, 0, DateTimeKind.Utc), VotingEligible = true, TcOrTaxId = $"3104829104{idx}", City = tenant.City, District = "Merkez", Address = $"{tenant.City} Merkez Mah. Dernek Cad. No: 12", Commission = "Yönetim Kurulu", DuesPeriod = DuesPeriod.Annual, BoardDecisionNo = $"YK-2022/0{idx}", BoardDecisionDate = new DateTime(2022, 4, 10, 0, 0, 0, DateTimeKind.Utc), KvkkConsent = true, BylawConsent = true, DigitalNoticeConsent = true });
            db.Members.Add(new Member { TenantId = tenant.Id, Code = $"{code}-UYE-102", FullName = $"{tenant.City} Temsilci Üye", Email = $"uye@{code.ToLowerInvariant()}.org.tr", Phone = $"+90 533 812 20 1{idx}", MemberType = MemberType.Individual, Branch = branchName, DuesStatus = idx % 2 == 0 ? DuesStatus.Overdue : DuesStatus.Pending, AnnualDuesAmount = 2400, Currency = CurrencyCode.TRY, JoinedDate = new DateTime(2024, 9, 5, 0, 0, 0, DateTimeKind.Utc), LastPaymentDate = new DateTime(2025, 2, 1, 0, 0, 0, DateTimeKind.Utc), VotingEligible = false, TcOrTaxId = $"4281904412{idx}", City = tenant.City, District = "Merkez", Address = $"{tenant.City} Atatürk Bulvarı No: 45/3", Commission = "Kaynak Geliştirme", DuesPeriod = DuesPeriod.Annual, BoardDecisionNo = $"YK-2024/1{idx}", BoardDecisionDate = new DateTime(2024, 9, 1, 0, 0, 0, DateTimeKind.Utc), KvkkConsent = true, BylawConsent = true, DigitalNoticeConsent = true });
            db.ProjectEvents.Add(new ProjectEvent { TenantId = tenant.Id, Code = $"{code}-PRJ-01", Title = $"{tenant.City} Bölgesel Saha Programı", Kind = ProjectKind.Project, Branch = branchName, Country = "Türkiye", Region = $"{tenant.City} Bölgesi", Lead = tenant.President, BudgetTry = 800000, SpentTry = 416000, FundingModel = FundingModel.Hybrid, FixedPackageLabel = "Destek Paketi (₺2.500)", FixedPackageTry = 2500, FixedRaisedTry = 320000, FlexibleRaisedTry = 200000, Supporters = 48, ProgressPct = 65, DateRange = "01 Ara 2026 – 31 Mar 2027", Capacity = 50, Status = ProjectStatus.InProgress });
            db.Donations.Add(new Donation { TenantId = tenant.Id, Code = $"{code}-DON-01", DonorName = $"{tenant.City} Kurumsal Destek Fonu", Campaign = "Anadolu Kış Destek Fonu", Channel = DonationChannel.BankTransfer, Restriction = DonationRestriction.Restricted, Amount = 300000, Currency = CurrencyCode.TRY, Date = new DateTime(2026, 12, 8, 0, 0, 0, DateTimeKind.Utc), ReceiptNo = $"MKB-2026-{8100 + idx}", Status = DonationStatus.Approved });
            db.CashAids.Add(new CashAid { TenantId = tenant.Id, Code = $"{code}-NKY-01", BeneficiaryName = $"{tenant.City} Bölge Destek Programı ({idx + 2} Hane)", HouseholdSize = idx + 2, AidProgram = idx == 1 ? CashAidProgram.EducationScholarship : CashAidProgram.EmergencyCashAid, City = tenant.City, AmountTry = 9500 + idx * 1500, Frequency = CashAidFrequency.OneTime, Caseworker = tenant.President, Status = CashAidStatus.PendingApproval });
        }

        // ---- Global hareketler -> ilgili kiracinin cashflow kaydi ----
        foreach (var g in Arr("globalMovements").EnumerateArray())
        {
            var assocId = S(g, "associationId");
            if (!tenants.TryGetValue(assocId, out var tenant)) continue;
            var type = S(g, "type");
            db.CashflowEntries.Add(new CashflowEntry
            {
                TenantId = tenant.Id, Code = S(g, "id"), Date = Dt(g, "date"), Description = S(g, "description"),
                Category = type switch { "Aidat" => CashflowCategory.DuesIncome, "Hibe" => CashflowCategory.Grant, "Nakdi Yardım" => CashflowCategory.CashAid, _ => CashflowCategory.DonationIncome },
                Direction = S(g, "direction") == "out" ? FlowDirection.Out : FlowDirection.In,
                Amount = D(g, "amountTRY"), Currency = CurrencyCode.TRY, Branch = $"{tenant.City} Genel Merkez",
                Status = En<MovementStatus>(g, "status")
            });
        }

        // ---- Otomasyon + Denetim (App.tsx INITIAL_*) ----
        db.AutomationRules.AddRange(
            new AutomationRule { Code = "auto-dues", Title = "Geciken Aidat WhatsApp & SMS Hatırlatması", Trigger = "Her Pazartesi 09:00", ActionSummary = "Geciken üyelere tek tık ödeme bağlantılı hatırlatma gönderir", Enabled = true, LastRun = "Bugün 09:00", ExecutionsCount = 142 },
            new AutomationRule { Code = "auto-receipt", Title = "Bağış Sonrası Otomatik Makbuz & Yevmiye Fişi", Trigger = "Online POS Tahsilatı", ActionSummary = "PDF bağış makbuzu keser ve DERBİS uyumlu 600 hesaba işler", Enabled = true, LastRun = "18 dk önce", ExecutionsCount = 894 },
            new AutomationRule { Code = "auto-stock", Title = "Kritik Depo Stok Satın Alma Tetikleyicisi", Trigger = "Stok < 150 Birim", ActionSummary = "Satın alma & lojistik ekibine öncelikli tedarik görevi açar", Enabled = true, LastRun = "Dün 16:40", ExecutionsCount = 27 },
            new AutomationRule { Code = "auto-tcmb", Title = "TCMB Günlük Döviz Kuru Senkronizasyonu", Trigger = "Her Gün 15:30", ActionSummary = "TRY, USD, EUR ve GBP çapraz kurlarını defter değerlemesiyle eşitler", Enabled = true, LastRun = "Bugün 15:30", ExecutionsCount = 310 });
        db.AuditLogs.AddRange(
            new AuditLogEntry { Code = "AUD-104", Actor = "Otomasyon Motoru", Action = "Bağış Sonrası Otomatik Makbuz & Yevmiye Fişi çalıştırıldı", ModuleLabel = "Muhasebe & Bağış" },
            new AuditLogEntry { Code = "AUD-103", Actor = "Kerem Başar", Action = "Anadolu Kış Destek Fonu mutabakatı onaylandı", ModuleLabel = "Aidat & Nakit Akışı" },
            new AuditLogEntry { Code = "AUD-102", Actor = "Otomasyon Motoru", Action = "Geciken 2 üye için aidat hatırlatma akışı tetiklendi", ModuleLabel = "Üye & Aidat" },
            new AuditLogEntry { Code = "AUD-101", Actor = "Deniz Kılıç", Action = "Hane sosyal inceleme dosyası (NKY-402) ödeme onayına sunuldu", ModuleLabel = "Nakdi Yardımlar" });

        // Demo makbuzları da aynı sicil ve kaynak kimliğiyle bağlanır; bilinmeyen aktörler atanmaz.
        var seededDonors = db.Donors.Local.ToLookup(d => (d.TenantId, d.Name));
        var seededProjects = db.ProjectEvents.Local.ToLookup(p => (p.TenantId, p.Title));
        var seededCampaigns = db.Campaigns.Local.ToLookup(c => (c.TenantId, c.Title));
        foreach (var donation in db.Donations.Local)
        {
            var matches = seededDonors[(donation.TenantId, donation.DonorName)].ToList();
            if (matches.Count == 1 && !Donor.IsLegacyPlaceholder(donation.DonorName))
            {
                donation.DonorId = matches[0].Id;
                donation.DonorType = matches[0].Type;
            }
            var projects = seededProjects[(donation.TenantId, donation.Campaign)].ToList();
            var campaigns = seededCampaigns[(donation.TenantId, donation.Campaign)].ToList();
            if (projects.Count == 1 && campaigns.Count == 0) donation.ProjectId = projects[0].Id;
            if (campaigns.Count == 1 && projects.Count == 0) donation.CampaignId = campaigns[0].Id;
        }

        // ---- Kullanicilar (3 parca) ----
        db.Users.Add(new AppUser { Code = "USR-ADMIN", Email = "superadmin@dernekotomasyonu.org.tr", PasswordHash = DevelopmentOnly, FullName = "Platform Süper Admin", Role = UserRole.PlatformAdmin, TenantId = null });
        foreach (var (code, tenant) in tenants)
        {
            var email = code == "ASSOC-01" ? "kerem.basar@dernekotomasyonu.org.tr" : $"baskan@{code.ToLowerInvariant()}.org.tr";
            db.Users.Add(new AppUser { Code = $"USR-{code}", Email = email, PasswordHash = DevelopmentOnly, FullName = tenant.President, Role = UserRole.TenantAdmin, TenantId = tenant.Id });
        }
        await db.SaveChangesAsync(ct); // uye kullanicisi baglantisi icin once yaz
        var demoMember = await db.Members.IgnoreQueryFilters().FirstOrDefaultAsync(m => m.Code == "UYE-1001", ct);
        if (demoMember is not null)
            db.Users.Add(new AppUser { Code = "USR-MEMBER-01", Email = "ahmet.karahan@dernekotomasyonu.org.tr", PasswordHash = DevelopmentOnly, FullName = demoMember.FullName, Role = UserRole.Member, TenantId = t1.Id, MemberId = demoMember.Id });

        await db.SaveChangesAsync(ct);

    }
}
