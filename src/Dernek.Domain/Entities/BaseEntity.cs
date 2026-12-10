namespace Dernek.Domain.Entities;

public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    /// <summary>Insan okunur kod (UYE-1001, DON-8805...). Sample'daki id'lerin karsiligi.</summary>
    public string Code { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }
}

/// <summary>Kiracili (multitenant) entity tabani. Tum dernek verisi TenantId ile izole edilir; EF global query filter uygular.</summary>
public abstract class TenantEntity : BaseEntity
{
    public Guid TenantId { get; set; }
}
