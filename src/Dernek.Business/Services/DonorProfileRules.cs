using Dernek.Common.Enums;
using Dernek.Common.Logic;
using Dernek.Domain.Entities;
using System.Text.RegularExpressions;

namespace Dernek.Business.Services;

public enum DonorMatchReason { Member, Identity, Phone, Email }
public sealed record DonorMatch(Guid OtherId, DonorMatchReason Reason);
public sealed record DonorRegistry(List<Donor> Donors, IReadOnlyDictionary<Guid, DonorMatch> Matches,
    bool CanEdit, bool CanReadHistory, bool CanManageAccess);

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
    public static string CleanName(string value) => Regex.Replace(value.Normalize().Trim(), @"\s+", " ");
    public static string NameKey(string value) => CleanName(value).Replace('İ', 'I').Replace('ı', 'i').ToUpperInvariant();

    internal static string CountryKey(string? value) =>
        IsTurkey(value) ? "TR" : CountryDirectory.CodeFor(value?.Trim()) ?? value?.Trim().ToUpperInvariant() ?? "";

    private static string PhoneKey(string? phone, string country)
    {
        if (!IsPhoneValid(phone)) return "";
        var digits = Regex.Replace(phone!, "[^0-9]", "");
        if (digits.StartsWith("00", StringComparison.Ordinal)) digits = digits[2..];
        if (country == "TR" && !phone!.TrimStart().StartsWith('+'))
        {
            if (digits.Length == 11 && digits[0] == '0') digits = digits[1..];
            if (digits.Length == 10) digits = "90" + digits;
        }
        return digits.Length >= 7 ? digits : "";
    }

    // Aynı telefon aile üyelerince kullanılabilir. Benzerlik inceleme içindir ve sahipliği değiştirmez.
    public static IReadOnlyDictionary<Guid, DonorMatch> FindMatches(IEnumerable<Donor> donors)
    {
        var result = new Dictionary<Guid, DonorMatch>();
        var rows = donors.Where(d => d.TenantId != Guid.Empty && d.Id != Guid.Empty && !Donor.IsLegacyPlaceholder(d.Name))
            .DistinctBy(d => d.Id).OrderBy(d => d.Id).Select(d => new
            {
                d.Id, d.TenantId, d.Type, d.MemberId, Name = NameKey(d.Name), Country = CountryKey(d.Country),
                Identity = NormalizeIdentity(d.IdentityNumber), Email = d.ContactEmail?.Trim().ToUpperInvariant() ?? "",
                Phone = PhoneKey(d.ContactPhone, CountryKey(d.Country))
            }).ToList();
        foreach (var group in rows.Where(x => x.MemberId.HasValue).GroupBy(x => (x.TenantId, x.MemberId)))
            Link(group.Select(x => x.Id), DonorMatchReason.Member);
        foreach (var group in rows.Where(x => x.Country != "" && x.Identity != "").GroupBy(x => (x.TenantId, x.Country, x.Identity)))
            Link(group.Select(x => x.Id), DonorMatchReason.Identity);

        foreach (var reason in new[] { DonorMatchReason.Phone, DonorMatchReason.Email })
        {
            var groups = rows.Where(x => x.Name.Length > 1 && (reason == DonorMatchReason.Phone ? x.Phone : x.Email) != "")
                .GroupBy(x => (x.TenantId, x.Country, x.Type, x.Name, Contact: reason == DonorMatchReason.Phone ? x.Phone : x.Email));
            foreach (var group in groups.Where(g => g.Count() > 1))
            {
                // İki farklı üye veya iki ayrı kimlik, yalnız bir iletişim bilgisi ortak diye eşleşmez.
                var samples = group.GroupBy(x => (x.MemberId.HasValue, x.Identity.Length > 0)).SelectMany(g => g.Take(2)).ToList();
                foreach (var row in group)
                {
                    var peer = samples.FirstOrDefault(x => x.Id != row.Id && (!x.MemberId.HasValue || !row.MemberId.HasValue)
                        && (x.Identity == "" || row.Identity == ""));
                    if (peer != null) result.TryAdd(row.Id, new DonorMatch(peer.Id, reason));
                }
            }
        }
        return result;

        void Link(IEnumerable<Guid> keys, DonorMatchReason reason)
        {
            var ids = keys.ToList();
            if (ids.Count < 2) return;
            foreach (var id in ids) result.TryAdd(id, new DonorMatch(id == ids[0] ? ids[1] : ids[0], reason));
        }
    }

    public static bool HasReceiptDetails(Donor donor) =>
        IsDomesticIdentityValid(donor.IdentityNumber, donor.Type) && IsPhoneValid(donor.ContactPhone);
    public static string MaskIdentity(string? identity)
    {
        if (string.IsNullOrWhiteSpace(identity)) return "—";
        return identity.Length <= 4 ? new string('•', identity.Length) : new string('•', identity.Length - 4) + identity[^4..];
    }
}
