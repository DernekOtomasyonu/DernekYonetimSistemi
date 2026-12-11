namespace Dernek.Domain.Entities;

// Üyenin kendi profil fotoğrafı veya kapak görseli.
public enum MemberImageKind { Avatar, Cover }

public sealed class MemberProfileImage : TenantEntity
{
    public Guid MemberId { get; set; }
    public MemberImageKind Kind { get; set; }
    public string ContentType { get; set; } = "";
    public byte[] Content { get; set; } = [];
}
