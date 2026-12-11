using Dernek.Business.Dtos;
using Dernek.Common.Enums;
using Dernek.Common.Logic;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public interface IAidService
{
    Task<List<QurbaniRecord>> ListQurbaniAsync(CancellationToken ct = default);
    Task AddQurbaniAsync(NewQurbaniDto dto, CancellationToken ct = default);
    Task SendQurbaniMediaAsync(Guid id, CancellationToken ct = default);
    Task AddSocialAidAsync(NewSocialAidDto input, CancellationToken ct = default);
    Task AddInventoryAsync(NewInventoryDto input, CancellationToken ct = default);
    Task AddSustainableAsync(NewSustainableProgramDto input, CancellationToken ct = default);
    Task<List<SocialAidTracking>> ListSocialAidAsync(CancellationToken ct = default);
    Task ConfirmSocialAidAsync(Guid id, CancellationToken ct = default);
    Task<List<CashAid>> ListCashAidsAsync(CancellationToken ct = default);
    Task AddCashAidAsync(NewCashAidDto dto, CancellationToken ct = default);
    Task ApproveCashAidAsync(Guid id, Guid evidenceId, CancellationToken ct = default);
    Task<List<InKindInventory>> ListInventoryAsync(CancellationToken ct = default);
    Task DispatchStockAsync(Guid id, int qty, string destination, CancellationToken ct = default);
    Task<List<InventoryMovement>> ListInventoryMovementsAsync(CancellationToken ct = default);
    Task<List<SustainableProgram>> ListSustainableAsync(CancellationToken ct = default);
}

public sealed class AidService : IAidService
{
    private readonly DernekDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ICurrentUserContext _user;
    private readonly FinanceService _finance;
    public AidService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user, FinanceService finance)
    { _db = db; _tenant = tenant; _user = user; _finance = finance; }

    public async Task<List<QurbaniRecord>> ListQurbaniAsync(CancellationToken ct = default)
    {
        var db = _db;
        return await db.QurbaniRecords.AsNoTracking().OrderByDescending(q => q.SlaughterDate).ToListAsync(ct);
    }

    public async Task AddQurbaniAsync(NewQurbaniDto dto, CancellationToken ct = default)
    {
        await PermissionPolicy.EnsureConfiguredAsync(_db,_tenant.TenantId,_user.UserId,PermissionArea.Finance,ct);
        var db = _db;
        var n = await db.QurbaniRecords.CountAsync(ct) + 107;
        var certNo = $"KRB-2026-{n}";
        if (dto.Shares <= 0 || dto.AmountTry <= 0) throw new InvalidOperationException("Hisse ve tutar 0'dan büyük olmalıdır.");
        var qurbani = new QurbaniRecord
        {
            Code = $"KRB-{n}", DonorName = dto.DonorName, DonorPhone = dto.DonorPhone, Period = dto.Period, QurbaniType = dto.Type,
            Country = dto.Country, Region = dto.Region, Shares = dto.Shares, AmountTry = dto.AmountTry, Currency = CurrencyCode.TRY,
            SlaughterDate = DateTime.UtcNow.Date, SlaughterStatus = SlaughterStatus.Planned, MediaStatus = MediaStatus.Awaiting,
            MediaTitle = "", MediaVideoDuration = "", MediaPhotoCount = 0,
            FieldTeam = $"{dto.Country} Saha Ekibi", CertificateNo = certNo
        };
        var donation = await _finance.AddDonationCoreAsync(db, new NewDonationDto(dto.DonorName, $"{DisplayNames.Of(dto.Period)} ({DisplayNames.Of(dto.Type)})", dto.AmountTry, CurrencyCode.TRY, DonationRestriction.Restricted, FundingMode.Fixed, dto.DonorId, null, dto.Channel), ct, dto.Country, dto.Region, qurbaniRecordId: qurbani.Id);
        qurbani.DonorName = donation.DonorName;
        qurbani.MemberId = donation.MemberId;
        db.QurbaniRecords.Add(qurbani);
        AuditHelper.Append(db, _tenant, _user, $"{donation.DonorName} için {certNo} kurban kaydı oluşturuldu", "Kurban Organizasyonu");
        await db.SaveChangesAsync(ct);
    }

    public async Task SendQurbaniMediaAsync(Guid id, CancellationToken ct = default)
    {
        await Task.CompletedTask;
        throw new InvalidOperationException("Gerçek medya dosyası ve gönderim servisi olmadan gönderilmiş olarak işaretlenemez.");
    }

    private async Task<Guid> AuthorizeAidAsync(CancellationToken ct)
    {
        var tenant = _tenant.TenantId ?? throw new UnauthorizedAccessException();
        var actor = _user.UserId ?? throw new UnauthorizedAccessException();
        await PermissionPolicy.EnsureAsync(_db,tenant,actor,PermissionArea.Finance,ct);
        return tenant;
    }
    private static bool ValidText(string? value, int max=200) => !string.IsNullOrWhiteSpace(value) && value.Trim().Length<=max;
    private static bool ValidMoney(decimal value) => value>=0 && value<=9999999999999999m && decimal.Round(value,2)==value;
    public async Task AddSocialAidAsync(NewSocialAidDto input, CancellationToken ct=default)
    {
        var tenant=await AuthorizeAidAsync(ct);
        if(!Enum.IsDefined(input.Kind)||!ValidText(input.Beneficiary)||!ValidText(input.Program)||!ValidText(input.Country)||!ValidText(input.Region)||!ValidText(input.Quantity)||!ValidText(input.Caseworker)||!ValidText(input.ReceiptReference)||!ValidMoney(input.AmountTry)||input.DeliveryDate==default)
            throw new InvalidOperationException("Yararlanıcı, yardım programı, konum, miktar, tarih, sorumlu ve belge referansı gereklidir.");
        if(await _db.SocialAidTrackings.AnyAsync(x=>x.TenantId==tenant&&x.ReceiptNo==input.ReceiptReference.Trim(),ct)) throw new InvalidOperationException("Teslimat referansı zaten kayıtlı.");
        var row=new SocialAidTracking{TenantId=tenant,Code=$"SA-{Guid.NewGuid():N}",AidKind=input.Kind,BeneficiaryOrGroup=input.Beneficiary.Trim(),ProgramName=input.Program.Trim(),Country=input.Country.Trim(),Region=input.Region.Trim(),QuantityOrAmountLabel=input.Quantity.Trim(),AmountTry=input.AmountTry,DeliveredDate=DateTime.SpecifyKind(input.DeliveryDate.Date,DateTimeKind.Utc),Caseworker=input.Caseworker.Trim(),ReceiptNo=input.ReceiptReference.Trim(),ProofStatus=ProofStatus.PendingApproval};
        _db.SocialAidTrackings.Add(row);
        AuditHelper.Append(_db,_tenant,_user,$"{row.Code} sosyal yardım kaydı oluşturuldu","Sosyal Yardımlar");
        await _db.SaveChangesAsync(ct);
    }
    public async Task AddInventoryAsync(NewInventoryDto input, CancellationToken ct=default)
    {
        var tenant=await AuthorizeAidAsync(ct);
        if(!Enum.IsDefined(input.Category)||!ValidText(input.Name)||!ValidText(input.Warehouse)||!ValidText(input.Unit)||!ValidText(input.LotCode)||input.Quantity<=0||input.ExpiryDate==default)
            throw new InvalidOperationException("Malzeme, depo, lot, birim, pozitif stok ve tarih zorunludur.");
        var row=new InKindInventory{TenantId=tenant,Code=$"ST-{Guid.NewGuid():N}",ItemName=input.Name.Trim(),Warehouse=input.Warehouse.Trim(),Category=input.Category,StockQty=input.Quantity,Unit=input.Unit.Trim(),LotCode=input.LotCode.Trim(),ExpiryDate=DateTime.SpecifyKind(input.ExpiryDate.Date,DateTimeKind.Utc),Status=input.Quantity<150?InventoryStatus.CriticalStock:InventoryStatus.Sufficient};
        _db.InKindInventory.Add(row);
        _db.InventoryMovements.Add(CreateStockMovement(row, InventoryMovementKind.Receipt, input.Quantity, 0, input.Quantity, row.Warehouse));
        AuditHelper.Append(_db,_tenant,_user,$"{row.Code} stok girişi kaydedildi","Ayni Yardımlar");await _db.SaveChangesAsync(ct);
    }
    public async Task AddSustainableAsync(NewSustainableProgramDto input, CancellationToken ct=default)
    {
        var tenant=await AuthorizeAidAsync(ct);
        if(!Enum.IsDefined(input.Model)||!ValidText(input.Title)||!ValidText(input.Country)||!ValidText(input.Region)||input.BeneficiaryCount<0||!ValidMoney(input.MonthlyCommitmentTry))
            throw new InvalidOperationException("Program, bölge, yararlanıcı ve tutar bilgilerini kontrol ediniz.");
        var row=new SustainableProgram{TenantId=tenant,Code=$"SP-{Guid.NewGuid():N}",Title=input.Title.Trim(),Model=input.Model,Country=input.Country.Trim(),Region=input.Region.Trim(),BeneficiaryCount=input.BeneficiaryCount,MonthlyCommitmentTry=input.MonthlyCommitmentTry,Status=SustainableStatus.SeekingFunding};
        _db.SustainablePrograms.Add(row);AuditHelper.Append(_db,_tenant,_user,$"{row.Code} program oluşturuldu","Sürdürülebilir Yardımlar");await _db.SaveChangesAsync(ct);
    }

    public async Task<List<SocialAidTracking>> ListSocialAidAsync(CancellationToken ct = default)
    {
        var db = _db;
        var tenant = await AuthorizeAidAsync(ct);
        return await db.SocialAidTrackings.AsNoTracking().Where(x=>x.TenantId==tenant).OrderByDescending(s => s.DeliveredDate).ToListAsync(ct);
    }

    public async Task ConfirmSocialAidAsync(Guid id, CancellationToken ct = default)
    {
        var db = _db;
        var tenant = await AuthorizeAidAsync(ct);
        var s = await db.SocialAidTrackings.FirstOrDefaultAsync(x => x.TenantId==tenant && x.Id == id, ct);
        if (s is null) throw new InvalidOperationException("Teslimat kaydı bulunamadı.");
        if (s.ProofStatus==ProofStatus.Delivered) return;
        if(s.DeliveredDate.Date>DateTime.UtcNow.Date) throw new InvalidOperationException("Gelecekteki teslimat onaylanamaz.");
        s.ProofStatus = ProofStatus.Delivered;
        AuditHelper.Append(db, _tenant, _user, $"{s.BeneficiaryOrGroup} ({s.ReceiptNo}) saha teslimat kanıtı onaylandı", "Sosyal Yardımlar");
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<CashAid>> ListCashAidsAsync(CancellationToken ct = default)
    {
        var db = _db;
        return await db.CashAids.AsNoTracking().OrderByDescending(c => c.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task AddCashAidAsync(NewCashAidDto dto, CancellationToken ct = default)
    {
        await PermissionPolicy.EnsureConfiguredAsync(_db,_tenant.TenantId,_user.UserId,PermissionArea.Finance,ct);
        var tenantId = _tenant.TenantId ?? throw new InvalidOperationException("Dernek seçilmelidir.");
        if (string.IsNullOrWhiteSpace(dto.BeneficiaryName) || string.IsNullOrWhiteSpace(dto.City) || string.IsNullOrWhiteSpace(dto.Country))
            throw new InvalidOperationException("Yararlanıcı, ülke ve şehir zorunludur.");
        if (dto.HouseholdSize <= 0 || dto.AmountTry <= 0 || decimal.Round(dto.AmountTry, 2) != dto.AmountTry)
            throw new InvalidOperationException("Hane büyüklüğü ve yardım tutarı geçerli olmalıdır.");
        if (!Enum.IsDefined(dto.Program) || !Enum.IsDefined(dto.Frequency)) throw new InvalidOperationException("Yardım türü veya sıklığı geçersiz.");
        var db = _db;
        db.CashAids.Add(new CashAid
        {
            TenantId = tenantId, Code = await CodeHelper.NextAsync(db.CashAids, "NKY", 404, ct), BeneficiaryName = dto.BeneficiaryName, HouseholdSize = dto.HouseholdSize,
            AidProgram = dto.Program, City = dto.City, Country = dto.Country, Region = dto.Region, AmountTry = dto.AmountTry, Frequency = dto.Frequency,
            Caseworker = _user.UserName, Status = CashAidStatus.PendingApproval
        });
        AuditHelper.Append(db, _tenant, _user, $"{dto.BeneficiaryName} için nakdi yardım dosyası açıldı", "Nakdi Yardımlar");
        await db.SaveChangesAsync(ct);
    }

    public async Task ApproveCashAidAsync(Guid id, Guid evidenceId, CancellationToken ct = default)
    {
        await PermissionPolicy.EnsureConfiguredAsync(_db,_tenant.TenantId,_user.UserId,PermissionArea.Finance,ct);
        var db = _db;
        var tenantId = _tenant.TenantId ?? throw new InvalidOperationException("Dernek seçilmelidir.");
        var actor = _user.UserId ?? throw new UnauthorizedAccessException();
        if (!await db.Users.AnyAsync(u => u.Id == actor && u.IsActive && (u.Role == UserRole.PlatformAdmin || (u.Role == UserRole.TenantAdmin && u.TenantId == tenantId)), ct)) throw new UnauthorizedAccessException();
        if (!await db.EvidenceDocuments.AnyAsync(d => d.Id == evidenceId && d.TenantId == tenantId, ct)) throw new InvalidOperationException("Yardım belgesi zorunludur.");
        var a = await db.CashAids.SingleAsync(x => x.Id == id && x.TenantId == tenantId, ct);
        if (a.Status == CashAidStatus.Paid || await db.CashflowEntries.AnyAsync(c => c.TenantId == tenantId && c.CashAidId == id, ct)) throw new InvalidOperationException("Yardım ödeme kaydı mevcut.");
        a.Status = CashAidStatus.UnderReview;
        var branch = await db.Branches.Where(b => b.TenantId == tenantId).OrderBy(b => b.Type == BranchType.Headquarters ? 0 : 1).FirstOrDefaultAsync(ct);
        db.CashflowEntries.Add(new CashflowEntry
        {
            TenantId = tenantId, CashAidId = id, EvidenceDocumentId = evidenceId, RecordedByUserId = actor,
            Code = await CodeHelper.NextAsync(db.CashflowEntries, "NKT", 509, ct), Date = DateTime.UtcNow.Date,
            Description = $"{a.BeneficiaryName} — {DisplayNames.Of(a.AidProgram)}", Category = CashflowCategory.CashAid, Direction = FlowDirection.Out,
            Amount = a.AmountTry, Currency = CurrencyCode.TRY, Branch = branch?.Name ?? "Genel Merkez", Status = MovementStatus.Pending
        });
        AuditHelper.Append(db, _tenant, _user, $"{a.Code} yardım ödeme teyidine gönderildi", "Nakdi Yardımlar");
        await db.SaveChangesAsync(ct);
    }

    private InventoryMovement CreateStockMovement(InKindInventory item, InventoryMovementKind kind, int qty, int before, int after, string destination) => new()
    {
        TenantId = item.TenantId, InventoryId = item.Id, Code = $"STM-{Guid.NewGuid():N}", Kind = kind,
        ItemName = item.ItemName, Warehouse = item.Warehouse, LotCode = item.LotCode, Unit = item.Unit,
        Quantity = qty, PreviousStock = before, RemainingStock = after, Destination = destination, ActorUserId = _user.UserId
    };

    public async Task DispatchStockAsync(Guid id, int qty, string destination, CancellationToken ct = default)
    {
        var tenant = await AuthorizeAidAsync(ct);
        if (qty <= 0) throw new InvalidOperationException("Sevk miktarı pozitif olmalıdır.");
        if (!ValidText(destination)) throw new InvalidOperationException("Sevk edilecek yer veya teslim alan zorunludur.");
        var db = _db;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var item = await db.InKindInventory.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct)
                ?? throw new InvalidOperationException("Stok kaydı bulunamadı.");
            if (item.StockQty - item.ReservedQty < qty) throw new InvalidOperationException("Rezerve olmayan stok miktarı yetersiz.");
            var changed = await db.InKindInventory.Where(x => x.TenantId == tenant && x.Id == id && x.StockQty - x.ReservedQty >= qty)
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.StockQty, x => x.StockQty - qty)
                    .SetProperty(x => x.Status, x => x.StockQty - qty < 150 ? InventoryStatus.CriticalStock : InventoryStatus.Sufficient)
                    .SetProperty(x => x.UpdatedAtUtc, DateTime.UtcNow), ct);
            if (changed != 1) throw new InvalidOperationException("Stok değişti; listeyi yenileyiniz.");
            var remaining = await db.InKindInventory.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == id).Select(x => x.StockQty).SingleAsync(ct);
            db.InventoryMovements.Add(CreateStockMovement(item, InventoryMovementKind.Dispatch, qty, remaining + qty, remaining, destination.Trim()));
            AuditHelper.Append(db, _tenant, _user, $"{item.Code} ({qty} {item.Unit}) saha sevkiyatı çıkarıldı", "Ayni Yardımlar");
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    public async Task<List<InventoryMovement>> ListInventoryMovementsAsync(CancellationToken ct = default)
    {
        var tenant = await AuthorizeAidAsync(ct);
        return await _db.InventoryMovements.AsNoTracking().Where(x => x.TenantId == tenant).OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task<List<InKindInventory>> ListInventoryAsync(CancellationToken ct = default)
    {
        var db = _db;
        var tenant=await AuthorizeAidAsync(ct);
        return await db.InKindInventory.AsNoTracking().Where(x=>x.TenantId==tenant).OrderBy(i => i.StockQty).ToListAsync(ct);
    }

    public async Task<List<SustainableProgram>> ListSustainableAsync(CancellationToken ct = default)
    {
        var db = _db;
        var tenant=await AuthorizeAidAsync(ct);
        return await db.SustainablePrograms.AsNoTracking().Where(x=>x.TenantId==tenant).OrderByDescending(s => s.FundedPct).ToListAsync(ct);
    }
}

public interface IProjectService
{
    Task AddAsync(NewProjectEventDto input, CancellationToken ct = default);
    Task<List<ProjectEvent>> ListAsync(CancellationToken ct = default);
    Task ContributeAsync(Guid projectId, decimal amountTry, FundingMode mode, Guid donorId, DonationChannel channel = DonationChannel.BankTransfer, CancellationToken ct = default);
    Task ContributeForMemberAsync(Guid projectId, decimal amountTry, FundingMode mode, Guid memberId, CancellationToken ct = default);
    Task IncrementParticipantAsync(Guid projectId, CancellationToken ct = default);
}

public sealed class ProjectService : IProjectService
{
    private readonly DernekDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ICurrentUserContext _user;
    private readonly FinanceService _finance;
    public ProjectService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user, FinanceService finance)
    { _db = db; _tenant = tenant; _user = user; _finance = finance; }

    public async Task AddAsync(NewProjectEventDto input, CancellationToken ct=default)
    {
        var tenant=_tenant.TenantId??throw new UnauthorizedAccessException();
        var actor=_user.UserId??throw new UnauthorizedAccessException();
        await PermissionPolicy.EnsureAsync(_db,tenant,actor,PermissionArea.Finance,ct);
        if(string.IsNullOrWhiteSpace(input.Title)||input.Title.Trim().Length>256||string.IsNullOrWhiteSpace(input.Branch)||string.IsNullOrWhiteSpace(input.Country)||string.IsNullOrWhiteSpace(input.Lead)||input.BudgetTry<0||input.BudgetTry>9999999999999999m||decimal.Round(input.BudgetTry,2)!=input.BudgetTry||input.Capacity<0||input.StartDate==default||input.EndDate<input.StartDate||!Enum.IsDefined(input.Kind)||!Enum.IsDefined(input.FundingModel))
            throw new InvalidOperationException("Proje adı, şube, ülke, sorumlu, bütçe ve tarih bilgilerini kontrol ediniz.");
        if(input.FundingModel!=FundingModel.Flexible&&(string.IsNullOrWhiteSpace(input.FixedPackageLabel)||input.FixedPackageTry is null or <=0||input.FixedPackageTry>9999999999999999m||decimal.Round(input.FixedPackageTry.Value,2)!=input.FixedPackageTry.Value))
            throw new InvalidOperationException("Sabit fon paketi adı ve tutarı gereklidir.");
        if(!await _db.Branches.AnyAsync(b=>b.TenantId==tenant&&b.Name==input.Branch,ct))throw new InvalidOperationException("Geçerli bir şube seçiniz.");
        var row=new ProjectEvent{TenantId=tenant,Code=$"PRJ-{Guid.NewGuid():N}",Title=input.Title.Trim(),Kind=input.Kind,Branch=input.Branch,Country=input.Country.Trim(),Region=input.Region.Trim(),Lead=input.Lead.Trim(),BudgetTry=input.BudgetTry,Capacity=input.Capacity,DateRange=$"{input.StartDate:dd.MM.yyyy} – {input.EndDate:dd.MM.yyyy}",FundingModel=input.FundingModel,FixedPackageLabel=input.FundingModel==FundingModel.Flexible?null:input.FixedPackageLabel,FixedPackageTry=input.FundingModel==FundingModel.Flexible?null:input.FixedPackageTry,Status=ProjectStatus.Planned};
        _db.ProjectEvents.Add(row);AuditHelper.Append(_db,_tenant,_user,$"{row.Code} proje veya etkinlik oluşturuldu","Proje & Etkinlik");await _db.SaveChangesAsync(ct);
    }
    public async Task<List<ProjectEvent>> ListAsync(CancellationToken ct = default)
    {
        var db = _db;
        return await db.ProjectEvents.AsNoTracking().OrderByDescending(p => p.ProgressPct).ToListAsync(ct);
    }

    public Task ContributeAsync(Guid projectId, decimal amountTry, FundingMode mode, Guid donorId, DonationChannel channel = DonationChannel.BankTransfer, CancellationToken ct = default)
        => ContributeCoreAsync(projectId, amountTry, mode, donorId, null, "", channel, ct);

    public async Task ContributeForMemberAsync(Guid projectId, decimal amountTry, FundingMode mode, Guid memberId, CancellationToken ct = default)
    {
        var tenantId = _tenant.TenantId ?? throw new InvalidOperationException("Dernek seçilmelidir.");
        var authorized = _user.UserId.HasValue && await _db.Users.AnyAsync(u => u.Id == _user.UserId && u.TenantId == tenantId && u.MemberId == memberId, ct);
        if (!authorized) throw new UnauthorizedAccessException("Kendi üye kaydınızla bağış yapabilirsiniz.");
        var member = await _db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.Id == memberId && m.TenantId == tenantId, ct)
            ?? throw new InvalidOperationException("Üye kaydı bulunamadı.");
        await ContributeCoreAsync(projectId, amountTry, mode, null, memberId, member.FullName, DonationChannel.OnlinePos, ct);
    }

    private async Task ContributeCoreAsync(Guid projectId, decimal amountTry, FundingMode mode, Guid? donorId, Guid? memberId, string donorName, DonationChannel channel, CancellationToken ct)
    {
        var tenantId = _tenant.TenantId ?? throw new InvalidOperationException("Dernek seçilmelidir.");
        var db = _db;
        var p = await db.ProjectEvents.FirstOrDefaultAsync(x => x.Id == projectId && x.TenantId == tenantId, ct)
            ?? throw new InvalidOperationException("Proje bulunamadı.");
        await _finance.AddDonationCoreAsync(db, new NewDonationDto(donorName, p.Title, amountTry, CurrencyCode.TRY, DonationRestriction.Restricted, mode, donorId, null, channel), ct, p.Country, p.Region, projectId: p.Id, memberId: memberId);
        AuditHelper.Append(db, _tenant, _user, $"{p.Title} projesine {DisplayNames.Of(mode)} bağış eklendi ({amountTry:N0} TRY)", "Proje & Etkinlik");
        await db.SaveChangesAsync(ct);
    }

    public async Task IncrementParticipantAsync(Guid projectId, CancellationToken ct = default)
    {
        var db = _db;
        var p = await db.ProjectEvents.FirstOrDefaultAsync(x => x.Id == projectId, ct);
        if (p is not null && p.Participants < p.Capacity) { p.Participants++; await db.SaveChangesAsync(ct); }
    }
}
