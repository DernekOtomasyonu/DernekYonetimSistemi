using System.Globalization;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record SeasonInput(Guid CommandId,string Name,DateTime StartUtc,DateTime EndUtc);
public sealed record ProductInput(Guid CommandId,Guid OperationId,string Title,CampaignProductKind Kind,int? CapacityUnits=null,Guid? SpeciesRuleId=null);
public sealed record PriceInput(Guid CommandId,Guid ProductId,CurrencyCode Currency,decimal Amount,DateTime StartUtc,DateTime EndUtc);
public sealed record CatalogRevision(Guid Revision);
public sealed record PricePublishInput(Guid Revision, Guid? EvidenceId=null);
public sealed record SpeciesRuleInput(Guid CommandId,CampaignSpeciesKind Species,int CapacityUnitsPerRecord,Guid EvidenceId);
public sealed record SpeciesRuleReview(Guid Revision,Guid EvidenceId);
public sealed record RegionInput(Guid CommandId, string CountryCode, string Name, Guid? ParentId, string TimeZoneId);
public sealed record SiteInput(Guid CommandId, Guid RegionId, Guid? BranchId, string Name, string? TimeZoneId);
public sealed record SiteStatusInput(Guid Revision, bool Active);
public sealed record BranchOption(Guid Id, string Name);
public sealed record ProductQuote(Guid ProductId,Guid PriceId,CurrencyCode Currency,decimal UnitAmount,int Quantity,decimal TotalAmount,DateTime ValidUntilUtc);
public sealed record CampaignCatalogData(List<CampaignSeason> Seasons,List<CampaignProduct> Products,List<CampaignPrice> Prices, List<OperationRegion> Regions, List<OperationSite> Sites, List<BranchOption> Branches,List<CampaignSpeciesRule> Rules);

public sealed class CampaignCatalogService(DernekDbContext db,ITenantContext tenant,ICurrentUserContext user)
{
    private async Task<(Guid Tenant,Guid Actor)> ScopeAsync(CancellationToken ct)
    {
        var id=tenant.TenantId??throw new UnauthorizedAccessException();
        var actor=user.UserId??throw new UnauthorizedAccessException();
        await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.Finance,ct);
        if(!await db.Tenants.AnyAsync(x=>x.Id==id&&x.Status==TenantStatus.Active,ct))throw new UnauthorizedAccessException();
        return(id,actor);
    }
    private static void Dates(DateTime start,DateTime end)
    { if(start.Kind!=DateTimeKind.Utc||end.Kind!=DateTimeKind.Utc||start>=end)throw new InvalidOperationException("Geçerli UTC başlangıç ve bitiş tarihi giriniz."); }
    private static string Name(string value)=>!string.IsNullOrWhiteSpace(value)&&value.Trim().Length<=200?value.Trim():throw new InvalidOperationException("Ad zorunludur (en fazla 200 karakter).");
    private async Task SaveAsync(string action, CancellationToken ct)
    {
        AuditHelper.Append(db,tenant,user,action,"Kampanya Yönetimi");
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { db.ChangeTracker.Clear(); throw; }
    }
    public async Task<CampaignCatalogData> ListAsync(CancellationToken ct=default)
    {
        var(id,_)=await ScopeAsync(ct);
        return new(await db.CampaignSeasons.AsNoTracking().Where(x=>x.TenantId==id).OrderByDescending(x=>x.StartUtc).ToListAsync(ct),
            await db.CampaignProducts.AsNoTracking().Where(x=>x.TenantId==id).OrderBy(x=>x.Title).ToListAsync(ct),
            await db.CampaignPrices.AsNoTracking().Where(x=>x.TenantId==id).OrderByDescending(x=>x.StartUtc).ToListAsync(ct),
            await db.OperationRegions.AsNoTracking().Where(x=>x.TenantId==id).OrderBy(x=>x.CountryCode).ThenBy(x=>x.Name).ToListAsync(ct),
            await db.OperationSites.AsNoTracking().Where(x=>x.TenantId==id).OrderBy(x=>x.Name).ToListAsync(ct),
            await db.Branches.AsNoTracking().Where(x=>x.TenantId==id).OrderBy(x=>x.Name).Select(x=>new BranchOption(x.Id,x.Name)).ToListAsync(ct),
            await db.CampaignSpeciesRules.AsNoTracking().Where(x=>x.TenantId==id).OrderBy(x=>x.Species).ThenByDescending(x=>x.Version).ToListAsync(ct));
    }
    private static readonly HashSet<string> CountryCodes = CultureInfo.GetCultures(CultureTypes.SpecificCultures)
        .Select(c => new RegionInfo(c.Name).TwoLetterISORegionName)
        .Where(c => c.Length == 2 && c.All(char.IsAsciiLetterUpper)).ToHashSet(StringComparer.Ordinal);

    public async Task<Guid> CreateRegionAsync(RegionInput input, CancellationToken ct = default)
    {
        var (id, _) = await ScopeAsync(ct);
        var country = input.CountryCode?.Trim().ToUpperInvariant() ?? "";
        var name = input.Name?.Trim() ?? "";
        var zone = input.TimeZoneId?.Trim() ?? "";
        if (input.CommandId == Guid.Empty || !CountryCodes.Contains(country) || name.Length is < 1 or > 150 ||
            zone.Length is < 1 or > 100 || !TimeZoneInfo.TryFindSystemTimeZoneById(zone, out _) ||
            (zone != "UTC" && !TimeZoneInfo.TryConvertIanaIdToWindowsId(zone, out _)))
            throw new InvalidOperationException("Geçerli ISO ülke kodu, bölge adı ve IANA saat dilimi gereklidir.");
        var prior = await db.OperationRegions.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == input.CommandId, ct);
        if (prior is not null)
        {
            if (prior.CountryCode != country || prior.Name != name || prior.ParentId != input.ParentId || prior.TimeZoneId != zone)
                throw new InvalidOperationException("İşlem referansı başka bir bölge için kullanılmış.");
            return prior.Id;
        }
        if (input.ParentId is { } parent && !await db.OperationRegions.AnyAsync(x => x.TenantId == id && x.Id == parent && x.CountryCode == country, ct))
            throw new InvalidOperationException("Üst bölge aynı derneğe ve ülkeye ait olmalıdır.");
        var path = $"{input.ParentId?.ToString("N") ?? "root"}:{name.ToUpperInvariant()}";
        if (await db.OperationRegions.AnyAsync(x => x.TenantId == id && x.CountryCode == country && x.NormalizedPath == path, ct))
            throw new InvalidOperationException("Aynı konumda bu bölge adı zaten kayıtlı.");
        var row = new OperationRegion { Id = input.CommandId, TenantId = id, Code = $"RG-{input.CommandId:N}",
            CountryCode = country, ParentId = input.ParentId, Name = name, NormalizedPath = path, TimeZoneId = zone };
        db.OperationRegions.Add(row);
        await SaveAsync($"{row.Id} bölge oluşturuldu", ct);
        return row.Id;
    }

    public async Task<Guid> CreateSiteAsync(SiteInput input, CancellationToken ct = default)
    {
        var (id, actor) = await ScopeAsync(ct);
        var name = input.Name?.Trim() ?? "";
        var region = await db.OperationRegions.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == input.RegionId, ct)
            ?? throw new InvalidOperationException("Geçerli bir bölge seçiniz.");
        var zone = string.IsNullOrWhiteSpace(input.TimeZoneId) ? region.TimeZoneId : input.TimeZoneId.Trim();
        if (input.CommandId == Guid.Empty || name.Length is < 1 or > 150 || zone.Length > 100 ||
            !TimeZoneInfo.TryFindSystemTimeZoneById(zone, out _) ||
            (zone != "UTC" && !TimeZoneInfo.TryConvertIanaIdToWindowsId(zone, out _)))
            throw new InvalidOperationException("Saha adı ve IANA saat dilimi geçerli olmalıdır.");
        if (input.BranchId is { } branch && !await db.Branches.AnyAsync(x => x.TenantId == id && x.Id == branch, ct))
            throw new InvalidOperationException("Şube aynı derneğe ait olmalıdır.");
        var previous = await db.OperationSites.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id && x.Id == input.CommandId, ct);
        if (previous is not null)
        {
            if (previous.RegionId != input.RegionId || previous.BranchId != input.BranchId ||
                previous.Name != name || previous.TimeZoneId != zone)
                throw new InvalidOperationException("İşlem referansı başka bir saha için kullanılmış.");
            return previous.Id;
        }
        var normalized = name.ToUpperInvariant();
        if (await db.OperationSites.AnyAsync(x => x.TenantId == id && x.RegionId == region.Id && x.NormalizedName == normalized, ct))
            throw new InvalidOperationException("Aynı bölgede bu saha adı zaten kayıtlı.");
        var row = new OperationSite { Id = input.CommandId, TenantId = id, Code = $"SITE-{input.CommandId:N}",
            RegionId = region.Id, BranchId = input.BranchId, Name = name, NormalizedName = normalized, TimeZoneId = zone };
        db.OperationSites.Add(row);
        OperationOutbox.Append(db, id, actor, row.Id, row.Revision, OperationEventKind.SiteCreated);
        await SaveAsync($"{row.Id} saha sicili oluşturuldu", ct);
        return row.Id;
    }

    public async Task SetSiteStatusAsync(Guid key, SiteStatusInput input, CancellationToken ct = default)
    {
        var (id, actor) = await ScopeAsync(ct);
        var row = await db.OperationSites.SingleOrDefaultAsync(x => x.TenantId == id && x.Id == key, ct) ?? throw new KeyNotFoundException();
        if (row.Revision != input.Revision) throw new InvalidOperationException("Saha kaydı değişmiş.");
        if (row.Active == input.Active) return;
        row.Active = input.Active;
        row.Revision = Guid.NewGuid();
        OperationOutbox.Append(db, id, actor, row.Id, row.Revision, OperationEventKind.SiteStatusChanged);
        await SaveAsync($"{row.Id} saha durumu güncellendi", ct);
    }

    private async Task<CampaignSpeciesRule?> ValidateRuleLinkAsync(Guid id,CampaignOperation op,ProductInput input,CancellationToken ct)
    {
        if(input.SpeciesRuleId is not {} ruleId)return null;
        var rule=await db.CampaignSpeciesRules.SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==ruleId&&x.Status==SpeciesRuleStatus.Approved,ct);
        if(op.AidKind!=CampaignAidKind.Qurbani||input.Kind!=CampaignProductKind.FixedContribution||rule is null)
            throw new InvalidOperationException("Yalnız onaylı idari kural sürümü uygun sabit ürüne bağlanabilir.");
        return rule;
    }
    public async Task<Guid> CreateRuleAsync(SpeciesRuleInput input,CancellationToken ct=default)
    {
        var(id,actor)=await ScopeAsync(ct);
        if(input.CommandId==Guid.Empty||!Enum.IsDefined(input.Species)||input.CapacityUnitsPerRecord is <1 or >10000||
            !await db.EvidenceDocuments.AnyAsync(x=>x.TenantId==id&&x.Id==input.EvidenceId,ct))
            throw new InvalidOperationException("Geçerli uzman/kurum belge kaydı ve pozitif idari kapasite gerekir.");
        var prior=await db.CampaignSpeciesRules.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==input.CommandId,ct);
        if(prior is not null){if(prior.CreatedBy!=actor||prior.Species!=input.Species||prior.CapacityUnitsPerRecord!=input.CapacityUnitsPerRecord||prior.EvidenceId!=input.EvidenceId)throw new InvalidOperationException("İşlem referansı kullanılmış.");return prior.Id;}
        var version=(await db.CampaignSpeciesRules.Where(x=>x.TenantId==id&&x.Species==input.Species).Select(x=>(int?)x.Version).MaxAsync(ct)??0)+1;
        var row=new CampaignSpeciesRule{Id=input.CommandId,TenantId=id,Code=$"RULE-{input.CommandId:N}",Species=input.Species,Version=version,CapacityUnitsPerRecord=input.CapacityUnitsPerRecord,EvidenceId=input.EvidenceId,CreatedBy=actor};
        db.CampaignSpeciesRules.Add(row);OperationOutbox.Append(db,id,actor,row.Id,row.Revision,OperationEventKind.SpeciesRuleCreated);
        await SaveAsync($"{row.Id} kural taslağı kaydedildi",ct);return row.Id;
    }
    public async Task ReviewRuleAsync(Guid key,SpeciesRuleReview input,CancellationToken ct=default)
    {
        var(id,actor)=await ScopeAsync(ct);await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.Compliance,ct);
        var row=await db.CampaignSpeciesRules.SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==key,ct)??throw new KeyNotFoundException();
        if(row.Revision!=input.Revision||row.CreatedBy==actor||row.Status!=SpeciesRuleStatus.Draft||
            !await db.EvidenceDocuments.AnyAsync(x=>x.TenantId==id&&x.Id==input.EvidenceId,ct))
            throw new InvalidOperationException("Güncel belge kaydı bağımsız inceleme gerektirir.");
        row.Status=SpeciesRuleStatus.Approved;row.ApprovedBy=actor;row.ApprovedAtUtc=DateTime.UtcNow;row.ReviewEvidenceId=input.EvidenceId;row.Revision=Guid.NewGuid();
        OperationOutbox.Append(db,id,actor,row.Id,row.Revision,OperationEventKind.SpeciesRuleApproved);await SaveAsync($"{row.Id} idari kural onaylandı",ct);
    }
    public async Task RetireRuleAsync(Guid key,Guid revision,CancellationToken ct=default)
    {
        var(id,actor)=await ScopeAsync(ct);await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.Compliance,ct);
        var row=await db.CampaignSpeciesRules.SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==key,ct)??throw new KeyNotFoundException();
        if(row.Revision!=revision||row.Status!=SpeciesRuleStatus.Approved)throw new InvalidOperationException("Güncel onaylı kural gerekir.");
        // A version can be retired only after products are no longer offered; historical snapshots retain it.
        if(await db.CampaignProducts.AnyAsync(x=>x.TenantId==id&&x.SpeciesRuleId==key&&x.Enabled,ct))
            throw new InvalidOperationException("Kuralı kullanan ürünleri önce pasifleştiriniz.");
        row.Status=SpeciesRuleStatus.Retired;row.RetiredBy=actor;row.RetiredAtUtc=DateTime.UtcNow;row.Revision=Guid.NewGuid();
        OperationOutbox.Append(db,id,actor,row.Id,row.Revision,OperationEventKind.SpeciesRuleRetired);await SaveAsync($"{row.Id} kural arşive alındı",ct);
    }

    public async Task<ProductQuote> QuoteAsync(Guid productId,CurrencyCode currency,int quantity,CancellationToken ct=default)
    {
        var(id,_)=await ScopeAsync(ct);
        if(quantity<=0||!Enum.IsDefined(currency))throw new InvalidOperationException("Miktar veya para birimi geçersiz.");
        var now=DateTime.UtcNow;
        var price=await db.CampaignPrices.AsNoTracking().Where(x=>x.TenantId==id&&x.ProductId==productId&&x.Currency==currency&&x.Status==CampaignPriceStatus.Published&&x.StartUtc<=now&&now<x.EndUtc&&x.Product.Enabled&&x.Product.Operation.Status==CampaignOperationStatus.Active&&(x.Product.Operation.AidKind!=CampaignAidKind.Qurbani||(x.SpeciesRuleId!=null&&x.SpeciesRuleId==x.Product.SpeciesRuleId&&x.SpeciesRule!.Status==SpeciesRuleStatus.Approved&&x.ApprovalEvidenceId!=null))&&x.Product.Operation.StartUtc<=now&&now<x.Product.Operation.EndUtc&&(x.Product.Operation.SeasonId==null||(x.Product.Operation.Season!.Status==CampaignSeasonStatus.Active&&x.Product.Operation.Season.StartUtc<=now&&now<x.Product.Operation.Season.EndUtc))).SingleOrDefaultAsync(ct)
            ??throw new InvalidOperationException("Geçerli fiyat bulunamadı.");
        if(price.Amount>9999999999999999m/quantity)throw new InvalidOperationException("Toplam tutar sınırı aşıldı.");
        return new(productId,price.Id,currency,price.Amount,quantity,price.Amount*quantity,price.EndUtc);
    }
    public async Task<Guid> CreateSeasonAsync(SeasonInput input,CancellationToken ct=default)
    {
        var(id,actor)=await ScopeAsync(ct);Dates(input.StartUtc,input.EndUtc);var name=Name(input.Name);
        if(input.CommandId==Guid.Empty)throw new InvalidOperationException("İşlem referansı zorunludur.");
        var prior=await db.CampaignSeasons.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==input.CommandId,ct);
        if(prior!=null){if(prior.CreatedBy!=actor||prior.Name!=name||prior.StartUtc!=input.StartUtc||prior.EndUtc!=input.EndUtc)throw new InvalidOperationException("İşlem referansı kullanılmış.");return prior.Id;}
        var row=new CampaignSeason{Id=input.CommandId,TenantId=id,Code=$"SE-{input.CommandId:N}",Name=name,StartUtc=input.StartUtc,EndUtc=input.EndUtc,CreatedBy=actor};
        db.CampaignSeasons.Add(row);await SaveAsync($"{row.Id} dönem taslağı oluşturuldu",ct);return row.Id;
    }
    public async Task UpdateSeasonAsync(Guid key,Guid revision,SeasonInput input,CancellationToken ct=default)
    {
        var(id,_)=await ScopeAsync(ct);Dates(input.StartUtc,input.EndUtc);var name=Name(input.Name);
        var row=await db.CampaignSeasons.SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==key,ct)??throw new KeyNotFoundException();
        if(row.Status!=CampaignSeasonStatus.Draft||row.Revision!=revision)throw new InvalidOperationException("Yalnız güncel dönem taslağı düzenlenebilir.");
        if(await db.CampaignOperations.AnyAsync(x=>x.TenantId==id&&x.SeasonId==key&&(x.StartUtc<input.StartUtc||x.EndUtc>input.EndUtc),ct))throw new InvalidOperationException("Mevcut kampanyalar tarih aralığı dışında kalamaz.");
        row.Name=name;row.StartUtc=input.StartUtc;row.EndUtc=input.EndUtc;row.Revision=Guid.NewGuid();await SaveAsync($"{row.Id} dönem taslağı güncellendi",ct);
    }
    public async Task SetSeasonStatusAsync(Guid key,Guid revision,bool close,CancellationToken ct=default)
    {
        var(id,actor)=await ScopeAsync(ct);
        var row=await db.CampaignSeasons.SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==key,ct)??throw new KeyNotFoundException();
        if(row.Revision!=revision)throw new InvalidOperationException("Dönem değişmiş.");
        if(close){
            if(row.Status!=CampaignSeasonStatus.Active||await db.CampaignOperations.AnyAsync(x=>x.TenantId==id&&x.SeasonId==key&&x.Status!=CampaignOperationStatus.Closed,ct))throw new InvalidOperationException("Açık kampanyalar kapanmalıdır.");
            row.Status=CampaignSeasonStatus.Closed;
        }else{
            if(row.Status!=CampaignSeasonStatus.Draft||row.CreatedBy==actor||row.EndUtc<=DateTime.UtcNow)throw new InvalidOperationException("Dönem farklı bir yönetici tarafından onaylanmalıdır.");
            await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.Compliance,ct);
            row.Status=CampaignSeasonStatus.Active;
        }
        row.Revision=Guid.NewGuid();await SaveAsync($"{row.Id} dönem durumu güncellendi",ct);
    }
    public async Task<Guid> CreateProductAsync(ProductInput input,CancellationToken ct=default)
    {
        var(id,_)=await ScopeAsync(ct);var name=Name(input.Title);
        if(input.CommandId==Guid.Empty||!Enum.IsDefined(input.Kind)||input.CapacityUnits is <=0)throw new InvalidOperationException("Ürün türü veya referans geçersiz.");
        var prior=await db.CampaignProducts.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==input.CommandId,ct);
        if(prior!=null){if(prior.OperationId!=input.OperationId||prior.Title!=name||prior.Kind!=input.Kind||prior.CapacityUnits!=input.CapacityUnits||prior.SpeciesRuleId!=input.SpeciesRuleId)throw new InvalidOperationException("İşlem referansı kullanılmış.");return prior.Id;}
        var op=await db.CampaignOperations.SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==input.OperationId,ct)??throw new KeyNotFoundException();
        var rule=await ValidateRuleLinkAsync(id,op,input,ct);
        if(op.Status==CampaignOperationStatus.Closed)throw new InvalidOperationException("Kapalı kampanyaya ürün eklenemez.");
        if(await db.CampaignProducts.AnyAsync(x=>x.TenantId==id&&x.OperationId==op.Id&&x.Title==name,ct))throw new InvalidOperationException("Ürün adı zaten kayıtlı.");
        var row=new CampaignProduct{Id=input.CommandId,TenantId=id,Code=$"PR-{input.CommandId:N}",OperationId=op.Id,Title=name,Kind=input.Kind,CapacityUnits=input.CapacityUnits,SpeciesRuleId=input.SpeciesRuleId};
        db.CampaignProducts.Add(row);op.Revision=Guid.NewGuid();if(rule is not null)rule.Revision=Guid.NewGuid();await SaveAsync($"{row.Id} ürün oluşturuldu",ct);return row.Id;
    }
    public async Task UpdateProductAsync(Guid key,Guid revision,ProductInput input,CancellationToken ct=default)
    {
        var(id,_)=await ScopeAsync(ct);var name=Name(input.Title);
        var row=await db.CampaignProducts.Include(x=>x.Operation).SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==key,ct)??throw new KeyNotFoundException();
        if(row.Revision!=revision||row.Operation.Status==CampaignOperationStatus.Closed||input.OperationId!=row.OperationId||!Enum.IsDefined(input.Kind)||input.CapacityUnits is <=0)throw new InvalidOperationException("Ürün veya kampanya değişmiş.");
        if(await db.CampaignProducts.AnyAsync(x=>x.TenantId==id&&x.OperationId==row.OperationId&&x.Title==name&&x.Id!=key,ct))throw new InvalidOperationException("Ürün adı zaten kayıtlı.");
        var rule=await ValidateRuleLinkAsync(id,row.Operation,input,ct);
        if(input.SpeciesRuleId!=row.SpeciesRuleId&&await db.CapacityReservations.AnyAsync(x=>x.TenantId==id&&x.ProductId==key&&(x.Status==CapacityReservationStatus.Active||x.Status==CapacityReservationStatus.Converted),ct))
            throw new InvalidOperationException("Ayrılmış ürünün kural sürümü değiştirilemez.");
        if(input.Kind!=row.Kind&&await db.CampaignPrices.AnyAsync(x=>x.TenantId==id&&x.ProductId==key,ct))throw new InvalidOperationException("Fiyat kaydı olan ürünün finansman modeli değiştirilemez.");
        if(input.CapacityUnits.HasValue)
        {
            var now=DateTime.UtcNow;
            var committed=await db.CapacityReservations.Where(x=>x.TenantId==id&&x.ProductId==key&&(x.Status==CapacityReservationStatus.Converted||x.Status==CapacityReservationStatus.Active&&x.ExpiresAtUtc>now)).SumAsync(x=>(long)x.Units,ct);
            if(input.CapacityUnits<committed)throw new InvalidOperationException("Kapasite mevcut ayrılan birimlerin altına düşürülemez.");
        }
        row.CapacityUnits=input.CapacityUnits;row.SpeciesRuleId=input.SpeciesRuleId;if(rule is not null)rule.Revision=Guid.NewGuid();
        row.Title=name;row.Kind=input.Kind;row.Revision=Guid.NewGuid();row.Operation.Revision=Guid.NewGuid();await SaveAsync($"{row.Id} ürün güncellendi",ct);
    }
    public async Task SetProductEnabledAsync(Guid key,Guid revision,bool enabled,CancellationToken ct=default)
    {
        var(id,_)=await ScopeAsync(ct);
        var row=await db.CampaignProducts.Include(x=>x.Operation).SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==key,ct)??throw new KeyNotFoundException();
        if(row.Revision!=revision||row.Operation.Status==CampaignOperationStatus.Closed)throw new InvalidOperationException("Ürün veya kampanya değişmiş.");
        if(enabled&&row.SpeciesRuleId.HasValue)
        {
            var rule=await db.CampaignSpeciesRules.SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==row.SpeciesRuleId&&x.Status==SpeciesRuleStatus.Approved,ct)
                ??throw new InvalidOperationException("Ürünün kural sürümü arşivde.");
            rule.Revision=Guid.NewGuid();
        }
        row.Enabled=enabled;row.Revision=Guid.NewGuid();row.Operation.Revision=Guid.NewGuid();await SaveAsync($"{row.Id} ürün durumu güncellendi",ct);
    }
    public async Task<Guid> CreatePriceAsync(PriceInput input,CancellationToken ct=default)
    {
        var(id,actor)=await ScopeAsync(ct);Dates(input.StartUtc,input.EndUtc);
        if(input.CommandId==Guid.Empty||!Enum.IsDefined(input.Currency)||input.Amount<=0||input.Amount>9999999999999999m||decimal.Round(input.Amount,2)!=input.Amount)throw new InvalidOperationException("Geçerli fiyat ve para birimi giriniz.");
        var prior=await db.CampaignPrices.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==input.CommandId,ct);
        if(prior!=null){if(prior.CreatedBy!=actor||prior.ProductId!=input.ProductId||prior.Currency!=input.Currency||prior.Amount!=input.Amount||prior.StartUtc!=input.StartUtc||prior.EndUtc!=input.EndUtc)throw new InvalidOperationException("İşlem referansı kullanılmış.");return prior.Id;}
        var product=await db.CampaignProducts.Include(x=>x.Operation).SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==input.ProductId,ct)??throw new KeyNotFoundException();
        if(!product.Enabled||product.Operation.Status==CampaignOperationStatus.Closed||input.StartUtc<product.Operation.StartUtc||input.EndUtc>product.Operation.EndUtc)throw new InvalidOperationException("Fiyat aralığı kampanya döneminde olmalıdır.");
        var row=new CampaignPrice{Id=input.CommandId,TenantId=id,Code=$"PV-{input.CommandId:N}",ProductId=product.Id,SpeciesRuleId=product.SpeciesRuleId,Currency=input.Currency,Amount=input.Amount,StartUtc=input.StartUtc,EndUtc=input.EndUtc,CreatedBy=actor};
        db.CampaignPrices.Add(row);product.Revision=Guid.NewGuid();product.Operation.Revision=Guid.NewGuid();await SaveAsync($"{row.Id} fiyat taslağı oluşturuldu",ct);return row.Id;
    }
    public async Task UpdatePriceAsync(Guid key,Guid revision,PriceInput input,CancellationToken ct=default)
    {
        var(id,_)=await ScopeAsync(ct);Dates(input.StartUtc,input.EndUtc);
        if(!Enum.IsDefined(input.Currency)||input.Amount<=0||input.Amount>9999999999999999m||decimal.Round(input.Amount,2)!=input.Amount)throw new InvalidOperationException("Geçerli fiyat giriniz.");
        var row=await db.CampaignPrices.Include(x=>x.Product).ThenInclude(x=>x.Operation).SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==key,ct)??throw new KeyNotFoundException();
        if(row.Revision!=revision||row.Status!=CampaignPriceStatus.Draft||input.ProductId!=row.ProductId||!row.Product.Enabled||row.Product.Operation.Status==CampaignOperationStatus.Closed||input.StartUtc<row.Product.Operation.StartUtc||input.EndUtc>row.Product.Operation.EndUtc)
            throw new InvalidOperationException("Yalnız geçerli fiyat taslağı düzenlenebilir.");
        row.SpeciesRuleId=row.Product.SpeciesRuleId;row.Amount=input.Amount;row.Currency=input.Currency;row.StartUtc=input.StartUtc;row.EndUtc=input.EndUtc;row.Revision=Guid.NewGuid();row.Product.Operation.Revision=Guid.NewGuid();await SaveAsync($"{row.Id} fiyat taslağı güncellendi",ct);
    }
    public async Task PublishPriceAsync(Guid key,Guid revision,CancellationToken ct=default,Guid? evidenceId=null)
    {
        var(id,actor)=await ScopeAsync(ct);
        await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.Compliance,ct);
        var row=await db.CampaignPrices.Include(x=>x.Product).ThenInclude(x=>x.Operation).SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==key,ct)??throw new KeyNotFoundException();
        if(row.Revision!=revision||row.Status!=CampaignPriceStatus.Draft||row.CreatedBy==actor||!row.Product.Enabled||row.Product.Operation.Status==CampaignOperationStatus.Closed||row.StartUtc<row.Product.Operation.StartUtc||row.EndUtc>row.Product.Operation.EndUtc||row.EndUtc<=DateTime.UtcNow)
            throw new InvalidOperationException("Fiyatı farklı bir yönetici onaylamalı; ürün ve dönem geçerli olmalıdır.");
        if(row.SpeciesRuleId!=row.Product.SpeciesRuleId)throw new InvalidOperationException("Fiyat sürümünün kural bağı değişmiş; taslağı yeniden düzenleyiniz.");
        if(row.SpeciesRuleId.HasValue && (!evidenceId.HasValue||
            !await db.EvidenceDocuments.AnyAsync(x=>x.TenantId==id&&x.Id==evidenceId,ct)||
            !await db.CampaignSpeciesRules.AnyAsync(x=>x.TenantId==id&&x.Id==row.SpeciesRuleId&&x.Status==SpeciesRuleStatus.Approved,ct)))
            throw new InvalidOperationException("Kural bağlı fiyat için ayrı onay belgesi zorunludur.");
        if(evidenceId.HasValue&&!await db.EvidenceDocuments.AnyAsync(x=>x.TenantId==id&&x.Id==evidenceId,ct))throw new InvalidOperationException("Belge bulunamadı.");
        if(await db.CampaignPrices.AnyAsync(x=>x.TenantId==id&&x.ProductId==row.ProductId&&x.Currency==row.Currency&&x.Status==CampaignPriceStatus.Published&&x.StartUtc<row.EndUtc&&row.StartUtc<x.EndUtc,ct))
            throw new InvalidOperationException("Yayınlanan fiyat dönemiyle çakışıyor.");
        // Aynı ürünün paralel fiyat onayları ortak concurrency token üzerinde çakışır.
        row.ApprovalEvidenceId=evidenceId;row.Product.Revision=Guid.NewGuid();row.Product.Operation.Revision=Guid.NewGuid();row.Status=CampaignPriceStatus.Published;row.ApprovedBy=actor;row.Revision=Guid.NewGuid();
        await SaveAsync($"{row.Id} fiyat sürümü yayınlandı",ct);
    }
    public async Task RetirePriceAsync(Guid key,SpeciesRuleReview input,CancellationToken ct=default)
    {
        var(id,actor)=await ScopeAsync(ct);await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.Compliance,ct);
        var row=await db.CampaignPrices.Include(x=>x.Product).ThenInclude(x=>x.Operation).SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==key,ct)??throw new KeyNotFoundException();
        if(row.Revision!=input.Revision||row.Status!=CampaignPriceStatus.Published||
           !await db.EvidenceDocuments.AnyAsync(x=>x.TenantId==id&&x.Id==input.EvidenceId,ct))
            throw new InvalidOperationException("Güncel yayınlı fiyat ve arşiv belgesi gerekir.");
        var now=DateTime.UtcNow;
        if(await db.CapacityReservations.AnyAsync(x=>x.TenantId==id&&x.OrderLine.PriceId==key&&x.Status==CapacityReservationStatus.Active&&x.ExpiresAtUtc>now,ct))
            throw new InvalidOperationException("Geçerli rezervasyonun fiyat sürümü arşive alınamaz.");
        row.Status=CampaignPriceStatus.Retired;row.RetiredBy=actor;row.RetiredAtUtc=now;row.RetirementEvidenceId=input.EvidenceId;row.Revision=Guid.NewGuid();
        row.Product.Revision=Guid.NewGuid();row.Product.Operation.Revision=Guid.NewGuid();
        await SaveAsync($"{row.Id} fiyat sürümü arşive alındı",ct);
    }

}
