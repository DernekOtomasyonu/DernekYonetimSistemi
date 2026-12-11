using Dernek.Business.Services;

namespace Dernek.Web;

internal sealed class FieldNotificationWorker(IServiceScopeFactory scopes, ILogger<FieldNotificationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<DonorInvitationDelivery>().DispatchAsync(ct);
                await scope.ServiceProvider.GetRequiredService<TelegramService>().DispatchFieldEventsAsync(
                    scope.ServiceProvider.GetRequiredService<FieldStaffService>(), ct);
            }
            catch (Exception) when (!ct.IsCancellationRequested) { logger.LogWarning("Saha bildirim kuyruğu işlenemedi."); }
        }
    }
}
