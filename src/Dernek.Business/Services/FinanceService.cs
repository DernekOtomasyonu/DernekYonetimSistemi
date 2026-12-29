using Dernek.Business.Dtos;
using Dernek.Common.Enums;
using Dernek.Common.Logic;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public interface IFinanceService
{
    Task<List<FinanceAccount>> ListAccountsAsync(CancellationToken ct = default);
    Task CreateAccountAsync(string name, FinanceAccountKind kind, string institution, string identifier, CurrencyCode currency, CancellationToken ct = default, Guid? bankId = null);
    Task<List<CashflowEntry>> ListCashflowAsync(CancellationToken ct = default);
    Task ConfirmOtherIncomeAsync(Guid id, string account, string reference, decimal? confirmedTry = null, Guid? paymentEvidenceId = null, DateTime? paymentDate = null, CancellationToken ct = default);
    Task ConfirmDonationAsync(Guid id, string account, string reference, decimal? confirmedTry = null, Guid? paymentEvidenceId = null, string? sourceCountry = null, Guid? foreignNoticeId = null, DateTime? paymentDate = null, CancellationToken ct = default);
    Task CreateExpenseAsync(string description, decimal amount, CurrencyCode currency, Guid? projectId, Guid evidenceId, CancellationToken ct = default);
    Task ConfirmExpenseAsync(Guid id, string account, string reference, decimal? confirmedTry = null, Guid? paymentEvidenceId = null, DateTime? paymentDate = null, CancellationToken ct = default);
    Task ConfirmDuesAsync(Guid id, string account, string reference, decimal? confirmedTry = null, Guid? paymentEvidenceId = null, DateTime? paymentDate = null, CancellationToken ct = default);
    Task<CashflowSummary> CashflowSummaryAsync(CurrencyCode target, CancellationToken ct = default);
    Task<List<Donation>> ListDonationsAsync(CancellationToken ct = default, Guid? donorId = null);
    Task<HashSet<Guid>> ListCorrectableDonationIdsAsync(CancellationToken ct = default);
    Task SetCampaignPermitAsync(Guid campaignId, bool required, string number, DateTime? start, DateTime? end, Guid evidenceId, CancellationToken ct = default);
    Task CloseCampaignAsync(Guid campaignId, Guid evidenceId, CancellationToken ct = default);
    Task<List<Campaign>> ListCampaignsAsync(CancellationToken ct = default);
    Task<List<Campaign>> ListFundingTargetsAsync(CancellationToken ct = default);
    Task<List<Campaign>> ListMemberFundingCampaignsAsync(Guid memberId, CancellationToken ct = default);
    Task AddDonationAsync(NewDonationDto dto, CancellationToken ct = default);
    Task CorrectPendingDonationAsync(Guid id, decimal amount, DonationChannel channel, string reason, CancellationToken ct = default);
    Task AddMemberDonationAsync(Guid memberId, NewDonationDto dto, CancellationToken ct = default);
    Task BoostCampaignAsync(Guid campaignId, decimal amountTry, FundingMode mode, Guid donorId, DonationChannel channel = DonationChannel.BankTransfer, CancellationToken ct = default, Guid? commandId = null);
    Task<TenantDashboard> GetDashboardAsync(CancellationToken ct = default);
}

public sealed class FinanceService : IFinanceService
{
    private readonly DernekDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ICurrentUserContext _user;
    public FinanceService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user)
    { _db = db; _tenant = tenant; _user = user; }

    public async Task<List<CashflowEntry>> ListCashflowAsync(CancellationToken ct = default)
    {
        var (tenantId, _) = await FinanceActorAsync(ct);
        return await _db.CashflowEntries.AsNoTracking().Where(c => c.TenantId == tenantId).OrderByDescending(c => c.Date).ToListAsync(ct);
    }

    public async Task ConfirmOtherIncomeAsync(Guid id, string account, string reference, decimal? confirmedTry = null, Guid? paymentEvidenceId = null, DateTime? paymentDate = null, CancellationToken ct = default)
    {
        var (tenant, actor) = await FinanceActorAsync(ct);
        account = Guid.TryParse(account, out var accountId) ? accountId.ToString() : throw new InvalidOperationException("Finans hesabı seçilmelidir.");
        if (string.IsNullOrWhiteSpace(reference) || reference.Length > 256) throw new InvalidOperationException("Ödeme referansı zorunludur.");
        await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        _db.RefreshFinancialState();
        var c = await _db.CashflowEntries.SingleAsync(x => x.Id == id && x.TenantId == tenant && x.Direction == FlowDirection.In, ct);
        if (c.Category != CashflowCategory.Grant || c.DonationId.HasValue || c.MemberId.HasValue || c.CashAidId.HasValue)
            throw new InvalidOperationException("Geçerli bekleyen genel gelir bulunamadı.");
        await RequireUnpostedAsync(c, confirmedTry, ct);
        if (await _db.CashflowEntries.AnyAsync(x => x.TenantId == tenant && x.PaymentAccount == account && x.PaymentReference == reference.Trim(), ct))
            throw new InvalidOperationException("İşlem referansı daha önce kaydedilmiş.");
        var acc = await ResolvePaymentAccountAsync(tenant, account, paymentEvidenceId, c.Currency, ct);
        var actualDate = PaymentDate(c, paymentDate);
        await EnsurePostingAllowedAsync(c, acc.Id, actualDate, ct);
        var amount = c.Currency == CurrencyCode.TRY ? c.Amount : confirmedTry ?? throw new InvalidOperationException("Belgeli TL karşılığı zorunludur.");
        if (amount <= 0 || amount > 9999999999999999m || decimal.Round(amount, 2) != amount) throw new InvalidOperationException("Geçersiz tutar.");
        c.Date = actualDate; c.Status = MovementStatus.Approved; c.PaymentAccount = account; c.PaymentReference = reference.Trim(); c.ConfirmedAmountTry = amount;
        c.ConfirmedAtUtc = DateTime.UtcNow; c.ConfirmedByUserId = actor; c.FinanceAccountId = acc.Id; c.PaymentEvidenceDocumentId = paymentEvidenceId;
        AppendJournal(_db, c, amount, LedgerFundType.UnrestrictedFund, acc.Kind == FinanceAccountKind.Cash);
        AuditHelper.Append(_db, _tenant, _user, $"{c.Code} belgeli gelir mutabakatı tamamlandı", "Finans");
        await _db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    internal static IQueryable<CashflowEntry> DocumentedPayments(IQueryable<CashflowEntry> rows, IQueryable<EvidenceDocument> evidence) =>
        rows.Where(c => c.Status == MovementStatus.Approved && c.Amount > 0 && c.ConfirmedAmountTry > 0 &&
            (c.Currency != CurrencyCode.TRY || c.Amount == c.ConfirmedAmountTry) && c.PaymentEvidenceDocumentId != null &&
            evidence.Any(e => e.TenantId == c.TenantId && e.Id == c.PaymentEvidenceDocumentId));

    public async Task<CashflowSummary> CashflowSummaryAsync(CurrencyCode target, CancellationToken ct = default)
    {
        var (tenantId, _) = await FinanceActorAsync(ct);
        return await SummarizeAsync(tenantId, target, ct);
    }

    private async Task<CashflowSummary> SummarizeAsync(Guid tenantId, CurrencyCode target, CancellationToken ct)
    {
        var rows = _db.CashflowEntries.AsNoTracking().Where(c => c.TenantId == tenantId);
        var verified = DocumentedPayments(rows, _db.EvidenceDocuments.Where(e => e.TenantId == tenantId)).Select(c => c.Id);
        // TL için belgeli karşılığı, döviz için yalnız aynı para birimindeki asıl tutarı göster.
        var entries = await rows.Where(c => c.Status == MovementStatus.Approved &&
                (target == CurrencyCode.TRY || c.Currency == target))
            .Select(c => new { c.Id, c.Direction, Valid = verified.Contains(c.Id),
                Value = target == CurrencyCode.TRY ? c.ConfirmedAmountTry : c.Amount }).ToListAsync(ct);
        decimal Total(FlowDirection direction) => entries.Where(e => e.Valid && e.Direction == direction).Sum(e => e.Value ?? 0);
        var income = Total(FlowDirection.In);
        var spending = Total(FlowDirection.Out);
        return new CashflowSummary(income, spending, income - spending)
        {
            ReviewIds = entries.Where(e => !e.Valid).Select(e => e.Id).ToHashSet()
        };
    }

    public async Task<List<Donation>> ListDonationsAsync(CancellationToken ct = default, Guid? donorId = null)
    {
        var (tenantId, _) = await FinanceActorAsync(ct);
        var rows = _db.Donations.AsNoTracking().Where(d => d.TenantId == tenantId);
        if (donorId.HasValue) rows = rows.Where(d => d.DonorId == donorId.Value);
        return await rows.OrderByDescending(d => d.Date).ThenByDescending(d => d.CreatedAtUtc).ThenBy(d => d.Id).ToListAsync(ct);
    }

    public async Task<HashSet<Guid>> ListCorrectableDonationIdsAsync(CancellationToken ct = default)
    {
        var (tenantId, _) = await FinanceActorAsync(ct);
        var ids = await _db.Donations.AsNoTracking().Where(d => d.TenantId == tenantId &&
            d.Status == DonationStatus.PendingReconciliation && d.ConfirmedAtUtc == null && d.DonorId != null &&
            d.OfficialReceiptNumber == null && d.ForeignAidNoticeId == null &&
            d.PaymentReference == null &&
            !_db.CampaignOrderPayments.Any(payment => payment.TenantId == tenantId && payment.DonationId == d.Id))
            .Select(d => d.Id).ToListAsync(ct);
        return ids.ToHashSet();
    }

    public async Task<List<Campaign>> ListCampaignsAsync(CancellationToken ct = default)
    {
        var (tenant, _) = await FinanceActorAsync(ct);
        return await _db.Campaigns.AsNoTracking().Where(c => c.TenantId == tenant)
            .OrderByDescending(c => c.IsFeatured).ThenBy(c => c.DaysLeft).ToListAsync(ct);
    }

    public async Task<List<Campaign>> ListFundingTargetsAsync(CancellationToken ct = default)
    {
        var (tenant, _) = await FinanceActorAsync(ct);
        return await FundingCampaigns(tenant, DateTime.UtcNow).OrderBy(c => c.Title).ToListAsync(ct);
    }

    private IQueryable<Campaign> OpenCampaigns(Guid tenant, DateTime date) =>
        _db.Campaigns.Where(c => c.TenantId == tenant && c.ClosedAtUtc == null &&
            (c.RequiresCollectionPermit != true || (c.PermitNumber != null && c.PermitNumber.Trim() != "" &&
             c.PermitStartUtc <= date && c.PermitEndUtc >= date &&
             _db.EvidenceDocuments.Any(e => e.TenantId == tenant && e.Id == c.PermitEvidenceId))));

    private IQueryable<Campaign> FundingCampaigns(Guid tenant, DateTime now) =>
        OpenCampaigns(tenant, now.Date).AsNoTracking().Where(c => c.Status == CampaignStatus.Live &&
            !_db.CampaignOperations.Any(o => o.TenantId == tenant && o.CampaignId == c.Id));

    public async Task<List<Campaign>> ListMemberFundingCampaignsAsync(Guid memberId, CancellationToken ct = default)
    {
        var member = await RequireActiveMemberAsync(memberId, ct);
        return await FundingCampaigns(member.TenantId, DateTime.UtcNow)
            .OrderByDescending(c => c.IsFeatured).ThenBy(c => c.DaysLeft).ThenBy(c => c.Title).ToListAsync(ct);
    }

    public Task AddDonationAsync(NewDonationDto dto, CancellationToken ct = default) =>
        RecordDonationAsync(dto, null, null, ct);

    // Formun işlem kimliği bağışın anahtarıdır. Aynı komut defterde ikinci hareket oluşturmaz.
    internal Task RecordDonationAsync(NewDonationDto input, Guid? memberId, Guid? projectId, CancellationToken ct) =>
        CommandTransaction.RunAsync(_db, input.CommandId, async () =>
        {
            var dto = input;
            if (dto.CommandId == Guid.Empty) throw new InvalidOperationException("İşlem referansı geçersiz.");
            var tenant = _tenant.TenantId ?? throw new UnauthorizedAccessException();
            var actor = _user.UserId ?? throw new UnauthorizedAccessException();
            if (memberId.HasValue)
            {
                var member = await RequireActiveMemberAsync(memberId.Value, ct);
                if (dto.Channel != DonationChannel.BankTransfer)
                    throw new InvalidOperationException("Üye bağışlarında havale / EFT kullanılabilir.");
                dto = dto with { DonorName = member.FullName, DonorId = null };
            }
            else
            {
                await PermissionPolicy.FinanceScopeAsync(_db, _tenant, _user, ct);
                if (dto.DonorId is null || dto.DonorId == Guid.Empty)
                    throw new InvalidOperationException("Sicilden bağışçı seçin.");
            }
            if (dto.CommandId is Guid command)
            {
                var prior = await _db.Donations.AsNoTracking().SingleOrDefaultAsync(d => d.TenantId == tenant && d.Id == command, ct);
                if (prior != null)
                {
                    if (prior.RecordedByUserId == actor && prior.ProjectId == projectId && prior.QurbaniRecordId == null &&
                        prior.CampaignId == dto.CampaignId && prior.SustainableProgramId == dto.SustainableProgramId &&
                        prior.Currency == dto.Currency && prior.Amount == dto.Amount && prior.FundingMode == dto.FundingMode &&
                        prior.Channel == dto.Channel && prior.Restriction == dto.Restriction &&
                        (memberId.HasValue ? prior.MemberId == memberId : prior.DonorId == dto.DonorId) &&
                        (projectId.HasValue || dto.CampaignId.HasValue || dto.SustainableProgramId.HasValue || prior.Campaign == dto.Campaign.Trim()) &&
                        !await _db.CampaignOrderPayments.AnyAsync(p => p.TenantId == tenant && p.DonationId == command, ct))
                        return command;
                    throw new InvalidOperationException("İşlem referansı farklı bir bağış için kullanılmış.");
                }
            }
            if (dto.CampaignId is { } campaignId &&
                !await FundingCampaigns(tenant, DateTime.UtcNow).AnyAsync(c => c.Id == campaignId, ct))
                throw new InvalidOperationException("Bu kampanya şu anda bağışa açık değil.");
            ProjectEvent? project = null;
            if (projectId.HasValue)
            {
                project = await _db.ProjectEvents.AsNoTracking().SingleOrDefaultAsync(x =>
                    x.Id == projectId && x.TenantId == tenant, ct) ?? throw new InvalidOperationException("Proje bulunamadı.");
                if (project.Status == ProjectStatus.Completed) throw new InvalidOperationException("Etkinlik tamamlandı.");
                dto = dto with { Campaign = project.Title };
            }
            var recorded = await AddDonationCoreAsync(_db, dto, ct, project?.Country, project?.Region, projectId, memberId: memberId);
            if (project != null)
                AuditHelper.Append(_db, _tenant, _user, $"Proje {project.Id} için bağış kaydı açıldı ({recorded.Id})", "Proje & Etkinlik");
            await _db.SaveChangesAsync(ct);
            return recorded.Id;
        }, ct);

    public async Task CorrectPendingDonationAsync(Guid id, decimal amount, DonationChannel channel, string reason, CancellationToken ct = default)
    {
        var (tenantId, actor) = await FinanceActorAsync(ct);
        reason = reason.Trim();
        if (reason.Length is < 1 or > 300)
            throw new InvalidOperationException("Düzeltme gerekçesi 1–300 karakter olmalıdır.");

        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        try
        {
            _db.RefreshFinancialState();
            var original = await _db.Donations.SingleOrDefaultAsync(d => d.TenantId == tenantId && d.Id == id, ct)
                ?? throw new InvalidOperationException("Bağış kaydı bulunamadı.");
            if (original.Status != DonationStatus.PendingReconciliation || original.ConfirmedAtUtc.HasValue ||
                original.DonorId is not { } donorId ||
                original.OfficialReceiptNumber is not null || original.ForeignAidNoticeId.HasValue ||
                await _db.CampaignOrderPayments.AnyAsync(payment => payment.TenantId == tenantId && payment.DonationId == id, ct))
                throw new InvalidOperationException("Yalnızca mutabakat bekleyen, sipariş veya resmî belgeye bağlı olmayan bağışlar bu ekrandan düzeltilebilir.");
            if (original.QurbaniRecordId.HasValue && original.Amount != amount)
                throw new InvalidOperationException("Kurban kaydına bağlı tutar bu ekrandan değiştirilemez. Ödeme kanalı düzeltilebilir.");
            if (original.Amount == amount && original.Channel == channel)
                throw new InvalidOperationException("Düzeltmek için tutarı veya ödeme kanalını değiştirin.");

            var movement = await PendingDonationMovementAsync(original, ct);
            if (movement.PaymentEvidenceDocumentId.HasValue || original.PaymentReference is not null)
                throw new InvalidOperationException("Ödeme kaydı değişti. Mutabakat bilgilerini kontrol edin.");

            var replacement = await AddDonationCoreAsync(_db, new NewDonationDto(original.DonorName, original.Campaign,
                amount, original.Currency, original.Restriction, original.FundingMode ?? FundingMode.Flexible,
                donorId, original.CampaignId, channel, original.SustainableProgramId), ct, original.Country, original.Region,
                projectId: original.ProjectId, qurbaniRecordId: original.QurbaniRecordId, memberId: original.MemberId);
            replacement.FundingMode = original.FundingMode;
            replacement.Date = original.Date;
            var replacementMovement = _db.CashflowEntries.Local.Single(entry => entry.TenantId == tenantId && entry.DonationId == replacement.Id);
            replacementMovement.Date = movement.Date;
            replacementMovement.Branch = movement.Branch;
            replacementMovement.ProjectId = movement.ProjectId;
            original.Status = DonationStatus.Cancelled;
            movement.Status = MovementStatus.Cancelled;
            AuditHelper.Append(_db, _tenant, _user,
                $"{original.ReceiptNo} yerine {replacement.ReceiptNo} düzeltme kaydı oluşturuldu. Gerekçe: {reason}", "Bağış Yönetimi");
            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            _db.ChangeTracker.Clear();
            throw;
        }
    }

    public Task AddMemberDonationAsync(Guid memberId, NewDonationDto dto, CancellationToken ct = default) =>
        RecordDonationAsync(dto, memberId, null, ct);

    private async Task<Member> RequireActiveMemberAsync(Guid memberId, CancellationToken ct)
    {
        var tenantId = _tenant.TenantId ?? throw new UnauthorizedAccessException("Dernek seçilmelidir.");
        var actor = _user.UserId ?? throw new UnauthorizedAccessException("Üye oturumu gereklidir.");
        return await PermissionPolicy.MemberAccount(_db, tenantId, actor).SingleOrDefaultAsync(m => m.Id == memberId, ct)
            ?? throw new UnauthorizedAccessException("Kendi etkin üye kaydınızla bağış yapabilirsiniz.");
    }

    /// <summary>Bağış, sicil, makbuz, nakit hareketi ve fon tutarları tek SaveChanges işleminde kaydedilir.</summary>
    internal async Task<Donation> AddDonationCoreAsync(DernekDbContext db, NewDonationDto dto, CancellationToken ct = default,
        string? country = null, string? region = null, Guid? projectId = null, Guid? qurbaniRecordId = null, Guid? memberId = null, Guid? orderOperationId = null)
    {
        var tenantId = _tenant.TenantId ?? throw new InvalidOperationException("Dernek seçilmelidir.");
        if (dto.Amount <= 0 || dto.Amount > 9999999999999999m || decimal.Round(dto.Amount, 2) != dto.Amount) throw new InvalidOperationException("Geçerli bir bağış tutarı giriniz.");
        if (!Enum.IsDefined(dto.Currency) || !Enum.IsDefined(dto.FundingMode) || !Enum.IsDefined(dto.Restriction) || !Enum.IsDefined(dto.Channel))
            throw new InvalidOperationException("Geçersiz bağış bilgisi.");

        // Aynı ad birden çok kişiye ait olabilir. Yalnız sicil ve oturumdaki üye bağı kullanılır.
        Donor? donor;
        if (dto.DonorId is { } donorId)
        {
            donor = await db.Donors.FirstOrDefaultAsync(d => d.Id == donorId && d.TenantId == tenantId, ct)
                ?? throw new InvalidOperationException("Seçilen bağışçı bu dernekte bulunamadı.");
        }
        else
        {
            if (memberId is not Guid mid) throw new InvalidOperationException("Sicilden bağışçı seçin.");
            var candidates = db.Donors.Where(d => d.TenantId == tenantId);
            donor = await candidates.SingleOrDefaultAsync(d => d.MemberId == mid, ct);
            if (donor is null)
            {
                var member = await db.Members.AsNoTracking().SingleOrDefaultAsync(m => m.TenantId == tenantId && m.Id == mid, ct)
                    ?? throw new InvalidOperationException("Üye kaydı bulunamadı.");
                var identity = DonorProfileRules.NormalizeIdentity(member.TcOrTaxId);
                var type = DonorProfileRules.TypeOf(member);
                var memberCountry = await db.Branches.Where(b => b.TenantId == tenantId && b.Name == member.Branch)
                    .Select(b => b.Country).FirstOrDefaultAsync(ct);
                bool knownIdentity = DonorProfileRules.IsDomesticIdentityValid(identity, type);
                if (knownIdentity)
                {
                    var matches = await candidates.Where(d => d.IdentityNumber == identity).OrderBy(d => d.Id).Take(2).ToListAsync(ct);
                    if (matches.Count > 1 || matches.Count == 1 &&
                        (matches[0].MemberId.HasValue || DonorProfileRules.NameKey(matches[0].Name) != DonorProfileRules.NameKey(member.FullName) ||
                         matches[0].Type != type || DonorProfileRules.CountryKey(matches[0].Country) != DonorProfileRules.CountryKey(memberCountry)))
                        throw new InvalidOperationException("Bağışçı sicilinde kimlik eşleşmesi kontrol edilmelidir.");
                    donor = matches.SingleOrDefault();
                }
                donor ??= new Donor
                {
                    TenantId = tenantId, Code = CodeHelper.New("BGC"), Name = member.FullName, Type = type,
                    Tier = "Tek Seferlik", ConsentKvkk = false, MemberId = mid,
                    RegisteredByName = _user.UserName, RegisteredByUserId = _user.UserId,
                    IdentityNumber = knownIdentity ? identity : null,
                    ContactPhone = DonorProfileRules.IsPhoneValid(member.Phone) ? member.Phone : null,
                    ContactEmail = string.IsNullOrWhiteSpace(member.Email) ? null : member.Email,
                    City = member.City, District = member.District, Country = memberCountry
                };
            }
        }
        if (Donor.IsLegacyPlaceholder(donor.Name)) throw new InvalidOperationException("Gerçek bir bağışçı sicili seçiniz.");
        SustainableProgram? program = null;
        if (dto.SustainableProgramId is { } programId)
        {
            if (dto.CampaignId.HasValue || projectId.HasValue || qurbaniRecordId.HasValue || orderOperationId.HasValue)
                throw new InvalidOperationException("Bağış için tek bir hedef seçin.");
            program = await db.SustainablePrograms.AsNoTracking()
                .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == programId, ct)
                ?? throw new InvalidOperationException("Yardım programı bulunamadı.");
        }
        Campaign? campaign = null;
        if (dto.CampaignId is { } campaignId)
            campaign = await OpenCampaigns(tenantId, DateTime.UtcNow.Date).AsNoTracking().SingleOrDefaultAsync(c => c.Id == campaignId, ct)
                ?? throw new InvalidOperationException("Kampanya kapalı veya geçerli yardım toplama izin kaydı eksik.");
        if (campaign is not null && await db.CampaignOperations.AnyAsync(x => x.TenantId == tenantId && x.CampaignId == campaign.Id && (orderOperationId == null || x.Id != orderOperationId), ct))
            throw new InvalidOperationException("Operasyon kampanyalarında tahsilat modülü etkinleştirilene kadar bağış kaydı yapılamaz.");
        if(orderOperationId.HasValue && (campaign is null || !await db.CampaignOperations.AnyAsync(x=>x.TenantId==tenantId&&x.Id==orderOperationId&&x.CampaignId==campaign.Id&&x.Status==CampaignOperationStatus.Active,ct)))
            throw new InvalidOperationException("Sipariş kampanyası geçerli değil.");
        var purpose = program?.Title ?? campaign?.Title ?? dto.Campaign.Trim();
        var v = ErpLogic.ValidateDonation(dto.Amount, donor.Name, purpose);
        if (!v.Valid || purpose.Length > 256) throw new InvalidOperationException(v.Error ?? "Geçersiz bağış amacı.");
        var today = DateTime.UtcNow.Date;
        var receiptNo = $"TXN-{today.Year}-{Guid.NewGuid():N}"[..29].ToUpperInvariant();
        var donation = new Donation
        {
            Id = dto.CommandId ?? Guid.NewGuid(), TenantId = tenantId, Code = CodeHelper.New("DON"),
            DonorId = donor.Id, DonorName = donor.Name, DonorType = donor.Type, Campaign = purpose,
            SustainableProgramId = program?.Id, ProjectId = projectId, CampaignId = campaign?.Id, QurbaniRecordId = qurbaniRecordId, MemberId = memberId ?? donor.MemberId,
            RecordedByUserId = _user.UserId, RecordedByName = _user.UserName,
            Channel = dto.Channel, Restriction = dto.Restriction, FundingMode = dto.FundingMode, Country = country ?? program?.Country ?? campaign?.Country ?? "Türkiye", Region = region ?? program?.Region ?? campaign?.Region,
            Amount = dto.Amount, Currency = dto.Currency, Date = today, ReceiptNo = receiptNo, Status = DonationStatus.PendingReconciliation
        };
        var branch = await db.Branches.Where(b => b.TenantId == tenantId).OrderBy(b => b.Type == BranchType.Headquarters ? 0 : 1).FirstOrDefaultAsync(ct);
        var cashflow = new CashflowEntry
        {
            TenantId = tenantId, DonationId = donation.Id, Code = CodeHelper.New("NKT"), RecordedByUserId = _user.UserId, Date = today,
            Description = $"{donor.Name} — {purpose} ({receiptNo})", Category = CashflowCategory.DonationIncome, Direction = FlowDirection.In,
            Amount = dto.Amount, Currency = dto.Currency, Branch = branch?.Name ?? "Genel Merkez", Status = MovementStatus.Pending
        };
        if (memberId.HasValue) donor.MemberId = memberId;
        if (db.Entry(donor).State == EntityState.Detached) db.Donors.Add(donor);
        donor.PreferredCampaign ??= purpose;
        db.Donations.Add(donation);
        db.CashflowEntries.Add(cashflow);
        AuditHelper.Append(db, _tenant, _user, $"{receiptNo} bağış kaydı mutabakat bekliyor", "Bağış Yönetimi");
        return donation;
    }

    internal static void ApplyCampaignIncome(Campaign campaign, decimal amountTry, FundingMode? funding)
    {
        campaign.RaisedTry += amountTry;
        campaign.Supporters++;
        if (funding == FundingMode.Fixed) campaign.FixedRaisedTry = (campaign.FixedRaisedTry ?? 0) + amountTry;
        else campaign.FlexibleRaisedTry = (campaign.FlexibleRaisedTry ?? 0) + amountTry;
        if (campaign.RaisedTry >= campaign.TargetTry) campaign.Status = CampaignStatus.GoalReached;
    }

    public async Task ConfirmDonationAsync(Guid id, string account, string reference, decimal? confirmedTry = null, Guid? paymentEvidenceId = null, string? sourceCountry = null, Guid? foreignNoticeId = null, DateTime? paymentDate = null, CancellationToken ct = default)
    {
        var (tenantId, actor) = await FinanceActorAsync(ct);
        if (string.IsNullOrWhiteSpace(account) || string.IsNullOrWhiteSpace(reference) || account.Length > 256 || reference.Length > 256)
            throw new InvalidOperationException("Ödeme hesabı ve doğrulanmış işlem/dekont referansı zorunludur.");
        account = Guid.TryParse(account, out var accountId) ? accountId.ToString() : throw new InvalidOperationException("Finans hesabı seçilmelidir.");
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        _db.RefreshFinancialState();
        var d = await _db.Donations.SingleAsync(x => x.Id == id && x.TenantId == tenantId, ct);
        var orderPayment=await _db.CampaignOrderPayments.Include(x=>x.Order).ThenInclude(x=>x.Operation)
            .SingleOrDefaultAsync(x=>x.TenantId==tenantId&&x.DonationId==id,ct);
        if(d.Status==DonationStatus.Approved && orderPayment is not null)
        {
            var previousCash=await _db.CashflowEntries.AsNoTracking().SingleAsync(x=>x.TenantId==tenantId&&x.DonationId==id,ct);
            var expectedTry=d.Currency==CurrencyCode.TRY?d.Amount:confirmedTry;
            if(d.PaymentAccount==account&&d.PaymentReference==reference.Trim()&&d.ConfirmedAmountTry==expectedTry&&
                previousCash.PaymentEvidenceDocumentId==paymentEvidenceId&&d.Date.Date==(paymentDate??d.Date).Date&&
                d.SourceCountry==(DonorProfileRules.IsTurkey(sourceCountry)?"Türkiye":sourceCountry?.Trim())&&d.ForeignAidNoticeId==foreignNoticeId)
                return;
        }
        if (d.Status != DonationStatus.PendingReconciliation) throw new InvalidOperationException("Bu bağış mutabakat beklemiyor.");
        if (d.QurbaniRecordId is Guid recordId)
        {
            var invalid = QurbaniIssue.InvalidIds(_db, tenantId);
            if (!await _db.QurbaniRecords.AsNoTracking().AnyAsync(q => q.TenantId == tenantId && q.Id == recordId && !invalid.Contains(q.Id), ct))
                throw new InvalidOperationException("Kurban belgesi veya tahsilat bağlantısı inceleme gerektiriyor.");
        }
        if(orderPayment is not null && (orderPayment.Order.Status!=CampaignOrderStatus.Open||orderPayment.CreatedBy==actor))
            throw new InvalidOperationException("Sipariş açık olmalı ve ödeme farklı bir yönetici tarafından doğrulanmalıdır.");
        if (await _db.CashflowEntries.AnyAsync(x => x.TenantId == tenantId && x.PaymentAccount == account.Trim() && x.PaymentReference == reference.Trim(), ct))
            throw new InvalidOperationException("Ödeme referansı daha önce kaydedilmiş.");
        var c = await PendingDonationMovementAsync(d, ct);
        await RequireUnpostedAsync(c, confirmedTry, ct);
        if ((orderPayment != null && (orderPayment.Order.DonorId != d.DonorId || orderPayment.Order.Operation.CampaignId != d.CampaignId)) ||
            (d.DonorId.HasValue && d.MemberId.HasValue &&
             !await _db.Donors.AnyAsync(o => o.TenantId == tenantId && o.Id == d.DonorId && o.MemberId == d.MemberId, ct)))
            throw new InvalidOperationException("Bağış ile bekleyen tahsilat hareketi uyuşmuyor. Mutabakat gereklidir.");
        var financeAccount = await ResolvePaymentAccountAsync(tenantId, account, paymentEvidenceId, c.Currency, ct);
        if (!DonationMovement.MatchesAccount(new() { Donation = d, Cash = c, AccountKind = financeAccount.Kind }))
            throw new InvalidOperationException("Ödeme kanalı seçilen finans hesabıyla uyumlu olmalıdır.");
        var actualDate = PaymentDate(c, paymentDate);
        await EnsurePostingAllowedAsync(c, financeAccount.Id, actualDate, ct);
        Campaign? campaign = null;
        if (d.CampaignId is Guid campaignId)
            campaign = await OpenCampaigns(tenantId, actualDate).SingleOrDefaultAsync(x => x.Id == campaignId, ct)
                ?? throw new InvalidOperationException("Kampanya kapalı veya ödeme tarihi için geçerli izin kaydı eksik.");
        if (string.IsNullOrWhiteSpace(sourceCountry) || sourceCountry.Length > 128) throw new InvalidOperationException("Ödeme kaynağı ülkesi zorunludur.");
        var domestic = DonorProfileRules.IsTurkey(sourceCountry);
        if (!domestic)
        {
            if (financeAccount.Kind != FinanceAccountKind.Bank || !foreignNoticeId.HasValue || !await _db.ComplianceRecords.AnyAsync(x => x.TenantId == tenantId && x.Id == foreignNoticeId && x.Kind == ComplianceKind.ForeignAidNotice && x.Status == ComplianceStatus.Completed && x.ReviewOutcome == ReviewOutcome.Verified && x.SubjectReference == d.Code, ct))
                throw new InvalidOperationException("Yurt dışı kaynaklı işlem için banka hesabı ve tamamlanmış ilgili bildirim inceleme kaydı gerekir.");
        }
        var amountTry = d.Currency == CurrencyCode.TRY ? d.Amount : confirmedTry ?? throw new InvalidOperationException("Döviz ödemesi için belgeli TL karşılığı zorunludur.");
        if (amountTry <= 0 || amountTry > 9999999999999999m || decimal.Round(amountTry, 2) != amountTry)
            throw new InvalidOperationException("TL karşılığı geçersiz.");
        decimal netAfter=0;
        if(orderPayment is not null)
        {
            var order=orderPayment.Order;
            var previous=(await _db.CampaignOrderPayments.Where(x=>x.TenantId==tenantId&&x.OrderId==order.Id&&x.DonationId!=d.Id&&x.Donation.Status==DonationStatus.Approved).Select(x=>x.Donation.Amount).ToListAsync(ct)).Sum();
            var refunded=(await _db.CampaignOrderRefunds.Where(x=>x.TenantId==tenantId&&x.Payment.OrderId==order.Id&&x.Status==OrderRefundStatus.Confirmed).Select(x=>x.CashflowEntry.Amount).ToListAsync(ct)).Sum();
            netAfter=previous+d.Amount-refunded;
            if(d.Currency!=order.Currency||netAfter>order.TotalAmount)throw new InvalidOperationException("Sipariş ödeme toplamı geçersiz.");
        }
        try
        {
        c.FinanceAccountId = financeAccount.Id; c.PaymentEvidenceDocumentId = paymentEvidenceId;
        d.Date = actualDate; c.Date = actualDate;
        d.SourceCountry = domestic ? "Türkiye" : sourceCountry.Trim(); d.ForeignAidNoticeId = domestic ? null : foreignNoticeId;
        d.ConfirmedAmountTry = amountTry;
        c.ConfirmedAmountTry = amountTry; c.PaymentAccount = account.Trim(); c.PaymentReference = reference.Trim();
        d.PaymentAccount = account.Trim(); d.PaymentReference = reference.Trim(); d.ConfirmedAtUtc = DateTime.UtcNow; d.ConfirmedByUserId = actor;
        d.Status = DonationStatus.Approved; c.Status = MovementStatus.Approved; c.ConfirmedByUserId = actor; c.ConfirmedAtUtc = DateTime.UtcNow;
        AppendJournal(_db, c, amountTry, d.Restriction == DonationRestriction.Restricted ? LedgerFundType.RestrictedFund : LedgerFundType.UnrestrictedFund, financeAccount.Kind == FinanceAccountKind.Cash);
        if (d.DonorId is { } donorId)
        {
            var donor = await _db.Donors.SingleAsync(x => x.Id == donorId && x.TenantId == tenantId, ct);
            donor.TotalDonatedTry += amountTry; donor.DonationCount++; donor.LastDonationDate = d.Date;
        }
        if (campaign != null) ApplyCampaignIncome(campaign, amountTry, d.FundingMode);
        if (d.ProjectId is { } projectId)
        {
            var project = await _db.ProjectEvents.SingleAsync(x => x.Id == projectId && x.TenantId == tenantId, ct);
            if (d.FundingMode == FundingMode.Fixed) project.FixedRaisedTry = (project.FixedRaisedTry ?? 0) + amountTry;
            else project.FlexibleRaisedTry = (project.FlexibleRaisedTry ?? 0) + amountTry;
            project.Supporters = (project.Supporters ?? 0) + 1;
        }
        if(orderPayment is not null)
        {
            var order=orderPayment.Order;
            order.Status=netAfter==order.TotalAmount?CampaignOrderStatus.Settled:CampaignOrderStatus.Open;
            await ShareFunding.ApplyPaymentAsync(_db,order,actor,DateTime.UtcNow,ct);
            order.Revision=Guid.NewGuid();order.Operation.Revision=Guid.NewGuid();
            OperationOutbox.Append(_db,tenantId,actor,order.Id,order.Revision,OperationEventKind.OrderPaymentConfirmed);
        }
        AuditHelper.Append(_db, _tenant, _user, $"{d.Code} ödeme belgesine dayanılarak onaylandı", "Finans");
        await _db.SaveChangesAsync(ct);await transaction.CommitAsync(ct);
        }
        catch{_db.ChangeTracker.Clear();throw;}
    }

    public async Task ConfirmDuesAsync(Guid id, string account, string reference, decimal? confirmedTry = null, Guid? paymentEvidenceId = null, DateTime? paymentDate = null, CancellationToken ct = default)
    {
        var (tenantId, actor) = await FinanceActorAsync(ct);
        if (string.IsNullOrWhiteSpace(account) || string.IsNullOrWhiteSpace(reference) || account.Length > 256 || reference.Length > 256)
            throw new InvalidOperationException("Hesap ve işlem referansı zorunludur.");
        account = Guid.TryParse(account, out var accountId) ? accountId.ToString() : throw new InvalidOperationException("Finans hesabı seçilmelidir.");
        await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        _db.RefreshFinancialState();
        var c = await _db.CashflowEntries.SingleAsync(x => x.Id == id && x.TenantId == tenantId && x.Category == CashflowCategory.DuesIncome, ct);
        if (c.Direction != FlowDirection.In || c.MemberId is not Guid memberId || c.DonationId.HasValue || c.CashAidId.HasValue)
            throw new InvalidOperationException("Geçerli bekleyen aidat kaydı bulunamadı.");
        await RequireUnpostedAsync(c, confirmedTry, ct);
        if (await MemberService.PendingDues(_db, tenantId, memberId).AnyAsync(x => x.Id != id, ct))
            throw new InvalidOperationException("Birden fazla bekleyen aidat talebi var. Önce mutabakat yapılmalıdır.");
        if (await _db.CashflowEntries.AnyAsync(x => x.TenantId == tenantId && x.PaymentAccount == account.Trim() && x.PaymentReference == reference.Trim(), ct))
            throw new InvalidOperationException("Ödeme referansı daha önce kaydedilmiş.");
        var financeAccount = await ResolvePaymentAccountAsync(tenantId, account, paymentEvidenceId, c.Currency, ct);
        var actualDate = PaymentDate(c, paymentDate);
        await EnsurePostingAllowedAsync(c, financeAccount.Id, actualDate, ct);
        var member = await _db.Members.SingleAsync(x => x.Id == memberId && x.TenantId == tenantId, ct);
        if (member.MembershipStatus != MembershipStatus.Active) throw new InvalidOperationException("Üyelik aktif değil.");
        if (member.DuesStatus == DuesStatus.Paid) throw new InvalidOperationException("Aidat zaten ödenmiş.");
        if (c.Currency != member.Currency || c.Amount != member.AnnualDuesAmount)
            throw new InvalidOperationException("Bekleyen talep ile aidat tutarı veya para birimi uyuşmuyor.");
        var amount = c.Currency == CurrencyCode.TRY ? c.Amount : confirmedTry ?? throw new InvalidOperationException("Belgeli TL karşılığı zorunludur.");
        if (amount <= 0 || amount > 9999999999999999m || decimal.Round(amount, 2) != amount) throw new InvalidOperationException("Geçersiz tutar.");
        c.Date = actualDate; c.Status = MovementStatus.Approved; c.ConfirmedByUserId = actor; c.ConfirmedAtUtc = DateTime.UtcNow; c.PaymentAccount = account.Trim(); c.PaymentReference = reference.Trim(); c.ConfirmedAmountTry = amount;
        c.FinanceAccountId = financeAccount.Id; c.PaymentEvidenceDocumentId = paymentEvidenceId;
        member.DuesStatus = DuesStatus.Paid; member.VotingEligible = true; member.LastPaymentDate = actualDate;
        AppendJournal(_db, c, amount, LedgerFundType.UnrestrictedFund, financeAccount.Kind == FinanceAccountKind.Cash);
        AuditHelper.Append(_db, _tenant, _user, $"{c.Code} aidat mutabakatı tamamlandı", "Finans");
        await _db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    private async Task<CashflowEntry> PendingDonationMovementAsync(Donation donation, CancellationToken ct)
    {
        var movements = await _db.CashflowEntries.Where(c => c.TenantId == donation.TenantId && c.DonationId == donation.Id)
            .OrderBy(c => c.Id).Take(2).ToListAsync(ct);
        if (movements.Count != 1 || !movements[0].MatchesDonation(donation))
            throw new InvalidOperationException("Bağış için tek bir uyumlu bekleyen tahsilat hareketi bulunmalıdır. Mutabakat gereklidir.");
        return movements[0];
    }

    private async Task RequireUnpostedAsync(CashflowEntry c, decimal? confirmedTry, CancellationToken ct)
    {
        if (c.Status != MovementStatus.Pending || c.Amount <= 0 || decimal.Round(c.Amount, 2) != c.Amount ||
            c.Currency == CurrencyCode.TRY && confirmedTry.HasValue && confirmedTry != c.Amount ||
            c.ConfirmedAtUtc.HasValue || c.ConfirmedByUserId.HasValue || c.ConfirmedAmountTry.HasValue ||
            c.PaymentReference != null || c.PaymentAccount != null || c.PaymentEvidenceDocumentId.HasValue ||
            c.FinanceAccountId.HasValue ||
            await _db.LedgerEntries.AnyAsync(x => x.TenantId == c.TenantId && x.CashflowEntryId == c.Id, ct))
            throw new InvalidOperationException("Tutar veya ödeme kayıtları bekleyen hareketle uyuşmuyor. Mutabakat gereklidir.");
    }

    private Task<(Guid Tenant, Guid Actor)> FinanceActorAsync(CancellationToken ct) =>
        PermissionPolicy.FinanceScopeAsync(_db, _tenant, _user, ct);

    public async Task<List<FinanceAccount>> ListAccountsAsync(CancellationToken ct = default)
    {
        var (tenant, _) = await FinanceActorAsync(ct);
        return await _db.FinanceAccounts.AsNoTracking().Include(x => x.Bank).Where(x => x.TenantId == tenant).OrderBy(x => x.Name).ToListAsync(ct);
    }

    public async Task CreateAccountAsync(string name, FinanceAccountKind kind, string institution, string identifier, CurrencyCode currency, CancellationToken ct = default, Guid? bankId = null)
    {
        var (tenant, _) = await FinanceActorAsync(ct);
        if (string.IsNullOrWhiteSpace(name) || name.Length > 150 || !Enum.IsDefined(kind) || !Enum.IsDefined(currency) || institution.Length > 150 || identifier.Length > 150 ||
            kind != FinanceAccountKind.Cash && (string.IsNullOrWhiteSpace(identifier) || kind != FinanceAccountKind.Bank && string.IsNullOrWhiteSpace(institution)))
            throw new InvalidOperationException("Geçerli hesap bilgileri zorunludur.");
        if (await _db.FinanceAccounts.AnyAsync(x => x.TenantId == tenant && x.Name == name.Trim(), ct)) throw new InvalidOperationException("Hesap adı zaten mevcut.");
        if (kind == FinanceAccountKind.Bank)
        {
            // Earlier callers identify the bank by name. Accept only an exact catalog match.
            if (bankId == null && !string.IsNullOrWhiteSpace(institution))
                bankId = await _db.Banks.Where(b => b.Active && b.CountryCode == "TR" && b.Name == institution.Trim()).Select(b => (Guid?)b.Id).SingleOrDefaultAsync(ct);
            if (bankId == null || !await _db.Banks.AnyAsync(b => b.Id == bankId && b.Active, ct))
                throw new InvalidOperationException("Aktif bir banka tanımı seçiniz.");
        }
        _db.FinanceAccounts.Add(new FinanceAccount { TenantId = tenant, Code = $"ACC-{Guid.NewGuid():N}", Name = name.Trim(), Kind = kind,
            BankId = kind == FinanceAccountKind.Bank ? bankId : null, Institution = kind != FinanceAccountKind.Bank && kind != FinanceAccountKind.Cash ? institution.Trim() : null, AccountIdentifier = identifier.Trim(), Currency = currency, Active = true });
        AuditHelper.Append(_db, _tenant, _user, "Finans hesabı kaydedildi", "Finans");
        await _db.SaveChangesAsync(ct);
    }

    private async Task<FinanceAccount> ResolvePaymentAccountAsync(Guid tenant, string account, Guid? evidenceId, CurrencyCode currency, CancellationToken ct)
    {
        if (!Guid.TryParse(account, out var id)) throw new InvalidOperationException("Finans hesabı sicilden seçilmelidir.");
        var result = await _db.FinanceAccounts.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id && x.Active &&
            (x.Kind != FinanceAccountKind.Bank || x.Bank != null && x.Bank.Active), ct)
            ?? throw new InvalidOperationException("Aktif finans hesabı bulunamadı.");
        if (result.Currency != currency) throw new InvalidOperationException("Hesap para birimi işlemle aynı olmalıdır.");
        if (!evidenceId.HasValue || !await _db.EvidenceDocuments.AnyAsync(x => x.TenantId == tenant && x.Id == evidenceId, ct))
            throw new InvalidOperationException("Arşivdeki ödeme belgesi zorunludur.");
        return result;
    }

    public async Task CreateExpenseAsync(string description, decimal amount, CurrencyCode currency, Guid? projectId, Guid evidenceId, CancellationToken ct = default)
    {
        var (tenant, actor) = await FinanceActorAsync(ct);
        if (string.IsNullOrWhiteSpace(description) || description.Length > 500 || amount <= 0 || amount > 9999999999999999m || decimal.Round(amount, 2) != amount || !Enum.IsDefined(currency))
            throw new InvalidOperationException("Geçerli harcama bilgileri zorunludur.");
        if (!await _db.EvidenceDocuments.AnyAsync(x => x.Id == evidenceId && x.TenantId == tenant, ct)) throw new InvalidOperationException("Harcama belgesi arşivde bulunamadı.");
        if (projectId.HasValue && !await _db.ProjectEvents.AnyAsync(x => x.Id == projectId && x.TenantId == tenant, ct)) throw new InvalidOperationException("Proje bulunamadı.");
        _db.CashflowEntries.Add(new CashflowEntry { TenantId = tenant, Code = $"EXP-{Guid.NewGuid():N}", Date = DateTime.UtcNow.Date,
            Description = description.Trim(), Direction = FlowDirection.Out, Category = CashflowCategory.OperatingExpense, Amount = amount, Currency = currency,
            ProjectId = projectId, EvidenceDocumentId = evidenceId, RecordedByUserId = actor, Branch = "Genel Merkez", Status = MovementStatus.Pending });
        AuditHelper.Append(_db, _tenant, _user, "Belgeli harcama inceleme için kaydedildi", "Finans");
        await _db.SaveChangesAsync(ct);
    }
    public async Task ConfirmExpenseAsync(Guid id, string account, string reference, decimal? confirmedTry = null, Guid? paymentEvidenceId = null, DateTime? paymentDate = null, CancellationToken ct = default)
    {
        var (tenant, actor) = await FinanceActorAsync(ct);
        if (string.IsNullOrWhiteSpace(account) || string.IsNullOrWhiteSpace(reference) || account.Length > 256 || reference.Length > 256)
            throw new InvalidOperationException("Hesap ve ödeme referansı zorunludur.");
        account = Guid.TryParse(account, out var accountId) ? accountId.ToString() : throw new InvalidOperationException("Finans hesabı seçilmelidir.");
        await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        _db.RefreshFinancialState();
        var c = await _db.CashflowEntries.SingleAsync(x => x.Id == id && x.TenantId == tenant && x.Direction == FlowDirection.Out, ct);
        var refund=await _db.CampaignOrderRefunds.Include(x=>x.Payment).ThenInclude(x=>x.Donation)
            .Include(x=>x.Payment).ThenInclude(x=>x.Order).ThenInclude(x=>x.Operation).ThenInclude(x=>x.Campaign)
            .SingleOrDefaultAsync(x=>x.TenantId==tenant&&x.CashflowEntryId==id,ct);
        if ((c.Category == CashflowCategory.DonationRefund) != (refund != null))
            throw new InvalidOperationException("İade bağlantısı bulunamadı.");
        if(refund is not null&&refund.Status==OrderRefundStatus.Confirmed&&c.Status==MovementStatus.Approved&&
           c.PaymentAccount==account&&c.PaymentReference==reference.Trim()&&c.PaymentEvidenceDocumentId==paymentEvidenceId&&
           c.Date.Date==(paymentDate??c.Date).Date&&c.ConfirmedAmountTry==(c.Currency==CurrencyCode.TRY?c.Amount:confirmedTry))return;
        await RequireUnpostedAsync(c, confirmedTry, ct);
        if (c.RecordedByUserId is not Guid recorder || recorder == Guid.Empty || recorder == actor ||
            !await _db.EvidenceDocuments.AnyAsync(x => x.TenantId == tenant && x.Id == c.EvidenceDocumentId, ct))
            throw new InvalidOperationException("Harcamanın belgesi ve farklı bir yönetici onayı gerekir.");
        if (c.Category is not (CashflowCategory.OperatingExpense or CashflowCategory.CashAid or CashflowCategory.DonationRefund)
            || c.DonationId.HasValue || c.MemberId.HasValue || (c.Category == CashflowCategory.CashAid) != c.CashAidId.HasValue)
            throw new InvalidOperationException("Gider türü ve bağlantıları uyuşmuyor. Mutabakat gereklidir.");
        CashAid? aid = null;
        if (c.CashAidId is Guid aidId)
        {
            aid = await _db.CashAids.SingleOrDefaultAsync(x => x.Id == aidId && x.TenantId == tenant, ct);
            if (aid?.Status != CashAidStatus.UnderReview || aid.AmountTry != c.Amount || c.Currency != CurrencyCode.TRY ||
                c.ProjectId.HasValue || await _db.CashflowEntries.AnyAsync(x => x.TenantId == tenant && x.CashAidId == aidId && x.Id != id, ct))
                throw new InvalidOperationException("Yardım dosyası ve tekil ödeme hareketi uyuşmuyor. Mutabakat gereklidir.");
        }
        if (await _db.CashflowEntries.AnyAsync(x => x.TenantId == tenant && x.PaymentAccount == account.Trim() && x.PaymentReference == reference.Trim(), ct))
            throw new InvalidOperationException("Ödeme referansı daha önce kaydedilmiş.");
        var financeAccount = await ResolvePaymentAccountAsync(tenant, account, paymentEvidenceId, c.Currency, ct);
        var actualDate = PaymentDate(c, paymentDate);
        await EnsurePostingAllowedAsync(c, financeAccount.Id, actualDate, ct);
        var amount = c.Currency == CurrencyCode.TRY ? c.Amount : confirmedTry ?? throw new InvalidOperationException("Belgeli TL karşılığı zorunludur.");
        if (amount <= 0 || amount > 9999999999999999m || decimal.Round(amount, 2) != amount) throw new InvalidOperationException("Geçersiz tutar.");
        if(refund is not null)
        {
            try{await ConfirmOrderRefundCoreAsync(refund,c,financeAccount,actor,amount,actualDate,account,reference.Trim(),paymentEvidenceId,ct);await _db.SaveChangesAsync(ct);await tx.CommitAsync(ct);}catch{_db.ChangeTracker.Clear();throw;}
            return;
        }
        c.FinanceAccountId = financeAccount.Id; c.PaymentEvidenceDocumentId = paymentEvidenceId;
        c.Date = actualDate; c.Status = MovementStatus.Approved; c.PaymentAccount = account.Trim(); c.PaymentReference = reference.Trim(); c.ConfirmedAmountTry = amount;
        c.ConfirmedByUserId = actor; c.ConfirmedAtUtc = DateTime.UtcNow;
        AppendJournal(_db, c, amount, c.ProjectId.HasValue ? LedgerFundType.RestrictedFund : LedgerFundType.UnrestrictedFund, financeAccount.Kind == FinanceAccountKind.Cash);
        if (aid != null) aid.Status = CashAidStatus.Paid;
        if (c.ProjectId is Guid pid)
        {
            var p = await _db.ProjectEvents.SingleAsync(x => x.Id == pid && x.TenantId == tenant, ct);
            p.SpentTry += amount;
            if (p.BudgetTry > 0) p.ProgressPct = Math.Min(100, (int)Math.Round(p.SpentTry / p.BudgetTry * 100));
        }
        AuditHelper.Append(_db, _tenant, _user, $"{c.Code} belgeli gider mutabakatı tamamlandı", "Finans");
        await _db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    private async Task ConfirmOrderRefundCoreAsync(CampaignOrderRefund refund,CashflowEntry cash,FinanceAccount account,Guid actor,
        decimal amountTry,DateTime date,string accountRef,string reference,Guid? evidence,CancellationToken ct)
    {
        var id=cash.TenantId;
        var donation=refund.Payment.Donation;var order=refund.Payment.Order;var campaign=order.Operation.Campaign;
        if(refund.Status!=OrderRefundStatus.Pending||refund.RequestedBy==actor||donation.Status!=DonationStatus.Approved||
           !donation.ConfirmedAmountTry.HasValue||donation.Currency!=cash.Currency||cash.Currency!=order.Currency||order.Status==CampaignOrderStatus.Cancelled)
            throw new InvalidOperationException("Geçerli onaylı ödeme ve bağımsız iade onayı gerekir.");
        await ShareLifecycle.EnsureRefundableAsync(_db, id, order.Id, ct);
        var originals = await _db.CashflowEntries.AsNoTracking().Where(x => x.TenantId == id && x.DonationId == donation.Id)
            .Take(2).ToListAsync(ct);
        if (originals.Count != 1 || !originals[0].MatchesDonation(donation) || originals[0].FinanceAccountId != account.Id ||
            donation.DonorId != order.DonorId || donation.CampaignId != campaign.Id ||
            !DonationMovement.MatchesAccount(new() { Donation = donation, Cash = originals[0], AccountKind = account.Kind }) ||
            !await _db.EvidenceDocuments.AnyAsync(e => e.TenantId == id && e.Id == originals[0].PaymentEvidenceDocumentId, ct))
            throw new InvalidOperationException("İade için ilk ödemenin hareketi, finans hesabı ve belgesi doğrulanmalıdır.");
        var original = originals[0];
        var earlier=await _db.CampaignOrderRefunds.AsNoTracking().Where(x=>x.TenantId==id&&x.PaymentId==refund.PaymentId&&x.Id!=refund.Id&&x.Status==OrderRefundStatus.Confirmed)
            .Select(x=>new{x.CashflowEntry.Amount,x.ReversedOriginalTry}).ToListAsync(ct);
        var refunded=earlier.Sum(x=>x.Amount);
        if(earlier.Any(x=>!x.ReversedOriginalTry.HasValue))throw new InvalidOperationException("Önceki iade kayıtlarının başlangıç değeri doğrulanmalıdır.");
        var earlierTry=earlier.Sum(x=>x.ReversedOriginalTry??0);
        if(refunded+cash.Amount>donation.Amount)throw new InvalidOperationException("İade onaylı ödeme tutarını aşamaz.");
        var expected=refunded+cash.Amount==donation.Amount?donation.ConfirmedAmountTry.Value-earlierTry:decimal.Round(donation.ConfirmedAmountTry.Value*(cash.Amount/donation.Amount),2);
        if(expected<0||earlierTry+expected>donation.ConfirmedAmountTry)
            throw new InvalidOperationException("İlk ödemenin kayıtlı değeri aşılamaz.");
        var difference=amountTry-expected;
        PostingAccount? fx=null;
        if(difference!=0)
        {
            if(cash.Currency==CurrencyCode.TRY)throw new InvalidOperationException("TL iade tutarı ilk kayıtla eşleşmelidir.");
            fx=await _db.PostingAccounts.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id&&x.Purpose==PostingPurpose.FxDifference,ct)
                ??throw new InvalidOperationException("Belgeli kur farkı için onaylı muhasebe hesap eşlemesi gereklidir.");
        }
        var journal=await _db.LedgerEntries.AsNoTracking().Where(x=>x.TenantId==id&&x.CashflowEntryId==original.Id).ToListAsync(ct);
        if(journal.Count!=2||journal.Sum(x=>x.DebitTry)!=donation.ConfirmedAmountTry||journal.Sum(x=>x.CreditTry)!=donation.ConfirmedAmountTry||
           journal.Count(x=>x.DebitTry>0)!=1||journal.Count(x=>x.CreditTry>0)!=1)
            throw new InvalidOperationException("İlk ödemenin dengeli muhasebe kaydı doğrulanamadı.");
        var donor=await _db.Donors.SingleAsync(x=>x.TenantId==id&&x.Id==order.DonorId,ct);
        var fixedAmount=donation.FundingMode==FundingMode.Fixed?campaign.FixedRaisedTry??0:campaign.FlexibleRaisedTry??0;
        if(donor.TotalDonatedTry<expected||campaign.RaisedTry<expected||fixedAmount<expected)
            throw new InvalidOperationException("Mevcut bakiye ilk ödeme ile tutarlı değil; muhasebe incelemesi gerekir.");
        cash.FinanceAccountId=account.Id;cash.PaymentEvidenceDocumentId=evidence;cash.Date=date;cash.PaymentAccount=accountRef;cash.PaymentReference=reference;
        cash.ConfirmedAmountTry=amountTry;cash.ConfirmedByUserId=actor;cash.ConfirmedAtUtc=DateTime.UtcNow;cash.Status=MovementStatus.Approved;
        foreach(var entry in journal)
        {
            var debit=entry.CreditTry>0?expected:0;var credit=entry.DebitTry>0?amountTry:0;
            if(debit==0&&credit==0)continue;
            _db.LedgerEntries.Add(new LedgerEntry{TenantId=id,CashflowEntryId=cash.Id,Code=$"JRN-{Guid.NewGuid():N}",VoucherNo=cash.Code,Date=date,
                AccountCode=entry.AccountCode,AccountName=entry.AccountName,FundType=entry.FundType,
                DebitTry=debit,CreditTry=credit,DerbisSync=DerbisSyncStatus.ReviewRequired});
        }
        if(fx is not null)
            _db.LedgerEntries.Add(new LedgerEntry{TenantId=id,CashflowEntryId=cash.Id,Code=$"JRN-{Guid.NewGuid():N}",VoucherNo=cash.Code,Date=date,
                AccountCode=fx.AccountCode,AccountName=fx.AccountName,FundType=journal[0].FundType,
                DebitTry=difference>0?difference:0,CreditTry=difference<0?-difference:0,DerbisSync=DerbisSyncStatus.ReviewRequired});
        if (donation.ProjectId is Guid waterErpId && order.WaterProjectId.HasValue)
        {
            var project = await _db.ProjectEvents.SingleAsync(x => x.TenantId == id && x.Id == waterErpId, ct);
            var balance = donation.FundingMode == FundingMode.Fixed ? project.FixedRaisedTry ?? 0 : project.FlexibleRaisedTry ?? 0;
            if (balance < expected) throw new InvalidOperationException("Proje bakiyesi inceleme gerektiriyor.");
            if (donation.FundingMode == FundingMode.Fixed) project.FixedRaisedTry = balance - expected;
            else project.FlexibleRaisedTry = balance - expected;
        }
        donor.TotalDonatedTry-=expected;campaign.RaisedTry-=expected;
        if(donation.FundingMode==FundingMode.Fixed)campaign.FixedRaisedTry=fixedAmount-expected;else campaign.FlexibleRaisedTry=fixedAmount-expected;
        if(campaign.RaisedTry<campaign.TargetTry)campaign.Status=CampaignStatus.Live;
        var orderPaid=(await _db.CampaignOrderPayments.Where(x=>x.TenantId==id&&x.OrderId==order.Id&&x.Donation.Status==DonationStatus.Approved).Select(x=>x.Donation.Amount).ToListAsync(ct)).Sum();
        var priorRefunds=(await _db.CampaignOrderRefunds.Where(x=>x.TenantId==id&&x.Payment.OrderId==order.Id&&x.Status==OrderRefundStatus.Confirmed).Select(x=>x.CashflowEntry.Amount).ToListAsync(ct)).Sum();
        await ShareFunding.ApplyRefundAsync(_db,order,orderPaid-priorRefunds-cash.Amount,actor,DateTime.UtcNow,ct);
        refund.ReversedOriginalTry=expected;refund.Status=OrderRefundStatus.Confirmed;refund.Revision=Guid.NewGuid();order.Status=CampaignOrderStatus.Open;order.Revision=Guid.NewGuid();order.Operation.Revision=Guid.NewGuid();
        OperationOutbox.Append(_db,id,actor,order.Id,order.Revision,OperationEventKind.OrderRefundConfirmed);
        AuditHelper.Append(_db,_tenant,_user,$"{cash.Code} belgeli iade ters kaydı tamamlandı","Finans");
    }

    private static DateTime PaymentDate(CashflowEntry c, DateTime? date)
    {
        var value = (date ?? c.Date).Date;
        if (value.Year < 1900 || value > DateTime.UtcNow.Date) throw new InvalidOperationException("Ödeme tarihi geçersiz.");
        return DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }

    private async Task EnsurePostingAllowedAsync(CashflowEntry c, Guid accountId, DateTime actualDate, CancellationToken ct)
    {
        await AccountingService.EnsureOpenAsync(_db, c.TenantId, actualDate, ct);
        if (await _db.BankStatements.AnyAsync(x => x.TenantId == c.TenantId && x.FinanceAccountId == accountId && x.ReconciledAtUtc.HasValue && x.StartDateUtc <= actualDate && x.EndDateUtc >= actualDate, ct))
            throw new InvalidOperationException("Bu banka ekstre dönemi kapatılmış.");
    }

    internal static void AppendJournal(DernekDbContext db, CashflowEntry c, decimal amountTry, LedgerFundType fund, bool cash)
    {
        // Dahili dengeli kayıt; resmî hesap planı mali müşavir tarafından doğrulanmalıdır.
        var mappings = db.PostingAccounts.AsNoTracking().Where(x => x.TenantId == c.TenantId).ToDictionary(x => x.Purpose);
        var paymentPurpose = cash ? PostingPurpose.Cash : PostingPurpose.Bank;
        var categoryPurpose = c.Direction == FlowDirection.In ? c.Category switch { CashflowCategory.DonationIncome => PostingPurpose.DonationIncome, CashflowCategory.DuesIncome => PostingPurpose.DuesIncome, _ => PostingPurpose.OtherIncome } : c.Category == CashflowCategory.CashAid ? PostingPurpose.AidExpense : PostingPurpose.OtherExpense;
        AddMapped(paymentPurpose, cash ? "CASH" : "BANK", cash ? "Kasa" : "Banka", c.Direction == FlowDirection.In);
        AddMapped(categoryPurpose, c.Direction == FlowDirection.In ? "INCOME" : "EXPENSE", DisplayNames.Of(c.Category), c.Direction == FlowDirection.Out);
        void AddMapped(PostingPurpose purpose, string fallbackCode, string fallbackName, bool debit)
        {
            var mapping = mappings.GetValueOrDefault(purpose);
            Add(mapping?.AccountCode ?? fallbackCode, mapping?.AccountName ?? fallbackName, debit);
        }
        void Add(string account, string label, bool debit) => db.LedgerEntries.Add(new LedgerEntry
        {
            TenantId = c.TenantId, CashflowEntryId = c.Id, Code = $"JRN-{Guid.NewGuid():N}", VoucherNo = c.Code, Date = c.Date,
            AccountCode = account, AccountName = label, FundType = fund, DebitTry = debit ? amountTry : 0, CreditTry = debit ? 0 : amountTry,
            DerbisSync = DerbisSyncStatus.ReviewRequired
        });
    }

    public async Task SetCampaignPermitAsync(Guid campaignId, bool required, string number, DateTime? start, DateTime? end, Guid evidenceId, CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        _db.RefreshFinancialState();
        var (tenant, _) = await PermissionPolicy.FinanceScopeAsync(_db, _tenant, _user, ct, compliance: true);
        var campaign = await _db.Campaigns.SingleAsync(x => x.TenantId == tenant && x.Id == campaignId, ct);
        if (campaign.ClosedAtUtc.HasValue || !await _db.EvidenceDocuments.AnyAsync(x => x.TenantId == tenant && x.Id == evidenceId, ct) ||
            required && (string.IsNullOrWhiteSpace(number) || !start.HasValue || !end.HasValue || end.Value.Date < start.Value.Date))
            throw new InvalidOperationException("Kampanya değerlendirme ve izin kanıtı zorunludur.");
        var operation = await _db.CampaignOperations.SingleOrDefaultAsync(x => x.TenantId == tenant && x.CampaignId == campaignId, ct);
        if (operation is not null)
        {
            if (operation.Status != CampaignOperationStatus.Draft)
                throw new InvalidOperationException("Onaylı kampanyanın izin değerlendirmesi yeniden onay süreci olmadan değiştirilemez.");
            operation.Revision = Guid.NewGuid();
        }
        campaign.RequiresCollectionPermit = required; campaign.PermitNumber = required ? number.Trim() : null;
        campaign.PermitStartUtc = required ? DateTime.SpecifyKind(start!.Value.Date, DateTimeKind.Utc) : null;
        campaign.PermitEndUtc = required ? DateTime.SpecifyKind(end!.Value.Date, DateTimeKind.Utc) : null;
        campaign.PermitEvidenceId = evidenceId;
        AuditHelper.Append(_db, _tenant, _user, $"{campaign.Code} izin değerlendirmesi kaydedildi", "Kampanyalar");
        try { await _db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch { _db.ChangeTracker.Clear(); throw; }
    }
    public async Task CloseCampaignAsync(Guid campaignId, Guid evidenceId, CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        _db.RefreshFinancialState();
        var (tenant, _) = await FinanceActorAsync(ct);
        var campaign = await _db.Campaigns.SingleAsync(x => x.TenantId == tenant && x.Id == campaignId, ct);
        if (campaign.ClosedAtUtc.HasValue || !await _db.EvidenceDocuments.AnyAsync(x => x.TenantId == tenant && x.Id == evidenceId, ct) ||
            await _db.Donations.AnyAsync(x => x.TenantId == tenant && x.CampaignId == campaignId && x.Status == DonationStatus.PendingReconciliation, ct))
            throw new InvalidOperationException("Kapanış kanıtı ve tüm ödeme mutabakatlarının tamamlanması gerekir.");
        if (await _db.CampaignOperations.AnyAsync(x => x.TenantId == tenant && x.CampaignId == campaignId, ct))
            throw new InvalidOperationException("Operasyon kampanyasını kendi yönetim ekranından kapatınız.");
        campaign.ClosedAtUtc = DateTime.UtcNow; campaign.CloseoutEvidenceId = evidenceId;
        AuditHelper.Append(_db, _tenant, _user, $"{campaign.Code} kampanya dönemi kapatıldı", "Kampanyalar");
        try { await _db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch { _db.ChangeTracker.Clear(); throw; }
    }

    public Task BoostCampaignAsync(Guid campaignId, decimal amountTry, FundingMode mode, Guid donorId,
        DonationChannel channel = DonationChannel.BankTransfer, CancellationToken ct = default, Guid? commandId = null) =>
        AddDonationAsync(new NewDonationDto("", "", amountTry, CurrencyCode.TRY,
            DonationRestriction.Restricted, mode, donorId, campaignId, channel, CommandId: commandId), ct);

    public async Task<TenantDashboard> GetDashboardAsync(CancellationToken ct = default)
    {
        var db = _db;
        var (tenantId, _) = await PermissionPolicy.FinanceScopeAsync(db, _tenant, _user, ct);
        var members = await db.Members.AsNoTracking().Where(m => m.TenantId == tenantId && m.MembershipStatus == MembershipStatus.Active).Select(m => new { m.DuesStatus, m.VotingEligible }).ToListAsync(ct);
        var dues = DuesComplianceSummary.From(members.Select(m => (m.DuesStatus, m.VotingEligible)));
        var cash = await SummarizeAsync(tenantId, CurrencyCode.TRY, ct);

        // Sahaya bağlanan eski belgenin hisseleri siparişte bir kez sayılır.
        var invalidRecords = QurbaniIssue.InvalidIds(db, tenantId);
        var direct = await db.QurbaniRecords.AsNoTracking().Where(q => q.TenantId == tenantId && !invalidRecords.Contains(q.Id) &&
            !db.CampaignOrderPayments.Any(p => p.TenantId == tenantId && p.Donation.QurbaniRecordId == q.Id))
            .SumAsync(q => (long)q.Shares, ct);
        var ordered = await db.CampaignOrderLines.AsNoTracking().Where(l => l.TenantId == tenantId &&
            l.Order.Operation.AidKind == CampaignAidKind.Qurbani && l.Order.Status != CampaignOrderStatus.Cancelled)
            .SumAsync(l => (long)l.Quantity, ct);
        return new TenantDashboard(
            members.Count, dues,
            cash.TotalIn, cash.TotalOut, cash.Net,
            await db.CashflowEntries.CountAsync(c => c.TenantId == tenantId && c.Status == MovementStatus.Pending, ct),
            await db.CashAids.AsNoTracking().CountAsync(a => a.TenantId == tenantId && a.Status == CashAidStatus.PendingApproval, ct),
            await db.InKindInventory.AsNoTracking().CountAsync(i => i.TenantId == tenantId && i.Status == InventoryStatus.CriticalStock, ct),
            direct + ordered,
            await db.Campaigns.AsNoTracking().CountAsync(c => c.TenantId == tenantId && c.Status == CampaignStatus.Live && c.ClosedAtUtc == null, ct),
            cash.ReviewIds.Count);
    }
}
