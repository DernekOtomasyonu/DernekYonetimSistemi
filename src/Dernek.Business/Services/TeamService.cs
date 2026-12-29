using System.Net.Mail;
using Dernek.Business.Dtos;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public interface ITeamService
{
    Task<List<TeamListItem>> ListTeamsAsync(CancellationToken ct = default);
    Task<(byte[] Data, string ContentType)?> GetPhotoAsync(Guid id, CancellationToken ct = default);
    Task<List<TeamStaffItem>> ListStaffAsync(CancellationToken ct = default);
    Task SaveTeamAsync(Guid? id, TeamEditDto dto, CancellationToken ct = default);
    Task DeleteTeamAsync(Guid id, CancellationToken ct = default);
    Task SaveStaffAsync(Guid? id, StaffEditDto dto, CancellationToken ct = default);
    Task DeleteStaffAsync(Guid id, CancellationToken ct = default);
}

public sealed class TeamService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user) : ITeamService
{
    public const int MaxPhotoBytes = 2 * 1024 * 1024;
    private async Task<Guid> AuthorizeAsync(CancellationToken ct) =>
        (await PermissionPolicy.ScopeAsync(db, tenant, user, PermissionArea.AccessManagement, ct)).Tenant;
    private static readonly (string Code, string Name, string Description)[] Defaults =
    [
        ("board", "Yönetim Kurulu", "Derneğin yönetim kurulu üyeleri"),
        ("executive", "Yönetim Ekibi", "Genel sekreterlik ve kurumsal yönetim"),
        ("field", "Saha Ekibi", "Saha operasyonları ve lojistik"),
        ("women", "Kadın Kolları", "Kadın kolları ve sosyal faaliyetler"),
        ("volunteers", "Gönüllüler", "Gönüllü ekip ve koordinasyon"),
        ("staff", "Personel", "İdari ve operasyonel çalışanlar")
    ];

    private async Task EnsureTeamsAsync(Guid tid, CancellationToken ct)
    {
        if (await db.OrganizationTeams.AnyAsync(t => t.TenantId == tid, ct)) return;
        var teams = Defaults.Select((d, i) => new OrganizationTeam
        {
            TenantId = tid, Code = d.Code, Name = d.Name, Description = d.Description, SortOrder = i + 1
        }).ToList();
        db.OrganizationTeams.AddRange(teams);
        var staff = await db.HrStaff.Where(s => s.TenantId == tid && s.TeamId == null).ToListAsync(ct);
        foreach (var person in staff)
        {
            var code = person.ContractType == HrContractType.FieldContractor ? "field" :
                person.ContractType == HrContractType.VolunteerCoordinator ? "volunteers" :
                person.Department == "Yönetim" ? "executive" : "staff";
            person.TeamId = teams.Single(t => t.Code == code).Id;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<TeamListItem>> ListTeamsAsync(CancellationToken ct = default)
    {
        var tid = await AuthorizeAsync(ct);
        await EnsureTeamsAsync(tid, ct);
        var teams = await db.OrganizationTeams.AsNoTracking().Where(t => t.TenantId == tid).OrderBy(t => t.SortOrder).ThenBy(t => t.Name)
            .Select(t => new TeamListItem(t.Id, t.Name, t.Description, t.SortOrder,
                db.HrStaff.Count(s => s.TenantId == tid && s.TeamId == t.Id))).ToListAsync(ct);
        return teams;
    }

    public async Task<(byte[] Data, string ContentType)?> GetPhotoAsync(Guid id, CancellationToken ct = default)
    {
        var tid = await AuthorizeAsync(ct);
        var photo = await db.HrStaff.AsNoTracking().Where(s => s.TenantId == tid && s.Id == id && s.PhotoData != null)
            .Select(s => new { s.PhotoData, s.PhotoContentType }).SingleOrDefaultAsync(ct);
        if (photo?.PhotoData == null || photo.PhotoContentType is not ("image/jpeg" or "image/png" or "image/webp"))
            return null;
        return (photo.PhotoData, photo.PhotoContentType);
    }

    public async Task<List<TeamStaffItem>> ListStaffAsync(CancellationToken ct = default)
    {
        var tid = await AuthorizeAsync(ct);
        await EnsureTeamsAsync(tid, ct);
        return await db.HrStaff.AsNoTracking().Where(s => s.TenantId == tid)
            .OrderBy(s => s.FullName).Select(s => new TeamStaffItem(s.Id, s.TeamId, s.Team == null ? "Atanmamış" : s.Team.Name,
                s.Code, s.FullName, s.Role, s.Department, s.Branch, s.Email, s.Phone, s.Bio, s.StartDate,
                s.ContractType, s.LeaveBalanceDays, s.Status, s.PhotoData != null, s.UpdatedAtUtc)).ToListAsync(ct);
    }

    public async Task SaveTeamAsync(Guid? id, TeamEditDto dto, CancellationToken ct = default)
    {
        var tid = await AuthorizeAsync(ct);
        var name = Text(dto.Name, "Ekip adı", 128, true);
        var description = ArticleContent.Normalize(dto.Description, "Açıklama");
        if (dto.SortOrder < 0 || dto.SortOrder > 10000) throw new InvalidOperationException("Sıra değeri 0–10000 arasında olmalıdır.");
        await EnsureTeamsAsync(tid, ct);
        if ((await db.OrganizationTeams.AsNoTracking().Where(t => t.TenantId == tid && t.Id != id).Select(t => t.Name).ToListAsync(ct))
            .Any(n => string.Equals(n, name, StringComparison.CurrentCultureIgnoreCase)))
            throw new InvalidOperationException("Bu isimde bir ekip zaten var.");
        OrganizationTeam team;
        if (id.HasValue)
            team = await FindTeamAsync(tid, id.Value, ct);
        else
        {
            team = new OrganizationTeam { TenantId = tid, Code = "team-" + Guid.NewGuid().ToString("N")[..12] };
            db.OrganizationTeams.Add(team);
        }
        team.Name = name;
        team.Description = description;
        team.SortOrder = dto.SortOrder;
        AuditHelper.Append(db, tenant, user, id.HasValue ? "Ekip güncellendi" : "Yeni ekip oluşturuldu", "Dernek Ekibi");
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteTeamAsync(Guid id, CancellationToken ct = default)
    {
        var tid = await AuthorizeAsync(ct);
        var team = await FindTeamAsync(tid, id, ct);
        if (await db.HrStaff.AnyAsync(s => s.TenantId == tid && s.TeamId == id, ct))
            throw new InvalidOperationException("Bu ekipte personel var. Önce personeli başka bir ekibe taşıyınız.");
        if (await db.OrganizationTeams.CountAsync(t => t.TenantId == tid, ct) <= 1)
            throw new InvalidOperationException("En az bir ekip bulunmalıdır.");
        db.OrganizationTeams.Remove(team);
        AuditHelper.Append(db, tenant, user, "Ekip kaldırıldı", "Dernek Ekibi");
        await db.SaveChangesAsync(ct);
    }

    public async Task SaveStaffAsync(Guid? id, StaffEditDto dto, CancellationToken ct = default)
    {
        var tid = await AuthorizeAsync(ct);
        var name = Text(dto.FullName, "Ad soyad", 256, true);
        var role = Text(dto.Role, "Görev / unvan", 128, true);
        var department = Text(dto.Department, "Bölüm", 128);
        var branch = Text(dto.Branch, "Şube", 128);
        var email = Text(dto.Email, "E-posta", 256);
        if (email.Length > 0 && (!MailAddress.TryCreate(email, out var address) || address.Address != email))
            throw new InvalidOperationException("Geçerli bir e-posta adresi giriniz.");
        var phone = Text(dto.Phone, "Telefon", 40);
        var bio = ArticleContent.Normalize(dto.Bio, "Özgeçmiş");
        if (dto.TeamId is null) throw new InvalidOperationException("Bir ekip seçiniz.");
        if (!Enum.IsDefined(dto.ContractType) || !Enum.IsDefined(dto.Status))
            throw new InvalidOperationException("Personel türü veya durum geçersiz.");
        if (dto.LeaveBalanceDays < 0 || dto.LeaveBalanceDays > 365) throw new InvalidOperationException("İzin bakiyesi 0–365 gün arasında olmalıdır.");
        var photoType = dto.NewPhoto is null ? null : DetectPhotoType(dto.NewPhoto);
        if (!await db.OrganizationTeams.AnyAsync(t => t.TenantId == tid && t.Id == dto.TeamId, ct))
            throw new InvalidOperationException("Ekip bulunamadı.");
        HrStaff staff;
        if (id.HasValue) staff = await FindStaffAsync(tid, id.Value, ct);
        else
        {
            staff = new HrStaff { TenantId = tid, Code = "IK-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant() };
            db.HrStaff.Add(staff);
        }
        staff.TeamId = dto.TeamId;
        staff.FullName = name;
        staff.Role = role;
        staff.Department = department;
        staff.Branch = branch;
        staff.Email = email;
        staff.Phone = phone;
        staff.Bio = bio;
        staff.StartDate = dto.StartDate.HasValue ? DateTime.SpecifyKind(dto.StartDate.Value.Date, DateTimeKind.Utc) : null;
        staff.ContractType = dto.ContractType;
        staff.LeaveBalanceDays = dto.LeaveBalanceDays;
        staff.Status = dto.Status;
        if (dto.NewPhoto is not null) { staff.PhotoData = dto.NewPhoto; staff.PhotoContentType = photoType; }
        else if (dto.RemovePhoto) { staff.PhotoData = null; staff.PhotoContentType = null; }
        AuditHelper.Append(db, tenant, user, id.HasValue ? "Personel güncellendi" : "Yeni personel kaydedildi", "Dernek Ekibi");
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteStaffAsync(Guid id, CancellationToken ct = default)
    {
        var staff = await FindStaffAsync(await AuthorizeAsync(ct), id, ct);
        db.HrStaff.Remove(staff);
        AuditHelper.Append(db, tenant, user, "Personel kaydı kaldırıldı", "Dernek Ekibi");
        await db.SaveChangesAsync(ct);
    }

    private async Task<OrganizationTeam> FindTeamAsync(Guid tid, Guid id, CancellationToken ct) =>
        await db.OrganizationTeams.SingleOrDefaultAsync(t => t.TenantId == tid && t.Id == id, ct)
        ?? throw new InvalidOperationException("Ekip bulunamadı.");
    private async Task<HrStaff> FindStaffAsync(Guid tid, Guid id, CancellationToken ct) =>
        await db.HrStaff.SingleOrDefaultAsync(s => s.TenantId == tid && s.Id == id, ct)
        ?? throw new InvalidOperationException("Personel bulunamadı.");

    private static string Text(string? input, string label, int max, bool required = false)
    {
        var value = input?.Trim() ?? "";
        if (required && value.Length == 0) throw new InvalidOperationException($"{label} zorunludur.");
        if (value.Length > max) throw new InvalidOperationException($"{label} en fazla {max} karakter olabilir.");
        return value;
    }

    public static string DetectPhotoType(byte[] photo)
    {
        if (photo.Length == 0 || photo.Length > MaxPhotoBytes)
            throw new InvalidOperationException("Fotoğraf en fazla 2 MB olabilir.");
        var span = photo.AsSpan();
        if (span.Length >= 4 && span[0] == 0xff && span[1] == 0xd8 && span[2] == 0xff && span[^2] == 0xff && span[^1] == 0xd9) return "image/jpeg";
        if (span.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) && span.Length > 32 &&
            span.Slice(12, 4).SequenceEqual("IHDR"u8) && span.Slice(span.Length - 8, 4).SequenceEqual("IEND"u8))
            return "image/png";
        if (span.Length >= 20 && span[..4].SequenceEqual("RIFF"u8) && span.Slice(8, 4).SequenceEqual("WEBP"u8))
            return "image/webp";
        throw new InvalidOperationException("Yalnızca geçerli JPEG, PNG veya WebP fotoğraf yükleyebilirsiniz.");
    }
}
