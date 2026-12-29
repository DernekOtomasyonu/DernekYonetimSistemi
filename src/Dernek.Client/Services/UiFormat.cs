using Dernek.Business.Services;
using Dernek.Common.Enums;
using Dernek.Domain.Entities;
using Dernek.Common.Logic;

namespace Dernek.Client.Services;

/// <summary>UI formatlari tek yerde (para/tarih).</summary>
public static class UiFormat
{
    public static string Money(decimal amount, CurrencyCode currency = CurrencyCode.TRY)
        => ErpLogic.FormatMoney(amount, currency);

    public static string ShareAmounts(decimal total, int count)
    {
        if (count < 1 || total < 0 || decimal.Round(total, 2) != total) return "Hisse hesabını kontrol edin";
        var split = new Dernek.Domain.Entities.QurbaniSplit(total, count);
        return split.ExtraCentShares == 0
            ? $"{count} × {MoneyTry(split.BaseAmount)}"
            : $"{split.ExtraCentShares} × {MoneyTry(split.BaseAmount + 0.01m)} + {count - split.ExtraCentShares} × {MoneyTry(split.BaseAmount)}";
    }

    public static string ShareCode(string value) => value.Length > 8 ? value[^8..].ToUpperInvariant() : value;

    public static string ShareProgress(DonorShareView share) => share switch
    {
        { Status: CampaignShareStatus.Cancelled } => "Hisse iptal edildi",
        { Status: CampaignShareStatus.FundingIssue } => "Finans veya kapasite incelemesinde",
        { FieldStatus: FieldTaskState.Approved } => share.Media.Count == 0 ? "Saha kaydı onaylandı" : "Saha kaydı onaylandı · Belge yayımlandı",
        { VerifiedProxy: false } => "Saha için vekâlet kontrolü gerekiyor",
        { FieldStatus: FieldTaskState.Submitted } => "Saha kaydı incelemede",
        { FieldStatus: FieldTaskState.NeedsCorrection } => "Saha kaydı güncelleniyor",
        { FieldStatus: FieldTaskState.Started } => "Saha kaydı açıldı",
        { FieldStatus: FieldTaskState.Accepted } => "Saha ekibi görevi kabul etti",
        { FieldStatus: FieldTaskState.Assigned } => "Saha ekibine atandı",
        { AnimalTag: not null } => "Saha planına alındı",
        _ => "Grup eşleştirmesi bekleniyor"
    };

    public static string MoneyTry(decimal amountTry) => ErpLogic.FormatMoney(amountTry, CurrencyCode.TRY);

    public static string Date(DateTime d) => d == DateTime.MinValue ? "—" : d.ToString("dd.MM.yyyy");
    public static string DateTimeLabel(DateTime d) => d.ToString("dd.MM.yyyy HH:mm");
}
