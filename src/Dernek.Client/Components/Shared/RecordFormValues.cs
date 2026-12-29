using System.Globalization;

namespace Dernek.Client.Components.Shared;

public static class RecordFormValues
{
    public static bool TryMoney(string value, out decimal result, bool allowZero = false)
    {
        const NumberStyles styles = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign;
        return (decimal.TryParse(value, styles, CultureInfo.InvariantCulture, out result)
                || decimal.TryParse(value, styles, CultureInfo.GetCultureInfo("tr-TR"), out result))
            && result <= 9999999999999999m && (allowZero ? result >= 0 : result > 0) && decimal.Round(result, 2) == result;
    }

    public static decimal Money(string value, string label, bool allowZero = false)
    {
        if (!TryMoney(value, out var result, allowZero))
            throw new InvalidOperationException($"{label} için geçerli bir tutar giriniz.");
        return result;
    }

    public static DateTime? OptionalDate(string value, string label)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw new InvalidOperationException($"{label} için geçerli bir tarih giriniz.");
        return DateTime.SpecifyKind(date.Date, DateTimeKind.Utc);
    }

    public static Guid RequiredGuid(string? value, string label, bool english = false)
        => Guid.TryParse(value, out var id) && id != Guid.Empty
            ? id : throw new InvalidOperationException(english ? $"Select a valid {label}." : $"{label} seçiniz.");

    public static int PositiveInt(string value, string label)
        => int.TryParse(value, out var number) && number > 0 ? number : throw new InvalidOperationException($"{label} 0'dan büyük olmalıdır.");
}
