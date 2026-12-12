namespace Dernek.Domain.Entities;

// One parent list per source identity. Streets and door numbers can belong to more than one parent.
public sealed class AddressDirectoryBranch
{
    public string CountryCode { get; set; } = "";
    public int Level { get; set; }
    public Guid ParentId { get; set; }
    public byte[] Payload { get; set; } = [];
}

public sealed class AddressSeedRevision
{
    public string Id { get; set; } = "";
}
