using Dernek.Common.Enums;
using Dernek.Domain.Entities;
using System.Text.RegularExpressions;

namespace Dernek.Business.Services;

/// <summary>Bağışçı kimliği, makbuz bilgi yeterliliği ve üye bağlantısı için ortak kurallar.</summary>
public static class DonorProfileRules
{
    public const string Individual = "Bireysel";
    public const string Organization = "Kurumsal";
    public const string InternationalFund = "Uluslararası Fon";
    public static string TypeOf(Member member) => member.MemberType == MemberType.Corporate ? Organization : Individual;
    public static bool IsTurkey(string? country) => country?.Trim().ToUpperInvariant() is "TÜRKİYE" or "TÜRKIYE" or "TURKEY" or "TR";
    public static string NormalizeIdentity(string? value) => Regex.Replace(value ?? "", @"\s+", "").ToUpperInvariant();
    public static bool IsDomesticIdentityValid(string? identity, string type) =>
        Regex.IsMatch(identity ?? "", type == Individual ? @"^[0-9]{11}$" : @"^[0-9]{10}$");
    public static bool IsPhoneValid(string? phone)
    {
        var digits = Regex.Replace(phone ?? "", "[^0-9]", "");
        return digits.Length is >= 7 and <= 15;
    }
    public static bool HasReceiptDetails(Donor donor) =>
        IsDomesticIdentityValid(donor.IdentityNumber, donor.Type) && IsPhoneValid(donor.ContactPhone);
    public static string MaskIdentity(string? identity)
    {
        if (string.IsNullOrWhiteSpace(identity)) return "—";
        return identity.Length <= 4 ? new string('•', identity.Length) : new string('•', identity.Length - 4) + identity[^4..];
    }
}
