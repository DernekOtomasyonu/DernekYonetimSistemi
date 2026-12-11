using Dernek.Business.Services;
using Microsoft.AspNetCore.Antiforgery;

namespace Dernek.Web;
internal static class DonorActivityEndpoints
{
    internal const string SessionCookie = "__Host-DernekDonor";
    public static void MapDonorActivity(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/donor").AddEndpointFilter(async (context, next) => {
            var http = context.HttpContext;
            http.Response.Headers.CacheControl = "no-store";
            try
            {
                if (!HttpMethods.IsGet(http.Request.Method)) await http.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(http);
                return await next(context);
            }
            catch (UnauthorizedAccessException) { return Results.Unauthorized(); }
            catch (KeyNotFoundException) { return Results.NotFound(); }
            catch (AntiforgeryValidationException) { return Results.BadRequest(); }
        });
        group.MapPost("/access/verify", async (HttpContext http, DonorActivityService service, CancellationToken ct) =>
        {
            var form = await http.Request.ReadFormAsync(ct);
            string value;
            try { value = await service.RedeemAsync(form["slug"].ToString().Trim(), form["code"].ToString().Trim(), ct); }
            catch (UnauthorizedAccessException) when (http.Request.GetTypedHeaders().Accept?.Any(x => x.MediaType.Value == "text/html") == true)
            {
                return Results.Redirect("/member/aid?access=invalid");
            }
            http.Response.Cookies.Append(SessionCookie, value, new CookieOptions { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict,
                Path = "/", MaxAge = TimeSpan.FromHours(2), IsEssential = true });
            return Results.Redirect("/member/aid");
        }).RequireRateLimiting("donor-access");
        group.MapPost("/access/logout", async (HttpContext http, DonorActivityService service, CancellationToken ct) =>
        {
            await service.LogoutAsync(http.Request.Cookies[SessionCookie], ct);
            http.Response.Cookies.Delete(SessionCookie, new CookieOptions { Secure = true, Path = "/" });
            return Results.Redirect("/member/aid");
        });
        group.MapGet("/me", async (HttpContext http, DonorActivityService service, CancellationToken ct) =>
            Results.Ok(await service.ReadAsync(http.User, http.Request.Cookies[SessionCookie], ct)));
        group.MapGet("/me/proofs/{id:guid}", async (Guid id, HttpContext http, DonorActivityService service, CancellationToken ct) =>
        {
            var file = await service.ReadMediaAsync(http.User, http.Request.Cookies[SessionCookie], id, ct);
            return Results.File(file.Bytes, file.Mime, enableRangeProcessing: true);
        });
    }
}
