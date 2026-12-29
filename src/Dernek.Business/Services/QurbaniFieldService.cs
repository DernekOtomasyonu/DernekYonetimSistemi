using Dernek.Common.Enums;
using Dernek.Common.Logic;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record QurbaniFieldOffer(Guid OperationId, Guid ProductId, Guid PriceId, string Campaign, string Product, decimal UnitPrice);
public sealed record QurbaniFieldSource(Guid RecordId, Guid DonationId, Guid DonorId, string Certificate, int Shares, decimal Amount);
public sealed record QurbaniFieldPreview(Guid RecordId, List<QurbaniFieldSource> Sources, List<Guid> GroupRevisions,
    List<string> GroupNames, List<QurbaniFieldOffer> Offers);
public sealed record QurbaniFieldInput(Guid CommandId, Guid RecordId, Guid PriceId, Guid[] GroupRevisions, Guid[] DonationIds);

// Bir belge birden fazla gruba bölünebilir. Bağlı gruplar tek işlemde aktarılır,
// tahsilat ve muhasebe fişi tekrar üretilmez. Vekâlet ve plan onayı ayrı işlemlerdir.
public sealed class QurbaniFieldService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user,
    IAidService aid, CampaignAnimalService registry, CampaignOrderService orders, ShareReservationService reservations)
{
    private async Task<(Guid Tenant, Guid Actor)> ScopeAsync(CancellationToken ct)
    {
        var (id, actor) = await registry.ScopeAsync(ct);
        await PermissionPolicy.EnsureAsync(db, id, actor, PermissionArea.Finance, ct);
        return (id, actor);
    }

    private static (HashSet<Guid> Records, List<QurbaniShareGroup> Groups) Connected(QurbaniGroupingView view, Guid recordId)
    {
        var index = view.Groups.SelectMany(g => g.Members.Select(m => (m.QurbaniRecordId, Group: g)))
            .ToLookup(x => x.QurbaniRecordId, x => x.Group);
        var records = new HashSet<Guid> { recordId };
        var groups = new Dictionary<Guid, QurbaniShareGroup>();
        var queue = new Queue<Guid>();
        queue.Enqueue(recordId);
        while (queue.TryDequeue(out var key))
        {
            foreach (var group in index[key])
            {
                if (!groups.TryAdd(group.Id, group)) continue;
                foreach (var item in group.Members)
                    if (records.Add(item.QurbaniRecordId)) queue.Enqueue(item.QurbaniRecordId);
            }
        }

        var batch = groups.Values.OrderBy(g => g.Id).ToList();
        return (records, batch);
    }

    public async Task<QurbaniFieldPreview> PreviewAsync(Guid recordId, CancellationToken ct = default)
    {
        var (id, _) = await ScopeAsync(ct);
        var view = await aid.QurbaniGroupsAsync(ct);
        var root = view.Records.SingleOrDefault(x => x.Id == recordId) ?? throw new KeyNotFoundException();
        if (CountryDirectory.CodeFor(root.Country) is not { } country || string.IsNullOrWhiteSpace(root.Region))
            throw new InvalidOperationException("Kayıtlı ülke ve bölge doğrulanamadı.");

        var (records, batch) = Connected(view, recordId);
        if (batch.Count == 0 || view.Pending.Any(x => records.Contains(x.Record.Id)))
            throw new InvalidOperationException("Önce bu bağışın ve ortak gruplardaki diğer belgelerin tüm hisselerini gruplandırın.");
        if (batch.Any(g => g.LinkedToField || g.Species != batch[0].Species ||
            g.Members.Count > QurbaniShareGroup.CapacityFor(g.Species)))
            throw new InvalidOperationException("Bağlı grupların tamamı aynı hayvan türünde, kapasite içinde ve aktarılmamış olmalıdır.");
        var sources = new List<QurbaniFieldSource>();
        foreach (var q in view.Records.Where(q => records.Contains(q.Id)).OrderBy(q => q.Id))
        {
            if (view.Conflicts.ContainsKey(q.Id) || q.SlaughterStatus == SlaughterStatus.SlaughterCompleted ||
                q.Currency != CurrencyCode.TRY || q.Period != root.Period || q.QurbaniType != root.QurbaniType ||
                q.SlaughterDate.Year != root.SlaughterDate.Year || q.Country != root.Country || q.Region != root.Region)
                throw new InvalidOperationException("Bağlı belgelerin dönem, tür, bölge ve hisse kayıtlarını kontrol edin.");
            if (!view.Donations.TryGetValue(q.Id, out var d) || d.Status != DonationStatus.Approved || d.DonorId is not Guid donor ||
                d.MemberId != q.MemberId || d.Currency != CurrencyCode.TRY || d.Amount != q.AmountTry || d.ConfirmedAmountTry != q.AmountTry ||
                d.ConfirmedByUserId == null || d.ConfirmedAtUtc == null || string.IsNullOrWhiteSpace(d.PaymentReference) ||
                d.FundingMode != FundingMode.Fixed || d.Restriction != DonationRestriction.Restricted ||
                d.CampaignId != null || d.ProjectId != null || d.SustainableProgramId != null)
                throw new InvalidOperationException($"{q.CertificateNo} için tek bir onaylı, eş tutarlı ve sicile bağlı tahsilat gerekli.");
            sources.Add(new(q.Id, d.Id, donor, q.CertificateNo, q.Shares, q.AmountTry));
        }

        var donationIds = sources.Select(x => x.DonationId).ToArray();
        var cash = await db.CashflowEntries.AsNoTracking().Where(c => c.TenantId == id && c.DonationId.HasValue &&
            donationIds.Contains(c.DonationId.Value) && c.Status == MovementStatus.Approved && c.Direction == FlowDirection.In &&
            c.Category == CashflowCategory.DonationIncome && c.Currency == CurrencyCode.TRY && c.FinanceAccountId != null &&
            db.EvidenceDocuments.Any(e => e.TenantId == id && e.Id == c.PaymentEvidenceDocumentId))
            .Select(c => new { Id = c.DonationId!.Value, c.ConfirmedAmountTry, c.Amount, c.PaymentReference }).ToListAsync(ct);
        var movements = cash.ToLookup(x => x.Id);
        if (sources.Any(x => movements[x.DonationId].Count() != 1 ||
            movements[x.DonationId].Any(c => c.Amount != x.Amount || c.ConfirmedAmountTry != x.Amount ||
                c.PaymentReference != view.Donations[x.RecordId].PaymentReference)))
            throw new InvalidOperationException("Bağlı belgelerde kanıtlı ve onaylı tek bir mali hareket doğrulanamadı.");

        var active = await registry.CampaignsAsync(ct, openOnly: true);
        var allowed = active.Select(x => x.Id).ToArray();
        var now = DateTime.UtcNow;
        var maxGroup = batch.Max(x => x.Members.Count);
        var species = batch[0].Species;
        var prices = await db.CampaignPrices.AsNoTracking().Where(p => p.TenantId == id && allowed.Contains(p.Product.OperationId) &&
            p.StartUtc <= now && p.EndUtc > now && p.Status == CampaignPriceStatus.Published && p.Currency == CurrencyCode.TRY &&
            p.ApprovalEvidenceId != null && p.SpeciesRuleId == p.Product.SpeciesRuleId && p.Product.Enabled &&
            p.Product.Kind == CampaignProductKind.FixedContribution && p.SpeciesRule != null &&
            p.SpeciesRule.Species == species && p.SpeciesRule.Status == SpeciesRuleStatus.Approved &&
            p.SpeciesRule.CapacityUnitsPerRecord >= maxGroup && p.Product.Operation.Region != null &&
            p.Product.Operation.Region.CountryCode == country && p.Product.Operation.Campaign.ClosedAtUtc == null)
            .Select(p => new { p.Product.OperationId, p.ProductId, p.Id, p.Product.Operation.Region!.Name,
                Campaign = p.Product.Operation.Campaign.Title, p.Product.Title, p.Amount }).ToListAsync(ct);
        var offers = prices.Where(p => string.Equals(p.Name.Trim(), root.Region.Trim(), StringComparison.OrdinalIgnoreCase)
                && sources.All(s => s.Amount == s.Shares * p.Amount))
            .OrderBy(p => p.Campaign).ThenBy(p => p.Title)
            .Select(p => new QurbaniFieldOffer(p.OperationId, p.ProductId, p.Id, p.Campaign, p.Title, p.Amount)).ToList();
        if (offers.Count == 0)
            throw new InvalidOperationException("Bölge, hayvan türü, kapasite ve hisse tutarına uygun açık bir kampanya ve onaylı fiyat bulunamadı.");
        return new(recordId, sources, batch.Select(g => g.Revision).ToList(), batch.Select(g => g.Name).ToList(), offers);
    }

    public Task<Guid> LinkAsync(QurbaniFieldInput input, CancellationToken ct = default)
    {
        if (input.CommandId == Guid.Empty || input.PriceId == Guid.Empty || input.RecordId == Guid.Empty ||
            input.GroupRevisions is not { Length: > 0 } || input.DonationIds is not { Length: > 0 })
            throw new InvalidOperationException("İşlem, bağış ve fiyat bilgileri gereklidir.");
        return CommandTransaction.RunAsync(db, input.CommandId, async () =>
        {
            var (id, actor) = await ScopeAsync(ct);
            var prior = await db.CampaignOrders.AsNoTracking().SingleOrDefaultAsync(o => o.TenantId == id && o.Id == input.CommandId, ct);
            if (prior != null)
            {
                await registry.EnsureOperationScopeAsync(id, prior.OperationId, ct);
                var view = await aid.QurbaniGroupsAsync(ct);
                var (records, groups) = Connected(view, input.RecordId);
                if (prior.CreatedBy == actor && view.Orders.GetValueOrDefault(input.RecordId)?.OrderId == prior.Id &&
                    groups.Select(g => g.Revision).SequenceEqual(input.GroupRevisions) &&
                    records.All(r => view.Orders.GetValueOrDefault(r)?.OperationId == prior.OperationId &&
                        !view.Conflicts.ContainsKey(r) && view.Donations.ContainsKey(r)) &&
                    records.Order().Select(r => view.Donations[r].Id).SequenceEqual(input.DonationIds) &&
                    await db.CampaignOrderLines.AnyAsync(l => l.TenantId == id && l.OrderId == prior.Id && l.PriceId == input.PriceId, ct))
                    return prior.Id;
                throw new InvalidOperationException("İşlem referansı kullanılmış.");
            }

            var preview = await PreviewAsync(input.RecordId, ct);
            var offer = preview.Offers.SingleOrDefault(o => o.PriceId == input.PriceId);
            if (offer == null || !preview.GroupRevisions.SequenceEqual(input.GroupRevisions) ||
                !preview.Sources.Select(x => x.DonationId).SequenceEqual(input.DonationIds))
                throw new InvalidOperationException("Gruplar, tahsilat veya fiyat değişti. Önizlemeyi yenileyin.");
            await registry.EnsureOperationScopeAsync(id, offer.OperationId, ct);

            foreach (var source in preview.Sources)
            {
                var key = source.RecordId == input.RecordId ? input.CommandId : Guid.NewGuid();
                await orders.CreateAsync(new(key, source.DonorId, offer.OperationId, CurrencyCode.TRY,
                    [new(offer.ProductId, offer.PriceId, source.Shares)]), ct);
                var order = await db.CampaignOrders.Include(o => o.Operation).ThenInclude(o => o.Campaign)
                    .SingleAsync(o => o.TenantId == id && o.Id == key, ct);
                // Mevcut rezervasyon kontrolünü kullan. Tahsilat zaten teyitli olduğu için aynı işlemde dönüştür.
                await reservations.ReserveAsync(key, new(Guid.NewGuid(), order.Revision, 30), ct);
                await ShareFunding.EnsureSaleReadyAsync(db, order, DateTime.UtcNow, ct);
                db.CampaignOrderPayments.Add(new CampaignOrderPayment { TenantId = id, Code = $"OPAY-{Guid.NewGuid():N}",
                    OrderId = key, DonationId = source.DonationId, CreatedBy = actor });
                order.Status = CampaignOrderStatus.Settled;
                await ShareFunding.ApplyPaymentAsync(db, order, actor, DateTime.UtcNow, ct);
                if (order.FundingIssue.HasValue) throw new InvalidOperationException("Hisse kapasitesi tekrar incelenmelidir.");
                FinanceService.ApplyCampaignIncome(order.Operation.Campaign, source.Amount, FundingMode.Fixed);
                order.Revision = Guid.NewGuid();
                order.Operation.Revision = Guid.NewGuid();
                OperationOutbox.Append(db, id, actor, order.Id, order.Revision, OperationEventKind.OrderPaymentConfirmed);
                AuditHelper.Append(db, tenant, user, $"Kurban belgesi {source.RecordId} ve tahsilat {source.DonationId} siparişe bağlandı ({key})",
                    "Kurban Organizasyonu");
                await db.SaveChangesAsync(ct);
            }
            return input.CommandId;
        }, ct);
    }
}
