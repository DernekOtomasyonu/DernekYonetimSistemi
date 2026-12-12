using Dernek.Business.Services;
using Dernek.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Web;

internal static class DonationFormEndpoints
{
    internal sealed record TransferRequest(Guid RequestId, Guid AccountId, decimal Amount);

    internal static void MapDonationForms(this WebApplication app)
    {
        app.MapGet("/donate/{slug}", async (string slug, DonationFormService forms, IWebHostEnvironment env, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return await forms.ReadAsync(slug, ct: ct) == null ? Results.NotFound("Bağış formu yayında değil.") :
                Results.File(Path.Combine(env.WebRootPath, "donation-form.html"), "text/html; charset=utf-8");
        });
        var api = app.MapGroup("/api/v1/donation-forms/{slug}").RequireRateLimiting("donor-access");
        api.MapGet("", async (string slug, DonationFormService forms, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var form = await forms.ReadAsync(slug, ct: ct);
            return form == null ? Results.NotFound() : Results.Ok(new { form.Name, form.Presets, Banks = form.Banks.Select(b => new { b.Id, b.Bank, b.Iban, Currency = b.Currency.ToString() }) });
        });
        api.MapPost("/references", async (string slug, TransferRequest request, DonationFormService forms, DernekDbContext db, CancellationToken ct) =>
        {
            if (request.RequestId == Guid.Empty || request.Amount <= 0 || request.Amount > 9999999999999999m || decimal.Round(request.Amount, 2) != request.Amount)
                return Results.BadRequest();
            var info = await forms.ReadAsync(slug, ct: ct);
            var bank = info?.Banks.SingleOrDefault(b => b.Id == request.AccountId);
            if (bank == null) return Results.NotFound();
            var code = "BG-" + Guid.NewGuid().ToString("N")[..16].ToUpperInvariant();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "TransferReferences" ("Id","TenantId","AccountId","Amount","Currency","Code","CreatedAtUtc")
                SELECT {request.RequestId}, a."TenantId", a."Id", {request.Amount}, a."Currency", {code}, now()
                FROM "FinanceAccounts" a JOIN "Banks" b ON b."Id" = a."BankId" AND b."Active" JOIN "Tenants" t ON t."Id" = a."TenantId"
                WHERE t."Slug" = {slug} AND t."Status" = 'Active' AND a."Id" = {bank.Id} AND a."Active" AND a."AcceptsDonations"
                  AND a."Currency" = {bank.Currency.ToString()} AND a."Kind" = 'Bank'
                ON CONFLICT ("Id") DO NOTHING
                """, ct);
            var saved = await (from r in db.TransferReferences.IgnoreQueryFilters() join t in db.Tenants on r.TenantId equals t.Id
                where t.Slug == slug && r.Id == request.RequestId && r.AccountId == bank.Id && r.Amount == request.Amount
                select r.Code).SingleOrDefaultAsync(ct);
            return saved == null ? Results.Conflict() : Results.Ok(new { reference = saved });
        });
    }
}
