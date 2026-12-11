namespace Dernek.Domain.Entities;

public sealed class TenantAccessProfile : TenantEntity
{
    public Guid UserId { get; set; }
    public Guid? RegistryRegionId { get; set; }
    public Guid? AnimalReviewMandateId { get; set; }
    public bool Finance { get; set; }
    public bool Accounting { get; set; }
    public bool Compliance { get; set; }
    public bool Privacy { get; set; }
    public bool Archive { get; set; }
    public bool Membership { get; set; }
    public bool AccessManagement { get; set; }
    public Guid ChangedByUserId { get; set; }
}
public enum PermissionArea
{
    /// <summary>Finans ve ödeme onayı.</summary>
    Finance,
    /// <summary>Muhasebe ve banka mutabakatı.</summary>
    Accounting,
    /// <summary>Mevzuat, defter ve kurumsal yönetim.</summary>
    Compliance,
    /// <summary>Kişisel veri yönetimi.</summary>
    Privacy,
    /// <summary>Belge arşivi ve belge erişimi.</summary>
    Archive,
    /// <summary>Üyelik süreçleri.</summary>
    Membership,
    /// <summary>Yetki yönetimi ve denetim kayıtları.</summary>
    AccessManagement
}
