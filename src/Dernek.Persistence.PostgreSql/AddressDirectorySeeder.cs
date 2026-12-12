using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Dernek.Data.Persistence;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Dernek.Persistence.PostgreSql;

public static class AddressDirectorySeeder
{
    private const string Revision = "tr-maks-2026-11-25";
    public static async Task ApplyAsync(DernekDbContext db, CancellationToken ct = default)
    {
        await ApplyTurkeyAsync(db, ct);
        await ApplyGlobalAsync(db, ct);
    }

    private static async Task ApplyTurkeyAsync(DernekDbContext db, CancellationToken ct)
    {
        if (await db.AddressSeedRevisions.AnyAsync(r => r.Id == Revision, ct)) return;
        var directory = Path.Combine(AppContext.BaseDirectory, "AddressSeed");
        using var manifest = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(directory, "manifest.json"), ct));
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(248010483)", ct);
        if (await db.AddressSeedRevisions.AnyAsync(r => r.Id == Revision, ct)) return;
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        foreach (var part in manifest.RootElement.GetProperty("parts").EnumerateArray())
        {
            await using var input = File.OpenRead(Path.Combine(directory, part.GetProperty("file").GetString()!));
            var digest = Convert.ToHexString(await SHA256.HashDataAsync(input, ct));
            if (!digest.Equals(part.GetProperty("sha256").GetString(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Adres seed paketinin özeti uyuşmuyor.");
            input.Position = 0;
            using var unpack = new GZipStream(input, CompressionMode.Decompress);
            await using var copy = await connection.BeginRawBinaryCopyAsync(
                """COPY "AddressBranches" ("CountryCode","Level","ParentId","Payload") FROM STDIN (FORMAT binary)""", ct);
            await unpack.CopyToAsync(copy, ct);
        }
        var count = await db.AddressBranches.LongCountAsync(b => b.CountryCode == "TR", ct);
        if (count != manifest.RootElement.GetProperty("rows").GetInt64()) throw new InvalidDataException("Adres sicili satır sayısı uyuşmuyor.");
        db.AddressSeedRevisions.Add(new AddressSeedRevision { Id = Revision });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private sealed record Place(Guid Id, string Name, List<Place>? Children);

    private static async Task ApplyGlobalAsync(DernekDbContext db, CancellationToken ct)
    {
        const string revision = "geonames-admin-v1";
        if (await db.AddressSeedRevisions.AnyAsync(r => r.Id == revision, ct)) return;
        var file = Path.Combine(AppContext.BaseDirectory, "AddressSeed", "global-admin.json.gz");
        await using var stream = File.OpenRead(file);
        using var input = new GZipStream(stream, CompressionMode.Decompress);
        var countries = await JsonSerializer.DeserializeAsync<Dictionary<string, List<Place>>>(input,
            new JsonSerializerOptions(JsonSerializerDefaults.Web), ct) ?? throw new InvalidDataException();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(248010483)", ct);
        if (await db.AddressSeedRevisions.AnyAsync(r => r.Id == revision, ct)) return;
        var branches = await db.AddressBranches.Where(b => b.CountryCode != "TR" && b.Level <= 2)
            .ToDictionaryAsync(b => (b.CountryCode, b.Level, b.ParentId), ct);

        void Merge(string country, int level, Guid parent, List<Place> places)
        {
            Dictionary<Guid, string> names = [];
            if (branches.TryGetValue((country, level, parent), out var branch))
            {
                using var stored = new MemoryStream(branch.Payload);
                using var unpack = new ZLibStream(stored, CompressionMode.Decompress);
                names = JsonSerializer.Deserialize<Dictionary<Guid, string>>(unpack) ?? throw new InvalidDataException();
            }
            else
            {
                branch = new AddressDirectoryBranch { CountryCode = country, Level = level, ParentId = parent };
                db.AddressBranches.Add(branch);
            }

            var existing = names.ToLookup(entry => entry.Value, StringComparer.OrdinalIgnoreCase);
            var used = new HashSet<Guid>();
            foreach (var place in places)
            {
                var id = place.Id;
                if (!names.ContainsKey(id))
                {
                    var match = existing[place.Name].FirstOrDefault(entry => !used.Contains(entry.Key));
                    if (match.Key != Guid.Empty) id = match.Key;
                    else names.Add(id, place.Name);
                }
                used.Add(id);
                if (place.Children is { Count: > 0 }) Merge(country, level + 1, id, place.Children);
            }
            using var output = new MemoryStream();
            using (var zip = new ZLibStream(output, CompressionLevel.Fastest, true))
                JsonSerializer.Serialize(zip, names);
            branch.Payload = output.ToArray();
        }

        foreach (var (country, places) in countries) Merge(country, 1, Guid.Empty, places);
        db.AddressSeedRevisions.Add(new AddressSeedRevision { Id = revision });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
