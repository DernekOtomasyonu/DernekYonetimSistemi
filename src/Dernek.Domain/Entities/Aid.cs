using Dernek.Common.Enums;

namespace Dernek.Domain.Entities;

// Bölünemeyen kuruşlar belge üzerindeki ilk hisse numaralarına birer kez verilir.
// Grup sırası, bölünme ve yeniden gruplama belge toplamını değiştirmez.
public readonly record struct QurbaniSplit
{
    public decimal BaseAmount { get; }
    public int ExtraCentShares { get; }
    public int Count { get; }

    public QurbaniSplit(decimal total, int count)
    {
        if (count <= 0 || total < 0 || decimal.Round(total, 2) != total)
            throw new ArgumentOutOfRangeException(nameof(total), "Hisse sayısı ve tutar geçersiz.");
        Count = count;
        var cents = total * 100m;
        ExtraCentShares = (int)(cents % count);
        BaseAmount = (cents - ExtraCentShares) / count / 100m;
    }

    public decimal AmountFor(int number) => number >= 1 && number <= Count
        ? BaseAmount + (number <= ExtraCentShares ? 0.01m : 0m)
        : throw new ArgumentOutOfRangeException(nameof(number));
}

public class QurbaniRecord : TenantEntity
{
    public string DonorName { get; set; } = "";
    public string DonorPhone { get; set; } = "";
    public QurbaniPeriod Period { get; set; }
    public QurbaniType QurbaniType { get; set; }
    public string Country { get; set; } = "";
    public string Region { get; set; } = "";
    public int Shares { get; set; }
    public decimal AmountTry { get; set; }
    public CurrencyCode Currency { get; set; } = CurrencyCode.TRY;
    public DateTime SlaughterDate { get; set; }
    public SlaughterStatus SlaughterStatus { get; set; } = SlaughterStatus.Planned;
    public MediaStatus MediaStatus { get; set; } = MediaStatus.Awaiting;
    public string MediaTitle { get; set; } = "";
    public string MediaVideoDuration { get; set; } = "";
    public int MediaPhotoCount { get; set; }
    public string? MediaSentAtLabel { get; set; }
    public string FieldTeam { get; set; } = "";
    public string CertificateNo { get; set; } = "";
    public Guid? MemberId { get; set; }
}

public class SocialAidTracking : TenantEntity
{
    public AidKind AidKind { get; set; }
    public string BeneficiaryOrGroup { get; set; } = "";
    public string ProgramName { get; set; } = "";
    public string Country { get; set; } = "";
    public string Region { get; set; } = "";
    public string QuantityOrAmountLabel { get; set; } = "";
    public decimal AmountTry { get; set; }
    public DateTime DeliveredDate { get; set; }
    public Guid? CaseworkerStaffId { get; set; }
    public string Caseworker { get; set; } = "";
    public string ReceiptNo { get; set; } = "";
    public ProofStatus ProofStatus { get; set; } = ProofStatus.PendingApproval;
}

public class CashAid : TenantEntity
{
    public string BeneficiaryName { get; set; } = "";
    public int HouseholdSize { get; set; }
    public CashAidProgram AidProgram { get; set; }
    public string City { get; set; } = "";
    public string? Country { get; set; }
    public string? Region { get; set; }
    public decimal AmountTry { get; set; }
    public CashAidFrequency Frequency { get; set; } = CashAidFrequency.OneTime;
    public string Caseworker { get; set; } = "";
    public CashAidStatus Status { get; set; } = CashAidStatus.PendingApproval;
}

public class InKindInventory : TenantEntity
{
    public string ItemName { get; set; } = "";
    public string Warehouse { get; set; } = "";
    public string? Country { get; set; }
    public string? Region { get; set; }
    public InventoryCategory Category { get; set; }
    public int StockQty { get; set; }
    public string Unit { get; set; } = "adet";
    public int ReservedQty { get; set; }
    public string LotCode { get; set; } = "";
    public DateTime ExpiryDate { get; set; }
    public InventoryStatus Status { get; set; } = InventoryStatus.Sufficient;
}

public enum InventoryMovementKind { OpeningBalance, Receipt, Dispatch }

public sealed class InventoryMovement : TenantEntity
{
    public Guid InventoryId { get; set; }
    public InventoryMovementKind Kind { get; set; }
    public string ItemName { get; set; } = "";
    public string Warehouse { get; set; } = "";
    public string LotCode { get; set; } = "";
    public string Unit { get; set; } = "";
    public int Quantity { get; set; }
    public int PreviousStock { get; set; }
    public int RemainingStock { get; set; }
    public string Destination { get; set; } = "";
    public Guid? ActorUserId { get; set; }
}

public class SustainableProgram : TenantEntity
{
    public string Title { get; set; } = "";
    public string? Country { get; set; }
    public string Region { get; set; } = "";
    public SustainableModel Model { get; set; }
    public int BeneficiaryCount { get; set; }
    public decimal MonthlyCommitmentTry { get; set; }
    public int FundedPct { get; set; }
    public SustainableStatus Status { get; set; } = SustainableStatus.Active;
}

public sealed class QurbaniShareGroup : TenantEntity
{
    public string Name { get; set; } = "";
    public CampaignSpeciesKind Species { get; set; }
    public int Capacity { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
    public List<QurbaniShareGroupMember> Members { get; set; } = [];

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public bool LinkedToField { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public bool RequiresReview { get; set; }

    public static int CapacityFor(CampaignSpeciesKind species) => species switch
    {
        CampaignSpeciesKind.SmallLivestock => 1,
        CampaignSpeciesKind.LargeLivestock => 7,
        _ => throw new ArgumentOutOfRangeException(nameof(species))
    };
}

public sealed class QurbaniShareGroupMember : TenantEntity
{
    public Guid GroupId { get; set; }
    public Guid QurbaniRecordId { get; set; }
    public QurbaniRecord Record { get; set; } = null!;
    public int ShareNumber { get; set; }

    public decimal AmountTry() => new QurbaniSplit(Record.AmountTry, Record.Shares).AmountFor(ShareNumber);
}
