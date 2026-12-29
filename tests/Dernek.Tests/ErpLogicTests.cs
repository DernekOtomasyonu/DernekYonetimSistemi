using Dernek.Common.Enums;
using Dernek.Common.Logic;
using Dernek.Common.Security;

namespace Dernek.Tests;

public class ErpLogicTests
{
    [Fact]
    public void ConvertCurrency_TryToUsd_UsesRates()
    {
        var usd = ErpLogic.ConvertCurrency(1000m, CurrencyCode.TRY, CurrencyCode.USD);
        Assert.Equal(28.50m, usd);
    }

    [Fact]
    public void ConvertCurrency_RoundTrip()
    {
        var tryAmount = 2500m;
        var eur = ErpLogic.ConvertCurrency(tryAmount, CurrencyCode.TRY, CurrencyCode.EUR);
        var back = ErpLogic.ConvertCurrency(eur, CurrencyCode.EUR, CurrencyCode.TRY);
        Assert.Equal(tryAmount, back);
    }

    [Fact]
    public void CampaignProgress_Clamps()
    {
        Assert.Equal(0, ErpLogic.CampaignProgress(100, 0));
        Assert.Equal(50, ErpLogic.CampaignProgress(50, 100));
        Assert.Equal(100, ErpLogic.CampaignProgress(150, 100));
    }

    [Fact]
    public void FundingSplit_PercentagesSum100()
    {
        var s = ErpLogic.FundingSplit(750, 250);
        Assert.Equal(75, s.FixedPct);
        Assert.Equal(25, s.FlexiblePct);
        Assert.Equal(1000, s.Total);
    }

    [Fact]
    public void ValidateDonation_Rules()
    {
        Assert.False(ErpLogic.ValidateDonation(0, "Ali", "Fonu").Valid);
        Assert.False(ErpLogic.ValidateDonation(100, "", "Fonu").Valid);
        Assert.True(ErpLogic.ValidateDonation(100, "Ali", "Fonu").Valid);
    }

    [Fact]
    public void ValidateDetailedMember_DoesNotRequirePrivacyConsent()
    {
        var ok = ErpLogic.ValidateDetailedMember("Ali Veli", "ali@ornek.org.tr", "05321112233", "12345678901", "İstanbul", "Adres 1", 2400, true, true);
        Assert.True(ok.Valid);
        var noKvkk = ErpLogic.ValidateDetailedMember("Ali Veli", "ali@ornek.org.tr", "05321112233", "12345678901", "İstanbul", "Adres 1", 2400, false, true);
        Assert.True(noKvkk.Valid);
        var badTc = ErpLogic.ValidateDetailedMember("Ali Veli", "ali@ornek.org.tr", "05321112233", "123", "İstanbul", "Adres 1", 2400, true, true);
        Assert.False(badTc.Valid);
    }

    [Fact]
    public void FormatMoney_Try()
    {
        Assert.Equal("₺1.640.500", ErpLogic.FormatMoney(1640500, CurrencyCode.TRY));
    }

    [Fact]
    public void DisplayNames_SeedLabelsParseBack()
    {
        // Seed JSON'undaki Turkce etiketler enum'a geri donmeli (seed dogrulugu)
        Assert.Equal(DuesStatus.Paid, DisplayNames.Parse<DuesStatus>("Ödendi"));
        Assert.Equal(QurbaniType.Obligatory, DisplayNames.Parse<QurbaniType>("Vacip"));
        Assert.Equal(MediaStatus.Sent, DisplayNames.Parse<MediaStatus>("Gönderildi"));
        Assert.Equal(FundingModel.Hybrid, DisplayNames.Parse<FundingModel>("Karma"));
        Assert.Equal("Ödendi", DisplayNames.Of(DuesStatus.Paid));
    }

    [Fact]
    public void ModuleCatalog_SeparatesOperationalModulesFromSettings()
    {
        Assert.DoesNotContain(ModuleCatalog.Modules, m => m.Group == "digital");
        Assert.DoesNotContain(ModuleCatalog.Modules, m => m.Id is "content-management" or "integrations");
        Assert.Null(SettingsCatalog.Find("content"));
        Assert.Null(SettingsCatalog.Find("website"));
        Assert.Null(SettingsCatalog.Find("mobile"));
        Assert.Null(SettingsCatalog.Find("member-portal"));
        Assert.Equal("payments", SettingsCatalog.FromLegacyModule("donation-portal"));
        Assert.Equal("", SettingsCatalog.FromLegacyModule("custom-mobile"));
        Assert.Equal("social-profiles", SettingsCatalog.FromLegacyModule("web-seo"));
        Assert.Equal("overview", ModuleCatalog.Modules[0].Id);
        Assert.Contains(ModuleCatalog.Modules, m => m.Id == "sacrifice-management");
    }

    [Fact]
    public void PasswordHasher_RoundTrip()
    {
        var value = Guid.NewGuid().ToString("N");
        var hash = PasswordHasher.Hash(value);
        Assert.True(PasswordHasher.Verify(value, hash));
        Assert.False(PasswordHasher.Verify("yanlis", hash));
    }

    [Fact]
    public void ContainsTr_TurkishCaseInsensitive()
    {
        Assert.True(ErpLogic.ContainsTr("DernekOtomasyonu İnsani", "insani"));
        Assert.True(ErpLogic.ContainsTr("İstanbul", "istanbul"));
        Assert.False(ErpLogic.ContainsTr("İstanbul", "ankara"));
    }
}
