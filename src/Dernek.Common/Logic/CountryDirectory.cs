using System.Text.Json;

namespace Dernek.Common.Logic;

public static class CountryDirectory
{
    private sealed record CountryName(string tr, string en);
    private static readonly Dictionary<string, CountryName> Names = Load();
    public static IReadOnlyList<string> Codes { get; } = Names.Keys.Order().ToArray();

    private static Dictionary<string, CountryName> Load()
    {
        using var stream = typeof(CountryDirectory).Assembly.GetManifestResourceStream("Addresses.CountryNames")!;
        return JsonSerializer.Deserialize<Dictionary<string, CountryName>>(stream)!;
    }

    public static string Label(string? code, bool english = false) =>
        code == null ? "Ülke belirtilmemiş" : Names.TryGetValue(code, out var value) ? (english ? value.en : value.tr) : code;

    public static string? CodeFor(string? value) =>
        string.Equals(value, "Turkey", StringComparison.OrdinalIgnoreCase) ? "TR" : Names.Keys.FirstOrDefault(c => string.Equals(c, value, StringComparison.OrdinalIgnoreCase)
            || string.Equals(Names[c].tr, value, StringComparison.OrdinalIgnoreCase) || string.Equals(Names[c].en, value, StringComparison.OrdinalIgnoreCase));
}
