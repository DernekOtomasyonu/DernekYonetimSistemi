using System.Security.Cryptography;
using System.Text.Json;
using Dernek.Business.Dtos;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed record OrderLineInput(Guid ProductId, Guid PriceId, int Quantity, decimal? FlexibleAmount=null);
public sealed record OrderInput(Guid CommandId, Guid DonorId, Guid OperationId, CurrencyCode Currency, List<OrderLineInput> Lines);
public sealed record OrderPaymentInput(Guid CommandId, Guid Revision, decimal Amount, CurrencyCode Currency, DonationChannel Channel);
public sealed record OrderCancelInput(Guid Revision,string Reason);
public sealed record OrderRefundInput(Guid CommandId, Guid Revision, Guid PaymentId, decimal Amount, string Reason, Guid EvidenceId);
public sealed record OrderPaymentReview(Guid AccountId,string Reference,Guid EvidenceId,string SourceCountry,DateTime PaymentDate,decimal? ConfirmedTry=null,Guid? ForeignNoticeId=null);
public sealed record OrderRefundReview(Guid AccountId,string Reference,Guid EvidenceId,DateTime PaymentDate,decimal? ConfirmedTry=null);
public sealed record OrderRow(Guid Id,string Code,Guid DonorId,string DonorName,Guid OperationId,string Campaign, CurrencyCode Currency,
    decimal TotalAmount,decimal Confirmed,decimal Pending,decimal RefundPending,CampaignOrderStatus Status,Guid Revision,CampaignAidKind AidKind=CampaignAidKind.Other,ShareFundingIssue? FundingIssue=null);
public sealed record OrderLineRow(Guid Id,string Product,CampaignProductKind Kind,int Quantity,decimal UnitAmount,decimal Total);
public sealed record OrderPaymentRow(Guid Id,Guid DonationId,string ReceiptNo,decimal Amount,DonationStatus Status);
public sealed record OrderRefundRow(Guid Id,Guid PaymentId,Guid CashflowId,decimal Amount,OrderRefundStatus Status);
public sealed record OrderDetail(OrderRow Order,List<OrderLineRow> Lines,List<OrderPaymentRow> Payments,List<OrderRefundRow> Refunds);

public sealed class CampaignOrderService(DernekDbContext db,ITenantContext tenant,ICurrentUserContext user,FinanceService finance)
{
    internal const decimal MaxAmount=9999999999999999m;
    internal static bool ValidAmount(decimal value)=>value>0&&value<=MaxAmount&&decimal.Round(value,2)==value;

    private Task<(Guid Tenant, Guid Actor)> ScopeAsync(CancellationToken ct) =>
        PermissionPolicy.FinanceScopeAsync(db, tenant, user, ct);


    private IQueryable<CampaignOrderPayment> Payments(Guid tenantId,Guid orderId)=>db.CampaignOrderPayments.Where(x=>x.TenantId==tenantId&&x.OrderId==orderId);
    private IQueryable<CampaignOrderRefund> Refunds(Guid tenantId,Guid orderId)=>db.CampaignOrderRefunds.Where(x=>x.TenantId==tenantId&&x.Payment.OrderId==orderId);
    private static string Hash(OrderInput input)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{input.DonorId,input.OperationId,input.Currency,input.Lines})));
    private async Task<CampaignOrder> FindAsync(Guid id,Guid orderId,Guid revision,CancellationToken ct)
    {
        var row=await db.CampaignOrders.Include(x=>x.Operation).ThenInclude(x=>x.Campaign).SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==orderId,ct)??throw new KeyNotFoundException();
        if(row.Revision!=revision)throw new InvalidOperationException("Sipariş değişmiş; listeyi yenileyiniz.");
        return row;
    }
    private static void EnsureActive(CampaignOperation operation,DateTime now)
    {
        if(operation.Status!=CampaignOperationStatus.Active||operation.StartUtc>now||operation.EndUtc<=now||operation.Campaign.ClosedAtUtc.HasValue)
            throw new InvalidOperationException("Kampanya sipariş için açık değil.");
    }
    private async Task SaveAsync(CampaignOrder order,Guid actor,OperationEventKind kind,string action,CancellationToken ct)
    {
        OperationOutbox.Append(db,order.TenantId,actor,order.Id,order.Revision,kind);
        AuditHelper.Append(db,tenant,user,$"{order.Id} {action}","Sipariş ve Tahsilat");
        try{await db.SaveChangesAsync(ct);}catch(DbUpdateException){db.ChangeTracker.Clear();throw;}
    }

    public async Task<List<OrderRow>> ListAsync(CancellationToken ct=default,int offset=0,int limit=500)
    {
        var(id,_)=await ScopeAsync(ct);
        if(offset<0||limit is <1 or >500)throw new InvalidOperationException("Geçerli sayfalama parametresi giriniz.");
        var orders=await db.CampaignOrders.AsNoTracking().Include(x=>x.Donor).Include(x=>x.Operation).ThenInclude(x=>x.Campaign)
            .Where(x=>x.TenantId==id).OrderByDescending(x=>x.CreatedAtUtc).ThenBy(x=>x.Id).Skip(offset).Take(limit).ToListAsync(ct);
        var keys=orders.Select(x=>x.Id).ToList();
        var payments=await db.CampaignOrderPayments.AsNoTracking().Where(x=>x.TenantId==id&&keys.Contains(x.OrderId))
            .Select(x=>new{x.OrderId,x.Donation.Amount,x.Donation.Status}).ToListAsync(ct);
        var refunds=await db.CampaignOrderRefunds.AsNoTracking().Where(x=>x.TenantId==id&&keys.Contains(x.Payment.OrderId))
            .Select(x=>new{x.Payment.OrderId,x.CashflowEntry.Amount,x.Status}).ToListAsync(ct);
        return orders.Select(o=>new OrderRow(o.Id,o.Code,o.DonorId,o.Donor.Name,o.OperationId,o.Operation.Campaign.Title,o.Currency,o.TotalAmount,
            payments.Where(p=>p.OrderId==o.Id&&p.Status==DonationStatus.Approved).Sum(p=>p.Amount)-refunds.Where(r=>r.OrderId==o.Id&&r.Status==OrderRefundStatus.Confirmed).Sum(r=>r.Amount),
            payments.Where(p=>p.OrderId==o.Id&&p.Status==DonationStatus.PendingReconciliation).Sum(p=>p.Amount),
            refunds.Where(r=>r.OrderId==o.Id&&r.Status==OrderRefundStatus.Pending).Sum(r=>r.Amount),o.Status,o.Revision,o.Operation.AidKind,o.FundingIssue)).ToList();
    }

    public async Task<OrderDetail> GetAsync(Guid orderId,CancellationToken ct=default)
    {
        var(id,_)=await ScopeAsync(ct);
        var o=await db.CampaignOrders.AsNoTracking().Include(x=>x.Donor).Include(x=>x.Operation).ThenInclude(x=>x.Campaign).SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==orderId,ct)??throw new KeyNotFoundException();
        var payments=await Payments(id,orderId).AsNoTracking().Select(x=>new OrderPaymentRow(x.Id,x.DonationId,x.Donation.ReceiptNo,x.Donation.Amount,x.Donation.Status)).ToListAsync(ct);
        var refunds=await Refunds(id,orderId).AsNoTracking().Select(x=>new OrderRefundRow(x.Id,x.PaymentId,x.CashflowEntryId,x.CashflowEntry.Amount,x.Status)).ToListAsync(ct);
        var lines=await db.CampaignOrderLines.AsNoTracking().Where(x=>x.TenantId==id&&x.OrderId==orderId).Select(x=>new OrderLineRow(x.Id,x.ProductTitle,x.ProductKind,x.Quantity,x.UnitAmount,x.LineTotal)).ToListAsync(ct);
        return new(new(o.Id,o.Code,o.DonorId,o.Donor.Name,o.OperationId,o.Operation.Campaign.Title,o.Currency,o.TotalAmount,
            payments.Where(p=>p.Status==DonationStatus.Approved).Sum(p=>p.Amount)-refunds.Where(r=>r.Status==OrderRefundStatus.Confirmed).Sum(r=>r.Amount),
            payments.Where(p=>p.Status==DonationStatus.PendingReconciliation).Sum(p=>p.Amount),refunds.Where(r=>r.Status==OrderRefundStatus.Pending).Sum(r=>r.Amount),o.Status,o.Revision,o.Operation.AidKind,o.FundingIssue),lines,payments,refunds);
    }

    public async Task<Guid> CreateAsync(OrderInput input,CancellationToken ct=default)
    {
        var(id,actor)=await ScopeAsync(ct);
        if(input.CommandId==Guid.Empty||!Enum.IsDefined(input.Currency)||input.Lines is null||input.Lines.Count is <1 or >100||
           input.Lines.Any(x=>x is null || x.Quantity is <1 or >50000)||input.Lines.Select(x=>x.ProductId).Distinct().Count()!=input.Lines.Count)
            throw new InvalidOperationException("Geçerli sipariş ve ürün satırları gereklidir.");
        var hash=Hash(input);
        var existing=await db.CampaignOrders.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==input.CommandId,ct);
        if(existing is not null){if(existing.CreatedBy!=actor||existing.CreationHash!=hash)throw new InvalidOperationException("İşlem referansı kullanılmış.");return existing.Id;}
        if(!await db.Donors.AnyAsync(x=>x.TenantId==id&&x.Id==input.DonorId,ct))throw new KeyNotFoundException();
        var donor=await db.Donors.AsNoTracking().SingleAsync(x=>x.TenantId==id&&x.Id==input.DonorId,ct);
        if(Donor.IsLegacyPlaceholder(donor.Name))throw new InvalidOperationException("Gerçek bağışçı sicili seçiniz.");
        var operation=await db.CampaignOperations.Include(x=>x.Campaign).Include(x=>x.Season).SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==input.OperationId,ct)??throw new KeyNotFoundException();
        var now=DateTime.UtcNow;EnsureActive(operation,now);
        if(operation.Season is { } season&&(season.Status!=CampaignSeasonStatus.Active||season.StartUtc>now||season.EndUtc<=now))
            throw new InvalidOperationException("Organizasyon dönemi açık değil.");
        var rows=new List<CampaignOrderLine>();decimal total=0;bool? flexible=null;
        foreach(var line in input.Lines)
        {
            var price=await db.CampaignPrices.Include(x=>x.Product).Include(x=>x.SpeciesRule).SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==line.PriceId&&x.ProductId==line.ProductId&&
                x.Product.OperationId==operation.Id&&x.Product.Enabled&&x.Currency==input.Currency&&x.Status==CampaignPriceStatus.Published&&x.StartUtc<=now&&x.EndUtc>now,ct)
                ??throw new InvalidOperationException("Yalnız aktif onaylı fiyat sürümü kullanılabilir.");
            if(operation.AidKind==CampaignAidKind.Qurbani&&price.Product.Kind!=CampaignProductKind.FixedContribution)
                throw new InvalidOperationException("Bu organizasyon için yalnız sabit pay taslağı kullanılabilir.");
            var isFlexible=price.Product.Kind==CampaignProductKind.FlexibleContribution;
            if(flexible.HasValue&&flexible.Value!=isFlexible)throw new InvalidOperationException("Sabit ve serbest katkı ayrı sipariş olmalıdır.");
            flexible=isFlexible;
            var amount=isFlexible?(line.Quantity==1&&line.FlexibleAmount.HasValue?line.FlexibleAmount.Value:0):price.Amount;
            if(!isFlexible&&line.FlexibleAmount.HasValue||!ValidAmount(amount)||amount>MaxAmount/line.Quantity)
                throw new InvalidOperationException("Geçersiz satır miktarı veya tutarı.");
            var lineTotal=amount*line.Quantity;
            if(total>MaxAmount-lineTotal)throw new InvalidOperationException("Sipariş tutarı sınırı aşıldı.");
            total+=lineTotal;
            var ruleSnapshot=operation.AidKind==CampaignAidKind.Qurbani&&price.SpeciesRuleId==price.Product.SpeciesRuleId&&price.ApprovalEvidenceId.HasValue&&
                price.SpeciesRule?.Status==SpeciesRuleStatus.Approved?price.SpeciesRule:null;
            rows.Add(new(){TenantId=id,Code=$"OL-{Guid.NewGuid():N}",OrderId=input.CommandId,OperationId=operation.Id,ProductId=line.ProductId,PriceId=line.PriceId,
                ProductTitle=price.Product.Title,ProductKind=price.Product.Kind,SpeciesRuleId=ruleSnapshot?.Id,RuleCapacitySnapshot=ruleSnapshot?.CapacityUnitsPerRecord,Quantity=line.Quantity,UnitAmount=amount,LineTotal=lineTotal});
            // Same catalog revision protects quote acceptance from concurrent product/price changes.
            price.Product.Revision=Guid.NewGuid();
        }
        Guid? waterId = null;
        if (operation.AidKind == CampaignAidKind.WaterWell)
        {
            var productIds = rows.Select(x => x.ProductId).ToArray();
            var links = await db.Set<WaterProjectProduct>().AsNoTracking().Where(x => x.TenantId == id && x.OperationId == operation.Id
                && productIds.Contains(x.ProductId)).Select(x => x.WaterProjectId).ToListAsync(ct);
            if (links.Count != productIds.Length || links.Distinct().Count() != 1)
                throw new InvalidOperationException("Tüm ürünler aynı onaylı su kuyusu projesine bağlı olmalıdır.");
            var water = await db.Set<WaterProject>().SingleAsync(x => x.TenantId == id && x.Id == links[0], ct);
            if (water.Status != WaterProjectStatus.Approved || water.Currency != input.Currency ||
                rows.Any(x => water.Model == FundingModel.Fixed && x.ProductKind == CampaignProductKind.FlexibleContribution
                    || water.Model == FundingModel.Flexible && x.ProductKind != CampaignProductKind.FlexibleContribution))
                throw new InvalidOperationException("Proje durumu, fonlama türü veya para birimi uygun değil.");
            var reserved = db.CampaignOrders.Where(x => x.TenantId == id && x.WaterProjectId == water.Id && x.Status != CampaignOrderStatus.Cancelled);
            if (await reserved.SumAsync(x => x.TotalAmount, ct) + total > water.Target ||
                rows.Any(x => x.ProductKind == CampaignProductKind.FullProject) && (rows.Count != 1 || rows[0].Quantity != 1 || total != water.Target))
                throw new InvalidOperationException("Proje hedef tutarı veya tam proje sınırı aşıldı.");
            if (water.FixedCapacity.HasValue && flexible != true)
            {
                var units = await db.CampaignOrderLines.Where(x => x.TenantId == id && x.ProductKind != CampaignProductKind.FlexibleContribution
                    && reserved.Any(o => o.Id == x.OrderId)).SumAsync(x => x.Quantity, ct);
                if (units + rows.Sum(x => x.Quantity) > water.FixedCapacity) throw new InvalidOperationException("Proje kapasitesi dolu.");
            }
            waterId = water.Id;
            water.Revision = Guid.NewGuid();
        }
        var order=new CampaignOrder{Id=input.CommandId,TenantId=id,Code=$"ORD-{input.CommandId:N}",DonorId=input.DonorId,OperationId=operation.Id,
            WaterProjectId=waterId,Currency=input.Currency,TotalAmount=total,CreatedBy=actor,CreationHash=hash};
        db.CampaignOrders.Add(order);db.CampaignOrderLines.AddRange(rows);operation.Revision=Guid.NewGuid();
        if (operation.AidKind == CampaignAidKind.Qurbani && ShareLifecycle.CanPrepare(rows))
            ShareLifecycle.Prepare(db, order, rows, actor);
        await SaveAsync(order,actor,OperationEventKind.OrderCreated,"sipariş oluşturuldu",ct);return order.Id;
    }

    public async Task<Guid> RecordPaymentAsync(Guid orderId,OrderPaymentInput input,CancellationToken ct=default)
    {
        var(id,actor)=await ScopeAsync(ct);
        if(input.CommandId==Guid.Empty||!ValidAmount(input.Amount)||!Enum.IsDefined(input.Channel))throw new InvalidOperationException("Geçerli ödeme bilgileri gerekir.");
        var prior=await db.CampaignOrderPayments.AsNoTracking().Include(x=>x.Donation).SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==input.CommandId,ct);
        if(prior is not null){if(prior.OrderId!=orderId||prior.CreatedBy!=actor||prior.Donation.Amount!=input.Amount||prior.Donation.Currency!=input.Currency||prior.Donation.Channel!=input.Channel)throw new InvalidOperationException("İşlem referansı kullanılmış.");return prior.Id;}
        var order=await FindAsync(id,orderId,input.Revision,ct);
        EnsureActive(order.Operation,DateTime.UtcNow);
        Guid? erpProjectId = null;
        if (order.Operation.AidKind == CampaignAidKind.WaterWell)
        {
            erpProjectId = await db.Set<WaterProject>().Where(x => x.TenantId == id && x.OperationId == order.OperationId && x.Id == order.WaterProjectId
                && x.Status == WaterProjectStatus.Approved && x.Currency == order.Currency).Select(x => (Guid?)x.ProjectEventId).SingleOrDefaultAsync(ct)
                ?? throw new InvalidOperationException("Sipariş için onaylı proje bağlantısı gereklidir.");
        }
        if(order.Operation.AidKind==CampaignAidKind.Qurbani)
            await ShareFunding.EnsureSaleReadyAsync(db,order,DateTime.UtcNow,ct);
        if(order.Status!=CampaignOrderStatus.Open||order.Currency!=input.Currency)throw new InvalidOperationException("Açık sipariş ve aynı para birimi gerekir.");
        if(await Refunds(id,orderId).AnyAsync(x=>x.Status==OrderRefundStatus.Pending,ct))throw new InvalidOperationException("Bekleyen iade tamamlanmalıdır.");
        var reserved=(await Payments(id,orderId).Where(x=>x.Donation.Status!=DonationStatus.Cancelled).Select(x=>x.Donation.Amount).ToListAsync(ct)).Sum();
        var refunded=(await Refunds(id,orderId).Where(x=>x.Status==OrderRefundStatus.Confirmed).Select(x=>x.CashflowEntry.Amount).ToListAsync(ct)).Sum();
        if(input.Amount>order.TotalAmount-reserved+refunded)throw new InvalidOperationException("Siparişin kalan ödeme tutarı aşılamaz.");
        var mode=await db.CampaignOrderLines.Where(x=>x.TenantId==id&&x.OrderId==orderId).Select(x=>x.ProductKind).FirstAsync(ct)==CampaignProductKind.FlexibleContribution?FundingMode.Flexible:FundingMode.Fixed;
        var donation=await finance.AddDonationCoreAsync(db,new("",order.Operation.Campaign.Title,input.Amount,order.Currency,DonationRestriction.Restricted,mode,order.DonorId,order.Operation.CampaignId,input.Channel),ct,projectId:erpProjectId,orderOperationId:order.OperationId);
        db.CampaignOrderPayments.Add(new(){Id=input.CommandId,TenantId=id,Code=$"OPAY-{input.CommandId:N}",OrderId=order.Id,Donation=donation,DonationId=donation.Id,CreatedBy=actor});
        order.Revision=Guid.NewGuid();order.Operation.Revision=Guid.NewGuid();
        await SaveAsync(order,actor,OperationEventKind.OrderPaymentRecorded,"bekleyen ödeme kaydedildi",ct);return input.CommandId;
    }

    public async Task ConfirmPaymentAsync(Guid orderId,Guid paymentId,OrderPaymentReview input,CancellationToken ct=default)
    {
        var(id,_)=await ScopeAsync(ct);
        var payment=await Payments(id,orderId).AsNoTracking().SingleOrDefaultAsync(x=>x.Id==paymentId,ct)??throw new KeyNotFoundException();
        await finance.ConfirmDonationAsync(payment.DonationId,input.AccountId.ToString(),input.Reference,input.ConfirmedTry,input.EvidenceId,input.SourceCountry,input.ForeignNoticeId,input.PaymentDate,ct);
    }

    public async Task CancelAsync(Guid orderId,OrderCancelInput input,CancellationToken ct=default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        db.RefreshFinancialState();
        var(id,actor)=await ScopeAsync(ct);var order=await FindAsync(id,orderId,input.Revision,ct);
        var confirmed=(await Payments(id,orderId).Where(x=>x.Donation.Status==DonationStatus.Approved).Select(x=>x.Donation.Amount).ToListAsync(ct)).Sum();
        var refunded=(await Refunds(id,orderId).Where(x=>x.Status==OrderRefundStatus.Confirmed).Select(x=>x.CashflowEntry.Amount).ToListAsync(ct)).Sum();
        if(order.Status!=CampaignOrderStatus.Open||string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>500||confirmed!=refunded||
           await Refunds(id,orderId).AnyAsync(x=>x.Status==OrderRefundStatus.Pending,ct))
            throw new InvalidOperationException("Net onaylı ödemesi veya bekleyen iadesi bulunan sipariş iptal edilemez.");
        if(await db.ProxyAuthorizations.AnyAsync(x=>x.TenantId==id&&x.OrderId==orderId&&(x.Status==ProxyAuthorizationStatus.Pending||x.Status==ProxyAuthorizationStatus.Verified),ct))
            throw new InvalidOperationException("Açık vekâlet kayıtları iptal edilmeden sipariş kapatılamaz.");
        var pending=await Payments(id,orderId).Include(x=>x.Donation).Where(x=>x.Donation.Status==DonationStatus.PendingReconciliation).ToListAsync(ct);
        var pendingIds = pending.Select(p => p.DonationId).ToList();
        var entries = await db.CashflowEntries.Where(x => x.TenantId == id && x.DonationId.HasValue &&
            pendingIds.Contains(x.DonationId.Value)).ToListAsync(ct);
        var movements = CashflowEntry.DonationIndex(pending.Select(p => p.Donation), entries);
        if (movements.Count != pending.Count || pending.Any(p => p.Donation.DonorId != order.DonorId ||
            p.Donation.CampaignId != order.Operation.CampaignId || p.Donation.Currency != order.Currency))
            throw new InvalidOperationException("Siparişin bekleyen ödeme hareketleri uyuşmuyor. Mutabakat gereklidir.");
        foreach(var payment in pending)
        {
            var cash = movements[payment.DonationId];
            payment.Donation.Status=DonationStatus.Cancelled;cash.Status=MovementStatus.Cancelled;
        }
        var activeReservations=await db.CapacityReservations.Include(x=>x.Product).Where(x=>x.TenantId==id&&x.OrderId==orderId&&x.Status==CapacityReservationStatus.Active).ToListAsync(ct);
        foreach(var reservation in activeReservations){reservation.Status=CapacityReservationStatus.Released;reservation.ReleasedAtUtc=DateTime.UtcNow;reservation.ReleaseReason="Order cancelled";reservation.Revision=Guid.NewGuid();reservation.Product.Revision=Guid.NewGuid();}
        var change=Guid.NewGuid();
        foreach(var unit in await db.CampaignShares.Where(x=>x.TenantId==id&&x.OrderId==orderId).ToListAsync(ct))
            ShareLifecycle.Change(db,unit,CampaignShareStatus.Cancelled,actor,change,"Order cancelled");
        order.Status=CampaignOrderStatus.Cancelled;order.CancelledAtUtc=DateTime.UtcNow;order.CancellationReason=input.Reason.Trim();order.Revision=Guid.NewGuid();order.Operation.Revision=Guid.NewGuid();
        try
        {
            await SaveAsync(order,actor,OperationEventKind.OrderCancelled,"sipariş ve bekleyen ödemeler iptal edildi",ct);
            await tx.CommitAsync(ct);
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    public async Task<Guid> RequestRefundAsync(Guid orderId,OrderRefundInput input,CancellationToken ct=default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var(id,actor)=await ScopeAsync(ct);
        if(input.CommandId==Guid.Empty||!ValidAmount(input.Amount)||string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>500)
            throw new InvalidOperationException("Geçerli iade tutarı ve gerekçe zorunludur.");
        var prior=await db.CampaignOrderRefunds.AsNoTracking().Include(x=>x.CashflowEntry).Include(x=>x.Payment).SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==input.CommandId,ct);
        if(prior is not null){if(prior.Payment.OrderId!=orderId||prior.PaymentId!=input.PaymentId||prior.RequestedBy!=actor||prior.CashflowEntry.Amount!=input.Amount||prior.CashflowEntry.EvidenceDocumentId!=input.EvidenceId||prior.Reason!=input.Reason.Trim())throw new InvalidOperationException("İşlem referansı kullanılmış.");return prior.Id;}
        var order=await FindAsync(id,orderId,input.Revision,ct);
        var payment=await Payments(id,orderId).Include(x=>x.Donation).SingleOrDefaultAsync(x=>x.Id==input.PaymentId&&x.Donation.Status==DonationStatus.Approved,ct)??throw new InvalidOperationException("Onaylı ödeme seçiniz.");
        if(order.Status==CampaignOrderStatus.Cancelled||!await db.EvidenceDocuments.AnyAsync(x=>x.TenantId==id&&x.Id==input.EvidenceId,ct))
            throw new InvalidOperationException("İade dayanak belgesi zorunludur.");
        await ShareLifecycle.EnsureRefundableAsync(db, id, orderId, ct);
        var priorAmounts=(await db.CampaignOrderRefunds.Where(x=>x.TenantId==id&&x.PaymentId==payment.Id&&x.Status!=OrderRefundStatus.Cancelled).Select(x=>x.CashflowEntry.Amount).ToListAsync(ct)).Sum();
        if(input.Amount>payment.Donation.Amount-priorAmounts)throw new InvalidOperationException("İade tutarı onaylı ödeme tutarını aşamaz.");
        var cash=new CashflowEntry{TenantId=id,Code=$"REF-{Guid.NewGuid():N}",Date=DateTime.UtcNow.Date,Description=$"{order.Code} iade talebi",
            Direction=FlowDirection.Out,Category=CashflowCategory.DonationRefund,Amount=input.Amount,Currency=order.Currency,EvidenceDocumentId=input.EvidenceId,RecordedByUserId=actor,Status=MovementStatus.Pending,Branch="Genel Merkez"};
        db.CashflowEntries.Add(cash);db.CampaignOrderRefunds.Add(new(){Id=input.CommandId,TenantId=id,Code=$"ORF-{input.CommandId:N}",PaymentId=payment.Id,CashflowEntry=cash,CashflowEntryId=cash.Id,Reason=input.Reason.Trim(),RequestedBy=actor});
        order.Revision=Guid.NewGuid();order.Operation.Revision=Guid.NewGuid();
        await SaveAsync(order,actor,OperationEventKind.OrderRefundRequested,"iade mutabakatı hazırlandı",ct);
        await tx.CommitAsync(ct);
        return input.CommandId;
    }
    public async Task CancelRefundAsync(Guid orderId,Guid refundId,OrderCancelInput input,CancellationToken ct=default)
    {
        var(id,actor)=await ScopeAsync(ct);
        var refund=await Refunds(id,orderId).Include(x=>x.CashflowEntry).Include(x=>x.Payment).ThenInclude(x=>x.Order).ThenInclude(x=>x.Operation)
            .SingleOrDefaultAsync(x=>x.Id==refundId,ct)??throw new KeyNotFoundException();
        if(refund.Status==OrderRefundStatus.Cancelled)return;
        var order=refund.Payment.Order;
        if(order.Revision!=input.Revision||refund.Status!=OrderRefundStatus.Pending||refund.CashflowEntry.Status!=MovementStatus.Pending||
            string.IsNullOrWhiteSpace(input.Reason)||input.Reason.Length>500)
            throw new InvalidOperationException("Yalnız bekleyen iade geçerli gerekçe ile iptal edilebilir.");
        refund.Status=OrderRefundStatus.Cancelled;refund.CashflowEntry.Status=MovementStatus.Cancelled;
        refund.CancelledAtUtc=DateTime.UtcNow;refund.CancelledBy=actor;refund.CancellationReason=input.Reason.Trim();
        refund.Revision=Guid.NewGuid();order.Revision=Guid.NewGuid();order.Operation.Revision=Guid.NewGuid();

        await SaveAsync(order,actor,OperationEventKind.OrderRefundCancelled,"bekleyen iade iptal edildi",ct);
    }

    public async Task ConfirmRefundAsync(Guid orderId,Guid refundId,OrderRefundReview input,CancellationToken ct=default)
    {
        var(id,_)=await ScopeAsync(ct);
        var refund=await Refunds(id,orderId).AsNoTracking().SingleOrDefaultAsync(x=>x.Id==refundId,ct)??throw new KeyNotFoundException();
        await finance.ConfirmExpenseAsync(refund.CashflowEntryId,input.AccountId.ToString(),input.Reference,input.ConfirmedTry,input.EvidenceId,input.PaymentDate,ct);
    }
}
