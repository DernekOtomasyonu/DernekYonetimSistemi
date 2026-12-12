using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text;
using Dernek.Common.Enums;
using Dernek.Common.Logic;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record AddressOption(Guid Id, string Name);

public sealed record AddressMatch(Guid[] Path, string Label);

public sealed class AddressDirectoryService(DbContextOptions<DernekDbContext> options, ITenantContext tenant, ICurrentUserContext user)
{
    private static readonly Lazy<HashSet<(int,Guid)>> Unavailable = new(() =>
    {
        var file = Path.Combine(AppContext.BaseDirectory, "AddressSeed", "manifest.json");
        using var manifest = JsonDocument.Parse(File.ReadAllText(file));
        return manifest.RootElement.GetProperty("unavailableParents").EnumerateArray()
            .Select(row => (row.GetProperty("depth").GetInt32(), row.GetProperty("parent").GetGuid())).ToHashSet();
    });
    public bool IsSourceGap(string country, int level, Guid parent) =>
        country == "TR" && level == 4 && Unavailable.Value.Contains((level, parent));

    private static readonly StringComparer AddressOrder = CultureInfo.GetCultureInfo("tr-TR").CompareInfo
        .GetStringComparer(CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);

    private static async Task<Dictionary<Guid,string>> Decode(byte[]? payload, CancellationToken ct)
    {
        if (payload == null) return [];
        using var packed = new MemoryStream(payload);
        using var input = new ZLibStream(packed, CompressionMode.Decompress);
        return await JsonSerializer.DeserializeAsync<Dictionary<Guid,string>>(input, cancellationToken: ct) ?? [];
    }

    public async Task<List<AddressOption>> ChildrenAsync(string country, int level, Guid parent, CancellationToken ct = default)
    {
        if (level is < 1 or > 5 || (level == 1) != (parent == Guid.Empty) || !CountryDirectory.Codes.Contains(country)) return [];
        await using var db = new DernekDbContext(options, tenant);
        var bytes = await db.AddressBranches.AsNoTracking().Where(b => b.CountryCode == country && b.Level == level && b.ParentId == parent)
            .Select(b => b.Payload).SingleOrDefaultAsync(ct);
        var children = await Decode(bytes, ct);
        return children.Select(e => new AddressOption(e.Key, e.Value)).OrderBy(e => e.Name, AddressOrder).ThenBy(e => e.Id).ToList();
    }

    public static string SearchKey(string value) => string.Concat(value.Replace('ı','i').Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)).ToLowerInvariant();

    public async Task<List<AddressMatch>> SearchPlacesAsync(string country, string query, CancellationToken ct = default)
    {
        var terms = SearchKey(query.Trim()).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (query.Trim().Length < 2 || terms.Length == 0 || !CountryDirectory.Codes.Contains(country)) return [];
        await using var db = new DernekDbContext(options, tenant);
        var rows = await db.AddressBranches.AsNoTracking().Where(b => b.CountryCode == country && b.Level <= 3)
            .Select(b => new { b.Level, b.ParentId, b.Payload }).ToListAsync(ct);
        var branches = rows.ToDictionary(b => (b.Level,b.ParentId), b => b.Payload);
        var results = new List<AddressMatch>();
        async Task Visit(Guid[] path, string label)
        {
            ct.ThrowIfCancellationRequested();
            var depth = path.Length + 1;
            if (!branches.TryGetValue((depth, path.LastOrDefault()), out var bytes)) return;
            foreach (var (id, name) in await Decode(bytes, ct))
            {
                var fullName = path.Length == 0 ? name : $"{label} / {name}";
                var key = SearchKey(fullName);
                if (terms.All(t => key.Contains(t)) && terms.Any(t => SearchKey(name).Contains(t)))
                    results.Add(new([.. path, id], fullName));
                if (depth < 3) await Visit([.. path, id], fullName);
            }
        }
        await Visit([], "");
        return results.OrderBy(r => r.Path.Length).ThenBy(r => r.Label, AddressOrder).ToList();
    }

    public async Task AddAsync(string country, IReadOnlyList<Guid> path, string name, CancellationToken ct = default)
    {
        await using var db = new DernekDbContext(options, tenant);
        if (user.UserId is not { } actor || !await db.Users.IgnoreQueryFilters().AnyAsync(u =>
            u.Id == actor && u.IsActive && u.Role == UserRole.PlatformAdmin && u.TenantId == null, ct))
            throw new UnauthorizedAccessException("Platform yöneticisi yetkisi gereklidir.");
        name = name.Trim();
        if (!CountryDirectory.Codes.Contains(country) || path.Count >= 5 || name.Length is < 1 or > 256 || name.Any(char.IsControl))
            throw new InvalidOperationException("Bir ülke ve geçerli bir yer adı seçin.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(248010483)", ct);
        var parent = Guid.Empty;
        for (var level = 1; level <= path.Count; level++)
        {
            var bytes = await db.AddressBranches.Where(b => b.CountryCode == country && b.Level == level && b.ParentId == parent)
                .Select(b => b.Payload).SingleOrDefaultAsync(ct);
            if (!(await Decode(bytes, ct)).ContainsKey(path[level-1])) throw new InvalidOperationException("Adres hiyerarşisi değişti. Yeniden seçin.");
            parent = path[level-1];
        }
        var depth = path.Count + 1;
        var branch = await db.AddressBranches.FindAsync([country, depth, parent], ct);
        var children = await Decode(branch?.Payload, ct);
        if (children.Values.Contains(name, StringComparer.OrdinalIgnoreCase)) throw new InvalidOperationException("Bu ad seçili konumda zaten kayıtlı.");
        children.Add(Guid.NewGuid(),name);
        using var output = new MemoryStream();
        using (var zip = new ZLibStream(output, CompressionLevel.Fastest, true))
            await JsonSerializer.SerializeAsync(zip, children, cancellationToken: ct);
        if (branch == null) { branch = new() { CountryCode = country, Level = depth, ParentId = parent }; db.AddressBranches.Add(branch); }
        branch.Payload = output.ToArray();
        AuditHelper.Append(db, tenant, user, $"{country} adres siciline {depth}. düzey kayıt eklendi", "Adres tanımları");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
