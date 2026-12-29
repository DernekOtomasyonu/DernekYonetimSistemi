namespace Dernek.Common.Logic;

public static class CountryTimeZones
{
    private static readonly Dictionary<string, IReadOnlyList<string>> Zones = Load();

    public static IReadOnlyList<string> ForCountry(string code) =>
        Zones.TryGetValue(code, out var zones) ? zones : [];

    private static Dictionary<string, IReadOnlyList<string>> Load()
    {
        using var stream = typeof(CountryTimeZones).Assembly.GetManifestResourceStream("Addresses.CountryTimeZones")!;
        using var reader = new StreamReader(stream);
        var zones = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var columns = line.Split('\t');
            if (!zones.TryGetValue(columns[0], out var countryZones))
                zones[columns[0]] = countryZones = [];
            countryZones.Add(columns[1]);
        }
        return zones.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<string>)pair.Value.AsReadOnly(), StringComparer.OrdinalIgnoreCase);
    }
}
