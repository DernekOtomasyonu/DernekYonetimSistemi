using Dernek.Common.Enums;

namespace Dernek.Business.Dtos;

public sealed record TeamListItem(Guid Id, string Name, string Description, int SortOrder, int StaffCount);
public sealed record TeamStaffItem(Guid Id, Guid? TeamId, string TeamName, string Code, string FullName, string Role,
    string Department, string Branch, string Email, string Phone, string Bio, DateTime? StartDate,
    HrContractType ContractType, int LeaveBalanceDays, HrStatus Status, bool HasPhoto, DateTime? UpdatedAtUtc);

public sealed class TeamEditDto
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public int SortOrder { get; set; }
}

public sealed class StaffEditDto
{
    public Guid? TeamId { get; set; }
    public string FullName { get; set; } = "";
    public string Role { get; set; } = "";
    public string Department { get; set; } = "";
    public string Branch { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Bio { get; set; } = "";
    public DateTime? StartDate { get; set; }
    public HrContractType ContractType { get; set; } = HrContractType.FullTime;
    public int LeaveBalanceDays { get; set; }
    public HrStatus Status { get; set; } = HrStatus.Active;
    public byte[]? NewPhoto { get; set; }
    public bool RemovePhoto { get; set; }
}
