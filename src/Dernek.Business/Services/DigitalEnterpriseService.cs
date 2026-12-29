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
    Task SetTaskCompletedAsync(Guid id, bool completed, CancellationToken ct = default);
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

    private async Task<Guid> AuthorizeAsync(CancellationToken ct) =>
        (await PermissionPolicy.ScopeAsync(_db, _tenant, _user, PermissionArea.AccessManagement, ct)).Tenant;

    private async Task<IQueryable<T>> ScopedAsync<T>(CancellationToken ct) where T : TenantEntity
    {
        var tenant = await AuthorizeAsync(ct);
        return _db.Set<T>().AsNoTracking().Where(x => x.TenantId == tenant);
    }

    public async Task<List<DigitalChannelMetric>> ListChannelsAsync(CancellationToken ct = default) =>
        await (await ScopedAsync<DigitalChannelMetric>(ct)).ToListAsync(ct);

    public Task SetChannelEnabledAsync(Guid id, bool enabled, CancellationToken ct = default) =>
        CommandTransaction.RunAsync(_db, id, async () =>
        {
            var channels = (await ScopedAsync<DigitalChannelMetric>(ct)).Where(c => c.Id == id);
            if (!await channels.AnyAsync(ct)) throw new InvalidOperationException("Kanal bulunamadı.");
            if (await channels.Where(c => c.Enabled != enabled).ExecuteUpdateAsync(s => s.SetProperty(c => c.Enabled, enabled)
                .SetProperty(c => c.UpdatedAtUtc, DateTime.UtcNow), ct) == 1)
            {
                AuditHelper.Append(_db, _tenant, _user, $"{id} kanal tercihi güncellendi", "Ayarlar");
                await _db.SaveChangesAsync(ct);
            }
            return id;
        }, ct);

    public async Task<List<ContentArticle>> ListArticlesAsync(CancellationToken ct = default)
        => await (await ScopedAsync<ContentArticle>(ct)).OrderByDescending(a => a.PublishedDate).ToListAsync(ct);

    public async Task AddArticleAsync(string title, ArticleChannel channel, ArticleLanguage language, CancellationToken ct = default)
    {
        var db = _db;
        var tenant = await AuthorizeAsync(ct);
        if (string.IsNullOrWhiteSpace(title) || !Enum.IsDefined(channel) || !Enum.IsDefined(language))
            throw new InvalidOperationException("İçerik başlığı, kanal ve dil gereklidir.");
        var article = new ContentArticle { TenantId = tenant, Code = CodeHelper.New("ICR"), Title = title.Trim(),
            Channel = channel, Author = _user.UserName, Language = language, Status = ArticleStatus.Draft };
        db.Articles.Add(article);
        AuditHelper.Append(db, _tenant, _user, $"{article.Code} içerik taslağı kaydedildi", "İçerik Yönetimi");
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<LedgerEntry>> ListLedgerAsync(CancellationToken ct = default)
    {
        var (tenant, _) = await PermissionPolicy.ScopeAsync(_db, _tenant, _user, PermissionArea.Accounting, ct);
        return await _db.LedgerEntries.AsNoTracking().Where(l => l.TenantId == tenant)
            .OrderByDescending(l => l.Date).ToListAsync(ct);
    }

    public async Task AddCrmAsync(NewCrmContactDto input, CancellationToken ct=default)
    {
        var tenant = await AuthorizeAsync(ct);
        if(string.IsNullOrWhiteSpace(input.ContactName)||input.ContactName.Trim().Length>200||string.IsNullOrWhiteSpace(input.Owner)||input.Owner.Trim().Length>200||input.Organization?.Length>200||input.EstimatedValueTry<0||input.EstimatedValueTry>9999999999999999m||decimal.Round(input.EstimatedValueTry,2)!=input.EstimatedValueTry||!Enum.IsDefined(input.Stage)||input.NextFollowUp==default)
            throw new InvalidOperationException("İletişim kişisi, sorumlu, aşama, takip tarihi ve tutar bilgilerini kontrol ediniz.");
        var row=new CrmContact{TenantId=tenant,Code=$"CRM-{Guid.NewGuid():N}",ContactName=input.ContactName.Trim(),Organization=input.Organization?.Trim()??"",Stage=input.Stage,Owner=input.Owner.Trim(),EstimatedValueTry=input.EstimatedValueTry,NextFollowUp=DateTime.SpecifyKind(input.NextFollowUp.Date,DateTimeKind.Utc)};
        _db.CrmContacts.Add(row);AuditHelper.Append(_db,_tenant,_user,$"{row.Code} iş ortağı kaydedildi","CRM");await _db.SaveChangesAsync(ct);
    }
    public async Task<List<CrmContact>> ListCrmAsync(CancellationToken ct = default)
        => await (await ScopedAsync<CrmContact>(ct)).OrderByDescending(c => c.EstimatedValueTry).ToListAsync(ct);

    public async Task<List<HrStaff>> ListHrAsync(CancellationToken ct = default)
        => await (await ScopedAsync<HrStaff>(ct)).ToListAsync(ct);

    public async Task<List<IntegrationItem>> ListIntegrationsAsync(CancellationToken ct = default)
        => await (await ScopedAsync<IntegrationItem>(ct)).ToListAsync(ct);

    public async Task ToggleIntegrationAsync(Guid id, CancellationToken ct = default)
    {
        await AuthorizeAsync(ct);
        throw new InvalidOperationException("Doğrulanmış servis adaptörü kurulmadan bağlantı etkinleştirilemez.");
    }

    public async Task<List<ProductivityTask>> ListTasksAsync(CancellationToken ct = default)
        => await (await ScopedAsync<ProductivityTask>(ct)).OrderBy(t => t.Completed).ThenBy(t => t.DueDate).ToListAsync(ct);

    public Task SetTaskCompletedAsync(Guid id, bool completed, CancellationToken ct = default) =>
        CommandTransaction.RunAsync(_db, id, async () =>
        {
            var tasks = (await ScopedAsync<ProductivityTask>(ct)).Where(t => t.Id == id);
            var code = await tasks.Select(t => t.Code).SingleOrDefaultAsync(ct)
                ?? throw new InvalidOperationException("Görev bulunamadı.");
            if (await tasks.Where(t => t.Completed != completed).ExecuteUpdateAsync(s => s.SetProperty(t => t.Completed, completed)
                .SetProperty(t => t.UpdatedAtUtc, DateTime.UtcNow), ct) == 1)
            {
                AuditHelper.Append(_db, _tenant, _user, $"{code} görev {(completed ? "tamamlandı" : "yeniden açıldı")}", "Verimlilik Araçları");
                await _db.SaveChangesAsync(ct);
            }
            return id;
        }, ct);

    public Task AddTaskAsync(string title, string workflow, CancellationToken ct = default)
        => AddTaskAsync(title, workflow, DateTime.UtcNow.Date.AddDays(7), _user.UserName, TaskPriority.Normal, ct);

    public async Task AddTaskAsync(string title, string workflow, DateTime dueDate, string assignee, TaskPriority priority, CancellationToken ct = default)
    {
        var tenant = await AuthorizeAsync(ct);
        if (dueDate == default) throw new InvalidOperationException("Son tarih gereklidir.");
        if (string.IsNullOrWhiteSpace(title)) throw new InvalidOperationException("Görev başlığı zorunludur.");
        if (!Enum.IsDefined(priority)) throw new InvalidOperationException("Geçersiz öncelik.");
        title = title.Trim();
        var db = _db;
        var task = new ProductivityTask { TenantId = tenant, Code = CodeHelper.New("VR"), Title = title, Workflow = workflow?.Trim() ?? "", Assignee = string.IsNullOrWhiteSpace(assignee) ? _user.UserName : assignee.Trim(), DueDate = DateTime.SpecifyKind(dueDate.Date, DateTimeKind.Utc), Priority = priority, Completed = false };
        db.ProductivityTasks.Add(task);
        AuditHelper.Append(db, _tenant, _user, $"{task.Code} iş akışı görevi eklendi", "Verimlilik Araçları");
        await db.SaveChangesAsync(ct);
    }
}
