using Dernek.Business.Dtos;
using Dernek.Common.Enums;
using Dernek.Common.Logic;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record QurbaniDraftShareRequest(QurbaniRecord? Context, bool PreselectDonor);
public sealed record QurbaniPendingShare(QurbaniRecord Record, int Available);
public sealed record QurbaniGroupingView(List<QurbaniShareGroup> Groups, List<QurbaniPendingShare> Pending);
public sealed record QurbaniGroupInput(Guid Id, Guid? Revision, string Name, CampaignSpeciesKind Species,
    IReadOnlyDictionary<Guid, int> Shares);

public interface IAidService
{
    Task<List<QurbaniRecord>> ListQurbaniAsync(CancellationToken ct = default);
    Task<QurbaniGroupingView> QurbaniGroupsAsync(CancellationToken ct = default);
    Task SaveQurbaniGroupAsync(QurbaniGroupInput input, CancellationToken ct = default);
    Task DeleteQurbaniGroupAsync(Guid groupId, Guid? revision, CancellationToken ct = default);
    Task<Guid> AddQurbaniAsync(NewQurbaniDto dto, CancellationToken ct = default);
    Task SendQurbaniMediaAsync(Guid id, CancellationToken ct = default);
    Task<List<FieldOption>> ListCaseworkersAsync(CancellationToken ct = default);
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
    Task<List<Donation>> ListProgramDonationsAsync(Guid programId, CancellationToken ct = default);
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

    public async Task<QurbaniGroupingView> QurbaniGroupsAsync(CancellationToken ct = default)
    {
        var tenantId = await AuthorizeAidAsync(ct);
        var groups = await _db.Set<QurbaniShareGroup>().AsNoTracking().Where(g => g.TenantId == tenantId)
            .Include(g => g.Members).ThenInclude(m => m.Record)
            .OrderByDescending(g => g.CreatedAtUtc).ToListAsync(ct);
        var records = await _db.QurbaniRecords.AsNoTracking().Where(r => r.TenantId == tenantId &&
            r.SlaughterStatus != SlaughterStatus.SlaughterCompleted).OrderByDescending(r => r.CreatedAtUtc).ToListAsync(ct);
        var assignedCounts = groups.SelectMany(g => g.Members).GroupBy(m => m.QurbaniRecordId).ToDictionary(g => g.Key, g => g.Count());
        return new(groups, records.Select(r => new QurbaniPendingShare(r, r.Shares - assignedCounts.GetValueOrDefault(r.Id)))
            .Where(r => r.Available > 0).ToList());
    }

    public async Task SaveQurbaniGroupAsync(QurbaniGroupInput input, CancellationToken ct = default)
    {
        var tenantId = await AuthorizeAidAsync(ct);
        if (input.Id == Guid.Empty || !Enum.IsDefined(input.Species) || input.Name.Trim().Length > 120)
            throw new InvalidOperationException("Hayvan türünü seçin. Grup adı en fazla 120 karakter olabilir.");
        var capacity = QurbaniShareGroup.CapacityFor(input.Species);
        if (input.Shares.Count is 0 || input.Shares.Any(x => x.Value <= 0) || input.Shares.Sum(x => (long)x.Value) > capacity)
            throw new InvalidOperationException($"Bu hayvan için 1 ile {capacity} arasında hisse seçin.");
        var name = string.IsNullOrWhiteSpace(input.Name)
            ? $"{(input.Species == CampaignSpeciesKind.SmallLivestock ? "Küçükbaş" : "Büyükbaş")} · {input.Id.ToString("N")[..8].ToUpperInvariant()}"
            : input.Name.Trim();

        await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        try
        {
            var group = await _db.Set<QurbaniShareGroup>().Include(g => g.Members)
                .SingleOrDefaultAsync(g => g.TenantId == tenantId && g.Id == input.Id, ct);
            if (group != null && group.Revision != input.Revision)
            {
                var saved = group.Members.GroupBy(m => m.QurbaniRecordId).ToDictionary(g => g.Key, g => g.Count());
                if (group.Name == name && group.Capacity == capacity && group.Species == input.Species &&
                    saved.Count == input.Shares.Count && saved.All(x => input.Shares.GetValueOrDefault(x.Key) == x.Value)) return;
                throw new InvalidOperationException("Grup değişti. Listeyi yenileyip tekrar deneyin.");
            }

            var ids = input.Shares.Keys.ToArray();
            var records = await _db.QurbaniRecords.AsNoTracking()
                .Where(r => r.TenantId == tenantId && ids.Contains(r.Id)).ToListAsync(ct);
            if (records.Count != ids.Length || records.Any(r => r.SlaughterStatus == SlaughterStatus.SlaughterCompleted) ||
                records.Select(r => (r.Period, r.QurbaniType, r.SlaughterDate.Year, r.Country, r.Region)).Distinct().Count() != 1)
                throw new InvalidOperationException("Aynı yıl, dönem, kurban türü ve bölgeden, işlemi tamamlanmamış kayıtları seçin.");

            var otherAssignments = await _db.Set<QurbaniShareGroupMember>().AsNoTracking()
                .Where(m => m.TenantId == tenantId && m.GroupId != input.Id && ids.Contains(m.QurbaniRecordId)).ToListAsync(ct);
            var unavailable = otherAssignments.ToLookup(m => m.QurbaniRecordId, m => m.ShareNumber);
            if (group == null)
            {
                if (input.Revision != null) throw new InvalidOperationException("Grup bulunamadı.");
                group = new QurbaniShareGroup { Id = input.Id, TenantId = tenantId, Code = $"KG-{input.Id:N}" };
                _db.Add(group);
            }
            else if (await _db.QurbaniRecords.AnyAsync(r => r.TenantId == tenantId &&
                r.SlaughterStatus == SlaughterStatus.SlaughterCompleted &&
                _db.Set<QurbaniShareGroupMember>().Any(m => m.TenantId == tenantId && m.GroupId == group.Id && m.QurbaniRecordId == r.Id), ct))
                throw new InvalidOperationException("Tamamlanan kayıt içeren grup düzenlenemez.");

            var existing = group.Members.ToArray();
            var keep = new HashSet<Guid>();
            foreach (var record in records)
            {
                var count = input.Shares[record.Id];
                var positions = unavailable[record.Id].ToHashSet();
                foreach (var member in existing.Where(m => m.QurbaniRecordId == record.Id && m.ShareNumber <= record.Shares)
                    .OrderBy(m => m.ShareNumber).Take(count))
                {
                    keep.Add(member.Id);
                    positions.Add(member.ShareNumber);
                    count--;
                }
                if (count > record.Shares - positions.Count)
                    throw new InvalidOperationException("Seçilen kayıtlardan birinde yeterli boş hisse kalmadı.");
                for (var number = 1; count > 0; number++)
                {
                    if (positions.Contains(number)) continue;
                    _db.Add(new QurbaniShareGroupMember { TenantId = tenantId, GroupId = group.Id, QurbaniRecordId = record.Id,
                        ShareNumber = number, Code = $"KH-{Guid.NewGuid():N}" });
                    count--;
                }
            }
            _db.RemoveRange(existing.Where(m => !keep.Contains(m.Id)));
            group.Name = name;
            group.Species = input.Species;
            group.Capacity = capacity;
            group.Revision = Guid.NewGuid();
            AuditHelper.Append(_db, _tenant, _user, $"{group.Code} hisse grubu kaydedildi", "Kurban Organizasyonu");
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch { _db.ChangeTracker.Clear(); throw; }
    }

    public async Task DeleteQurbaniGroupAsync(Guid groupId, Guid? revision, CancellationToken ct = default)
    {
        var tenantId = await AuthorizeAidAsync(ct);
        if (groupId == Guid.Empty) throw new InvalidOperationException("Grup bulunamadı.");

        await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        try
        {
            var group = await _db.Set<QurbaniShareGroup>().Include(g => g.Members)
                .SingleOrDefaultAsync(g => g.TenantId == tenantId && g.Id == groupId, ct)
                ?? throw new InvalidOperationException("Grup bulunamadı.");
            if (revision.HasValue && group.Revision != revision.Value)
                throw new InvalidOperationException("Grup değişti. Listeyi yenileyip tekrar deneyin.");

            if (await _db.QurbaniRecords.AnyAsync(r => r.TenantId == tenantId &&
                r.SlaughterStatus == SlaughterStatus.SlaughterCompleted &&
                _db.Set<QurbaniShareGroupMember>().Any(m => m.TenantId == tenantId && m.GroupId == group.Id && m.QurbaniRecordId == r.Id), ct))
                throw new InvalidOperationException("Kesimi tamamlanan kayıt içeren grup dağıtılamaz.");

            _db.RemoveRange(group.Members);
            _db.Remove(group);
            AuditHelper.Append(_db, _tenant, _user, $"{group.Code} hisse grubu dağıtıldı", "Kurban Organizasyonu");
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch { _db.ChangeTracker.Clear(); throw; }
    }

    public async Task<Guid> AddQurbaniAsync(NewQurbaniDto dto, CancellationToken ct = default)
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
        return qurbani.Id;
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
    private IQueryable<HrStaff> ActiveCaseworkers(Guid tenant) =>
        _db.HrStaff.AsNoTracking().Where(x => x.TenantId == tenant && x.Status == HrStatus.Active);

    public async Task<List<FieldOption>> ListCaseworkersAsync(CancellationToken ct = default)
    {
        var tenant = await AuthorizeAidAsync(ct);
        return await ActiveCaseworkers(tenant).OrderBy(x => x.FullName).ThenBy(x => x.Code)
            .Select(x => new FieldOption(x.Id, x.FullName + " · " + x.Code)).ToListAsync(ct);
    }

    public async Task AddSocialAidAsync(NewSocialAidDto input, CancellationToken ct=default)
    {
        var tenant=await AuthorizeAidAsync(ct);
        if(!Enum.IsDefined(input.Kind)||!ValidText(input.Beneficiary)||!ValidText(input.Program)||!ValidText(input.Country)||!ValidText(input.Region)||!ValidText(input.Quantity)||!ValidText(input.ReceiptReference)||!ValidMoney(input.AmountTry)||input.DeliveryDate==default)
            throw new InvalidOperationException("Yararlanıcı, yardım programı, konum, miktar, tarih, sorumlu ve belge referansı gereklidir.");
        if(await _db.SocialAidTrackings.AnyAsync(x=>x.TenantId==tenant&&x.ReceiptNo==input.ReceiptReference.Trim(),ct)) throw new InvalidOperationException("Teslimat referansı zaten kayıtlı.");
        var caseworkerName = await ActiveCaseworkers(tenant).Where(x => x.Id == input.CaseworkerStaffId)
            .Select(x => x.FullName).SingleOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("Derneğin aktif personel listesinden bir saha sorumlusu seçin.");
        var row=new SocialAidTracking{TenantId=tenant,Code=$"SA-{Guid.NewGuid():N}",AidKind=input.Kind,BeneficiaryOrGroup=input.Beneficiary.Trim(),ProgramName=input.Program.Trim(),Country=input.Country.Trim(),Region=input.Region.Trim(),QuantityOrAmountLabel=input.Quantity.Trim(),AmountTry=input.AmountTry,DeliveredDate=DateTime.SpecifyKind(input.DeliveryDate.Date,DateTimeKind.Utc),CaseworkerStaffId=input.CaseworkerStaffId,Caseworker=caseworkerName,ReceiptNo=input.ReceiptReference.Trim(),ProofStatus=ProofStatus.PendingApproval};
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

    public async Task<List<Donation>> ListProgramDonationsAsync(Guid programId, CancellationToken ct = default)
    {
        var tenant = await AuthorizeAidAsync(ct);
        return await _db.Donations.AsNoTracking().Where(x => x.TenantId == tenant && x.SustainableProgramId == programId)
            .OrderByDescending(x => x.Date).ThenByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task<List<SustainableProgram>> ListSustainableAsync(CancellationToken ct = default)
    {
        var db = _db;
        var tenant=await AuthorizeAidAsync(ct);
        return await db.SustainablePrograms.AsNoTracking().Where(x=>x.TenantId==tenant).OrderByDescending(s => s.FundedPct).ToListAsync(ct);
    }
}

public sealed record ProjectAttendee(Guid MemberId, string Name, DateTime JoinedUtc);
public sealed record ProjectReport(ProjectEvent Project, List<ProjectAttendee> Attendance, List<Donation> Donations);

public interface IProjectService
{
    Task AddAsync(NewProjectEventDto input, CancellationToken ct = default);
    Task<List<ProjectEvent>> ListAsync(CancellationToken ct = default);
    Task ContributeAsync(Guid projectId, decimal amountTry, FundingMode mode, Guid donorId, DonationChannel channel = DonationChannel.BankTransfer, CancellationToken ct = default);
    Task ContributeForMemberAsync(Guid projectId, decimal amountTry, FundingMode mode, Guid memberId, CancellationToken ct = default);
    Task<HashSet<Guid>> MyJoinedProjectsAsync(CancellationToken ct = default);
    Task<ProjectReport> ReportAsync(Guid projectId, CancellationToken ct = default);
    Task JoinAsync(Guid projectId, CancellationToken ct = default);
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
        var tenant = _tenant.TenantId ?? throw new UnauthorizedAccessException();
        return await db.ProjectEvents.AsNoTracking().Where(p => p.TenantId == tenant).OrderByDescending(p => p.ProgressPct).ToListAsync(ct);
    }

    public Task ContributeAsync(Guid projectId, decimal amountTry, FundingMode mode, Guid donorId, DonationChannel channel = DonationChannel.BankTransfer, CancellationToken ct = default)
        => ContributeCoreAsync(projectId, amountTry, mode, donorId, null, "", channel, ct);

    public async Task ContributeForMemberAsync(Guid projectId, decimal amountTry, FundingMode mode, Guid memberId, CancellationToken ct = default)
    {
        var tenantId = _tenant.TenantId ?? throw new InvalidOperationException("Dernek seçilmelidir.");
        var member = await CurrentMemberAsync(tenantId, ct);
        if (member.Id != memberId) throw new UnauthorizedAccessException();
        await ContributeCoreAsync(projectId, amountTry, mode, null, memberId, member.FullName, DonationChannel.BankTransfer, ct);
    }

    private async Task ContributeCoreAsync(Guid projectId, decimal amountTry, FundingMode mode, Guid? donorId, Guid? memberId, string donorName, DonationChannel channel, CancellationToken ct)
    {
        var tenantId = _tenant.TenantId ?? throw new InvalidOperationException("Dernek seçilmelidir.");
        var db = _db;
        var p = await db.ProjectEvents.FirstOrDefaultAsync(x => x.Id == projectId && x.TenantId == tenantId, ct)
            ?? throw new InvalidOperationException("Proje bulunamadı.");
        if (memberId.HasValue && p.Status == ProjectStatus.Completed) throw new InvalidOperationException("Etkinlik tamamlandı.");
        await _finance.AddDonationCoreAsync(db, new NewDonationDto(donorName, p.Title, amountTry, CurrencyCode.TRY, DonationRestriction.Restricted, mode, donorId, null, channel), ct, p.Country, p.Region, projectId: p.Id, memberId: memberId);
        AuditHelper.Append(db, _tenant, _user, $"{p.Title} projesine {DisplayNames.Of(mode)} bağış eklendi ({amountTry:N0} TRY)", "Proje & Etkinlik");
        await db.SaveChangesAsync(ct);
    }

    private async Task<Member> CurrentMemberAsync(Guid tenant, CancellationToken ct)
    {
        var actor = _user.UserId ?? throw new UnauthorizedAccessException();
        return await (from u in _db.Users.AsNoTracking()
            join m in _db.Members on new { u.TenantId, Id = u.MemberId } equals new { TenantId = (Guid?)m.TenantId, Id = (Guid?)m.Id }
            where u.TenantId == tenant && u.Id == actor && u.IsActive && u.Role == UserRole.Member &&
                m.MembershipStatus == MembershipStatus.Active
            select m).SingleOrDefaultAsync(ct) ?? throw new UnauthorizedAccessException();
    }

    public async Task<HashSet<Guid>> MyJoinedProjectsAsync(CancellationToken ct = default)
    {
        var tenant = _tenant.TenantId ?? throw new UnauthorizedAccessException();
        var member = await CurrentMemberAsync(tenant, ct);
        return await _db.Set<ProjectAttendance>().Where(a => a.TenantId == tenant && a.MemberId == member.Id)
            .Select(a => a.ProjectId).ToHashSetAsync(ct);
    }

    public async Task JoinAsync(Guid projectId, CancellationToken ct = default)
    {
        var tenant = _tenant.TenantId ?? throw new UnauthorizedAccessException();
        var member = await CurrentMemberAsync(tenant, ct);
        var attendance = _db.Set<ProjectAttendance>();
        var existing = attendance.Where(a => a.TenantId == tenant && a.ProjectId == projectId && a.MemberId == member.Id);
        if (await existing.AnyAsync(ct)) return;
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var updated = await _db.ProjectEvents.Where(p => p.Id == projectId && p.TenantId == tenant &&
            p.Status != ProjectStatus.Completed && p.Participants < p.Capacity)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Participants, p => p.Participants + 1), ct);
        // An earlier concurrent request can have claimed the same place while this update waited.
        if (await existing.AnyAsync(ct)) return;
        if (updated == 0) throw new InvalidOperationException("Etkinlik dolu veya katılıma kapalı.");
        attendance.Add(new ProjectAttendance { TenantId = tenant, ProjectId = projectId, MemberId = member.Id, Code = $"ATT-{Guid.NewGuid():N}" });
        AuditHelper.Append(_db, _tenant, _user, $"Etkinlik katılımı kaydedildi ({projectId})", "Proje & Etkinlik");
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<ProjectReport> ReportAsync(Guid projectId, CancellationToken ct = default)
    {
        var tenant = _tenant.TenantId ?? throw new UnauthorizedAccessException();
        var actor = _user.UserId ?? throw new UnauthorizedAccessException();
        await PermissionPolicy.EnsureAsync(_db, tenant, actor, PermissionArea.Finance, ct);
        var project = await _db.ProjectEvents.AsNoTracking().SingleAsync(p => p.TenantId == tenant && p.Id == projectId, ct);
        var rows = await (from a in _db.Set<ProjectAttendance>()
            join m in _db.Members on new { a.TenantId, Id = a.MemberId } equals new { m.TenantId, m.Id }
            where a.TenantId == tenant && a.ProjectId == projectId
            orderby m.FullName, m.Id
            select new ProjectAttendee(m.Id, m.FullName, a.CreatedAtUtc)).ToListAsync(ct);
        var donations = await _db.Donations.AsNoTracking().Where(d => d.TenantId == tenant && d.ProjectId == projectId)
            .OrderByDescending(d => d.Date).ThenByDescending(d => d.CreatedAtUtc).ToListAsync(ct);
        return new(project, rows, donations);
    }
}
