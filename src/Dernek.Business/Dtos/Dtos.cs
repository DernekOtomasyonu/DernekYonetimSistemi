using Dernek.Common.Enums;
using Dernek.Domain.Entities;

namespace Dernek.Business.Dtos;

public sealed record AuthenticatedUser(AppUser User, Tenant? Tenant);

public sealed record TenantListItem(Tenant Tenant, int MemberCount, int BranchCount, decimal MonthlyVolumeTry, int DuesCompliancePct);

public sealed record GlobalMovementItem(CashflowEntry Entry, string TenantName, Donation? Donation = null);

public sealed record GlobalDonationItem(Donation Donation, string TenantName);

/// <summary>Bağışçı sicilini, aynı dernekteki mevcut bağış ve kurban kayıtlarıyla birleştirir.</summary>
public sealed record GlobalDonorItem(
    Guid TenantId, string TenantName, string Name, Donor? RegisteredDonor,
    IReadOnlyList<Donation> Donations, IReadOnlyList<QurbaniRecord> Sacrifices,
    decimal RecordedDonationTotalTry);

public sealed record DuesComplianceSummary(int Total, int Paid, int Overdue, int Pending, int CompliancePct, int VotingEligible)
{
    public static DuesComplianceSummary From(IEnumerable<(DuesStatus Status, bool CanVote)> rows)
    {
        int total = 0, paid = 0, overdue = 0, pending = 0, eligible = 0;
        foreach (var (status, canVote) in rows)
        {
            total++;
            if (canVote) eligible++;
            switch (status)
            {
                case DuesStatus.Paid: paid++; break;
                case DuesStatus.Overdue: overdue++; break;
                case DuesStatus.Pending: pending++; break;
            }
        }
        return new(total, paid, overdue, pending, total == 0 ? 0 : (int)Math.Round(100m * paid / total), eligible);
    }
}

public sealed record CashflowSummary(decimal TotalIn, decimal TotalOut, decimal Net)
{
    public IReadOnlySet<Guid> ReviewIds { get; init; } = new HashSet<Guid>();
}

public sealed record TenantDashboard(
    int MemberCount, DuesComplianceSummary Dues, decimal CashInTry, decimal CashOutTry, decimal NetTry,
    int PendingCashflow, int PendingCashAid, int CriticalStock, decimal QurbaniShares, int ActiveCampaigns,
    int CashflowReviewCount = 0);

public sealed record PlatformDashboard(
    int TenantCount, int ActiveTenants, int TotalMembers, decimal MonthlyVolumeTry, int AvgCompliancePct, int PendingMovements);

public sealed record NewMemberDto(
    string FullName, string Email, string Phone, MemberType MemberType, string Branch, decimal AnnualDuesAmount, CurrencyCode Currency,
    string TcOrTaxId, DateTime? BirthDate, string Nationality, string Profession, string City, string District, string Address,
    string Commission, DuesPeriod DuesPeriod, bool CollectNow, string BoardDecisionNo, DateTime? BoardDecisionDate,
    string ReferenceMember, bool KvkkConsent, bool BylawConsent, bool DigitalNoticeConsent, bool PendingApplication = false, Guid? ApplicationDocumentId = null, DateTime? ApplicationDate = null);

public sealed record DonorProfileDto(
    Guid? MemberId, string Name, string Type, string IdentityNumber, string Phone, string Email,
    string Country, string City, string District, string Address, string TaxOffice, string ContactPerson,
    string Tier, string? PreferredCampaign, bool RequireReceiptDetails,
    bool PrivacyNoticeProvided, string PrivacyNoticeReference, string PrivacyNoticeMethod,
    bool EmailCommunicationConsent, bool SmsCommunicationConsent, string CommunicationConsentReference, string CommunicationConsentMethod);

public sealed record NewBranchDto(string Name, string Country, string City, BranchType Type, string Manager, decimal MonthlyBudgetTry, BranchStatus Status);

public sealed record NewDonationDto(string DonorName, string Campaign, decimal Amount, CurrencyCode Currency, DonationRestriction Restriction, FundingMode FundingMode, Guid? DonorId = null, Guid? CampaignId = null, DonationChannel Channel = DonationChannel.OnlinePos, Guid? SustainableProgramId = null, Guid? CommandId = null);

public sealed record NewQurbaniDto(string DonorName, string DonorPhone, QurbaniPeriod Period, QurbaniType Type, string Country, string Region, int Shares, decimal AmountTry, Guid? DonorId = null, DonationChannel Channel = DonationChannel.OnlinePos, Guid? CommandId = null);

public sealed record NewCashAidDto(string BeneficiaryName, int HouseholdSize, CashAidProgram Program, string City, decimal AmountTry, string Country = "Türkiye", string Region = "", CashAidFrequency Frequency = CashAidFrequency.OneTime);

public sealed record NewSocialAidDto(AidKind Kind, string Beneficiary, string Program, string Country, string Region, string Quantity, decimal AmountTry, DateTime DeliveryDate, Guid CaseworkerStaffId, string ReceiptReference);
public sealed record NewInventoryDto(string Name, string Warehouse, InventoryCategory Category, int Quantity, string Unit, string LotCode, DateTime ExpiryDate);
public sealed record NewSustainableProgramDto(string Title, SustainableModel Model, string Country, string Region, int BeneficiaryCount, decimal MonthlyCommitmentTry);
public sealed record NewProjectEventDto(string Title, ProjectKind Kind, string Branch, string Country, string Region, string Lead, decimal BudgetTry, int Capacity, DateTime StartDate, DateTime EndDate, FundingModel FundingModel, string? FixedPackageLabel, decimal? FixedPackageTry);
public sealed record NewCrmContactDto(string ContactName, string Organization, CrmStage Stage, string Owner, decimal EstimatedValueTry, DateTime NextFollowUp);
