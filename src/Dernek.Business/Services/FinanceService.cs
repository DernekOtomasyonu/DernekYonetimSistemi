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
    Task CreateAccountAsync(string name, FinanceAccountKind kind, string institution, string identifier, CurrencyCode currency, CancellationToken ct = default);
    Task<List<CashflowEntry>> ListCashflowAsync(CancellationToken ct = default);
    Task ConfirmOtherIncomeAsync(Guid id, string account, string reference, decimal? confirmedTry = null, Guid? paymentEvidenceId = null, DateTime? paymentDate = null, CancellationToken ct = default);
    Task ConfirmDonationAsync(Guid id, string account, string reference, decimal? confirmedTry = null, Guid? paymentEvidenceId = null, string? sourceCountry = null, Guid? foreignNoticeId = null, DateTime? paymentDate = null, CancellationToken ct = default);
    Task CreateExpenseAsync(string description, decimal amount, CurrencyCode currency, Guid? projectId, Guid evidenceId, CancellationToken ct = default);
    Task ConfirmExpenseAsync(Guid id, string account, string reference, decimal? confirmedTry = null, Guid? paymentEvidenceId = null, DateTime? paymentDate = null, CancellationToken ct = default);
    Task ConfirmDuesAsync(Guid id, string account, string reference, decimal? confirmedTry = null, Guid? paymentEvidenceId = null, DateTime? paymentDate = null, CancellationToken ct = default);
    Task<CashflowSummary> CashflowSummaryAsync(CurrencyCode target, CancellationToken ct = default);
    Task<List<Donation>> ListDonationsAsync(CancellationToken ct = default);
    Task SetCampaignPermitAsync(Guid campaignId, bool required, string number, DateTime? start, DateTime? end, Guid evidenceId, CancellationToken ct = default);
    Task CloseCampaignAsync(Guid campaignId, Guid evidenceId, CancellationToken ct = default);
    Task<List<Campaign>> ListCampaignsAsync(CancellationToken ct = default);
    Task AddDonationAsync(NewDonationDto dto, CancellationToken ct = default);
    Task AddMemberDonationAsync(Guid memberId, NewDonationDto dto, CancellationToken ct = default);
    Task BoostCampaignAsync(Guid campaignId, decimal amountTry, FundingMode mode, Guid donorId, DonationChannel channel = DonationChannel.BankTransfer, CancellationToken ct = default);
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
        await PermissionPolicy.EnsureConfiguredAsync(_db,_tenant.TenantId,_user.UserId,PermissionArea.Finance,ct);
        var db = _db;
        var tenantId = _tenant.TenantId ?? throw new InvalidOperationException("Dernek seçilmelidir.");
        return await db.CashflowEntries.AsNoTracking().Where(c => c.TenantId == tenantId).OrderByDescending(c => c.Date).ToListAsync(ct);
    }

    public async Task ConfirmOtherIncomeAsync(Guid id, string account, string reference, decimal? confirmedTry = null, Guid? paymentEvidenceId = null, DateTime? paymentDate = null, CancellationToken ct = default)
    {
        var (tenant, actor) = await FinanceActorAsync(ct);
        account = Guid.TryParse(account, out var accountId) ? accountId.ToString() : throw new InvalidOperationException("Finans hesabı seçilmelidir.");
        if (string.IsNullOrWhiteSpace(reference) || reference.Length > 256) throw new InvalidOperationException("Ödeme referansı zorunludur.");
        await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var c = await _db.CashflowEntries.SingleAsync(x => x.Id == id && x.TenantId == tenant && x.Direction == FlowDirection.In, ct);
        if (c.Status != MovementStatus.Pending || c.DonationId.HasValue || c.MemberId.HasValue) throw new InvalidOperationException("Geçerli bekleyen genel gelir bulunamadı.");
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

    public async Task<CashflowSummary> CashflowSummaryAsync(CurrencyCode target, CancellationToken ct = default)
    {
        var entries = await ListCashflowAsync(ct);
        decimal tin = 0, tout = 0;
        foreach (var e in entries.Where(e => e.Status == MovementStatus.Approved))
        {
            var v = target == CurrencyCode.TRY && e.ConfirmedAmountTry.HasValue ? e.ConfirmedAmountTry.Value : ErpLogic.ConvertCurrency(e.Amount, e.Currency, target);
            if (e.Direction == FlowDirection.In) tin += v; else tout += v;
        }
        return new CashflowSummary(tin, tout, tin - tout);
    }

    public async Task<List<Donation>> ListDonationsAsync(CancellationToken ct = default)
    {
        await PermissionPolicy.EnsureConfiguredAsync(_db,_tenant.TenantId,_user.UserId,PermissionArea.Finance,ct);
        var db = _db;
        var tenantId = _tenant.TenantId ?? throw new InvalidOperationException("Dernek seçilmelidir.");
        return await db.Donations.AsNoTracking().Where(d => d.TenantId == tenantId).OrderByDescending(d => d.Date).ThenByDescending(d => d.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task<List<Campaign>> ListCampaignsAsync(CancellationToken ct = default)
    {
        var db = _db;
        return await db.Campaigns.AsNoTracking().OrderByDescending(c => c.IsFeatured).ThenBy(c => c.DaysLeft).ToListAsync(ct);
    }

    public async Task AddDonationAsync(NewDonationDto dto, CancellationToken ct = default)
    {
        await PermissionPolicy.EnsureConfiguredAsync(_db,_tenant.TenantId,_user.UserId,PermissionArea.Finance,ct);
        await AddDonationCoreAsync(_db, dto, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task AddMemberDonationAsync(Guid memberId, NewDonationDto dto, CancellationToken ct = default)
    {
        var tenantId = _tenant.TenantId ?? throw new InvalidOperationException("Dernek seçilmelidir.");
        var authorized = _user.UserId.HasValue && await _db.Users.AnyAsync(u => u.Id == _user.UserId && u.TenantId == tenantId && u.MemberId == memberId, ct);
        if (!authorized) throw new UnauthorizedAccessException("Kendi üye kaydınızla bağış yapabilirsiniz.");
        var member = await _db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.Id == memberId && m.TenantId == tenantId && m.MembershipStatus == MembershipStatus.Active, ct)
            ?? throw new InvalidOperationException("Üye kaydı bulunamadı.");
        await AddDonationCoreAsync(_db, dto with { DonorName = member.FullName, DonorId = null, Channel = DonationChannel.OnlinePos }, ct, memberId: memberId);
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>Bağış, sicil, makbuz, nakit hareketi ve fon tutarları tek SaveChanges işleminde kaydedilir.</summary>
    internal async Task<Donation> AddDonationCoreAsync(DernekDbContext db, NewDonationDto dto, CancellationToken ct = default,
        string? country = null, string? region = null, Guid? projectId = null, Guid? qurbaniRecordId = null, Guid? memberId = null)
    {
        var tenantId = _tenant.TenantId ?? throw new InvalidOperationException("Dernek seçilmelidir.");
        if (dto.Amount <= 0 || dto.Amount > 9999999999999999m || decimal.Round(dto.Amount, 2) != dto.Amount) throw new InvalidOperationException("Geçerli bir bağış tutarı giriniz.");
        if (!Enum.IsDefined(dto.Currency) || !Enum.IsDefined(dto.FundingMode) || !Enum.IsDefined(dto.Restriction) || !Enum.IsDefined(dto.Channel))
            throw new InvalidOperationException("Geçersiz bağış bilgisi.");

        // Resolve identities by tenant and ID. Legacy callers may supply a name, but never a mismatched ID.
        Donor? donor;
        if (dto.DonorId is { } donorId)
        {
            donor = await db.Donors.FirstOrDefaultAsync(d => d.Id == donorId && d.TenantId == tenantId, ct)
                ?? throw new InvalidOperationException("Seçilen bağışçı bu dernekte bulunamadı.");
        }
        else
        {
            var name = dto.DonorName.Trim();
            if (string.IsNullOrWhiteSpace(name) || name.Length > 256) throw new InvalidOperationException("Bağışçı adı zorunludur.");
            var candidates = db.Donors.Where(d => d.TenantId == tenantId);
            var matches = await (memberId.HasValue ? candidates.Where(d => d.MemberId == memberId) : candidates.Where(d => d.Name == name)).Take(2).ToListAsync(ct);
            if (matches.Count > 1) throw new InvalidOperationException("Aynı adlı bağışçılar var; sicilden bir kayıt seçiniz.");
            donor = matches.SingleOrDefault();
            if (donor is null)
            {
                donor = new Donor { TenantId = tenantId, Code = await CodeHelper.NextAsync(db.Donors, "BGC", 300, ct), Name = name,
                    Type = "Bireysel", Tier = "Tek Seferlik", ConsentKvkk = false, MemberId = memberId, RegisteredByName = _user.UserName, RegisteredByUserId = _user.UserId };
                if (memberId is { } mid)
                {
                    var member = await db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.TenantId == tenantId && m.Id == mid, ct)
                        ?? throw new InvalidOperationException("Üye kaydı bulunamadı.");
                    var identity = DonorProfileRules.NormalizeIdentity(member.TcOrTaxId);
                    var type = DonorProfileRules.TypeOf(member);
                    // Previously recorded donor identity is matched only on verified member ID or a unique exact identity.
                    if (DonorProfileRules.IsDomesticIdentityValid(identity, type))
                    {
                        var directMatches = await candidates.Where(d => d.IdentityNumber == identity && d.Type == type).Take(2).ToListAsync(ct);
                        if (directMatches.Count > 1 || (directMatches.Count == 1 && (directMatches[0].MemberId.HasValue || directMatches[0].Name != member.FullName)))
                            throw new InvalidOperationException("Bağışçı sicilinde kimlik eşleşmesi kontrol edilmelidir.");
                        if (directMatches.Count == 1) donor = directMatches[0];
                        else donor.IdentityNumber = identity;
                    }
                    if (db.Entry(donor).State == EntityState.Detached)
                    {
                        donor.Type = type;
                        donor.ContactPhone = DonorProfileRules.IsPhoneValid(member.Phone) ? member.Phone : null;
                        donor.ContactEmail = string.IsNullOrWhiteSpace(member.Email) ? null : member.Email;
                        donor.City = member.City; donor.District = member.District;
                        donor.Country = await db.Branches.Where(b => b.TenantId == tenantId && b.Name == member.Branch).Select(b => b.Country).FirstOrDefaultAsync(ct);
                    }
                }
                // Do not add a new donor until the remaining input is validated.
            }
        }
        if (Donor.IsLegacyPlaceholder(donor.Name)) throw new InvalidOperationException("Gerçek bir bağışçı sicili seçiniz.");
        Campaign? campaign = null;
        if (dto.CampaignId is { } campaignId)
            campaign = await db.Campaigns.FirstOrDefaultAsync(c => c.Id == campaignId && c.TenantId == tenantId, ct)
                ?? throw new InvalidOperationException("Seçilen kampanya bulunamadı.");
        else if (projectId is null && qurbaniRecordId is null)
        {
            var matches = await db.Campaigns.Where(c => c.TenantId == tenantId && c.Title == dto.Campaign).Take(2).ToListAsync(ct);
            if (matches.Count > 1) throw new InvalidOperationException("Kampanyayı sicilden seçiniz.");
            campaign = matches.SingleOrDefault();
        }

        if (campaign is not null && (campaign.ClosedAtUtc.HasValue || campaign.RequiresCollectionPermit == true &&
            (!campaign.PermitEvidenceId.HasValue || campaign.PermitStartUtc > DateTime.UtcNow.Date || campaign.PermitEndUtc < DateTime.UtcNow.Date)))
            throw new InvalidOperationException("Kampanya kapalı veya geçerli yardım toplama izin kaydı eksik.");
        var purpose = campaign?.Title ?? dto.Campaign.Trim();
        var v = ErpLogic.ValidateDonation(dto.Amount, donor.Name, purpose);
        if (!v.Valid || purpose.Length > 256) throw new InvalidOperationException(v.Error ?? "Geçersiz bağış amacı.");
        var today = DateTime.UtcNow.Date;
        var receiptNo = $"TXN-{today.Year}-{Guid.NewGuid():N}"[..29].ToUpperInvariant();
        var donation = new Donation
        {
            TenantId = tenantId, Code = await CodeHelper.NextAsync(db.Donations, "DON", 8804, ct),
            DonorId = donor.Id, DonorName = donor.Name, DonorType = donor.Type, Campaign = purpose,
            ProjectId = projectId, CampaignId = campaign?.Id, QurbaniRecordId = qurbaniRecordId, MemberId = memberId ?? donor.MemberId,
            RecordedByUserId = _user.UserId, RecordedByName = _user.UserName,
            Channel = dto.Channel, Restriction = dto.Restriction, FundingMode = dto.FundingMode, Country = country ?? campaign?.Country ?? "Türkiye", Region = region ?? campaign?.Region,
            Amount = dto.Amount, Currency = dto.Currency, Date = today, ReceiptNo = receiptNo, Status = DonationStatus.PendingReconciliation
        };
        var branch = await db.Branches.Where(b => b.TenantId == tenantId).OrderBy(b => b.Type == BranchType.Headquarters ? 0 : 1).FirstOrDefaultAsync(ct);
        var cashflow = new CashflowEntry
        {
            TenantId = tenantId, DonationId = donation.Id, Code = await CodeHelper.NextAsync(db.CashflowEntries, "NKT", 509, ct), Date = today,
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

    public async Task ConfirmDonationAsync(Guid id, string account, string reference, decimal? confirmedTry = null, Guid? paymentEvidenceId = null, string? sourceCountry = null, Guid? foreignNoticeId = null, DateTime? paymentDate = null, CancellationToken ct = default)
    {
        var tenantId = _tenant.TenantId ?? throw new InvalidOperationException("Dernek seçilmelidir.");
        var actor = _user.UserId ?? throw new UnauthorizedAccessException("Yetkili oturum gereklidir.");
        if (!await _db.Users.AnyAsync(u => u.Id == actor && u.IsActive && (u.Role == UserRole.PlatformAdmin || (u.Role == UserRole.TenantAdmin && u.TenantId == tenantId)), ct))
            throw new UnauthorizedAccessException("Finans onayı için yönetici yetkisi gereklidir.");
        await PermissionPolicy.EnsureAsync(_db,tenantId,actor,PermissionArea.Finance,ct);
        if (string.IsNullOrWhiteSpace(account) || string.IsNullOrWhiteSpace(reference) || account.Length > 256 || reference.Length > 256)
            throw new InvalidOperationException("Ödeme hesabı ve doğrulanmış işlem/dekont referansı zorunludur.");
        account = Guid.TryParse(account, out var accountId) ? accountId.ToString() : throw new InvalidOperationException("Finans hesabı seçilmelidir.");
        await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var d = await _db.Donations.SingleAsync(x => x.Id == id && x.TenantId == tenantId, ct);
        if (d.Status == DonationStatus.Approved) throw new InvalidOperationException("Bu bağış zaten onaylanmış.");
        if (await _db.CashflowEntries.AnyAsync(x => x.TenantId == tenantId && x.PaymentAccount == account.Trim() && x.PaymentReference == reference.Trim(), ct))
            throw new InvalidOperationException("Ödeme referansı daha önce kaydedilmiş.");
        var c = await _db.CashflowEntries.SingleAsync(x => x.DonationId == id && x.TenantId == tenantId, ct);
        var financeAccount = await ResolvePaymentAccountAsync(tenantId, account, paymentEvidenceId, c.Currency, ct);
        var actualDate = PaymentDate(c, paymentDate);
        await EnsurePostingAllowedAsync(c, financeAccount.Id, actualDate, ct);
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
        if (d.CampaignId is { } campaignId)
        {
            var campaign = await _db.Campaigns.SingleAsync(x => x.Id == campaignId && x.TenantId == tenantId, ct);
            campaign.RaisedTry += amountTry; campaign.Supporters++;
            if (d.FundingMode == FundingMode.Fixed) campaign.FixedRaisedTry = (campaign.FixedRaisedTry ?? 0) + amountTry;
            else campaign.FlexibleRaisedTry = (campaign.FlexibleRaisedTry ?? 0) + amountTry;
            if (campaign.RaisedTry >= campaign.TargetTry) campaign.Status = CampaignStatus.GoalReached;
        }
        if (d.ProjectId is { } projectId)
        {
            var project = await _db.ProjectEvents.SingleAsync(x => x.Id == projectId && x.TenantId == tenantId, ct);
            if (d.FundingMode == FundingMode.Fixed) project.FixedRaisedTry = (project.FixedRaisedTry ?? 0) + amountTry;
            else project.FlexibleRaisedTry = (project.FlexibleRaisedTry ?? 0) + amountTry;
            project.Supporters = (project.Supporters ?? 0) + 1;
        }
        AuditHelper.Append(_db, _tenant, _user, $"{d.Code} ödeme belgesine dayanılarak onaylandı", "Finans");
        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task ConfirmDuesAsync(Guid id, string account, string reference, decimal? confirmedTry = null, Guid? paymentEvidenceId = null, DateTime? paymentDate = null, CancellationToken ct = default)
    {
        var tenantId = _tenant.TenantId ?? throw new InvalidOperationException("Dernek seçilmelidir.");
        var actor = _user.UserId ?? throw new UnauthorizedAccessException();
        if (!await _db.Users.AnyAsync(u => u.Id == actor && u.IsActive && (u.Role == UserRole.PlatformAdmin || (u.Role == UserRole.TenantAdmin && u.TenantId == tenantId)), ct)) throw new UnauthorizedAccessException();
        await PermissionPolicy.EnsureAsync(_db,tenantId,actor,PermissionArea.Finance,ct);
        if (string.IsNullOrWhiteSpace(account) || string.IsNullOrWhiteSpace(reference) || account.Length > 256 || reference.Length > 256)
            throw new InvalidOperationException("Hesap ve işlem referansı zorunludur.");
        account = Guid.TryParse(account, out var accountId) ? accountId.ToString() : throw new InvalidOperationException("Finans hesabı seçilmelidir.");
        await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var c = await _db.CashflowEntries.SingleAsync(x => x.Id == id && x.TenantId == tenantId && x.Category == CashflowCategory.DuesIncome, ct);
        if (c.Status == MovementStatus.Approved || c.MemberId is not Guid memberId) throw new InvalidOperationException("Geçerli bekleyen aidat kaydı bulunamadı.");
        if (await _db.CashflowEntries.AnyAsync(x => x.TenantId == tenantId && x.PaymentAccount == account.Trim() && x.PaymentReference == reference.Trim(), ct))
            throw new InvalidOperationException("Ödeme referansı daha önce kaydedilmiş.");
        var financeAccount = await ResolvePaymentAccountAsync(tenantId, account, paymentEvidenceId, c.Currency, ct);
        var actualDate = PaymentDate(c, paymentDate);
        await EnsurePostingAllowedAsync(c, financeAccount.Id, actualDate, ct);
        var member = await _db.Members.SingleAsync(x => x.Id == memberId && x.TenantId == tenantId, ct);
        if (member.MembershipStatus != MembershipStatus.Active) throw new InvalidOperationException("Üyelik aktif değil.");
        if (member.DuesStatus == DuesStatus.Paid) throw new InvalidOperationException("Aidat zaten ödenmiş.");
        var amount = c.Currency == CurrencyCode.TRY ? c.Amount : confirmedTry ?? throw new InvalidOperationException("Belgeli TL karşılığı zorunludur.");
        if (amount <= 0 || amount > 9999999999999999m || decimal.Round(amount, 2) != amount) throw new InvalidOperationException("Geçersiz tutar.");
        c.Date = actualDate; c.Status = MovementStatus.Approved; c.ConfirmedByUserId = actor; c.ConfirmedAtUtc = DateTime.UtcNow; c.PaymentAccount = account.Trim(); c.PaymentReference = reference.Trim(); c.ConfirmedAmountTry = amount;
        c.FinanceAccountId = financeAccount.Id; c.PaymentEvidenceDocumentId = paymentEvidenceId;
        member.DuesStatus = DuesStatus.Paid; member.VotingEligible = true; member.LastPaymentDate = actualDate;
        AppendJournal(_db, c, amount, LedgerFundType.UnrestrictedFund, financeAccount.Kind == FinanceAccountKind.Cash);
        AuditHelper.Append(_db, _tenant, _user, $"{c.Code} aidat mutabakatı tamamlandı", "Finans");
        await _db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    private async Task<(Guid Tenant, Guid Actor)> FinanceActorAsync(CancellationToken ct)
    {
        var tenantId = _tenant.TenantId ?? throw new InvalidOperationException("Dernek seçilmelidir.");
        var actor = _user.UserId ?? throw new UnauthorizedAccessException();
        if (!await _db.Users.AnyAsync(u => u.Id == actor && u.IsActive && (u.Role == UserRole.PlatformAdmin || (u.Role == UserRole.TenantAdmin && u.TenantId == tenantId)), ct))
            throw new UnauthorizedAccessException("Finans yetkisi gereklidir.");
        await PermissionPolicy.EnsureAsync(_db,tenantId,actor,PermissionArea.Finance,ct);
        return (tenantId, actor);
    }
    public async Task<List<FinanceAccount>> ListAccountsAsync(CancellationToken ct = default)
    {
        var (tenant, _) = await FinanceActorAsync(ct);
        return await _db.FinanceAccounts.AsNoTracking().Where(x => x.TenantId == tenant).OrderBy(x => x.Name).ToListAsync(ct);
    }

    public async Task CreateAccountAsync(string name, FinanceAccountKind kind, string institution, string identifier, CurrencyCode currency, CancellationToken ct = default)
    {
        var (tenant, _) = await FinanceActorAsync(ct);
        if (string.IsNullOrWhiteSpace(name) || name.Length > 150 || !Enum.IsDefined(kind) || !Enum.IsDefined(currency) || institution.Length > 150 || identifier.Length > 150 ||
            kind != FinanceAccountKind.Cash && (string.IsNullOrWhiteSpace(institution) || string.IsNullOrWhiteSpace(identifier)))
            throw new InvalidOperationException("Geçerli hesap bilgileri zorunludur.");
        if (await _db.FinanceAccounts.AnyAsync(x => x.TenantId == tenant && x.Name == name.Trim(), ct)) throw new InvalidOperationException("Hesap adı zaten mevcut.");
        _db.FinanceAccounts.Add(new FinanceAccount { TenantId = tenant, Code = $"ACC-{Guid.NewGuid():N}", Name = name.Trim(), Kind = kind,
            Institution = institution.Trim(), AccountIdentifier = identifier.Trim(), Currency = currency, Active = true });
        AuditHelper.Append(_db, _tenant, _user, "Finans hesabı kaydedildi", "Finans");
        await _db.SaveChangesAsync(ct);
    }

    private async Task<FinanceAccount> ResolvePaymentAccountAsync(Guid tenant, string account, Guid? evidenceId, CurrencyCode currency, CancellationToken ct)
    {
        if (!Guid.TryParse(account, out var id)) throw new InvalidOperationException("Finans hesabı sicilden seçilmelidir.");
        var result = await _db.FinanceAccounts.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Id == id && x.Active, ct)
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
        var c = await _db.CashflowEntries.SingleAsync(x => x.Id == id && x.TenantId == tenant && x.Direction == FlowDirection.Out, ct);
        if (c.Status != MovementStatus.Pending || !c.EvidenceDocumentId.HasValue || c.RecordedByUserId == actor)
            throw new InvalidOperationException("Harcamanın belgesi ve farklı bir yönetici onayı gerekir.");
        if (await _db.CashflowEntries.AnyAsync(x => x.TenantId == tenant && x.PaymentAccount == account.Trim() && x.PaymentReference == reference.Trim(), ct))
            throw new InvalidOperationException("Ödeme referansı daha önce kaydedilmiş.");
        var financeAccount = await ResolvePaymentAccountAsync(tenant, account, paymentEvidenceId, c.Currency, ct);
        var actualDate = PaymentDate(c, paymentDate);
        await EnsurePostingAllowedAsync(c, financeAccount.Id, actualDate, ct);
        var amount = c.Currency == CurrencyCode.TRY ? c.Amount : confirmedTry ?? throw new InvalidOperationException("Belgeli TL karşılığı zorunludur.");
        if (amount <= 0 || amount > 9999999999999999m || decimal.Round(amount, 2) != amount) throw new InvalidOperationException("Geçersiz tutar.");
        c.FinanceAccountId = financeAccount.Id; c.PaymentEvidenceDocumentId = paymentEvidenceId;
        c.Date = actualDate; c.Status = MovementStatus.Approved; c.PaymentAccount = account.Trim(); c.PaymentReference = reference.Trim(); c.ConfirmedAmountTry = amount;
        c.ConfirmedByUserId = actor; c.ConfirmedAtUtc = DateTime.UtcNow;
        AppendJournal(_db, c, amount, c.ProjectId.HasValue ? LedgerFundType.RestrictedFund : LedgerFundType.UnrestrictedFund, financeAccount.Kind == FinanceAccountKind.Cash);
        if (c.CashAidId is Guid aidId)
        {
            var aid = await _db.CashAids.SingleAsync(x => x.Id == aidId && x.TenantId == tenant, ct);
            aid.Status = CashAidStatus.Paid;
        }
        if (c.ProjectId is Guid pid)
        {
            var p = await _db.ProjectEvents.SingleAsync(x => x.Id == pid && x.TenantId == tenant, ct);
            p.SpentTry += amount;
            if (p.BudgetTry > 0) p.ProgressPct = Math.Min(100, (int)Math.Round(p.SpentTry / p.BudgetTry * 100));
        }
        AuditHelper.Append(_db, _tenant, _user, $"{c.Code} belgeli gider mutabakatı tamamlandı", "Finans");
        await _db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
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
        var (tenant, _) = await FinanceActorAsync(ct);
        var campaign = await _db.Campaigns.SingleAsync(x => x.TenantId == tenant && x.Id == campaignId, ct);
        if (campaign.ClosedAtUtc.HasValue || !await _db.EvidenceDocuments.AnyAsync(x => x.TenantId == tenant && x.Id == evidenceId, ct) ||
            required && (string.IsNullOrWhiteSpace(number) || !start.HasValue || !end.HasValue || end.Value.Date < start.Value.Date))
            throw new InvalidOperationException("Kampanya değerlendirme ve izin kanıtı zorunludur.");
        campaign.RequiresCollectionPermit = required; campaign.PermitNumber = required ? number.Trim() : null;
        campaign.PermitStartUtc = required ? DateTime.SpecifyKind(start!.Value.Date, DateTimeKind.Utc) : null;
        campaign.PermitEndUtc = required ? DateTime.SpecifyKind(end!.Value.Date, DateTimeKind.Utc) : null;
        campaign.PermitEvidenceId = evidenceId;
        AuditHelper.Append(_db, _tenant, _user, $"{campaign.Code} izin değerlendirmesi kaydedildi", "Kampanyalar");
        await _db.SaveChangesAsync(ct);
    }
    public async Task CloseCampaignAsync(Guid campaignId, Guid evidenceId, CancellationToken ct = default)
    {
        var (tenant, _) = await FinanceActorAsync(ct);
        var campaign = await _db.Campaigns.SingleAsync(x => x.TenantId == tenant && x.Id == campaignId, ct);
        if (campaign.ClosedAtUtc.HasValue || !await _db.EvidenceDocuments.AnyAsync(x => x.TenantId == tenant && x.Id == evidenceId, ct) ||
            await _db.Donations.AnyAsync(x => x.TenantId == tenant && x.CampaignId == campaignId && x.Status == DonationStatus.PendingReconciliation, ct))
            throw new InvalidOperationException("Kapanış kanıtı ve tüm ödeme mutabakatlarının tamamlanması gerekir.");
        campaign.ClosedAtUtc = DateTime.UtcNow; campaign.CloseoutEvidenceId = evidenceId;
        AuditHelper.Append(_db, _tenant, _user, $"{campaign.Code} kampanya dönemi kapatıldı", "Kampanyalar");
        await _db.SaveChangesAsync(ct);
    }

    public async Task BoostCampaignAsync(Guid campaignId, decimal amountTry, FundingMode mode, Guid donorId, DonationChannel channel = DonationChannel.BankTransfer, CancellationToken ct = default)
    {
        await PermissionPolicy.EnsureConfiguredAsync(_db,_tenant.TenantId,_user.UserId,PermissionArea.Finance,ct);
        var tenantId = _tenant.TenantId ?? throw new InvalidOperationException("Dernek seçilmelidir.");
        var campaign = await _db.Campaigns.FirstOrDefaultAsync(c => c.Id == campaignId && c.TenantId == tenantId, ct)
            ?? throw new InvalidOperationException("Kampanya bulunamadı.");
        await AddDonationCoreAsync(_db, new NewDonationDto("", campaign.Title, amountTry, CurrencyCode.TRY,
            DonationRestriction.Restricted, mode, donorId, campaign.Id, channel), ct, campaign.Country, campaign.Region);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<TenantDashboard> GetDashboardAsync(CancellationToken ct = default)
    {
        var db = _db;
        var members = await db.Members.AsNoTracking().Where(m => m.MembershipStatus == MembershipStatus.Active).Select(m => new { m.DuesStatus, m.VotingEligible }).ToListAsync(ct);
        var paid = members.Count(m => m.DuesStatus == DuesStatus.Paid);
        var dues = new DuesComplianceSummary(members.Count, paid, members.Count(m => m.DuesStatus == DuesStatus.Overdue), members.Count(m => m.DuesStatus == DuesStatus.Pending),
            members.Count == 0 ? 0 : (int)Math.Round((double)paid / members.Count * 100), members.Count(m => m.VotingEligible));
        var cash = await db.CashflowEntries.AsNoTracking().ToListAsync(ct);
        var approved = cash.Where(c => c.Status == MovementStatus.Approved);
        decimal TryOf(CashflowEntry e) => e.ConfirmedAmountTry ?? ErpLogic.ConvertCurrency(e.Amount, e.Currency, CurrencyCode.TRY);
        var qurbaniShares = await db.QurbaniRecords.AsNoTracking().SumAsync(q => q.Shares, ct);
        return new TenantDashboard(
            members.Count, dues,
            approved.Where(c => c.Direction == FlowDirection.In).Sum(TryOf),
            approved.Where(c => c.Direction == FlowDirection.Out).Sum(TryOf),
            approved.Where(c => c.Direction == FlowDirection.In).Sum(TryOf) - approved.Where(c => c.Direction == FlowDirection.Out).Sum(TryOf),
            cash.Count(c => c.Status == MovementStatus.Pending),
            await db.CashAids.AsNoTracking().CountAsync(a => a.Status == CashAidStatus.PendingApproval, ct),
            await db.InKindInventory.AsNoTracking().CountAsync(i => i.Status == InventoryStatus.CriticalStock, ct),
            qurbaniShares,
            await db.Campaigns.AsNoTracking().CountAsync(c => c.Status == CampaignStatus.Live, ct));
    }
}
