using System.Globalization;
using System.Text;
using Dernek.Business.Dtos;
using Dernek.Business.Services;
using Dernek.Client.Services;
using Dernek.Common.Enums;
using Dernek.Common.Logic;
using Dernek.Domain.Entities;
using Microsoft.AspNetCore.Components;
using MemberRecord = Dernek.Domain.Entities.Member;

namespace Dernek.Client.Components.Shared;

/// <summary>Grid başlığı, türü doğru sıralama anahtarı ve dışa aktarılabilecek görünür değer.</summary>
public sealed record UiGridColumn<T>(string Label, Func<T, object?>? SortKey, Func<T, object?>? ExportValue, bool Numeric = false, bool Action = false);

public sealed record UiGridSchema<T>(Func<T, object> RowKey, IReadOnlyList<UiGridColumn<T>> Columns);

public sealed record UiGridRowAction(string Label, string Icon, EventCallback Execute, bool Primary = false);

/// <summary>Her tablo yalnızca gösterdiği alanları sıralama ve dışa aktarma için tanımlar.</summary>
public static class GridSchemas
{
    private static UiGridColumn<T> Col<T>(string title, Func<T, object?> key, Func<T, object?>? export = null, bool numeric = false)
        => new(title, key, export ?? key, numeric);
    private static UiGridColumn<T> Num<T>(string title, Func<T, object?> key, Func<T, object?>? export = null)
        => Col(title, key, export, true);
    private static UiGridColumn<T> Action<T>(string title = "İşlem") => new(title, null, null, Action: true);
    private static UiGridSchema<T> Entity<T>(params UiGridColumn<T>[] columns) where T : BaseEntity => new(x => x.Id, columns);
    private static string Label(object? value) => DisplayNames.Of(value);
    private static decimal Try(decimal amount, CurrencyCode currency) => ErpLogic.ConvertCurrency(amount, currency, CurrencyCode.TRY);
    private static string Money(decimal amount, CurrencyCode currency) => $"{amount.ToString("0.00", CultureInfo.GetCultureInfo("tr-TR"))} {currency}";
    private static string Date(DateTime date) => UiFormat.Date(date);

    public static UiGridSchema<MemberRecord> Members { get; } = Entity(
        Col<MemberRecord>("Üye", x => x.FullName, x => $"{x.FullName} · {x.Email}"),
        Col<MemberRecord>("Tip", x => Label(x.MemberType)), Col<MemberRecord>("Şube", x => x.Branch),
        Num<MemberRecord>("Yıllık Aidat", x => Try(x.AnnualDuesAmount, x.Currency), x => Money(x.AnnualDuesAmount, x.Currency)),
        Col<MemberRecord>("Son Ödeme", x => x.LastPaymentDate, x => Date(x.LastPaymentDate)),
        Col<MemberRecord>("Aidat", x => Label(x.DuesStatus)), Col<MemberRecord>("Oy Hakkı", x => x.VotingEligible, x => x.VotingEligible ? "Var" : "Yok"),
        Action<MemberRecord>());
    public static UiGridSchema<Donor> Donors { get; } = Entity(
        Col<Donor>("Bağışçı", x => x.Name), Col<Donor>("Tip / Kademe", x => x.Type, x => $"{x.Type} · {x.Tier}"),
        Col<Donor>("Kaynak", x => x.MemberId.HasValue ? "Üye sicili" : "Üye dışı"), Col<Donor>("Ülke", x => x.Country),
        Col<Donor>("Makbuz bilgileri", x => DonorProfileRules.HasReceiptDetails(x) ? "Bilgiler hazır" : "Bilgiler eksik"),
        Num<Donor>("Toplam Bağış", x => x.TotalDonatedTry), Num<Donor>("Adet", x => x.DonationCount),
        Col<Donor>("Son Bağış", x => x.LastDonationDate, x => Date(x.LastDonationDate)), Col<Donor>("Tercih Edilen Kampanya", x => x.PreferredCampaign), Action<Donor>("İşlemler"));
    public static UiGridSchema<Branch> Branches { get; } = Entity(
        Col<Branch>("Şube", x => x.Name, x => $"{x.Name} · {x.City} · {x.Country}"), Col<Branch>("Tür", x => Label(x.Type)),
        Col<Branch>("Sorumlu", x => x.Manager), Num<Branch>("Üye", x => x.MemberCount), Num<Branch>("Aylık Bütçe", x => x.MonthlyBudgetTry),
        Col<Branch>("Program", x => x.MonthlyBudgetTry == 0 ? 0 : Math.Min(100, x.MemberCount)),
        Col<Branch>("Durum", x => Label(x.Status)));
    public static UiGridSchema<CashflowEntry> Cashflow { get; } = Entity(
        Col<CashflowEntry>("Tarih", x => x.Date, x => Date(x.Date)),
        Col<CashflowEntry>("Açıklama", x => x.Description, x => $"{x.Description} · {x.Code}"),
        Col<CashflowEntry>("Tür", x => Label(x.Category)), Col<CashflowEntry>("Şube", x => x.Branch),
        Num<CashflowEntry>("Tutar", x => Try(x.Direction == FlowDirection.In ? x.Amount : -x.Amount, x.Currency), x => Money(x.Direction == FlowDirection.In ? x.Amount : -x.Amount, x.Currency)),
        Col<CashflowEntry>("Durum", x => Label(x.Status)), Action<CashflowEntry>());
    public static UiGridSchema<Donation> Donations { get; } = Entity(
        Col<Donation>("Bağışçı", x => x.DonorName), Col<Donation>("Bağışçı türü", x => x.DonorType ?? "Bilinmiyor"), Col<Donation>("Proje / Kampanya", x => x.Campaign, x => x.FundingMode is null ? x.Campaign : $"{x.Campaign} · {Label(x.FundingMode)}"),
        Col<Donation>("Kanal", x => Label(x.Channel)), Col<Donation>("Kısıt", x => Label(x.Restriction)),
        Num<Donation>("Tutar", x => Try(x.Amount, x.Currency), x => Money(x.Amount, x.Currency)),
        Col<Donation>("Tarih", x => x.Date, x => Date(x.Date)), Col<Donation>("İşlem referansı", x => x.ReceiptNo, x => x.OfficialReceiptNumber is null ? x.ReceiptNo : $"{x.ReceiptNo} · Harici belge: {x.OfficialReceiptNumber}"), Col<Donation>("Kaydeden", x => x.RecordedByName ?? "Bilinmiyor"), Col<Donation>("Durum", x => Label(x.Status)));
    public static UiGridSchema<MemberDonationView> MemberDonations { get; } = new(x => x.Id,
    [
        Col<MemberDonationView>("Kampanya", x => x.Campaign), Col<MemberDonationView>("Kanal", x => Label(x.Channel)),
        Num<MemberDonationView>("Tutar", x => Try(x.Amount, x.Currency), x => Money(x.Amount, x.Currency)),
        Num<MemberDonationView>("İade", x => Try(x.Refunded, x.Currency),
            x => $"{(x.Refunded > 0 ? Money(x.Refunded, x.Currency) : "—")}{(x.RefundPending ? " · İade bekleniyor" : "")}"),
        Num<MemberDonationView>("Net (TL)", x => x.NetTry, x => x.NetTry is decimal amount ? Money(amount, CurrencyCode.TRY) :
            x.Status == DonationStatus.Approved ? "İnceleme gerekli" : "—"),
        Col<MemberDonationView>("Tarih", x => x.Date, x => Date(x.Date)),
        Col<MemberDonationView>("İşlem referansı", x => x.ReceiptNo, x => x.OfficialReceiptNumber is null ?
            x.ReceiptNo : $"{x.ReceiptNo} · Harici belge {x.OfficialReceiptNumber}"),
        Col<MemberDonationView>("Durum", x => Label(x.Status))
    ]);
    public static UiGridSchema<QurbaniRecord> Sacrifices { get; } = Entity(
        Col<QurbaniRecord>("Bağışçı", x => x.DonorName, x => $"{x.DonorName} · {x.CertificateNo}"),
        Col<QurbaniRecord>("Dönem / Tür", x => Label(x.Period), x => $"{Label(x.Period)} · {Label(x.QurbaniType)}"),
        Col<QurbaniRecord>("Ülke · Bölge", x => x.Country, x => $"{x.Country} · {x.Region}"),
        Num<QurbaniRecord>("Hisse", x => x.Shares), Num<QurbaniRecord>("Tutar", x => x.AmountTry),
        Col<QurbaniRecord>("Kesim", x => Label(x.SlaughterStatus)), Col<QurbaniRecord>("Medya", x => Label(x.MediaStatus)), Action<QurbaniRecord>());
    public static UiGridSchema<CashAid> CashAids { get; } = Entity(
        Col<CashAid>("Yararlanıcı", x => x.BeneficiaryName, x => $"{x.BeneficiaryName} · {x.Code}"), Col<CashAid>("Program", x => Label(x.AidProgram)),
        Col<CashAid>("Hane", x => x.HouseholdSize), Col<CashAid>("Bölge", x => x.City, x => $"{x.Country} · {x.City} · {x.Region}"),
        Num<CashAid>("Tutar", x => x.AmountTry), Col<CashAid>("Sıklık", x => Label(x.Frequency)),
        Col<CashAid>("Görevli", x => x.Caseworker), Col<CashAid>("Durum", x => Label(x.Status)), Action<CashAid>());
    public static UiGridSchema<SocialAidTracking> SocialAids { get; } = Entity(
        Col<SocialAidTracking>("Yararlanıcı / Grup", x => x.BeneficiaryOrGroup, x => $"{x.BeneficiaryOrGroup} · {x.ReceiptNo}"),
        Col<SocialAidTracking>("Program", x => x.ProgramName, x => $"{x.ProgramName} · {Label(x.AidKind)}"),
        Col<SocialAidTracking>("Ülke · Bölge", x => x.Country, x => $"{x.Country} · {x.Region}"),
        Col<SocialAidTracking>("Miktar / Tutar", x => x.AmountTry, x => $"{x.QuantityOrAmountLabel} · {UiFormat.MoneyTry(x.AmountTry)}"),
        Col<SocialAidTracking>("Teslim", x => x.DeliveredDate, x => Date(x.DeliveredDate)), Col<SocialAidTracking>("Saha Görevlisi", x => x.Caseworker),
        Col<SocialAidTracking>("Kanıt", x => Label(x.ProofStatus)), Action<SocialAidTracking>());
    public static string InventoryMovementLabel(InventoryMovementKind kind) => kind switch
    {
        InventoryMovementKind.OpeningBalance => "Başlangıç bakiyesi",
        InventoryMovementKind.Receipt => "Stok girişi",
        InventoryMovementKind.Dispatch => "Sevk çıkışı",
        _ => "Bilinmiyor"
    };
    public static UiGridSchema<InventoryMovement> InventoryMovements { get; } = Entity(
        Col<InventoryMovement>("Tarih", x => x.CreatedAtUtc, x => x.CreatedAtUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm")),
        Col<InventoryMovement>("Malzeme / lot", x => x.ItemName, x => $"{x.ItemName} · {x.LotCode}"),
        Col<InventoryMovement>("Depo", x => x.Warehouse), Col<InventoryMovement>("Hareket", x => InventoryMovementLabel(x.Kind)),
        Num<InventoryMovement>("Miktar", x => x.Kind == InventoryMovementKind.Dispatch ? -x.Quantity : x.Quantity),
        Num<InventoryMovement>("Önceki stok", x => x.PreviousStock), Num<InventoryMovement>("Kalan stok", x => x.RemainingStock),
        Col<InventoryMovement>("Hedef", x => x.Destination));
    public static UiGridSchema<InKindInventory> Inventory { get; } = Entity(
        Col<InKindInventory>("Malzeme", x => x.ItemName, x => $"{x.ItemName} · {x.Unit}"), Col<InKindInventory>("Depo", x => x.Warehouse),
        Col<InKindInventory>("Kategori", x => Label(x.Category)), Num<InKindInventory>("Stok", x => x.StockQty), Num<InKindInventory>("Rezerve", x => x.ReservedQty),
        Col<InKindInventory>("Lot / SKT", x => x.ExpiryDate, x => $"{x.LotCode} · {Date(x.ExpiryDate)}"),
        Col<InKindInventory>("Durum", x => Label(x.Status)), Action<InKindInventory>());
    public static UiGridSchema<ContentArticle> Articles { get; } = Entity(
        Col<ContentArticle>("Başlık", x => x.Title, x => $"{x.Title} · {x.Code}"), Col<ContentArticle>("Kanal", x => Label(x.Channel)),
        Col<ContentArticle>("Yazar", x => x.Author), Col<ContentArticle>("Dil", x => x.Language.ToString()),
        Col<ContentArticle>("Yayın", x => x.PublishedDate, x => Date(x.PublishedDate)), Num<ContentArticle>("Görüntülenme", x => x.Views),
        Num<ContentArticle>("SEO", x => x.SeoScore), Col<ContentArticle>("Durum", x => Label(x.Status)));
    public static UiGridSchema<DigitalChannelMetric> Channels { get; } = Entity(
        Col<DigitalChannelMetric>("Kanal", x => x.ChannelName), Col<DigitalChannelMetric>("Platform", x => Label(x.Platform)),
        Num<DigitalChannelMetric>("Aktif Kullanıcı", x => x.ActiveUsers), Num<DigitalChannelMetric>("Dönüşüm", x => x.ConversionRatePct),
        Num<DigitalChannelMetric>("Uptime", x => x.UptimePct), Col<DigitalChannelMetric>("Öne Çıkan Özellik", x => x.PrimaryFeature),
        Col<DigitalChannelMetric>("Aktif", x => x.Enabled, x => x.Enabled ? "Evet" : "Hayır"));
    public static UiGridSchema<LedgerEntry> Ledger { get; } = Entity(
        Col<LedgerEntry>("Fiş", x => x.VoucherNo), Col<LedgerEntry>("Tarih", x => x.Date, x => Date(x.Date)),
        Col<LedgerEntry>("Hesap", x => x.AccountCode, x => $"{x.AccountCode} · {x.AccountName}"), Col<LedgerEntry>("Fon", x => Label(x.FundType)),
        Num<LedgerEntry>("Borç", x => x.DebitTry), Num<LedgerEntry>("Alacak", x => x.CreditTry), Col<LedgerEntry>("İnceleme", x => x.CashflowEntryId.HasValue ? "Dahili fiş" : "Fiş bağlantısı yok"));
    public static UiGridSchema<CrmContact> Crm { get; } = Entity(
        Col<CrmContact>("Temas", x => x.ContactName), Col<CrmContact>("Kurum", x => x.Organization), Col<CrmContact>("Aşama", x => Label(x.Stage)),
        Col<CrmContact>("Sorumlu", x => x.Owner), Num<CrmContact>("Tahmini Değer", x => x.EstimatedValueTry),
        Col<CrmContact>("Sonraki Takip", x => x.NextFollowUp, x => Date(x.NextFollowUp)));
    public static UiGridSchema<HrStaff> Staff { get; } = Entity(
        Col<HrStaff>("Personel", x => x.FullName), Col<HrStaff>("Rol", x => x.Role), Col<HrStaff>("Bölüm", x => x.Department),
        Col<HrStaff>("Şube", x => x.Branch), Col<HrStaff>("Sözleşme", x => Label(x.ContractType)), Num<HrStaff>("İzin Bakiyesi", x => x.LeaveBalanceDays),
        Col<HrStaff>("Durum", x => Label(x.Status)));
    public static UiGridSchema<TeamStaffItem> TeamStaff { get; } = new(x => x.Id, [
        Col<TeamStaffItem>("Personel", x => x.FullName, x => $"{x.FullName} · {x.Code}"),
        Col<TeamStaffItem>("Görev", x => x.Role), Col<TeamStaffItem>("Ekip", x => x.TeamName),
        Col<TeamStaffItem>("Şube", x => x.Branch), Col<TeamStaffItem>("İletişim", x => x.Email, x => $"{x.Email} · {x.Phone}"),
        Col<TeamStaffItem>("Personel Türü", x => Label(x.ContractType)), Num<TeamStaffItem>("İzin", x => x.LeaveBalanceDays),
        Col<TeamStaffItem>("Durum", x => Label(x.Status)), Action<TeamStaffItem>()]);
    public static UiGridSchema<TenantListItem> Associations { get; } = new(x => x.Tenant.Id, [
        Col<TenantListItem>("Dernek & Başkan", x => x.Tenant.Name, x => $"{x.Tenant.Name} · {x.Tenant.President} · {x.Tenant.City}"),
        Col<TenantListItem>("DERBİS & Plan", x => x.Tenant.DerbisCode, x => $"{x.Tenant.DerbisCode} · {Label(x.Tenant.Plan)}"),
        Num<TenantListItem>("Üye", x => x.MemberCount), Num<TenantListItem>("Nakit Girişi", x => x.MonthlyVolumeTry),
        Col<TenantListItem>("Durum", x => Label(x.Tenant.Status)), Action<TenantListItem>("Erişim")]);
    public static UiGridSchema<GlobalMovementItem> GlobalMovements { get; } = new(x => x.Entry.Id, [
        Col<GlobalMovementItem>("Tarih & Açıklama", x => x.Entry.Date, x => $"{Date(x.Entry.Date)} · {x.Entry.Description} · {x.Entry.Code}"),
        Col<GlobalMovementItem>("Dernek", x => x.TenantName), Col<GlobalMovementItem>("Kaydeden", x => x.Donation?.RecordedByName ?? "—"), Col<GlobalMovementItem>("Tür", x => Label(x.Entry.Category)),
        Num<GlobalMovementItem>("Tutar", x => Try(x.Entry.Direction == FlowDirection.In ? x.Entry.Amount : -x.Entry.Amount, x.Entry.Currency),
            x => Money(x.Entry.Direction == FlowDirection.In ? x.Entry.Amount : -x.Entry.Amount, x.Entry.Currency)),
        Col<GlobalMovementItem>("Durum", x => Label(x.Entry.Status)), Action<GlobalMovementItem>()]);
    public static UiGridSchema<GlobalDonationItem> GlobalDonations { get; } = new(x => x.Donation.Id, [
        Col<GlobalDonationItem>("Bağışçı & Makbuz", x => x.Donation.DonorName, x => $"{x.Donation.DonorName} · {x.Donation.ReceiptNo}"),
        Col<GlobalDonationItem>("Bağışçı türü", x => x.Donation.DonorType ?? "Bilinmiyor"), Col<GlobalDonationItem>("Dernek", x => x.TenantName), Col<GlobalDonationItem>("Proje / Kampanya", x => x.Donation.Campaign),
        Col<GlobalDonationItem>("Tarih", x => x.Donation.Date, x => Date(x.Donation.Date)), Col<GlobalDonationItem>("Ödeme kanalı", x => Label(x.Donation.Channel)),
        Num<GlobalDonationItem>("Tutar", x => Try(x.Donation.Amount, x.Donation.Currency), x => Money(x.Donation.Amount, x.Donation.Currency)),
        Col<GlobalDonationItem>("Kaydeden", x => x.Donation.RecordedByName ?? "Bilinmiyor"), Col<GlobalDonationItem>("Durum", x => Label(x.Donation.Status))]);
    public static UiGridSchema<GlobalDonorItem> GlobalDonors { get; } = new(x => (x.TenantId, x.RegisteredDonor?.Id, x.Name), [
        Col<GlobalDonorItem>("Bağışçı", x => x.Name, x => $"{x.Name} · {x.RegisteredDonor?.Code ?? "Sicil kaydı yok"}"),
        Col<GlobalDonorItem>("Dernek", x => x.TenantName), Col<GlobalDonorItem>("Tür", x => x.RegisteredDonor?.Type),
        Num<GlobalDonorItem>("Kayıtlı bağış", x => x.Donations.Count), Num<GlobalDonorItem>("Kayıtlı tutar (₺)", x => x.RecordedDonationTotalTry),
        Action<GlobalDonorItem>("Geçmiş")]);
}

/// <summary>CSV yalnızca tanımlanmış görünür sütunları içerir; metin hücrelerinde formül enjeksiyonunu önler.</summary>
public static class GridCsv
{
    public static string Create<T>(UiGridSchema<T> schema, IEnumerable<T> rows)
    {
        var columns = schema.Columns.Where(c => c.ExportValue is not null).ToArray();
        var csv = new StringBuilder();
        csv.AppendLine(string.Join(";", columns.Select(c => Escape(c.Label))));
        foreach (var row in rows)
            csv.AppendLine(string.Join(";", columns.Select(c => Escape(c.ExportValue!(row)))));
        return csv.ToString();
    }

    private static string Escape(object? value)
    {
        var text = Convert.ToString(value, CultureInfo.GetCultureInfo("tr-TR")) ?? "";
        if (value is string && text.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@')
            text = "'" + text;
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
}
