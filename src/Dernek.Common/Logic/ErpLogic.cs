using System.Globalization;
using Dernek.Common.Enums;

namespace Dernek.Common.Logic;

/// <summary>sample/src/utils/erpLogic.ts mantiginin C# karsiligi - kurallar tek yerde.</summary>
public static class ErpLogic
{
    /// <summary>1 TRY = rates[currency] birim. Oranlar tenant organizasyonunda saklanir (seed: TRY 1, USD .0285, EUR .0264, GBP .0226).</summary>
    public static readonly IReadOnlyDictionary<CurrencyCode, decimal> DefaultRatesFromTry = new Dictionary<CurrencyCode, decimal>
    {
        [CurrencyCode.TRY] = 1m, [CurrencyCode.USD] = 0.0285m, [CurrencyCode.EUR] = 0.0264m, [CurrencyCode.GBP] = 0.0226m
    };

    public static decimal ConvertCurrency(decimal amount, CurrencyCode from, CurrencyCode to, IReadOnlyDictionary<CurrencyCode, decimal>? rates = null)
    {
        if (amount == 0) return 0;
        if (from == to) return Math.Round(amount, 2);
        rates ??= DefaultRatesFromTry;
        var fromRate = rates.TryGetValue(from, out var f) ? f : 1m;
        var toRate = rates.TryGetValue(to, out var t) ? t : 1m;
        if (fromRate == 0) return 0;
        return Math.Round(amount / fromRate * toRate, 2);
    }

    public static string FormatMoney(decimal amount, CurrencyCode currency)
    {
        var symbol = currency switch { CurrencyCode.USD => "$", CurrencyCode.EUR => "€", CurrencyCode.GBP => "£", _ => "₺" };
        var format = amount == decimal.Truncate(amount) ? "#,##0" : "#,##0.00";
        return $"{symbol}{amount.ToString(format, CultureInfo.GetCultureInfo("tr-TR"))}";
    }

    public static int CampaignProgress(decimal raised, decimal target)
        => target <= 0 ? 0 : Math.Clamp((int)Math.Round(raised / target * 100), 0, 100);

    public static (decimal Fixed, decimal Flexible, decimal Total, int FixedPct, int FlexiblePct) FundingSplit(decimal fixedRaised, decimal flexibleRaised)
    {
        var f = Math.Max(0, fixedRaised); var x = Math.Max(0, flexibleRaised);
        var total = f + x;
        if (total == 0) return (0, 0, 0, 0, 0);
        var fp = (int)Math.Round(f / total * 100);
        return (f, x, total, fp, 100 - fp);
    }

    public static (bool Valid, string? Error) ValidateDonation(decimal amount, string donorName, string campaign)
    {
        if (string.IsNullOrWhiteSpace(donorName)) return (false, "Bağışçı adı zorunludur.");
        if (string.IsNullOrWhiteSpace(campaign)) return (false, "Kampanya veya fon seçimi zorunludur.");
        if (amount <= 0) return (false, "Bağış tutarı 0'dan büyük olmalıdır.");
        return (true, null);
    }

    public static (bool Valid, string? Error) ValidateNewMember(string fullName, string email, decimal duesAmount)
    {
        if ((fullName?.Trim().Length ?? 0) < 3) return (false, "Ad Soyad en az 3 karakter olmalıdır.");
        if (!ValidEmail(email)) return (false, "Geçerli bir e-posta adresi giriniz.");
        if (duesAmount < 0) return (false, "Aidat tutarı negatif olamaz.");
        return (true, null);
    }

    public static (bool Valid, string? Error) ValidateDetailedMember(string fullName, string email, string phone, string tcOrTaxId, string city, string address, decimal annualDuesAmount, bool kvkk, bool bylaw)
    {
        var b = ValidateNewMember(fullName, email, annualDuesAmount);
        if (!b.Valid) return b;
        var digits = System.Text.RegularExpressions.Regex.Replace(tcOrTaxId ?? "", @"\s+", "");
        if (!System.Text.RegularExpressions.Regex.IsMatch(digits, @"^\d{10,11}$"))
            return (false, "T.C. Kimlik No (11 hane) veya Vergi No (10 hane) geçerli olmalıdır.");
        var contact = ValidateMemberContact(email, phone, city, address);
        if (!contact.Valid) return contact;
        if (!bylaw) return (false, "Dernek tüzüğü onayı zorunludur.");
        return (true, null);
    }

    private static bool ValidEmail(string? value) =>
        System.Net.Mail.MailAddress.TryCreate(value?.Trim(), out var parsed) &&
        parsed.Host.Contains('.') && parsed.Address == value!.Trim();

    public static (bool Valid, string? Error) ValidateMemberContact(string email, string phone, string city, string address)
    {
        if (!ValidEmail(email)) return (false, "Geçerli bir e-posta adresi giriniz.");
        if (string.IsNullOrWhiteSpace(phone) || phone.Count(char.IsAsciiDigit) < 7)
            return (false, "Geçerli bir telefon numarası giriniz.");
        if (string.IsNullOrWhiteSpace(city) || string.IsNullOrWhiteSpace(address))
            return (false, "DERBİS üye defteri için il ve adres bilgisi zorunludur.");
        return (true, null);
    }

    /// <summary>TR buyuk/kucuk harfe duyarli arama (sample filterRecords).</summary>
    public static bool ContainsTr(string? haystack, string? needle)
    {
        if (string.IsNullOrWhiteSpace(needle)) return true;
        return (haystack ?? "").ToLower(new CultureInfo("tr-TR")).Contains(needle.Trim().ToLower(new CultureInfo("tr-TR")));
    }
}

public sealed record ValidationResult(bool Valid, string? Error)
{
    public static readonly ValidationResult Ok = new(true, null);
    public static ValidationResult Fail(string e) => new(false, e);
}
