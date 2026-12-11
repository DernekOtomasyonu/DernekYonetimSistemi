using Dernek.Business.Services;
using Microsoft.AspNetCore.Antiforgery;

namespace Dernek.Web;

internal static class CampaignOrderEndpoints
{
    public static void MapCampaignOrders(this WebApplication app)
    {
        var group=CampaignOperationEndpoints.MapTenantApi(app,"/api/v1/orders");
        group.MapGet("/request-token",(HttpContext http,IAntiforgery antiforgery)=>Results.Ok(new{token=antiforgery.GetAndStoreTokens(http).RequestToken}));
        group.MapGet("",async(int? offset,int? limit,CampaignOrderService service,CancellationToken ct)=>Results.Ok(await service.ListAsync(ct,offset??0,limit??50)));
        group.MapGet("/{id:guid}",async(Guid id,CampaignOrderService service,CancellationToken ct)=>Results.Ok(await service.GetAsync(id,ct)));
        group.MapPost("",async(OrderInput input,CampaignOrderService service,CancellationToken ct)=>Results.Ok(new{id=await service.CreateAsync(input,ct)}));
        group.MapGet("/{id:guid}/reservations",async(Guid id,ShareReservationService service,CancellationToken ct)=>Results.Ok(await service.GetAsync(id,ct)));
        group.MapPost("/{id:guid}/reservations",async(Guid id,ReserveInput input,ShareReservationService service,CancellationToken ct)=>{await service.ReserveAsync(id,input,ct);return Results.NoContent();});
        group.MapPost("/{id:guid}/reservations/release",async(Guid id,ReservationReleaseInput input,ShareReservationService service,CancellationToken ct)=>{await service.ReleaseAsync(id,input,false,ct);return Results.NoContent();});
        group.MapPost("/{id:guid}/reservations/expire",async(Guid id,ReservationReleaseInput input,ShareReservationService service,CancellationToken ct)=>{await service.ReleaseAsync(id,input,true,ct);return Results.NoContent();});
        group.MapGet("/{id:guid}/proxies",async(Guid id,ProxyAuthorizationService service,CancellationToken ct)=>Results.Ok(await service.ListAsync(id,ct)));
        group.MapPost("/{id:guid}/share-units/prepare",async(Guid id,CatalogRevision input,ProxyAuthorizationService service,CancellationToken ct)=>{await service.PrepareUnitsAsync(id,input.Revision,ct);return Results.NoContent();});
        group.MapPost("/{id:guid}/proxies",async(Guid id,ProxyInput input,ProxyAuthorizationService service,CancellationToken ct)=>Results.Ok(new{id=await service.CreateAsync(id,input,ct)}));
        group.MapPost("/{id:guid}/proxies/{proxyId:guid}/review",async(Guid id,Guid proxyId,ProxyReviewInput input,ProxyAuthorizationService service,CancellationToken ct)=>{await service.ReviewAsync(id,proxyId,input,ct);return Results.NoContent();});
        group.MapPost("/{id:guid}/proxies/{proxyId:guid}/revoke",async(Guid id,Guid proxyId,ProxyRevokeInput input,ProxyAuthorizationService service,CancellationToken ct)=>{await service.RevokeAsync(id,proxyId,input,ct);return Results.NoContent();});
        group.MapPost("/{id:guid}/payments",async(Guid id,OrderPaymentInput input,CampaignOrderService service,CancellationToken ct)=>Results.Ok(new{id=await service.RecordPaymentAsync(id,input,ct)}));
        group.MapPost("/{id:guid}/payments/{paymentId:guid}/confirm",async(Guid id,Guid paymentId,OrderPaymentReview input,CampaignOrderService service,CancellationToken ct)=>{await service.ConfirmPaymentAsync(id,paymentId,input,ct);return Results.NoContent();});
        group.MapPost("/{id:guid}/cancel",async(Guid id,OrderCancelInput input,CampaignOrderService service,CancellationToken ct)=>{await service.CancelAsync(id,input,ct);return Results.NoContent();});
        group.MapPost("/{id:guid}/refunds",async(Guid id,OrderRefundInput input,CampaignOrderService service,CancellationToken ct)=>Results.Ok(new{id=await service.RequestRefundAsync(id,input,ct)}));
        group.MapPost("/{id:guid}/refunds/{refundId:guid}/cancel",async(Guid id,Guid refundId,OrderCancelInput input,CampaignOrderService service,CancellationToken ct)=>{await service.CancelRefundAsync(id,refundId,input,ct);return Results.NoContent();});
        group.MapPost("/{id:guid}/refunds/{refundId:guid}/confirm",async(Guid id,Guid refundId,OrderRefundReview input,CampaignOrderService service,CancellationToken ct)=>{await service.ConfirmRefundAsync(id,refundId,input,ct);return Results.NoContent();});
        var shares=CampaignOperationEndpoints.MapTenantApi(app,"/api/v1/shares");
        shares.MapGet("",async(Guid? orderId,int? offset,int? limit,ShareReservationService service,CancellationToken ct)=>Results.Ok(await service.ListAsync(orderId,offset??0,limit??100,ct)));
        shares.MapGet("/{id:guid}/history",async(Guid id,ShareReservationService service,CancellationToken ct)=>Results.Ok(await service.HistoryAsync(id,ct)));
        shares.MapGet("/legacy-review",async(ShareReservationService service,CancellationToken ct)=>Results.Ok(await service.LegacyAsync(ct)));
    }
}
