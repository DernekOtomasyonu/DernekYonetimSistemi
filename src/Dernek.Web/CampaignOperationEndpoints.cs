using System.Security.Claims;
using Dernek.Business.Services;
using Dernek.Common.Constants;
using Dernek.Data.Tenancy;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Web;

internal static class CampaignOperationEndpoints
{
    public static void MapCampaignOperations(this WebApplication app)
    {
        var group = MapTenantApi(app, "/api/v1/campaign-operations");
        group.MapGet("/request-token", (HttpContext http, IAntiforgery anti) => Results.Ok(new { token = anti.GetAndStoreTokens(http).RequestToken }));
        group.MapGet("/tracking-codes", async (Guid operationId, OperationLabelService service, CancellationToken ct) =>
            Results.Ok(await service.ListAsync(operationId, ct)));
        group.MapPost("/tracking-codes", async (LabelInput input, OperationLabelService service, CancellationToken ct) =>
            Results.Ok(new { id = await service.IssueAsync(input, ct) }));
        group.MapGet("/tracking-codes/{id:guid}/label", async (Guid id, OperationLabelService service, CancellationToken ct) =>
            Results.Ok(await service.PrintAsync(id, ct)));
        group.MapPost("/tracking-codes/resolve", async (LabelScan input, OperationLabelService service, CancellationToken ct) =>
            Results.Ok(await service.ResolveAsync(input, ct)));
        group.MapPost("/tracking-codes/{id:guid}/revoke", async (Guid id, LabelRevoke input, OperationLabelService service, CancellationToken ct) =>
        {
            await service.RevokeAsync(id, input, ct);
            return Results.NoContent();
        });
        group.MapGet("/plans", async (Guid operationId, CampaignAllocationService service, CancellationToken ct) =>
            Results.Ok(await service.ListAsync(operationId, ct)));
        group.MapPost("/plans", async (AllocationPlanInput input, CampaignAllocationService service, CancellationToken ct) =>
            Results.Ok(new { id = await service.CreateAsync(input, ct) }));
        group.MapGet("/plans/{id:guid}", async (Guid id, int? offset, CampaignAllocationService service, CancellationToken ct) =>
            Results.Ok(await service.GetAsync(id, offset ?? 0, ct)));
        group.MapGet("/plans/{id:guid}/items/{itemId:guid}/slots", async (Guid id, Guid itemId, CampaignAllocationService service, CancellationToken ct) =>
            Results.Ok(await service.SlotOptionsAsync(id, itemId, ct)));
        group.MapPatch("/plans/{id:guid}/items/{itemId:guid}", async (Guid id, Guid itemId, AllocationEdit input, CampaignAllocationService service, CancellationToken ct) =>
        {
            await service.EditAsync(id, itemId, input, ct);
            return Results.NoContent();
        });
        group.MapPost("/plans/{id:guid}/approve", async (Guid id, GroupRevision input, CampaignAllocationService service, CancellationToken ct) =>
        {
            await service.TransitionAsync(id, input.Revision, Dernek.Domain.Entities.AllocationPlanStatus.Approved, ct);
            return Results.NoContent();
        });
        group.MapPost("/plans/{id:guid}/commit", async (Guid id, GroupRevision input, CampaignAllocationService service, CancellationToken ct) =>
        {
            await service.TransitionAsync(id, input.Revision, Dernek.Domain.Entities.AllocationPlanStatus.Committed, ct);
            return Results.NoContent();
        });
        group.MapPost("/plans/{id:guid}/cancel", async (Guid id, GroupRevision input, CampaignAllocationService service, CancellationToken ct) =>
        {
            await service.TransitionAsync(id, input.Revision, Dernek.Domain.Entities.AllocationPlanStatus.Cancelled, ct);
            return Results.NoContent();
        });
        group.MapPost("/plans/{id:guid}/reversal", async (Guid id, PlanReversal input, CampaignAllocationService service, CancellationToken ct) =>
        {
            await service.RequestReversalAsync(id, input, ct);
            return Results.NoContent();
        });
        group.MapPost("/plans/{id:guid}/reversal/approve", async (Guid id, GroupRevision input, CampaignAllocationService service, CancellationToken ct) =>
        {
            await service.ConfirmReversalAsync(id, input.Revision, ct);
            return Results.NoContent();
        });
        group.MapGet("/registry-changes", async (Guid operationId, CampaignAnimalService service, CancellationToken ct) =>
            Results.Ok(await service.HistoryAsync(operationId, ct)));
        group.MapGet("/animals", async (Guid operationId, CampaignAnimalService service, CancellationToken ct) =>
            Results.Ok(await service.ListAsync(operationId, ct)));
        group.MapPost("/animals", async (CampaignAnimalInput input, CampaignAnimalService service, CancellationToken ct) =>
            Results.Ok(new { id = await service.CreateAsync(input, ct) }));
        group.MapPost("/animals/{id:guid}/approve", async (Guid id, AnimalApproval input, CampaignAnimalService service, CancellationToken ct) =>
        {
            await service.ApproveAsync(id, input, ct);
            return Results.NoContent();
        });
        group.MapGet("/animals/{id:guid}/slots", async (Guid id, CampaignAnimalService service, CancellationToken ct) =>
            Results.Ok(await service.SlotsAsync(id, ct)));
        group.MapGet("/groups/{id:guid}/overview", async (Guid id, CampaignAnimalService service, CancellationToken ct) =>
            Results.Ok(await service.GroupOverviewAsync(id, ct)));
        group.MapGet("/seasons/{id:guid}/overview", async (Guid id, CampaignAnimalService service, CancellationToken ct) =>
            Results.Ok(await service.SeasonOverviewAsync(id, ct)));
        group.MapGet("/groups", async (Guid operationId, CampaignAnimalService service, CancellationToken ct) =>
            Results.Ok(await service.GroupsAsync(operationId, ct)));
        group.MapPost("/groups", async (AnimalGroupInput input, CampaignAnimalService service, CancellationToken ct) =>
            Results.Ok(new { id = await service.CreateGroupAsync(input, ct) }));
        group.MapPost("/groups/{id:guid}/approve", async (Guid id, GroupRevision input, CampaignAnimalService service, CancellationToken ct) =>
        {
            await service.ApproveGroupAsync(id, input.Revision, ct);
            return Results.NoContent();
        });
        group.MapPatch("/animals/{id:guid}", async (Guid id, AnimalDraftEdit input, CampaignAnimalService service, CancellationToken ct) =>
        {
            await service.EditAnimalAsync(id, input, ct);
            return Results.NoContent();
        });
        group.MapPost("/animals/{id:guid}/availability-change", async (Guid id, RegistryDecision input, CampaignAnimalService service, CancellationToken ct) =>
        {
            await service.WithdrawAnimalAsync(id, input, ct);
            return Results.NoContent();
        });
        group.MapPatch("/groups/{id:guid}", async (Guid id, GroupDraftEdit input, CampaignAnimalService service, CancellationToken ct) =>
        {
            await service.EditGroupAsync(id, input, ct);
            return Results.NoContent();
        });
        group.MapPost("/groups/{id:guid}/cancel", async (Guid id, RegistryDecision input, CampaignAnimalService service, CancellationToken ct) =>
        {
            await service.CancelGroupAsync(id, input, ct);
            return Results.NoContent();
        });
        group.MapGet("/evidence-reviews",async(CampaignEvidenceReviewService service,CancellationToken ct)=>Results.Ok(await service.ListAsync(ct)));
        group.MapPost("/evidence-reviews",async(CampaignEvidenceInput input,CampaignEvidenceReviewService service,CancellationToken ct)=>Results.Ok(new{id=await service.CreateAsync(input,ct)}));
        group.MapPost("/evidence-reviews/{id:guid}/review",async(Guid id,CampaignEvidenceDecision input,CampaignEvidenceReviewService service,CancellationToken ct)=>{await service.ReviewAsync(id,input,ct);return Results.NoContent();});
        group.MapGet("/catalog", async (CampaignCatalogService service,CancellationToken ct)=>Results.Ok(await service.ListAsync(ct)));
        group.MapPost("/sites", async (SiteInput input, CampaignCatalogService service, CancellationToken ct) => Results.Ok(new { id = await service.CreateSiteAsync(input, ct) }));
        group.MapPost("/sites/{id:guid}/status", async (Guid id, SiteStatusInput input, CampaignCatalogService service, CancellationToken ct) => { await service.SetSiteStatusAsync(id, input, ct); return Results.NoContent(); });
        group.MapPost("/rules",async(SpeciesRuleInput input,CampaignCatalogService service,CancellationToken ct)=>Results.Ok(new{id=await service.CreateRuleAsync(input,ct)}));
        group.MapPost("/rules/{id:guid}/review",async(Guid id,SpeciesRuleReview input,CampaignCatalogService service,CancellationToken ct)=>{await service.ReviewRuleAsync(id,input,ct);return Results.NoContent();});
        group.MapPost("/rules/{id:guid}/retire",async(Guid id,CatalogRevision input,CampaignCatalogService service,CancellationToken ct)=>{await service.RetireRuleAsync(id,input.Revision,ct);return Results.NoContent();});
        group.MapPost("/regions", async (RegionInput input, CampaignCatalogService service, CancellationToken ct) => Results.Ok(new { id = await service.CreateRegionAsync(input, ct) }));
        group.MapPost("/seasons",async(SeasonInput input,CampaignCatalogService service,CancellationToken ct)=>Results.Ok(new{id=await service.CreateSeasonAsync(input,ct)}));
        group.MapPatch("/seasons/{id:guid}",async(Guid id,Guid revision,SeasonInput input,CampaignCatalogService service,CancellationToken ct)=>{await service.UpdateSeasonAsync(id,revision,input,ct);return Results.NoContent();});
        group.MapPost("/seasons/{id:guid}/approve",async(Guid id,CatalogRevision input,CampaignCatalogService service,CancellationToken ct)=>{await service.SetSeasonStatusAsync(id,input.Revision,false,ct);return Results.NoContent();});
        group.MapPost("/seasons/{id:guid}/close",async(Guid id,CatalogRevision input,CampaignCatalogService service,CancellationToken ct)=>{await service.SetSeasonStatusAsync(id,input.Revision,true,ct);return Results.NoContent();});
        group.MapPost("/products",async(ProductInput input,CampaignCatalogService service,CancellationToken ct)=>Results.Ok(new{id=await service.CreateProductAsync(input,ct)}));
        group.MapPatch("/products/{id:guid}",async(Guid id,Guid revision,ProductInput input,CampaignCatalogService service,CancellationToken ct)=>{await service.UpdateProductAsync(id,revision,input,ct);return Results.NoContent();});
        group.MapPost("/products/{id:guid}/enabled",async(Guid id,Guid revision,bool enabled,CampaignCatalogService service,CancellationToken ct)=>{await service.SetProductEnabledAsync(id,revision,enabled,ct);return Results.NoContent();});
        group.MapGet("/products/{id:guid}/quote",async(Guid id,Dernek.Common.Enums.CurrencyCode currency,int quantity,CampaignCatalogService service,CancellationToken ct)=>Results.Ok(await service.QuoteAsync(id,currency,quantity,ct)));
        group.MapPost("/prices",async(PriceInput input,CampaignCatalogService service,CancellationToken ct)=>Results.Ok(new{id=await service.CreatePriceAsync(input,ct)}));
        group.MapPatch("/prices/{id:guid}",async(Guid id,Guid revision,PriceInput input,CampaignCatalogService service,CancellationToken ct)=>{await service.UpdatePriceAsync(id,revision,input,ct);return Results.NoContent();});
        group.MapPost("/prices/{id:guid}/retire",async(Guid id,SpeciesRuleReview input,CampaignCatalogService service,CancellationToken ct)=>{await service.RetirePriceAsync(id,input,ct);return Results.NoContent();});
        group.MapPost("/prices/{id:guid}/publish",async(Guid id,PricePublishInput input,CampaignCatalogService service,CancellationToken ct)=>{await service.PublishPriceAsync(id,input.Revision,ct,input.EvidenceId);return Results.NoContent();});
        group.MapGet("", async (CampaignOperationService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)));
        group.MapPost("", async (CampaignOperationInput input, CampaignOperationService service, CancellationToken ct) => Results.Ok(new { id = await service.CreateAsync(input, ct) }));
        group.MapPatch("/{id:guid}", async (Guid id, Guid revision, CampaignOperationInput input, CampaignOperationService service, CancellationToken ct) =>
        { await service.UpdateAsync(id, revision, input, ct); return Results.NoContent(); });
        group.MapPost("/{id:guid}/approve", async (Guid id, CampaignOperationReview input, CampaignOperationService service, CancellationToken ct) =>
        { await service.ApproveAsync(id, input, ct); return Results.NoContent(); });
        group.MapPost("/{id:guid}/close", async (Guid id, CampaignOperationReview input, CampaignOperationService service, CancellationToken ct) =>
        { await service.CloseAsync(id, input, ct); return Results.NoContent(); });
    }
    internal static RouteGroupBuilder MapTenantApi(WebApplication app, string path)
    {
        var group = app.MapGroup(path).RequireAuthorization(p => p.RequireRole(AppRoles.TenantAdmin, AppRoles.PlatformAdmin));
        group.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            var principal = http.User;
            var platform = principal.IsInRole(AppRoles.PlatformAdmin);
            if (!Guid.TryParse(principal.FindFirstValue(platform ? AppClaims.ImpersonatingTenantId : AppClaims.TenantId), out var tenant)
                || !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var actor))
                return Results.Forbid();
            http.RequestServices.GetRequiredService<ITenantContext>().Set(tenant, null, null, platform);
            http.RequestServices.GetRequiredService<ICurrentUserContext>().Set(principal.Identity?.Name ?? "Yönetici", null, actor);
            http.Response.Headers.CacheControl = "no-store";
            try
            {
                if (!HttpMethods.IsGet(http.Request.Method))
                    await http.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(http);
                return await next(context);
            }
            catch (AntiforgeryValidationException) { return Results.BadRequest(new { error = "İstek doğrulanamadı." }); }
            catch (UnauthorizedAccessException) { return Results.Forbid(); }
            catch (KeyNotFoundException) { return Results.NotFound(); }
            catch (InvalidOperationException ex) when (ex.InnerException is System.Data.Common.DbException { SqlState: "40001" or "40P01" })
            { return Results.Conflict(new { error = "Eşzamanlı değişiklik algılandı. Kaydı yenileyiniz." }); }
            catch (InvalidOperationException ex) { return Results.Conflict(new { error = ex.Message }); }
            catch (System.Data.Common.DbException ex) when (ex.SqlState is "40001" or "40P01" or "23505")
            { return Results.Conflict(new { error = "Eşzamanlı değişiklik algılandı. Kaydı yenileyiniz." }); }
            catch (DbUpdateException) { return Results.Conflict(new { error = "Kayıt değişmiş veya mükerrer. Listeyi yenileyiniz." }); }
        });
        return group;
    }

}

internal sealed record GroupRevision(Guid Revision);
