namespace Dernek.Domain.Entities;

public sealed class MemberSocialLink : TenantEntity
{
    public Guid MemberId { get; set; }
    public string Platform { get; set; } = "";
    public string Url { get; set; } = "";
    public Guid Revision { get; set; } = Guid.NewGuid();
}
