using Dernek.Business.Services;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Web;

internal static class FieldOperationEndpoints
{
    public static void MapFieldOperations(this WebApplication app)
    {
        var reports = CampaignOperationEndpoints.MapTenantApi(app, "/api/v1/operation-reports");
        reports.MapGet("/audit", async (DateTime fromUtc, DateTime untilUtc, Guid? operationId, Guid? siteId, Guid? entityId, int? offset, OperationReportService service, CancellationToken ct) =>
            Results.Ok(await service.AuditAsync(new(fromUtc, untilUtc, operationId, siteId), entityId, offset ?? 0, ct)));
        reports.MapPost("/audit/exports", async (AuditExportInput input, OperationReportService service, CancellationToken ct) => Results.Ok(new { id = await service.ExportAuditAsync(input, ct) }));
        reports.MapGet("/audit/exports/{id:guid}", async (Guid id, OperationReportService service, CancellationToken ct) =>
            Results.File(await service.DownloadAuditAsync(id, ct), "text/csv; charset=utf-8", "audit.csv"));
        reports.MapGet("/overview", async (DateTime fromUtc, DateTime untilUtc, Guid? operationId, Guid? siteId, OperationReportService service, CancellationToken ct) =>
            Results.Ok(await service.ReadAsync(new(fromUtc, untilUtc, operationId, siteId), ct)));
        reports.MapPost("/exports", async (ReportExportInput input, OperationReportService service, CancellationToken ct) => Results.Ok(new { id = await service.ExportAsync(input, ct) }));
        reports.MapGet("/exports/{id:guid}", async (Guid id, OperationReportService service, CancellationToken ct) =>
            Results.File(await service.DownloadAsync(id, ct), "text/csv; charset=utf-8", "funding.csv"));
        var water = CampaignOperationEndpoints.MapTenantApi(app, "/api/v1/water-projects");
        water.MapGet("/", async (WaterProjectService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)));
        water.MapPost("/", async (WaterProjectInput input, WaterProjectService service, CancellationToken ct) => Results.Ok(new { id = await service.CreateAsync(input, ct) }));
        water.MapGet("/{id:guid}/funding", async (Guid id, WaterProjectService service, CancellationToken ct) => Results.Ok(await service.FundingAsync(id, ct)));
        water.MapGet("/{id:guid}/stages", async (Guid id, WaterProjectService service, CancellationToken ct) => Results.Ok(await service.StagesAsync(id, ct)));
        water.MapPost("/{id:guid}/stages", async (Guid id, WaterStageInput input, WaterProjectService service, CancellationToken ct) => Results.Ok(new { id = await service.StageAsync(id, input, ct) }));
        water.MapPost("/{id:guid}/products", async (Guid id, WaterProductInput input, WaterProjectService service, CancellationToken ct) =>
        {
            await service.LinkProductAsync(id, input, ct); return Results.NoContent();
        });
        water.MapPost("/{id:guid}/decisions", async (Guid id, WaterDecision input, WaterProjectService service, CancellationToken ct) =>
        {
            await service.DecideAsync(id, input, ct); return Results.NoContent();
        });
        var group = CampaignOperationEndpoints.MapTenantApi(app, "/api/v1/field-operations");
        group.MapGet("/notification-templates", async (TelegramService service, CancellationToken ct) => Results.Ok(await service.TemplatesAsync(ct)));
        group.MapPost("/notification-templates", async (TemplateInput input, TelegramService service, CancellationToken ct) => Results.Ok(new { id = await service.DraftTemplateAsync(input, ct) }));
        group.MapPost("/notification-templates/{id:guid}/approve", async (Guid id, Guid revision, TelegramService service, CancellationToken ct) =>
        {
            await service.ApproveTemplateAsync(id, revision, ct); return Results.NoContent();
        });
        group.MapGet("/deliveries/{id:guid}/attempts", async (Guid id, TelegramService service, CancellationToken ct) => Results.Ok(await service.AttemptsAsync(id, ct)));
        group.MapPost("/deliveries/{id:guid}/suppress", async (Guid id, TelegramService service, CancellationToken ct) =>
        {
            await service.SuppressAsync(id, ct); return Results.NoContent();
        });
        group.MapGet("/teams", async (Guid operationId, FieldStaffService service, CancellationToken ct) => Results.Ok(await service.TeamsAsync(operationId, ct)));
        group.MapPost("/teams", async (FieldTeamInput input, FieldStaffService service, CancellationToken ct) => Results.Ok(new { id = await service.CreateTeamAsync(input, ct) }));
        group.MapGet("/teams/{id:guid}/staff", async (Guid id, FieldStaffService service, CancellationToken ct) => Results.Ok(await service.StaffAsync(id, ct)));
        group.MapGet("/teams/{id:guid}/members", async (Guid id, FieldStaffService service, CancellationToken ct) => Results.Ok(await service.GrantsAsync(id, ct)));
        group.MapPost("/invitations", async (FieldInviteInput input, FieldStaffService service, CancellationToken ct) => Results.Ok(await service.InviteAsync(input, ct)));
        group.MapPost("/members/{id:guid}/revoke", async (Guid id, LabelRevoke input, FieldStaffService service, CancellationToken ct) =>
        {
            await service.RevokeAsync(id, input, ct);
            return Results.NoContent();
        });
        group.MapPost("/tasks/{id:guid}/remind", async (Guid id, Guid revision, FieldTaskService service, CancellationToken ct) =>
        {
            await service.RemindAsync(id, revision, ct); return Results.NoContent();
        });
        group.MapGet("/tasks", async (Guid operationId, FieldTaskService service, CancellationToken ct) => Results.Ok(await service.ListAsync(operationId, ct)));
        group.MapPost("/tasks", async (FieldTaskInput input, FieldTaskService service, CancellationToken ct) => Results.Ok(new { id = await service.CreateAsync(input, ct) }));
        group.MapPost("/tasks/{id:guid}/commands", async (Guid id, FieldTaskCommand input, FieldTaskService service, CancellationToken ct) =>
        {
            await service.ManageAsync(id, input, ct);
            return Results.NoContent();
        });
        app.MapPost("/telegram/{slug}/updates", async (string slug, HttpContext http, TelegramService service, CancellationToken ct) =>
        {
            if (http.Request.ContentLength > 131072) return Results.StatusCode(413);
            var limit = http.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
            if (limit is { IsReadOnly: false }) limit.MaxRequestBodySize = 131072;
            try
            {
                using var body = await System.Text.Json.JsonDocument.ParseAsync(http.Request.Body, cancellationToken: ct);
                await service.AcceptUpdateAsync(slug, http.Request.Headers["X-Telegram-Bot-Api-Secret-Token"].ToString(), body.RootElement, ct);
                return Results.Ok();
            }
            catch (UnauthorizedAccessException) { return Results.Unauthorized(); }
            catch (System.Text.Json.JsonException) { return Results.BadRequest(); }
            catch (InvalidOperationException) { return Results.BadRequest(); }
        });
        group.MapPost("/media/{id:guid}/retry", async (Guid id, Guid revision, FieldMediaService service, CancellationToken ct) =>
        {
            await service.RetryAsync(id, revision, ct); return Results.NoContent();
        });
        group.MapGet("/media", async (Guid operationId, FieldMediaService service, CancellationToken ct) => Results.Ok(await service.ListAsync(operationId, ct)));
        group.MapGet("/media/{id:guid}/preview", async (Guid id, FieldMediaService service, CancellationToken ct) =>
        {
            var file = await service.PreviewAsync(id, ct); return Results.File(file.Bytes, file.Mime, enableRangeProcessing: true);
        });
        group.MapGet("/media/{id:guid}/decisions", async (Guid id, FieldMediaService service, CancellationToken ct) =>
            Results.Ok(await service.DecisionsAsync(id, ct)));
        group.MapPost("/media/{id:guid}/review", async (Guid id, FieldMediaReview input, FieldMediaService service, CancellationToken ct) =>
        {
            await service.DecideAsync(id, input, ct); return Results.NoContent();
        });
        var field = app.MapGroup("/telegram/{slug}/field").RequireRateLimiting("telegram-field");
        field.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            http.Response.Headers.CacheControl = "no-store";
            try
            {
                var telegram = http.RequestServices.GetRequiredService<TelegramService>();
                var identity = await telegram.AuthenticateUploadAsync((string)http.Request.RouteValues["slug"]!,
                    http.Request.Headers["X-Telegram-Init-Data"].ToString(), http.RequestAborted);
                http.Items[typeof(SignedFieldActor)] = new SignedFieldActor(identity.TenantId, identity.Identity.Id, identity.Identity.Locale);
                return await next(context);
            }
            catch (UnauthorizedAccessException) when (http.Items.ContainsKey(typeof(SignedFieldActor))) { return Results.StatusCode(403); }
            catch (UnauthorizedAccessException) { return Results.Unauthorized(); }
            catch (KeyNotFoundException) { return Results.NotFound(); }
            catch (InvalidOperationException ex) { return Results.Conflict(new { error = ex.Message }); }
            catch (DbUpdateException) { return Results.Conflict(); }
        });
        field.MapPost("/media", async (HttpContext http, FieldMediaInput input, FieldMediaService service, CancellationToken ct) =>
        {
            var actor = (SignedFieldActor)http.Items[typeof(SignedFieldActor)]!;
            return Results.Ok(new { id = await service.BeginAsync(actor.TenantId, actor.TelegramId, input, ct) });
        });
        field.MapGet("/media/{id:guid}", async (Guid id, HttpContext http, FieldMediaService service, CancellationToken ct) =>
        {
            var actor = (SignedFieldActor)http.Items[typeof(SignedFieldActor)]!;
            return Results.Ok(await service.StatusAsync(actor.TenantId, actor.TelegramId, id, ct));
        });
        field.MapPut("/media/{id:guid}/parts/{number:int}", async (Guid id, int number, HttpContext http, FieldMediaService service, CancellationToken ct) =>
        {
            var actor = (SignedFieldActor)http.Items[typeof(SignedFieldActor)]!;
            if (http.Request.ContentLength is null or <= 0 or > FieldMediaService.PartSize) return Results.StatusCode(413);
            var bytes = new byte[(int)http.Request.ContentLength.Value];
            await http.Request.Body.ReadExactlyAsync(bytes, ct);
            await service.PartAsync(actor.TenantId, actor.TelegramId, id, number, bytes, ct); return Results.NoContent();
        });
        field.MapPost("/media/{id:guid}/complete", async (Guid id, HttpContext http, FieldMediaService service, CancellationToken ct) =>
        {
            var actor = (SignedFieldActor)http.Items[typeof(SignedFieldActor)]!;
            await service.CompleteAsync(actor.TenantId, actor.TelegramId, id, ct); return Results.NoContent();
        });
        field.MapPost("/scan", async (HttpContext http, LabelScan input, FieldTaskService service, CancellationToken ct) =>
        {
            var actor = (SignedFieldActor)http.Items[typeof(SignedFieldActor)]!;
            return Results.Ok(await service.ResolveAssignedAsync(actor.TenantId, actor.TelegramId, input, ct));
        });
        field.MapGet("/tasks", async (HttpContext http, FieldTaskService service, CancellationToken ct) =>
        {
            var actor = (SignedFieldActor)http.Items[typeof(SignedFieldActor)]!;
            return Results.Ok(await service.MineAsync(actor.TenantId, actor.TelegramId, ct));
        });
        field.MapPost("/tasks/{id:guid}/commands", async (Guid id, HttpContext http, FieldTaskCommand input, FieldTaskService service, CancellationToken ct) =>
        {
            var actor = (SignedFieldActor)http.Items[typeof(SignedFieldActor)]!;
            await service.RecordAsync(actor.TenantId, actor.TelegramId, id, input, ct);
            return Results.NoContent();
        });
        field.MapPost("/claim", async (HttpContext http, FieldClaim input, FieldStaffService service, CancellationToken ct) =>
        {
            var actor = (SignedFieldActor)http.Items[typeof(SignedFieldActor)]!;
            await service.ClaimAsync(actor.TenantId, actor.TelegramId, input, ct, actor.Locale);
            return Results.NoContent();
        });
    }
    internal sealed record SignedFieldActor(Guid TenantId, long TelegramId, string Locale);
}
