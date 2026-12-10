using Dernek.Common.Enums;
using Dernek.Common.Logic;

namespace Dernek.Client.Services;

/// <summary>UI formatlari tek yerde (para/tarih).</summary>
public static class UiFormat
{
    public static string Money(decimal amount, CurrencyCode currency = CurrencyCode.TRY)
        => ErpLogic.FormatMoney(amount, currency);

    public static string MoneyTry(decimal amountTry) => ErpLogic.FormatMoney(amountTry, CurrencyCode.TRY);

    public static string Date(DateTime d) => d == DateTime.MinValue ? "—" : d.ToString("dd.MM.yyyy");
    public static string DateTimeLabel(DateTime d) => d.ToString("dd.MM.yyyy HH:mm");
}
