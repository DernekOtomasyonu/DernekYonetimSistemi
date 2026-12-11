using Dernek.Business.Dtos;
using Dernek.Business.Services;
using Microsoft.AspNetCore.Antiforgery;

namespace Dernek.Web;

internal static class DonorEndpoints
{
    public sealed record DonorCreateRequest(Guid CommandId, DonorProfileDto Profile);
    public sealed record DonorUpdateRequest(Guid? Revision, DonorProfileDto Profile);

    public static void MapDonors(this WebApplication app)
    {
        var group = CampaignOperationEndpoints.MapTenantApi(app, "/api/v1/donors");
        group.MapGet("/request-token", (HttpContext http, IAntiforgery anti) =>
            Results.Ok(new { token = anti.GetAndStoreTokens(http).RequestToken }));
        group.MapGet("", async (string? search, string? type, int? offset, int? limit, IMemberService members, CancellationToken ct) =>
            Results.Ok(await members.SearchDonorsAsync(search, type, offset ?? 0, limit ?? 50, ct)));
        group.MapGet("/{id:guid}", async (Guid id, IMemberService members, CancellationToken ct) =>
        {
            var donor = await members.GetDonorAsync(id, ct);
            return Results.Ok(new
            {
                donor.Id, donor.Code, donor.Revision, donor.MemberId, donor.Name, donor.Type, donor.Tier,
                donor.IdentityNumber, donor.ContactPhone, donor.ContactEmail, donor.Country, donor.City, donor.District,
                donor.Address, donor.TaxOffice, donor.ContactPerson, donor.PreferredCampaign,
                donor.PrivacyNoticeProvidedAtUtc, donor.PrivacyNoticeReference, donor.PrivacyNoticeMethod,
                donor.EmailCommunicationConsent, donor.SmsCommunicationConsent, donor.EmailConsentUpdatedAtUtc,
                donor.SmsConsentUpdatedAtUtc, donor.CommunicationConsentReference, donor.CommunicationConsentMethod
            });
        });
        group.MapPost("/{id:guid}/access-invitations/{requestId:guid}/issue", async (Guid id, Guid requestId, CatalogRevision input, DonorRelationshipService service, CancellationToken ct) =>
            Results.Ok(new { code = await service.IssueAccessAsync(id, requestId, input.Revision, ct) }));
        group.MapPost("/{id:guid}/access-invitations/{requestId:guid}/send", async (Guid id, Guid requestId, CatalogRevision input, DonorInvitationDelivery delivery, CancellationToken ct) =>
        {
            await delivery.QueueAsync(id, requestId, input.Revision, ct); return Results.Accepted();
        });
        group.MapGet("/{id:guid}/relationships", async(Guid id,DonorRelationshipService service,CancellationToken ct)=>Results.Ok(await service.ListAsync(id,ct)));
        group.MapPost("/{id:guid}/access-invitations",async(Guid id,DonorAccessInput input,DonorRelationshipService service,CancellationToken ct)=>Results.Ok(new{id=await service.PrepareAsync(id,input,ct),status="Prepared",sent=false}));
        group.MapPost("/{id:guid}/access-invitations/{requestId:guid}/revoke",async(Guid id,Guid requestId,CatalogRevision input,DonorRelationshipService service,CancellationToken ct)=>{await service.RevokeAsync(id,requestId,input.Revision,ct);return Results.NoContent();});
        group.MapPost("/{id:guid}/crm-links/{linkId:guid}/revoke",async(Guid id,Guid linkId,CatalogRevision input,DonorRelationshipService service,CancellationToken ct)=>{await service.RevokeCrmAsync(id,linkId,input.Revision,ct);return Results.NoContent();});
        group.MapPost("/{id:guid}/crm-links",async(Guid id,DonorCrmInput input,DonorRelationshipService service,CancellationToken ct)=>Results.Ok(new{id=await service.LinkCrmAsync(id,input,ct)}));
        group.MapPost("", async (DonorCreateRequest input, IMemberService members, CancellationToken ct) =>
            input.Profile is null ? Results.BadRequest(new { error = "Bağışçı profili zorunludur." }) : Results.Ok(new { id = await members.SaveDonorProfileAsync(null, input.Profile, ct, commandId: input.CommandId) }));
        group.MapPatch("/{id:guid}", async (Guid id, DonorUpdateRequest input, IMemberService members, CancellationToken ct) =>
        {
            if (input.Revision is null || input.Profile is null) return Results.BadRequest(new { error = "Kayıt sürümü zorunludur." });
            await members.SaveDonorProfileAsync(id, input.Profile, ct, expectedRevision: input.Revision);
            return Results.NoContent();
        });
    }
}
