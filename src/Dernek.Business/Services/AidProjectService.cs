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
    Task<List<SocialAidTracking>> ListSocialAidAsync(CancellationToken ct = default);
    Task ConfirmSocialAidAsync(Guid id, CancellationToken ct = default);
    Task<List<CashAid>> ListCashAidsAsync(CancellationToken ct = default);
    Task AddCashAidAsync(NewCashAidDto dto, CancellationToken ct = default);
    Task ApproveCashAidAsync(Guid id, Guid evidenceId, CancellationToken ct = default);
    Task<List<InKindInventory>> ListInventoryAsync(CancellationToken ct = default);
    Task DispatchStockAsync(Guid id, int qty, CancellationToken ct = default);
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

    public async Task<List<SocialAidTracking>> ListSocialAidAsync(CancellationToken ct = default)
    {
        var db = _db;
        return await db.SocialAidTrackings.AsNoTracking().OrderByDescending(s => s.DeliveredDate).ToListAsync(ct);
    }

    public async Task ConfirmSocialAidAsync(Guid id, CancellationToken ct = default)
    {
        var db = _db;
        var s = await db.SocialAidTrackings.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (s is null) return;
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

    public async Task DispatchStockAsync(Guid id, int qty, CancellationToken ct = default)
    {
        var db = _db;
        var item = await db.InKindInventory.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (item is null) return;
        item.StockQty = Math.Max(0, item.StockQty - qty);
        item.Status = item.StockQty < 150 ? InventoryStatus.CriticalStock : InventoryStatus.Sufficient;
        AuditHelper.Append(db, _tenant, _user, $"{item.ItemName} ({qty} {item.Unit}) saha sevkiyatı çıkarıldı", "Ayni Yardımlar");
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<InKindInventory>> ListInventoryAsync(CancellationToken ct = default)
    {
        var db = _db;
        return await db.InKindInventory.AsNoTracking().OrderBy(i => i.StockQty).ToListAsync(ct);
    }

    public async Task<List<SustainableProgram>> ListSustainableAsync(CancellationToken ct = default)
    {
        var db = _db;
        return await db.SustainablePrograms.AsNoTracking().OrderByDescending(s => s.FundedPct).ToListAsync(ct);
    }
}

public interface IProjectService
{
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
