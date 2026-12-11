using Dernek.Data.Persistence;
using Dernek.Domain.Entities;

namespace Dernek.Business.Services;

// Olaylar ve domain kayıtları tek SaveChanges işleminde kaydedilir.
// Bu sınıf harici gönderim yapmaz; gelecekteki worker sadece kalıcı olayları işler.
internal static class OperationOutbox
{
    public static void Append(DernekDbContext db, Guid tenantId, Guid actorId, Guid aggregateId, Guid revision, OperationEventKind kind)
    {
        db.OperationEvents.Add(new OperationEvent
        {
            TenantId = tenantId,
            Code = $"EVT-{Guid.NewGuid():N}",
            ActorId = actorId,
            AggregateId = aggregateId,
            Revision = revision,
            Kind = kind
        });
    }
}
