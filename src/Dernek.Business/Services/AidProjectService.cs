using Dernek.Business.Dtos;
using Dernek.Common.Enums;
using Dernek.Common.Logic;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record QurbaniDraftShareRequest(QurbaniRecord? Context, bool PreselectDonor);
public sealed record QurbaniPendingShare(QurbaniRecord Record, int Available, decimal AvailableTry = 0);
public sealed record QurbaniOrderReference(Guid OperationId, Guid OrderId, string Code, CampaignOrderStatus Status,
    List<DonorShareView> Shares, decimal RefundedTry, bool PendingRefund);
public sealed record QurbaniGroupingView(List<QurbaniShareGroup> Groups, List<QurbaniPendingShare> Pending,
    List<QurbaniRecord> Records, Dictionary<Guid, Donation> Donations, Dictionary<Guid, string> Conflicts,
    Dictionary<Guid, QurbaniOrderReference> Orders);
// Aynı denetim liste, komut, özet ve bağışçı görünümünde uygulanır. İptal + düzeltme tek etkin kayıttır.
internal sealed class QurbaniIssue
{
    public Guid Id { get; init; }
    public bool Certificate { get; init; }
    public bool Duplicate { get; init; }
    public bool Finance { get; init; }
    public bool Movement { get; init; }
    public bool Order { get; init; }

    public string Reason => Certificate ? "Belge numarası birden fazla kurban kaydında kullanılmış." :
        Duplicate ? "Bir kurban kaydına birden fazla etkin tahsilat bağlanmış." :
        Finance ? "Tahsilat iptal edilmiş veya bağışçı, tutar ya da para birimi belgeyle uyuşmuyor." :
        Movement ? "Onaylı bağış için tek ve uyumlu bir mali hareket doğrulanamadı. Üye, hesap ve ödeme belgesini kontrol edin." :
        Order ? "Saha siparişi ile tahsilat bağlantısı tutarsız." :
        "Hisse numaraları, toplam tutar veya hisse adedi geçersiz.";

    private static IQueryable<Guid> UnverifiedPayments(DernekDbContext db, Guid tenant, IQueryable<Donation> receipts)
    {
        var approved = receipts.Where(d => d.Status == DonationStatus.Approved);
        var cash = db.CashflowEntries.AsNoTracking().Where(c => c.TenantId == tenant && c.DonationId.HasValue);
        // Durum veya kanıt filtresi ikinci hareketi gizlememeli.
        var single = cash.GroupBy(c => c.DonationId!.Value).Where(g => g.Count() == 1).Select(g => g.Key);
        var candidates = from d in approved
                         join c in cash on d.Id equals c.DonationId
                         join a in db.FinanceAccounts on c.FinanceAccountId equals a.Id
                         where single.Contains(d.Id) && a.TenantId == tenant && a.Currency == c.Currency &&
                               db.EvidenceDocuments.Any(e => e.TenantId == tenant && e.Id == c.PaymentEvidenceDocumentId)
                         select new DonationMovement { Cash = c, Donation = d, AccountKind = a.Kind };
        var verified = candidates.Where(DonationMovement.MatchRule).Where(DonationMovement.AccountRule).Select(x => x.Donation.Id);
        return approved.Where(d => !verified.Contains(d.Id)).Select(d => d.QurbaniRecordId!.Value);
    }

    internal static IQueryable<QurbaniIssue> Query(DernekDbContext db, Guid tenant)
    {
        var records = db.QurbaniRecords.AsNoTracking().Where(q => q.TenantId == tenant);
        var receipts = db.Donations.AsNoTracking().Where(d => d.TenantId == tenant && d.QurbaniRecordId.HasValue);
        var active = receipts.Where(d => d.Status != DonationStatus.Cancelled);
        var certificates = records.Where(q => q.CertificateNo.Trim() != "")
            .GroupBy(q => q.CertificateNo.Trim().ToUpper()).Where(g => g.Count() > 1).Select(g => g.Key);
        var duplicates = active.GroupBy(d => d.QurbaniRecordId!.Value).Where(g => g.Count() > 1).Select(g => g.Key);
        var cancelled = receipts.Select(d => d.QurbaniRecordId!.Value).Except(active.Select(d => d.QurbaniRecordId!.Value));
        var unverified = UnverifiedPayments(db, tenant, receipts);
        var mismatched = from d in active
                         join q in records on d.QurbaniRecordId equals (Guid?)q.Id
                         where d.MemberId != q.MemberId || d.Currency != q.Currency || d.Amount != q.AmountTry ||
                               d.Status == DonationStatus.Approved && d.ConfirmedAmountTry != q.AmountTry ||
                               !db.Donors.Any(o => o.TenantId == tenant && o.Id == d.DonorId &&
                                   (q.MemberId == null || o.MemberId == q.MemberId))
                         select q.Id;
        var badOrders = db.CampaignOrderPayments.AsNoTracking().Where(p => p.TenantId == tenant &&
                p.Donation.TenantId == tenant && p.Donation.QurbaniRecordId != null &&
                (p.Order.TenantId != tenant || p.Order.DonorId != p.Donation.DonorId || p.Donation.Status == DonationStatus.Cancelled))
            .Select(p => p.Donation.QurbaniRecordId!.Value);
        var badShares = db.Set<QurbaniShareGroupMember>().AsNoTracking().Where(m => m.TenantId == tenant &&
                (m.ShareNumber < 1 || m.ShareNumber > m.Record.Shares)).Select(m => m.QurbaniRecordId);
        return from q in records
               let certificate = certificates.Contains(q.CertificateNo.Trim().ToUpper())
               let duplicate = duplicates.Contains(q.Id)
               let finance = cancelled.Contains(q.Id) || mismatched.Contains(q.Id) || q.Currency != CurrencyCode.TRY
               let movement = unverified.Contains(q.Id)
               let order = badOrders.Contains(q.Id)
               where certificate || duplicate || finance || movement || order || q.Shares <= 0 || q.Shares > 50000 ||
                     q.AmountTry * 100m < q.Shares || badShares.Contains(q.Id)
               select new QurbaniIssue { Id = q.Id, Certificate = certificate, Duplicate = duplicate, Finance = finance,
                   Movement = movement, Order = order };
    }

    internal static IQueryable<Guid> InvalidIds(DernekDbContext db, Guid tenant) =>
        Query(db, tenant).Select(x => x.Id);
}

public sealed record QurbaniGroupInput(Guid Id, Guid? Revision, string Name, CampaignSpeciesKind Species,
    IReadOnlyDictionary<Guid, int> Shares);

public interface IAidService
{
    Task<List<QurbaniRecord>> ListQurbaniAsync(CancellationToken ct = default);
    Task<QurbaniGroupingView> QurbaniGroupsAsync(CancellationToken ct = default);
    Task SaveQurbaniGroupAsync(QurbaniGroupInput input, CancellationToken ct = default);
    Task DeleteQurbaniGroupAsync(Guid groupId, Guid? revision, CancellationToken ct = default);
    Task<Guid> AddQurbaniAsync(NewQurbaniDto dto, CancellationToken ct = default);
    Task<List<FieldOption>> ListCaseworkersAsync(CancellationToken ct = default);
    Task AddSocialAidAsync(NewSocialAidDto input, CancellationToken ct = default);
    Task AddInventoryAsync(NewInventoryDto input, CancellationToken ct = default);
    Task AddSustainableAsync(NewSustainableProgramDto input, CancellationToken ct = default);
    Task<List<SocialAidTracking>> ListSocialAidAsync(CancellationToken ct = default);
    Task ConfirmSocialAidAsync(Guid id, CancellationToken ct = default);
    Task AssignCaseworkerAsync(Guid id, Guid? previous, Guid staffId, CancellationToken ct = default);
    Task<List<CashAid>> ListCashAidsAsync(CancellationToken ct = default);
    Task AddCashAidAsync(NewCashAidDto dto, CancellationToken ct = default);
    Task ApproveCashAidAsync(Guid id, Guid evidenceId, CancellationToken ct = default);
    Task<List<InKindInventory>> ListInventoryAsync(CancellationToken ct = default);
    Task DispatchStockAsync(Guid id, int qty, string destination, CancellationToken ct = default, Guid? commandId = null);
    Task<List<InventoryMovement>> ListInventoryMovementsAsync(CancellationToken ct = default);
    Task<List<Donation>> ListProgramDonationsAsync(Guid programId, CancellationToken ct = default);
    Task<SustainableProgram?> FindSustainableAsync(Guid id, CancellationToken ct = default);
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
        var tenantId = await AuthorizeAidAsync(ct);
        return await RecordsAsync(tenantId, ct);
    }

    private Task<List<QurbaniRecord>> RecordsAsync(Guid id, CancellationToken ct) =>
        _db.QurbaniRecords.AsNoTracking().Where(q => q.TenantId == id)
            .OrderByDescending(q => q.SlaughterDate).ThenByDescending(q => q.CreatedAtUtc).ThenBy(q => q.Id).ToListAsync(ct);

    private IQueryable<CampaignOrderPayment> LinkedPayments(Guid id) =>
        _db.CampaignOrderPayments.AsNoTracking().Where(p => p.TenantId == id && p.Donation.TenantId == id &&
            p.Donation.QurbaniRecordId != null && p.Order.TenantId == id);

    public async Task<QurbaniGroupingView> QurbaniGroupsAsync(CancellationToken ct = default)
    {
        var tenantId = await AuthorizeAidAsync(ct);
        var records = await RecordsAsync(tenantId, ct);
        var groups = await _db.Set<QurbaniShareGroup>().AsNoTracking().Where(g => g.TenantId == tenantId)
            .Include(g => g.Members).OrderByDescending(g => g.CreatedAtUtc).ToListAsync(ct);
        var byId = records.ToDictionary(q => q.Id);
        var donations = await _db.Donations.AsNoTracking().Where(d => d.TenantId == tenantId &&
            d.QurbaniRecordId != null && d.Status != DonationStatus.Cancelled).ToListAsync(ct);
        var byRecord = donations.ToLookup(d => d.QurbaniRecordId!.Value);
        var links = await LinkedPayments(tenantId).Select(p => new { RecordId = p.Donation.QurbaniRecordId!.Value,
            p.Order.OperationId, p.OrderId, p.Order.Code, p.Order.Status }).ToListAsync(ct);
        var byOrder = links.ToLookup(p => p.RecordId);
        var conflicts = await QurbaniIssue.Query(_db, tenantId).ToDictionaryAsync(x => x.Id, x => x.Reason, ct);
        foreach (var pair in byOrder.Where(g => g.Count() > 1))
            conflicts[pair.Key] = "Bu belgeye birden fazla saha siparişi bağlı.";
        var orders = new Dictionary<Guid, QurbaniOrderReference>();
        if (links.Count > 0)
        {
            var actor = _user.UserId ?? throw new UnauthorizedAccessException();
            var access = await _db.TenantAccessProfiles.AsNoTracking()
                .SingleOrDefaultAsync(p => p.TenantId == tenantId && p.UserId == actor, ct);
            var canReadField = (access == null || access.RegistryRegionId != null) &&
                await _db.Users.AnyAsync(u => u.TenantId == tenantId && u.Id == actor && u.Role == UserRole.TenantAdmin && u.IsActive, ct);
            var linked = LinkedPayments(tenantId);
            var units = _db.CampaignShares.AsNoTracking().Where(s => s.TenantId == tenantId &&
                linked.Any(p => p.OrderId == s.OrderId && p.Donation.DonorId == s.Order.DonorId));
            if (access?.RegistryRegionId is Guid region)
                units = units.Where(s => s.Order.Operation.RegionId == region);
            List<DonorShareView> states = canReadField
                ? await ShareLifecycle.DetailsAsync(_db, tenantId, units, access?.Privacy != false, ct) : [];
            var roster = states.ToLookup(s => s.OrderId);
            var refunds = (await _db.CampaignOrderRefunds.AsNoTracking().Where(r => r.TenantId == tenantId &&
                r.Status != OrderRefundStatus.Cancelled && linked.Any(p => p.Id == r.PaymentId))
                .Select(r => new { r.Payment.OrderId, r.Status, r.ReversedOriginalTry, r.CashflowEntry.Amount }).ToListAsync(ct))
                .ToLookup(r => r.OrderId);
            foreach (var p in byOrder.Where(g => g.Count() == 1 && !conflicts.ContainsKey(g.Key)).Select(g => g.Single()))
                orders[p.RecordId] = new(p.OperationId, p.OrderId, p.Code, p.Status, roster[p.OrderId].ToList(),
                    refunds[p.OrderId].Where(r => r.Status == OrderRefundStatus.Confirmed).Sum(r => r.ReversedOriginalTry ?? r.Amount),
                    refunds[p.OrderId].Any(r => r.Status == OrderRefundStatus.Pending));
        }
        foreach (var group in groups)
        {
            group.LinkedToField = group.Members.Any(m => byOrder.Contains(m.QurbaniRecordId));
            foreach (var member in group.Members)
            {
                member.Record = byId[member.QurbaniRecordId];
            }
        }
        var assigned = groups.SelectMany(g => g.Members).ToLookup(m => m.QurbaniRecordId);
        var pending = new List<QurbaniPendingShare>();
        foreach (var record in records)
        {
            if (record.Shares <= 0 || record.AmountTry < 0 || decimal.Round(record.AmountTry, 2) != record.AmountTry ||
                assigned[record.Id].Select(m => m.ShareNumber).Distinct().Count() != assigned[record.Id].Count())
                conflicts.TryAdd(record.Id, "Hisse numaraları, toplam tutar veya hisse adedi geçersiz.");
            if (record.SlaughterStatus == SlaughterStatus.SlaughterCompleted || conflicts.ContainsKey(record.Id) || byOrder.Contains(record.Id)) continue;
            var available = record.Shares - assigned[record.Id].Count();
            if (available > 0) pending.Add(new(record, available, record.AmountTry - assigned[record.Id].Sum(m => m.AmountTry())));
        }
        foreach (var group in groups)
            group.RequiresReview = group.Members.Any(m => conflicts.ContainsKey(m.QurbaniRecordId));
        return new(groups, pending, records, byRecord.Where(g => g.Count() == 1 && !conflicts.ContainsKey(g.Key)).ToDictionary(g => g.Key, g => g.Single()), conflicts, orders);
    }

    private async Task EnsureGroupEditableAsync(Guid tenant, Guid[] ids, CancellationToken ct)
    {
        if (await LinkedPayments(tenant).AnyAsync(p => ids.Contains(p.Donation.QurbaniRecordId!.Value), ct))
            throw new InvalidOperationException("Saha siparişine bağlı hisseler manuel grupta değiştirilemez.");
        var issue = await QurbaniIssue.Query(_db, tenant).FirstOrDefaultAsync(x => ids.Contains(x.Id), ct);
        if (issue != null) throw new InvalidOperationException(issue.Reason);
    }

    public Task SaveQurbaniGroupAsync(QurbaniGroupInput input, CancellationToken ct = default)
    {
        if (input.Id == Guid.Empty || !Enum.IsDefined(input.Species) || (input.Name?.Trim().Length ?? 0) > 120)
            throw new InvalidOperationException("Hayvan türünü seçin. Grup adı en fazla 120 karakter olabilir.");
        var capacity = QurbaniShareGroup.CapacityFor(input.Species);
        if (input.Shares == null || input.Shares.Count is 0 || input.Shares.Any(x => x.Value <= 0) || input.Shares.Sum(x => (long)x.Value) > capacity)
            throw new InvalidOperationException($"Bu hayvan için 1 ile {capacity} arasında hisse seçin.");
        var name = string.IsNullOrWhiteSpace(input.Name)
            ? $"{(input.Species == CampaignSpeciesKind.SmallLivestock ? "Küçükbaş" : "Büyükbaş")} · {input.Id.ToString("N")[..8].ToUpperInvariant()}"
            : input.Name.Trim();

        return CommandTransaction.RunAsync(_db, input.Id, async () =>
        {
            var tenantId = await AuthorizeAidAsync(ct);
            var group = await _db.Set<QurbaniShareGroup>().Include(g => g.Members)
                .SingleOrDefaultAsync(g => g.TenantId == tenantId && g.Id == input.Id, ct);
            if (group != null)
            {
                var saved = group.Members.GroupBy(m => m.QurbaniRecordId).ToDictionary(g => g.Key, g => g.Count());
                if (group.Name == name && group.Capacity == capacity && group.Species == input.Species &&
                    saved.Count == input.Shares.Count && saved.All(x => input.Shares.GetValueOrDefault(x.Key) == x.Value)) return input.Id;
                if (group.Revision != input.Revision)
                    throw new InvalidOperationException("Grup değişti. Listeyi yenileyip tekrar deneyin.");
            }

            var ids = input.Shares.Keys.ToArray();
            await EnsureGroupEditableAsync(tenantId, ids.Union(group?.Members.Select(m => m.QurbaniRecordId) ?? []).ToArray(), ct);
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
            return group.Id;
        }, ct);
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
            if (group.Revision != revision)
                throw new InvalidOperationException("Grup değişti. Listeyi yenileyip tekrar deneyin.");

            if (await _db.QurbaniRecords.AnyAsync(r => r.TenantId == tenantId &&
                r.SlaughterStatus == SlaughterStatus.SlaughterCompleted &&
                _db.Set<QurbaniShareGroupMember>().Any(m => m.TenantId == tenantId && m.GroupId == group.Id && m.QurbaniRecordId == r.Id), ct))
                throw new InvalidOperationException("Kesimi tamamlanan kayıt içeren grup dağıtılamaz.");

            await EnsureGroupEditableAsync(tenantId, group.Members.Select(m => m.QurbaniRecordId).Distinct().ToArray(), ct);
            _db.RemoveRange(group.Members);
            _db.Remove(group);
            AuditHelper.Append(_db, _tenant, _user, $"{group.Code} hisse grubu dağıtıldı", "Kurban Organizasyonu");
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch { _db.ChangeTracker.Clear(); throw; }
    }

    public Task<Guid> AddQurbaniAsync(NewQurbaniDto dto, CancellationToken ct = default)
    {
        if (dto.CommandId == Guid.Empty || dto.DonorId is null || dto.DonorId == Guid.Empty ||
            !Enum.IsDefined(dto.Period) || !Enum.IsDefined(dto.Type) || !Enum.IsDefined(dto.Channel) ||
            !ValidText(dto.Country, 100) || !ValidText(dto.Region, 150) || dto.DonorPhone?.Length > 50 ||
            dto.Shares is < 1 or > 50000 || !ValidMoney(dto.AmountTry) || dto.AmountTry < dto.Shares / 100m)
            throw new InvalidOperationException("Sicilden bağışçı, dönem, tür, ülke ve bölge seçin. Her hisse en az bir kuruş olmalıdır.");

        var id = dto.CommandId ?? Guid.NewGuid();
        var phone = dto.DonorPhone?.Trim() ?? "";
        var country = dto.Country.Trim();
        var region = dto.Region.Trim();
        var now = DateTime.UtcNow;
        return CommandTransaction.RunAsync(_db, id, async () =>
        {
            var tenant = await AuthorizeAidAsync(ct);
            var prior = await _db.QurbaniRecords.AsNoTracking().SingleOrDefaultAsync(q => q.TenantId == tenant && q.Id == id, ct);
            if (prior != null)
            {
                var original = await _db.Donations.AsNoTracking().Where(d => d.TenantId == tenant && d.QurbaniRecordId == id)
                    .OrderBy(d => d.CreatedAtUtc).ThenBy(d => d.Id).FirstOrDefaultAsync(ct);
                if (original?.RecordedByUserId == _user.UserId && original!.DonorId == dto.DonorId && original.Channel == dto.Channel &&
                    prior.Shares == dto.Shares && prior.AmountTry == dto.AmountTry && prior.Country == country && prior.Region == region &&
                    prior.Period == dto.Period && prior.QurbaniType == dto.Type && prior.DonorPhone == phone)
                    return id;
                throw new InvalidOperationException("Bu işlem referansı farklı bir kurban bağışı için kullanılmış.");
            }

            var donation = await _finance.AddDonationCoreAsync(_db, new NewDonationDto("",
                $"{DisplayNames.Of(dto.Period)} ({DisplayNames.Of(dto.Type)})", dto.AmountTry, CurrencyCode.TRY,
                DonationRestriction.Restricted, FundingMode.Fixed, dto.DonorId, null, dto.Channel), ct, country, region, qurbaniRecordId: id);
            var certificate = $"KRB-{now.Year}-{id:N}"[..29].ToUpperInvariant();
            _db.QurbaniRecords.Add(new QurbaniRecord
            {
                Id = id, TenantId = tenant, Code = $"KRB-{id:N}", DonorName = donation.DonorName, DonorPhone = phone,
                MemberId = donation.MemberId, Period = dto.Period, QurbaniType = dto.Type, Country = country, Region = region,
                Shares = dto.Shares, AmountTry = dto.AmountTry, Currency = CurrencyCode.TRY, SlaughterDate = now.Date,
                SlaughterStatus = SlaughterStatus.Planned, MediaStatus = MediaStatus.Awaiting, CertificateNo = certificate
            });
            AuditHelper.Append(_db, _tenant, _user, $"{certificate} kurban kaydı oluşturuldu", "Kurban Organizasyonu");
            await _db.SaveChangesAsync(ct);
            return id;
        }, ct);
    }

    private async Task<Guid> AuthorizeAidAsync(CancellationToken ct) =>
        (await PermissionPolicy.FinanceScopeAsync(_db, _tenant, _user, ct)).Tenant;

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

    public Task AssignCaseworkerAsync(Guid id, Guid? previous, Guid staffId, CancellationToken ct = default) =>
        CommandTransaction.RunAsync(_db, id, async () =>
        {
            var tenant = await AuthorizeAidAsync(ct);
            var target = _db.SocialAidTrackings.Where(x => x.TenantId == tenant && x.Id == id &&
                (x.ProofStatus == ProofStatus.PendingApproval || x.ProofStatus == ProofStatus.InDistribution));
            var row = await target.AsNoTracking().SingleOrDefaultAsync(ct)
                ?? throw new InvalidOperationException("Açık teslimat bulunamadı.");
            var name = await ActiveCaseworkers(tenant).Where(x => x.Id == staffId).Select(x => x.FullName).SingleOrDefaultAsync(ct)
                ?? throw new InvalidOperationException("Aktif bir saha sorumlusu seçin.");
            if (row.CaseworkerStaffId == staffId) return id;
            if (await target.Where(x => x.CaseworkerStaffId == previous).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.CaseworkerStaffId, staffId).SetProperty(x => x.Caseworker, name)
                .SetProperty(x => x.UpdatedAtUtc, DateTime.UtcNow), ct) != 1)
                throw new InvalidOperationException("Sorumlu değişti. Listeyi yenileyin.");
            AuditHelper.Append(_db, _tenant, _user, $"{row.Code} saha sorumlusu atandı", "Sosyal Yardımlar");
            await _db.SaveChangesAsync(ct);
            return id;
        }, ct);

    public Task ConfirmSocialAidAsync(Guid id, CancellationToken ct = default) =>
        CommandTransaction.RunAsync(_db, id, async () =>
        {
            var tenant = await AuthorizeAidAsync(ct);
            var rows = _db.SocialAidTrackings.Where(x => x.TenantId == tenant);
            var target = rows.Where(x => x.Id == id);
            var row = await target.AsNoTracking().SingleOrDefaultAsync(ct)
                ?? throw new InvalidOperationException("Teslimat kaydı bulunamadı.");
            if (row.ProofStatus == ProofStatus.Delivered) return id;
            if (row.ProofStatus is not (ProofStatus.PendingApproval or ProofStatus.InDistribution) ||
                row.DeliveredDate == default || row.DeliveredDate.Date > DateTime.UtcNow.Date)
                throw new InvalidOperationException("Teslimat tarihi veya durumu onaya uygun değil.");
            if (!ValidText(row.ReceiptNo) || await rows.AnyAsync(x => x.Id != id && x.ReceiptNo.Trim() == row.ReceiptNo.Trim(), ct))
                throw new InvalidOperationException("Teslimat için benzersiz bir belge referansı gerekir.");
            if (row.CaseworkerStaffId is not Guid staffId || !await ActiveCaseworkers(tenant).AnyAsync(x => x.Id == staffId, ct))
                throw new InvalidOperationException("Teslimat için aktif bir saha sorumlusu gerekir.");
            var changed = await target.Where(x => x.ProofStatus == row.ProofStatus).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.ProofStatus, ProofStatus.Delivered).SetProperty(x => x.UpdatedAtUtc, DateTime.UtcNow), ct);
            if (changed != 1) throw new DbUpdateConcurrencyException();
            AuditHelper.Append(_db, _tenant, _user, $"{row.Code} saha teslimat kanıtı onaylandı", "Sosyal Yardımlar");
            await _db.SaveChangesAsync(ct);
            return id;
        }, ct);

    public async Task<List<CashAid>> ListCashAidsAsync(CancellationToken ct = default)
    {
        var db = _db;
        var tenantId = await AuthorizeAidAsync(ct);
        return await db.CashAids.AsNoTracking().Where(c => c.TenantId == tenantId)
            .OrderByDescending(c => c.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task AddCashAidAsync(NewCashAidDto dto, CancellationToken ct = default)
    {
        var tenantId = await AuthorizeAidAsync(ct);
        if (string.IsNullOrWhiteSpace(dto.BeneficiaryName) || string.IsNullOrWhiteSpace(dto.City) || string.IsNullOrWhiteSpace(dto.Country))
            throw new InvalidOperationException("Yararlanıcı, ülke ve şehir zorunludur.");
        if (dto.HouseholdSize <= 0 || dto.AmountTry <= 0 || !ValidMoney(dto.AmountTry))
            throw new InvalidOperationException("Hane büyüklüğü ve yardım tutarı geçerli olmalıdır.");
        if (!Enum.IsDefined(dto.Program) || !Enum.IsDefined(dto.Frequency)) throw new InvalidOperationException("Yardım türü veya sıklığı geçersiz.");
        var db = _db;
        var aid = new CashAid
        {
            TenantId = tenantId, Code = CodeHelper.New("NKY"), BeneficiaryName = dto.BeneficiaryName, HouseholdSize = dto.HouseholdSize,
            AidProgram = dto.Program, City = dto.City, Country = dto.Country, Region = dto.Region, AmountTry = dto.AmountTry, Frequency = dto.Frequency,
            Caseworker = _user.UserName, Status = CashAidStatus.PendingApproval
        };
        db.CashAids.Add(aid);
        AuditHelper.Append(db, _tenant, _user, $"{aid.Code} nakdi yardım dosyası açıldı", "Nakdi Yardımlar");
        await db.SaveChangesAsync(ct);
    }

    public async Task ApproveCashAidAsync(Guid id, Guid evidenceId, CancellationToken ct = default)
    {
        var db = _db;
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var (tenantId, actor) = await PermissionPolicy.FinanceScopeAsync(db, _tenant, _user, ct);
        if (!await db.EvidenceDocuments.AnyAsync(d => d.Id == evidenceId && d.TenantId == tenantId, ct)) throw new InvalidOperationException("Yardım belgesi zorunludur.");
        var files = db.CashAids.Where(x => x.Id == id && x.TenantId == tenantId);
        var a = await files.AsNoTracking().SingleOrDefaultAsync(ct) ?? throw new InvalidOperationException("Yardım dosyası bulunamadı.");
        if (a.AmountTry <= 0 || !ValidMoney(a.AmountTry) || a.HouseholdSize <= 0)
            throw new InvalidOperationException("Hane bilgileri ve yardım tutarı doğrulanmalıdır.");
        if (a.Status != CashAidStatus.PendingApproval || await db.CashflowEntries.AnyAsync(c => c.TenantId == tenantId && c.CashAidId == id, ct)) throw new InvalidOperationException("Yardım ödeme kaydı mevcut.");
        if (await files.Where(x => x.Status == CashAidStatus.PendingApproval && x.AmountTry == a.AmountTry)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, CashAidStatus.UnderReview).SetProperty(x => x.UpdatedAtUtc, DateTime.UtcNow), ct) != 1)
            throw new InvalidOperationException("Yardım dosyası değişti. Listeyi yenileyin.");
        var branch = await db.Branches.Where(b => b.TenantId == tenantId).OrderBy(b => b.Type == BranchType.Headquarters ? 0 : 1).FirstOrDefaultAsync(ct);
        db.CashflowEntries.Add(new CashflowEntry
        {
            TenantId = tenantId, CashAidId = id, EvidenceDocumentId = evidenceId, RecordedByUserId = actor,
            Code = CodeHelper.New("NKT"), Date = DateTime.UtcNow.Date,
            Description = $"{a.BeneficiaryName} — {DisplayNames.Of(a.AidProgram)}", Category = CashflowCategory.CashAid, Direction = FlowDirection.Out,
            Amount = a.AmountTry, Currency = CurrencyCode.TRY, Branch = branch?.Name ?? "Genel Merkez", Status = MovementStatus.Pending
        });
        AuditHelper.Append(db, _tenant, _user, $"{a.Code} yardım ödeme teyidine gönderildi", "Nakdi Yardımlar");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private InventoryMovement CreateStockMovement(InKindInventory item, InventoryMovementKind kind, int qty, int before, int after, string destination) => new()
    {
        TenantId = item.TenantId, InventoryId = item.Id, Code = $"STM-{Guid.NewGuid():N}", Kind = kind,
        ItemName = item.ItemName, Warehouse = item.Warehouse, LotCode = item.LotCode, Unit = item.Unit,
        Quantity = qty, PreviousStock = before, RemainingStock = after, Destination = destination, ActorUserId = _user.UserId
    };

    public Task DispatchStockAsync(Guid id, int qty, string destination, CancellationToken ct = default, Guid? commandId = null) =>
        CommandTransaction.RunAsync(_db, commandId, async () =>
        {
            var tenant = await AuthorizeAidAsync(ct);
            if (qty <= 0) throw new InvalidOperationException("Sevk miktarı pozitif olmalıdır.");
            if (!ValidText(destination)) throw new InvalidOperationException("Sevk edilecek yer veya teslim alan zorunludur.");
            var db = _db;
            if (commandId is Guid command)
            {
                if (command == Guid.Empty) throw new InvalidOperationException("Sevk işlem referansı geçersiz.");
                var prior = await db.InventoryMovements.AsNoTracking()
                    .SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == command, ct);
                if (prior != null)
                {
                    if (prior.Kind == InventoryMovementKind.Dispatch && prior.InventoryId == id && prior.Quantity == qty &&
                        prior.Destination == destination.Trim() && prior.ActorUserId == _user.UserId) return command;
                    throw new InvalidOperationException("İşlem referansı farklı bir sevkiyat için kullanılmış.");
                }
            }
            var item = await db.InKindInventory.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct)
                ?? throw new InvalidOperationException("Stok kaydı bulunamadı.");
            var today = DateTime.UtcNow.Date;
            if (item.ExpiryDate < today) throw new InvalidOperationException("Son kullanma veya takip tarihi geçmiş stok sevk edilemez.");
            if (item.ReservedQty < 0 || item.StockQty < item.ReservedQty || item.StockQty - item.ReservedQty < qty)
                throw new InvalidOperationException("Rezerve olmayan stok miktarı yetersiz veya geçersiz.");
            var changed = await db.InKindInventory.Where(x => x.TenantId == tenant && x.Id == id &&
                    x.ExpiryDate >= today && x.ReservedQty >= 0 && x.StockQty >= x.ReservedQty &&
                    x.StockQty - x.ReservedQty >= qty && x.LotCode == item.LotCode && x.Warehouse == item.Warehouse)
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.StockQty, x => x.StockQty - qty)
                    .SetProperty(x => x.Status, x => x.StockQty - qty < 150 ? InventoryStatus.CriticalStock : InventoryStatus.Sufficient)
                    .SetProperty(x => x.UpdatedAtUtc, DateTime.UtcNow), ct);
            if (changed != 1) throw new InvalidOperationException("Stok değişti; listeyi yenileyiniz.");
            var remaining = await db.InKindInventory.AsNoTracking().Where(x => x.TenantId == tenant && x.Id == id).Select(x => x.StockQty).SingleAsync(ct);
            var movement = CreateStockMovement(item, InventoryMovementKind.Dispatch, qty, remaining + qty, remaining, destination.Trim());
            if (commandId.HasValue) movement.Id = commandId.Value;
            db.InventoryMovements.Add(movement);
            AuditHelper.Append(db, _tenant, _user, $"{item.Code} ({qty} {item.Unit}) saha sevkiyatı çıkarıldı", "Ayni Yardımlar");
            await db.SaveChangesAsync(ct);
            return movement.Id;
        }, ct);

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

    public async Task<SustainableProgram?> FindSustainableAsync(Guid id, CancellationToken ct = default)
    {
        var tenant = await AuthorizeAidAsync(ct);
        return await _db.SustainablePrograms.AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id, ct);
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
    Task ContributeAsync(Guid projectId, decimal amountTry, FundingMode mode, Guid donorId, DonationChannel channel = DonationChannel.BankTransfer, CancellationToken ct = default, Guid? commandId = null);
    Task ContributeForMemberAsync(Guid projectId, decimal amountTry, FundingMode mode, Guid memberId, CancellationToken ct = default, Guid? commandId = null);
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
        var (tenant, _) = await PermissionPolicy.FinanceScopeAsync(_db, _tenant, _user, ct);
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
        var actor = _user.UserId ?? throw new UnauthorizedAccessException();
        if (!await PermissionPolicy.MemberAccount(db, tenant, actor).AnyAsync(ct))
            await PermissionPolicy.FinanceScopeAsync(db, _tenant, _user, ct);
        var projects = await db.ProjectEvents.AsNoTracking().Where(p => p.TenantId == tenant)
            .OrderByDescending(p => p.ProgressPct)
            .Select(p => new { Project = p, Count = db.Set<ProjectAttendance>().Count(a => a.TenantId == tenant && a.ProjectId == p.Id) })
            .ToListAsync(ct);
        foreach (var row in projects) row.Project.Participants = row.Count;
        return projects.Select(row => row.Project).ToList();
    }

    public Task ContributeAsync(Guid projectId, decimal amountTry, FundingMode mode, Guid donorId,
        DonationChannel channel = DonationChannel.BankTransfer, CancellationToken ct = default, Guid? commandId = null) =>
        _finance.RecordDonationAsync(new NewDonationDto("", "", amountTry, CurrencyCode.TRY,
            DonationRestriction.Restricted, mode, donorId, Channel: channel, CommandId: commandId), null, projectId, ct);

    public Task ContributeForMemberAsync(Guid projectId, decimal amountTry, FundingMode mode, Guid memberId,
        CancellationToken ct = default, Guid? commandId = null) =>
        _finance.RecordDonationAsync(new NewDonationDto("", "", amountTry, CurrencyCode.TRY,
            DonationRestriction.Restricted, mode, Channel: DonationChannel.BankTransfer, CommandId: commandId), memberId, projectId, ct);

    private async Task<Member> CurrentMemberAsync(Guid tenant, CancellationToken ct)
    {
        var actor = _user.UserId ?? throw new UnauthorizedAccessException();
        return await PermissionPolicy.MemberAccount(_db, tenant, actor).SingleOrDefaultAsync(ct)
            ?? throw new UnauthorizedAccessException();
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
        var project = _db.ProjectEvents.Where(p => p.Id == projectId && p.TenantId == tenant && p.Status != ProjectStatus.Completed);
        // Satır kilidi aynı etkinliğe eşzamanlı katılımları kapasite kontrolünden önce sıraya alır.
        var locked = await project.ExecuteUpdateAsync(s => s.SetProperty(p => p.Participants, p => p.Participants), ct);
        if (await existing.AnyAsync(ct)) return;
        if (locked == 0) throw new InvalidOperationException("Etkinlik dolu veya katılıma kapalı.");

        var count = await attendance.CountAsync(a => a.TenantId == tenant && a.ProjectId == projectId, ct);
        var capacity = await project.Select(p => p.Capacity).SingleAsync(ct);
        if (count >= capacity) throw new InvalidOperationException("Etkinlik dolu veya katılıma kapalı.");
        attendance.Add(new ProjectAttendance { TenantId = tenant, ProjectId = projectId, MemberId = member.Id, Code = $"ATT-{Guid.NewGuid():N}" });
        AuditHelper.Append(_db, _tenant, _user, $"Etkinlik katılımı kaydedildi ({projectId})", "Proje & Etkinlik");
        await _db.SaveChangesAsync(ct);
        await project.ExecuteUpdateAsync(s => s.SetProperty(p => p.Participants, count + 1), ct);
        await tx.CommitAsync(ct);
    }

    public async Task<ProjectReport> ReportAsync(Guid projectId, CancellationToken ct = default)
    {
        var (tenant, _) = await PermissionPolicy.FinanceScopeAsync(_db, _tenant, _user, ct);
        var project = await _db.ProjectEvents.AsNoTracking().SingleAsync(p => p.TenantId == tenant && p.Id == projectId, ct);
        var rows = await (from a in _db.Set<ProjectAttendance>()
            join m in _db.Members on new { a.TenantId, Id = a.MemberId } equals new { m.TenantId, m.Id }
            where a.TenantId == tenant && a.ProjectId == projectId
            orderby m.FullName, m.Id
            select new ProjectAttendee(m.Id, m.FullName, a.CreatedAtUtc)).ToListAsync(ct);
        var donations = await _db.Donations.AsNoTracking().Where(d => d.TenantId == tenant && d.ProjectId == projectId)
            .OrderByDescending(d => d.Date).ThenByDescending(d => d.CreatedAtUtc).ToListAsync(ct);
        project.Participants = rows.Count;
        return new(project, rows, donations);
    }
}
