using Dernek.Business.Dtos;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public interface IDigitalEnterpriseService
{
    Task<List<DigitalChannelMetric>> ListChannelsAsync(CancellationToken ct = default);
    Task ToggleChannelAsync(Guid id, CancellationToken ct = default);
    Task SetChannelEnabledAsync(Guid id, bool enabled, CancellationToken ct = default);
    Task<List<ContentArticle>> ListArticlesAsync(CancellationToken ct = default);
    Task AddArticleAsync(string title, ArticleChannel channel, ArticleLanguage language, CancellationToken ct = default);
    Task<List<LedgerEntry>> ListLedgerAsync(CancellationToken ct = default);
    Task AddCrmAsync(NewCrmContactDto input, CancellationToken ct = default);
    Task<List<CrmContact>> ListCrmAsync(CancellationToken ct = default);
    Task<List<HrStaff>> ListHrAsync(CancellationToken ct = default);
    Task<List<IntegrationItem>> ListIntegrationsAsync(CancellationToken ct = default);
    Task ToggleIntegrationAsync(Guid id, CancellationToken ct = default);
    Task<List<ProductivityTask>> ListTasksAsync(CancellationToken ct = default);
    Task ToggleTaskAsync(Guid id, CancellationToken ct = default);
    Task AddTaskAsync(string title, string workflow, CancellationToken ct = default);
    Task AddTaskAsync(string title, string workflow, DateTime dueDate, string assignee, TaskPriority priority, CancellationToken ct = default);
}

public sealed class DigitalEnterpriseService : IDigitalEnterpriseService
{
    private readonly DernekDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ICurrentUserContext _user;
    public DigitalEnterpriseService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user)
    { _db = db; _tenant = tenant; _user = user; }

    public async Task<List<DigitalChannelMetric>> ListChannelsAsync(CancellationToken ct = default)
    { var db = _db; return await db.DigitalChannels.AsNoTracking().ToListAsync(ct); }

    public async Task ToggleChannelAsync(Guid id, CancellationToken ct = default)
    { var db = _db; var x = await db.DigitalChannels.FirstOrDefaultAsync(c => c.Id == id, ct); if (x is not null) { x.Enabled = !x.Enabled; await db.SaveChangesAsync(ct); } }

    public async Task SetChannelEnabledAsync(Guid id, bool enabled, CancellationToken ct = default)
    {
        if (!_tenant.TenantId.HasValue) throw new InvalidOperationException("Dernek seçilmelidir.");
        var channel = await _db.DigitalChannels.FirstOrDefaultAsync(c => c.Id == id && c.TenantId == _tenant.TenantId, ct)
            ?? throw new InvalidOperationException("Kanal bulunamadı.");
        channel.Enabled = enabled;
        await _db.SaveChangesAsync(ct);
    }

    public async Task<List<ContentArticle>> ListArticlesAsync(CancellationToken ct = default)
    { var db = _db; return await db.Articles.AsNoTracking().OrderByDescending(a => a.PublishedDate).ToListAsync(ct); }

    public async Task AddArticleAsync(string title, ArticleChannel channel, ArticleLanguage language, CancellationToken ct = default)
    {
        var db = _db;
        db.Articles.Add(new ContentArticle { Code = await CodeHelper.NextAsync(db.Articles, "ICR", 904, ct), Title = title, Channel = channel, Author = _user.UserName, Language = language, PublishedDate = DateTime.UtcNow.Date, Views = 1, SeoScore = 90, Status = ArticleStatus.Published });
        AuditHelper.Append(db, _tenant, _user, $"Yeni içerik yayınlandı: {title}", "İçerik Yönetimi");
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<LedgerEntry>> ListLedgerAsync(CancellationToken ct = default)
    {
        await PermissionPolicy.EnsureConfiguredAsync(_db,_tenant.TenantId,_user.UserId,PermissionArea.Accounting,ct); var db = _db; return await db.LedgerEntries.AsNoTracking().OrderByDescending(l => l.Date).ToListAsync(ct); }

    public async Task AddCrmAsync(NewCrmContactDto input, CancellationToken ct=default)
    {
        var tenant=_tenant.TenantId??throw new UnauthorizedAccessException();
        var actor=_user.UserId??throw new UnauthorizedAccessException();
        await PermissionPolicy.EnsureAsync(_db,tenant,actor,PermissionArea.AccessManagement,ct);
        if(string.IsNullOrWhiteSpace(input.ContactName)||input.ContactName.Trim().Length>200||string.IsNullOrWhiteSpace(input.Owner)||input.Owner.Trim().Length>200||input.Organization?.Length>200||input.EstimatedValueTry<0||input.EstimatedValueTry>9999999999999999m||decimal.Round(input.EstimatedValueTry,2)!=input.EstimatedValueTry||!Enum.IsDefined(input.Stage)||input.NextFollowUp==default)
            throw new InvalidOperationException("İletişim kişisi, sorumlu, aşama, takip tarihi ve tutar bilgilerini kontrol ediniz.");
        var row=new CrmContact{TenantId=tenant,Code=$"CRM-{Guid.NewGuid():N}",ContactName=input.ContactName.Trim(),Organization=input.Organization?.Trim()??"",Stage=input.Stage,Owner=input.Owner.Trim(),EstimatedValueTry=input.EstimatedValueTry,NextFollowUp=DateTime.SpecifyKind(input.NextFollowUp.Date,DateTimeKind.Utc)};
        _db.CrmContacts.Add(row);AuditHelper.Append(_db,_tenant,_user,$"{row.Code} iş ortağı kaydedildi","CRM");await _db.SaveChangesAsync(ct);
    }
    public async Task<List<CrmContact>> ListCrmAsync(CancellationToken ct = default)
    { var db = _db; return await db.CrmContacts.AsNoTracking().OrderByDescending(c => c.EstimatedValueTry).ToListAsync(ct); }

    public async Task<List<HrStaff>> ListHrAsync(CancellationToken ct = default)
    { var db = _db; return await db.HrStaff.AsNoTracking().ToListAsync(ct); }

    public async Task<List<IntegrationItem>> ListIntegrationsAsync(CancellationToken ct = default)
    { var db = _db; return await db.Integrations.AsNoTracking().ToListAsync(ct); }

    public async Task ToggleIntegrationAsync(Guid id, CancellationToken ct = default)
    {
        await Task.CompletedTask;
        throw new InvalidOperationException("Doğrulanmış servis adaptörü kurulmadan bağlantı etkinleştirilemez.");
    }

    public async Task<List<ProductivityTask>> ListTasksAsync(CancellationToken ct = default)
    { var db = _db; return await db.ProductivityTasks.AsNoTracking().OrderBy(t => t.Completed).ThenBy(t => t.DueDate).ToListAsync(ct); }

    public async Task ToggleTaskAsync(Guid id, CancellationToken ct = default)
    { var db = _db; var x = await db.ProductivityTasks.FirstOrDefaultAsync(t => t.Id == id, ct); if (x is not null) { x.Completed = !x.Completed; await db.SaveChangesAsync(ct); } }

    public Task AddTaskAsync(string title, string workflow, CancellationToken ct = default)
        => AddTaskAsync(title, workflow, DateTime.UtcNow.Date.AddDays(7), _user.UserName, TaskPriority.Normal, ct);

    public async Task AddTaskAsync(string title, string workflow, DateTime dueDate, string assignee, TaskPriority priority, CancellationToken ct = default)
    {
        if (!_tenant.TenantId.HasValue) throw new InvalidOperationException("Dernek seçilmelidir.");
        if (string.IsNullOrWhiteSpace(title)) throw new InvalidOperationException("Görev başlığı zorunludur.");
        if (!Enum.IsDefined(priority)) throw new InvalidOperationException("Geçersiz öncelik.");
        title = title.Trim();
        var db = _db;
        db.ProductivityTasks.Add(new ProductivityTask { Code = await CodeHelper.NextAsync(db.ProductivityTasks, "VR", 10, ct), Title = title, Workflow = workflow.Trim(), Assignee = string.IsNullOrWhiteSpace(assignee) ? _user.UserName : assignee.Trim(), DueDate = DateTime.SpecifyKind(dueDate.Date, DateTimeKind.Utc), Priority = priority, Completed = false });
        AuditHelper.Append(db, _tenant, _user, $"Yeni iş akışı görevi eklendi: {title}", "Verimlilik Araçları");
        await db.SaveChangesAsync(ct);
    }
}
