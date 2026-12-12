namespace Dernek.Domain.Entities;

public sealed class BankDefinition
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string NameKey { get; set; } = "";
    public string? CountryCode { get; set; }
    public string? Category { get; set; }
    public string? ClearingCode { get; set; }
    public string? Website { get; set; }
    public string? Phone { get; set; }
    public string? Fax { get; set; }
    public string? Address { get; set; }
    public string? RegistryNote { get; set; }
    public string? SourceUrl { get; set; }
    public bool Digital { get; set; }
    public bool Active { get; set; } = true;
    public Guid Revision { get; set; } = Guid.NewGuid();
}
