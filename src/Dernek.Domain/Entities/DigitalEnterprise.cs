using Dernek.Common.Enums;

namespace Dernek.Domain.Entities;

public class ContentArticle : TenantEntity
{
    public string Title { get; set; } = "";
    public ArticleChannel Channel { get; set; }
    public string Author { get; set; } = "";
    public ArticleLanguage Language { get; set; } = ArticleLanguage.TR;
    public DateTime PublishedDate { get; set; }
    public int Views { get; set; }
    public int SeoScore { get; set; }
    public ArticleStatus Status { get; set; } = ArticleStatus.Draft;
}

public class DigitalChannelMetric : TenantEntity
{
    public string ChannelName { get; set; } = "";
    public DigitalPlatform Platform { get; set; }
    public int ActiveUsers { get; set; }
    public decimal ConversionRatePct { get; set; }
    public decimal UptimePct { get; set; }
    public string PrimaryFeature { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

public class CrmContact : TenantEntity
{
    public long? TelegramUserId { get; set; }
    public string? TelegramUsername { get; set; }
    public string ContactName { get; set; } = "";
    public string Organization { get; set; } = "";
    public CrmStage Stage { get; set; } = CrmStage.InitialContact;
    public string Owner { get; set; } = "";
    public decimal EstimatedValueTry { get; set; }
    public DateTime NextFollowUp { get; set; }
}

public class OrganizationTeam : TenantEntity
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public int SortOrder { get; set; }
}

public class HrStaff : TenantEntity
{
    public Guid? TeamId { get; set; }
    public OrganizationTeam? Team { get; set; }
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Bio { get; set; } = "";
    public DateTime? StartDate { get; set; }
    public byte[]? PhotoData { get; set; }
    public string? PhotoContentType { get; set; }
    public string FullName { get; set; } = "";
    public string Role { get; set; } = "";
    public string Department { get; set; } = "";
    public string Branch { get; set; } = "";
    public HrContractType ContractType { get; set; }
    public int LeaveBalanceDays { get; set; }
    public HrStatus Status { get; set; } = HrStatus.Active;
}

public class IntegrationItem : TenantEntity
{
    public string Name { get; set; } = "";
    public IntegrationCategory Category { get; set; }
    public string Description { get; set; } = "";
    public bool Connected { get; set; }
    public string LastSync { get; set; } = "";
    public string EndpointHint { get; set; } = "";
}

public class ProductivityTask : TenantEntity
{
    public string Title { get; set; } = "";
    public string Workflow { get; set; } = "";
    public string Assignee { get; set; } = "";
    public DateTime DueDate { get; set; }
    public TaskPriority Priority { get; set; } = TaskPriority.Normal;
    public bool Completed { get; set; }
}

/// <summary>Global otomasyon kurali (tum kiracilarda calisir; Admin ve Dernek overview ortak kullanir).</summary>
public class AutomationRule : BaseEntity
{
    public string Title { get; set; } = "";
    public string Trigger { get; set; } = "";
    public string ActionSummary { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public string LastRun { get; set; } = "";
    public int ExecutionsCount { get; set; }
}

public class AuditLogEntry : BaseEntity
{
    public Guid? TenantId { get; set; }
    public string Actor { get; set; } = "";
    public Guid? ActorUserId { get; set; }
    public string Action { get; set; } = "";
    public string ModuleLabel { get; set; } = "";
}
