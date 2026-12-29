# Dernek ERP — Önerilen Veritabanı Tasarımı

**Sürüm:** 1.0 · **Durum:** Mantıksal model / migration oluşturulmadı

Bu tasarım mevcut `DernekDbContext` modelini genişletir. Tablolarda mevcut ERP kayıtları ve bunlara bağlanan operasyon kayıtları gösterilir. Mantıksal adlar İngilizcedir. Uygulanan şema için PostgreSQL migration geçmişi esas alınır.

## 1. Veritabanı stratejisi ve konvansiyonlar

- PostgreSQL tek sağlayıcıdır. Tek migration assembly/snapshot ve domain modeli; migration uygulanmadan önce incelenecek. Mevcut tablolar fiziksel olarak silinmeyecek.
- Tenant entity'lerinde ortak kolonlar: Id (GUID PK), TenantId (GUID required FK Tenants.Id), Code (görünen kod, tenant içinde benzersiz gereken nesnelerde unique), CreatedAtUtc, UpdatedAtUtc, Revision (int64, optimistic concurrency token). Audit olayları append-only; Revision kullanılmayan immutable tablolarda belirtilir.
- Aşağıda Fk ifadelerinin tamamı tenant entity ilişkilerinde **(TenantId, RefId) → (TenantId, Id)** composite FK'dir. Principal tabloda unique/alternate key eklenmesi gerekir. Cross-tenant FK kesinlikle yok. Global referans CountryRef ve AppUser platform aktörü exception; actor yetki snapshot ile.
- Null olan alanlar `?`, diğerleri required. Uygun uzunluklar: Code ≤ 80, ad/label ≤ 150/256, ref ≤ 256, açıklama ArticleContent normalize sınırı; ISO country 2, currency 3, IANA zone ≤ 64; hash SHA-256 64 hex. Bounded fields API validasyonu. Para decimal(18,2) ERP ile uyumlu; FX quote decimal(18,8), lat/lon gerekirse decimal(10,7), oran decimal(9,4); provider'da precision explicit override. Double/float para kullanılmaz.
- Kimlik GUID, kullanıcıya gösterilen ID ayrı; count+1 değil tenant/campaign seq veya GUID-derived unique. Code identifier/security credential değildir.
- Her tablo: tenant+CreatedAtUtc index, FK/query index'leri aşağıda. Nullable unique ihtiyaçlarında NULL davranışına güvenmek yerine current pointer tabloları veya explicit filtered index migration (test edilerek). FK on delete Restrict/NoAction; işlem geçmişi cascade delete edilmez.
- UTC timestamp ve local date ayrımı; plan/field eventlerinde CapturedAtUtc, ReceivedAtUtc, source timezone/device timestamp; calendar date için DateOnly veya provider uyumlu date. Enum değerleri genişletilebilir; durum geçişleri servis domain rule, FK/check constraint ek güvence.
- Genelde PII join ERP Donor/Member üzerinden; yeni tablo bilgiyi kopyalamaz. Fatura/transaction kimlik snapshot'ı mevzuat gerektiriyorsa ERP finans sınırında kalır. Medya/GPS hassas; ACL, retention, encryption, private storage.
- Her tenant command tenant scope, transaction ve audit. Worker job tenancy explicit; tenant null global servis işlemi yasak. Read projection DB source ile reconcile.

## 2. Mevcut tablolardan yeniden kullanım / kontrollü değişiklik

| ERP tablo | Kullanım | Önerilen değişiklik |
|---|---|---|
| Tenants / Users | abonelik/tenant/actor | TenantSettings 1:1; mevcut user sistemi |
| TenantAccessProfiles | legacy ERP izinleri | AccessGrant konfigürasyonu; eski profil kuralları için adapter; yeni yetkiler varsayılan olarak kapalı |
| Donors, Members | tek bağışçı kişi/kurum ve üyelik sicili | composite alternate key ve tenant FK doğrulaması; mevcut MemberId boş kalabilir; portal access uzantısı |
| Campaigns | tek kampanya mali kayıt | CampaignOperation 1:1, finance totals tek sahibi ERP |
| ProjectEvents | tek proje mali kayıt | WaterProject 1:1, ERP ProjectId linki, SpentTry ayrı gerçek gider |
| Donation, CashflowEntries, LedgerEntries, FinanceAccounts, AccountingPeriods, BankStatement* | ödeme, teyit, muhasebe | PaymentAllocation unique DonationId; outbox hook confirm/reverse; ERP ters kayıt API'si yoksa önce geliştir; mali veri kopyalama yok |
| QurbaniRecords | legacy toplu kurban özet | LegacyLink cross-reference; yeni pay sayısı tek sahibi Share, eski UI read-only/adapter; geçmiş link belirsizse review |
| HrStaff, OrganizationTeams, Branches | personel, ekip, şube | StaffIdentity + FieldTeam; personeli yeniden açma |
| CrmContacts | genel iletişim kaydı | ActorLink optional CRM; Telegram UserId per tenant; kendiliğinden Donor/Staff değil |
| TelegramSettings | bot kimliği/token/menu | mevcut ProtectedBotToken DataProtection; webhook config secret ref ve public HTTPS tenant ayarı TenantSettings içinde; ikinci token deposu yok |
| TelegramVideos | eski genel video inbox | MediaAsset TelegramVideoId nullable unique (referans, binary kopyalama yok); yeni metadata-only intake için adaptasyon |
| EvidenceDocuments | yetkili arşiv kanıtı | vekâlet/uygunluk/teslim/finans evidence FK; büyük video storage ayrılır |
| PrivacyDocuments / PrivacyEvents / RetentionRules | notice, izin, imha | referans/consent policy; Notification kanal tercihleri doğrulanır |
| AuditLogs | actor ve işlem logu | AuditDetail 1:1/1:N immutable bilgi; eski UI/CSV kullan |
| ProductivityTasks / AutomationRules | genel görev ve görünüm | FieldTask authoritative; genel görev ekranında projection/adapter, duplicate yürütme yok |

## 3. ER görünümü (ana ilişkiler)

```mermaid
erDiagram
    TENANTS ||--o{ DONORS : owns
    TENANTS ||--o{ CAMPAIGNOPERATION : owns
    CAMPAIGNS ||--o| CAMPAIGNOPERATION : specializes
    CAMPAIGNOPERATION ||--o{ CAMPAIGNPRODUCT : offers
    CAMPAIGNPRODUCT ||--o{ CAMPAIGNPRICE : prices
    DONORS ||--o{ CAMPAIGNORDER : places
    CAMPAIGNOPERATION ||--o{ CAMPAIGNORDER : funds
    CAMPAIGNORDER ||--o{ CAMPAIGNORDERLINE : contains
    CAMPAIGNPRICE ||--o{ CAMPAIGNORDERLINE : quoted
    CAMPAIGNORDER ||--o{ PAYMENTALLOCATION : settled_by
    DONATIONS ||--o| PAYMENTALLOCATION : applied_once
    DONATIONS ||--o{ CASHFLOWENTRIES : recorded
    CASHFLOWENTRIES ||--o{ LEDGERENTRIES : posted
    CAMPAIGNORDERLINE ||--o{ SHARE : qurbani_units
    CAMPAIGNORDER ||--o{ PROXYAUTHORIZATION : authorizes
    PROXYAUTHORIZATION ||--o{ PROXYSHARE : covers
    SHARE ||--o{ PROXYSHARE : covered
    CAMPAIGNANIMAL ||--|{ ANIMALSLOT : capacity
    SHARE ||--o| ALLOCATION : current
    ANIMALSLOT ||--o| ALLOCATION : occupied
    GROUP ||--o{ GROUPANIMAL : includes
    CAMPAIGNANIMAL ||--o| GROUPANIMAL : current_group
    GROUP ||--o{ FIELDTASK : targets
    CAMPAIGNANIMAL ||--o{ FIELDTASK : targets
    HRSTAFF ||--o| STAFFIDENTITY : extends
    ORGANIZATIONTEAMS ||--o{ FIELDTEAM : scope
    FIELDTEAM ||--o{ FIELDTEAMMEMBER : contains
    STAFFIDENTITY ||--o{ FIELDTEAMMEMBER : joins
    FIELDTASK ||--o{ TASKASSIGNMENT : assigns
    FIELDTASK ||--o{ MEDIATASK : proofs
    MEDIAASSET ||--o{ MEDIATASK : linked
    MEDIAASSET ||--o{ MEDIASHARE : linked
    SHARE ||--o{ MEDIASHARE : proofs
    PROJECTEVENTS ||--o| WATERPROJECT : specializes
    WATERPROJECT ||--o{ WATERCONTRIBUTION : funded_by
    CAMPAIGNORDERLINE ||--o{ WATERCONTRIBUTION : water_units
    WATERPROJECT ||--o{ WATERSTAGE : progresses
    WATERSTAGE ||--o{ FIELDTASK : targets
    MEDIAASSET ||--o{ MEDIASTAGE : linked
    WATERSTAGE ||--o{ MEDIASTAGE : proofs
```

ER çizimi iletişim/ops yardımcı tablolarını dışarıda bırakır. FieldTask hedefinde GroupId/AnimalId/WaterStageId alternatifleri XOR'dur (aynı satırda üçü birden dolu olamaz). GroupAnimal yalnız **aktif üyeliği** gösterir; geçmiş ayrı event. Allocation yalnız aktif pay-slot bağlantısı, olay geçmişi ek tablodadır.

## 4. Tablo sözlüğü

Gösterim: kolonların tipi özet; ortak alanlar §1'den miras. Her açıklamada U=unique, FK=ilişki, C=check/invariant, I=index, A=append-only. Null default tarihi/veri uydurulmaz. Yeni kritik tabloların bütün uygun ilişkileri DB'de tanımlanır (legacy doğrulama sonrası).

### 4.1. Tenant, erişim, konum (M01 M02 M12 M13 M14 M19 M20 M21 M27)

| Tablo | Ek kolonlar | İlişki ve kısıt |
|---|---|---|
| TenantSettings | Enabled bool, DefaultLocale, DefaultZone, PolicyVersion, QuotaMediaBytes bigint, MaxOpenReservations int, WebhookSecretReference?, PublicBaseUrl?, FeatureFlags | U TenantId; Tenants 1:1; secret değeri değil referansı, tenant plan doğrulanır; limit pozitif |
| AccessGrant | UserId?, StaffIdentityId?, DonorAccessId?, RoleKey, PermissionKey, RegionId?, SiteId?, ValidFromUtc, ValidUntilUtc?, RevokedAtUtc?, GrantedByUserId | principal XOR; scoped active grant, default deny; region/site tenant eşleşmesi; I principal+permission; aynı scope grant duplicate engelle |
| StaffIdentity | HrStaffId, UserId?, Status, VerifiedAtUtc?, VerifiedByUserId?, DisabledAtUtc? | U Tenant+HrStaff; User link aynı tenant, aktif personel; ERP sicilini kopyalama |
| ActorLink | BotId?, TelegramUserId?, TelegramChatId?, StaffIdentityId?, DonorId?, CrmContactId?, VerificationEvidenceId?, VerifiedAtUtc?, RevokedAtUtc?, LinkPurpose | role subject XOR (CRM-only istisna; field/donor auth sağlamaz); verified link; U active bot+TelegramUserId+purpose; bot id mevcut TelegramSettings tenant; TelegramUserId long |
| IdentityInvite | StaffIdentityId? xor DonorId?, TokenHash, ExpiresAtUtc, UsedAtUtc?, IssuedBy, IntendedScope, AttemptCount | U TokenHash, tek kullanımlık immutable secret hash; expiry/revoke |
| DonorAccess | DonorId, UserId?, MemberId?, VerificationMethod, VerifiedAtUtc?, RevokedAtUtc?, Status | U aktif donor+principal, MemberId ilişkisi ERP Donor.MemberId ile uyumlu; DR kimliği başka kişiyi okuyamaz |
| MiniAppSession | BotId, ActorLinkId, SessionTokenHash, IssuedAtUtc, ExpiresAtUtc, RevokedAtUtc?, LastSeenAtUtc?, ScopeVersion | U token hash; no raw token; audience actor/tenant/bot; expiry |
| CountryRef (global, immutable katalog) | Iso2, DisplayNameTr, DisplayNameEn, Active | PK ISO kod; tenant yazamaz; operasyonel region global değil |
| OperationRegion | CountryIso2, ParentRegionId?, Name, Zone, Active | TenantId+Parent same country; U tenant+country+parent+canonical code; cycle guard |
| OperationSite | RegionId, BranchId?, Name, Latitude?, Longitude?, Zone, Active, LocationDisclosure | ERP Branch optional; coordinate optional, scope; U tenant+code |
| FieldTeam | OrganizationTeamId, SeasonId?, RegionId, SiteId?, CapacityUnits, Status, LeadStaffIdentityId? | mevcut ERP ekipten N saha scope; capacity nonnegative; lead aktif üyelik |
| FieldTeamMember | FieldTeamId, StaffIdentityId, RoleKey, FromUtc, UntilUtc?, Active | active membership unique current pointer veya validated interval; history preserve; I staff/team |

### 4.2. Kampanya, ürün, fiyat ve sipariş (M01–M08, M22/23)

| Tablo | Ek kolonlar | İlişki ve kısıt |
|---|---|---|
| CampaignSeason | Name, StartDate, EndDate, PeriodType, Zone, Status, RuleVersion | U tenant+code; start≤end, açık tarih kuralına göre; yıllık ve yıl içi |
| CampaignOperation | CampaignId, SeasonId?, RegionId?, AidKind, StartUtc, EndUtc, Status, CapacityUnits?, ApprovalEvidenceId?, ApprovedBy?, ApprovedAtUtc?, PolicyVersion | U Tenant+CampaignId; ERP permit & close state gate; region optional multi-site kural ile |
| CampaignProduct | CampaignOperationId, ProductKind (QurbaniShare/WaterShare/WaterFlexible/future), SpeciesRuleId?, WaterProjectId?, Title, Active, CapacityUnits?, ReservationTtlMinutes | U campaign+code; Qurbani→SpeciesRule; Water→WaterProject; uyumsuz XOR; capacity >0 if limited |
| CampaignSpeciesRule | SpeciesKind, Version, EligibleCapacity, RuleEvidenceId, ApprovedBy?, PublishedAtUtc?, RetiredAtUtc? | U tenant+code+version; approved immutable after publish; ör. kapasite 1 ve 7 test konfigürasyonu; fiziksel/dini uygunluk yetkili belgeli |
| CampaignPrice | ProductId, RegionId?, Currency, UnitAmount, ValidFromUtc, ValidUntilUtc?, Version, Status, ApprovedBy?, ApprovedAtUtc?, ApprovalEvidenceId? | UnitAmount>0; unique product+region/currency+version; yayınlanmış aynı scope/time overlap yok (transaction); nullable region exact/fallback deterministic |
| FxQuote | CurrencyFrom, CurrencyTo, Rate decimal(18,8), AsOfUtc, SourceReference, EvidenceDocumentId?, ExpiresAtUtc | immutable approved quote; actual confirmed payment TL karşılığı ERP tek source; rate>0 |
| CampaignOrder | DonorId, CampaignOperationId, WaterProjectId?, Currency, TotalAmount, ConfirmedAmount projection, Status, ExpiresAtUtc?, CreatedByActorId?, CancelledAtUtc?, CancellationReason? | 1 donor 1 campaign 1 currency; water order tek proje, tüm satırlar aynı proje; kurban ve su kuyusu karışmaz; TotalAmount=sum line totals; confirmed net=approved allocations minus reversals; U code; I donor/status/expiry |
| CampaignOrderLine | OrderId, ProductId, PriceVersionId, Quantity int, UnitPrice, LineTotal, Currency, FxQuoteId?, WaterProjectId?, ProductKindSnapshot | Quantity>0; price*quantity rounded line; quote snapshot immutable; WaterFlexible quantity=1 explicit amount; product/campaign/currency gate; I order/product |
| PaymentAllocation | OrderId, DonationId, AppliedAmount, Currency, AppliedAtUtc, StatusProjection, ConfirmedAtUtc? | U Tenant+DonationId (bir bağış sadece bir sipariş); aynı donor/campaign/currency ve varsa ERP ProjectEvent; AppliedAmount=ERP Donation.Amount (bu sürümde donation split yok); bir order N ödeme; net onay order total'i aşmaz |
| FinancialEvent | OrderId, PaymentAllocationId?, ERPDonationId?, ERPReversalReference?, Amount, Currency, EventKind, ActorId?, CorrelationId, OccurredAtUtc | A; duplicate ERP event id unique; refund finans ters kayıt id'si olmadan "Refunded" olmaz; minor rounding ve exchange farkı ERP |
| CapacityReservation | ProductId, OrderLineId, Units, ExpiresAtUtc, Status, ReleasedAtUtc? | U active line reservation; conditional transaction; reserved+sold <= product cap; payment confirmation transaction ile reserve→sold, expiry race yönetimi |
| Share | OrderLineId, UnitNumber, StatusProjection, FundedAtUtc?, EligibleAtUtc?, CompletedAtUtc?, DeliveredAtUtc?, CancelledAtUtc? | U Tenant+OrderLineId+UnitNumber; yalnızca QurbaniShare; line quantity ile count eşit; owner order→Donor; I status+campaign via join; ayrı donor adı saklanmaz |
| ShareEvent | ShareId, EventType, PreviousState?, NewState?, ActorId?, SourceEventId, OccurredAtUtc, Reason? | A, U tenant+share+source event; no delete; status projection buradan |
| ProxyAuthorization | OrderId, EvidenceDocumentId, GrantorReference, GrantedAtUtc, ValidUntilUtc?, ProxyType, ScopeText, Status, VerifiedBy?, VerifiedAtUtc?, RevokedAtUtc?, RevocationReason? | tek order/donor; signed/declared evidence; valid at operation; replace version append/history |
| ProxyShare | ProxyAuthorizationId, ShareId | U proxy+share; FK aynı order (command check/composite references); yürürlükteki yetki tek aktif versiyon (current pointer uygulanabilir), revoke history |
| LegacyLink | LegacyQurbaniRecordId, OrderId?, ShareId?, LegacyDonationId?, MappingStatus, ReviewedBy?, ReviewedAtUtc?, Reason? | Belirsiz legacy data manual review; U composite key veya map row sequence; gerçek bağlantı kanıtı yoksa null, paid/complete uydurulmaz |

**Kısmi ödeme kararı:** Sipariş tek para birimi ve kampanyaya ait, birden çok satır/bağış olabilir. Su kuyusu siparişinde tek proje bulunur; ERP Donation.ProjectId bu projenin ProjectEventId değeridir. Farklı projeler ve kurban ürünleri ayrı sipariş gerektirir. Bir sipariş tam **net** tahsil edilmeden hiçbir pay Eligible olmaz; bu ilk sürümde atomik finans/operasyon sınırını basitleştirir. İstenirse kullanıcı ayrı küçük siparişler açar. İleri sürümde line-level partial allocation ayrı ADR gerektirir; mevcut Donation'a çift posting yapılmaz. Esnek su kuyusu katkısı explicit miktarlı sipariş satırı. Bağışçı bağımsız “sponsor payı” seçiyorsa fiyat versiyonu snapshot mandatory. Ücretsiz/indirim izinleri ilk sürüm dışı.

### 4.3. Hayvan, grup, plan, görev, QR ve operasyon olayları (M05–M11, M15–M17)

| Tablo | Ek kolonlar | İlişki ve kısıt |
|---|---|---|
| CampaignAnimal | CampaignOperationId, ProductId, SpeciesRuleId, CapacitySnapshot, SiteId, Tag, Status, SuitabilityEvidenceId?, ApprovedBy?, ApprovedAtUtc?, Revision | U tenant+season/campaign+tag; capacity>0 approved immutable; product/species/site/campaign aynı kapsam; no physical process decision by software |
| AnimalSlot | AnimalId, SlotNumber | U Tenant+AnimalId+SlotNumber; 1..CapacitySnapshot, önceden üretilir, immutable; slot sayısı capacity |
| AnimalEvent | AnimalId, EventType, ActorId?, EvidenceId?, OccurredAtUtc, Reason?, SourceEventId | A; U tenant+animal+source event; state transition audit |
| Allocation | ShareId, AnimalSlotId, PlanRunId?, AllocatedByUserId, AllocatedAtUtc | **current only**, U Tenant+ShareId ve U Tenant+AnimalSlotId; share/slot eligibility, campaign/product/region same, tenant composite FK; eski satır çıkarılmadan önce history append |
| AllocationEvent | ShareId, AnimalSlotId, PlanRunId?, Action, ActorId?, Reason, OccurredAtUtc, SourceEventId | A; allocate/release/transfer, eski ve yeni slot eventleri correlation; completed lock |
| Group | CampaignOperationId, SiteId, SeasonId?, Name, Status, PlannedStartUtc?, PlannedEndUtc?, ApprovedAtUtc?, ApprovedBy? | U tenant+code; approved group site consistent; time range |
| GroupAnimal | GroupId, AnimalId, AddedAtUtc, AddedBy, PlanRunId? | current only U tenant+AnimalId; group animal belongs same site/region/season/campaign; group changes history |
| GroupEvent | GroupId, AnimalId?, EventType, ActorId?, OccurredAtUtc, Reason?, SourceEventId | A; add/remove/approve/commit event, unique source |
| PlanRun | CampaignOperationId, RegionId?, SeasonId?, InputVersionHash, RuleVersion, Status, CreatedBy, ApprovedBy?, ApprovedAtUtc?, CommittedAtUtc?, IdempotencyKey | U tenant+IdempotencyKey; draft immutable approval snapshot; source scope; no external side effects before commit |
| PlanItem | PlanRunId, BatchKey, ShareId?, AnimalSlotId?, GroupProposalKey?, AnimalId?, FieldTeamId?, StaffIdentityId?, TaskProposalKey?, ItemType, ExpectedRevisionData, Status, CommittedEntityId? | typed item + target validation; U plan+proposal key; duplicate draft share/place prevent; commit idempotent, partial results per batch |
| PlanIssue | PlanRunId, SubjectType, SubjectId?, IssueCode, Details, Severity, ResolvedAtUtc? | I run+severity; domain reasons, not PII; report, correction not bypass |
| FieldTask | GroupId?, AnimalId?, WaterStageId?, TaskKind, Title, SiteId, PlannedStartUtc?, DueAtUtc, Status, CurrentAssignmentId?, SourcePlanItemId?, AcceptedAtUtc?, SubmittedAtUtc?, ApprovedAtUtc?, ApprovedBy? | target XOR; target site consistent; source plan unique if applicable; I site/status/due, concurrency; task not generic ProductivityTask |
| TaskAssignment | TaskId, FieldTeamId?, StaffIdentityId?, AssignedBy, AssignedAtUtc, AcceptedAtUtc?, ReleasedAtUtc?, Reason? | owner XOR or explicit team+designated person rule (see below); current assignment via task pointer, history retained; team assignment not all members execution authority automatically |
| TaskEvent | TaskId, AssignmentId?, ActorIdentityId?, Action, ExpectedRevision, OccurredAtUtc, ReceivedAtUtc, Notes?, EvidenceId?, ClientOperationId?, SourceEventId | A; unique tenant+source, actor/task scope; offline idempotent |
| TrackingCode | TargetKind, AnimalId?, GroupId?, TaskId?, WaterProjectId?, TokenHash, PrintedLabel, Format, IssuedAtUtc, RevokedAtUtc?, ExpiresAtUtc?, IssuedBy | target XOR, U TokenHash, U tenant+label/version; token opaque high entropy, no PII; reissue invalidates preceding label; access not granted by QR |
| ScanEvent | TrackingCodeId, StaffIdentityId?, TaskId?, ScannedAtUtc, ReceivedAtUtc, ResultCode, SourceOperationId | A; unique source ID; reject unauthorized scope, limited diagnostic |
| OperationRecord | AnimalId, FieldTaskId, PlannedApprovalEvidenceId?, Status, RecordedStartedAtUtc?, RecordedCompletedAtUtc?, ReviewedBy?, ReviewedAtUtc?, ExceptionReason? | U tenant+AnimalId (one current physical operation; exceptions append not duplicate); task target animal or current group, verified readiness; no arbitrary status setter |
| OperationEvent | OperationRecordId, EventType, ActorIdentityId?, EvidenceId?, OccurredAtUtc, ReceivedAtUtc, Notes?, SourceOperationId | A; U tenant+source ID, status ordering, no physical instructions |
| LocationCapture | TaskId, TaskEventId?, StaffIdentityId, Lat decimal?, Lon decimal?, AccuracyMeters?, CapturedAtUtc, ReceivedAtUtc, ConsentOrBasisRef?, Source, RetentionUntilUtc? | optional only justified purpose; lat[-90,90], lon[-180,180], accuracy nonnegative, coordinate pair; no GPS data in donor exports |

**Atama kuralı:** Team assignment ile görev ekibe görünür, icra için aktif kişi ataması veya ekip liderinin yetkili delege olayı gerekli. CurrentAssignmentId yalnız bu TaskId'nin aktif assignment'ını gösterebilir. Bir görevde bir aktif yürütücü; başka ekip/kişi geçmiş assignment. Birden çok ayrı yürütücü gerekiyorsa ayrı görevler. Grup bir veya fazla hayvan, task grup seviyesinde ise hayvan kapsamı sabit snapshot; hayvan başına completion event ayrı.

### 4.4. Su kuyusu ve proje aşamaları (M22–M24)

| Tablo | Ek kolonlar | İlişki ve kısıt |
|---|---|---|
| WaterProject | ProjectEventId, CampaignOperationId, SiteId, TargetAmount, Currency, CapacityUnits?, FundingMode, Status, ApprovalEvidenceId?, ApprovedBy?, PlannedFromDate?, PlannedToDate? | U tenant+ProjectEventId; hedef pozitif; ERP BudgetTry/SpentTry mali source, toplanan fon ayrı; 1 proje N donor |
| WaterContribution | WaterProjectId, OrderLineId, UnitNumber, ContributionKind, Amount, Currency, StatusProjection, FundedAtUtc?, ReversedAtUtc? | U tenant+line+unit; fixed shares per quantity; flexible quantity=1; Amount>0; aynı project/campaign/price; no animal slots |
| WaterStage | WaterProjectId, StageCode, Sequence, Title, WeightPct, Status, DueAtUtc?, ApprovedAtUtc?, ApprovedBy?, RequiredEvidenceKind? | U tenant+project+stage code / sequence; Weight≥0 total=100 if weighted, no false progress by funds |
| StageDependency | StageId, PrerequisiteStageId | U stage+prereq, same project, no cycles; prerequisite approved before start/approve |
| StageEvent | WaterStageId, FieldTaskId?, ActorIdentityId?, EventType, OccurredAtUtc, ReceivedAtUtc, EvidenceDocumentId?, Notes?, SourceEventId | A, U source; scope; inspection/exception |
| ProjectDelivery | WaterProjectId, DeliveryVersion, EvidenceDocumentId, AcceptanceNotes, DeliveredAtUtc, ApprovedBy, PublishedAtUtc? | U tenant+project+version; approved required stages, independent review; corrective version not overwrite; delivery state derived |

Water capacity, if fixed shares, counts reserved+confirmed contributions in units. Esnek fon target bir tutardır, capacity adedi değildir; excess acceptance yönetici policy ve belgelendirmeye bağlı. Finansman kaynakları 1 currency per order; proje toplamı rapor para birimine approved TRY karşılığı ile çevrilir, kullanıcıya nominal + currency ayrı gösterilir. Hak sahibi donor order üzerinden türetilir.

### 4.5. Medya, upload, yayın (M18 M20 M21)

| Tablo | Ek kolonlar | İlişki ve kısıt |
|---|---|---|
| MediaAsset | TelegramVideoId?, EvidenceDocumentId?, StorageKey?, FileName, MediaKind, ContentType, SizeBytes bigint, Sha256, Status, UploadedByIdentityId?, SourceKind, CreatedFromTaskId?, DurationSeconds?, Width?, Height?, ThumbnailStorageKey?, ProcessingErrorCode?, RetentionUntilUtc? | source binary XOR; exactly one source pointer after upload; U tenant+TelegramVideoId (if present); tenant+storage key unique if present; sha dedupe tenant-bound policy, not global exposure; private raw |
| UploadSession | TaskId?, ActorIdentityId, ExpectedBytes, ExpectedSha256?, ContentTypeHint, SourceFileName, StorageStagingKey, State, ReceivedBytes, ExpiresAtUtc, ClientUploadId, CompletedAssetId? | U tenant+actor+client upload id; bytes >0 ≤ tenant cap; task scope at create/complete; expires cleanup; completed immutable |
| UploadPart | UploadSessionId, PartNumber, Offset, SizeBytes, Sha256, StoragePartRef | U session+part; contiguous offsets, part idempotent; checksums; expected total verified |
| ProcessJob | MediaAssetId, JobKind, JobVersion, Status, LeaseUntilUtc?, Attempt, NextAttemptUtc?, LastErrorCode? | U asset+jobkind+version; worker lease / retry; no storage data in log |
| MediaTask | MediaAssetId, FieldTaskId, LinkedBy, LinkedAtUtc | U asset+task, scope via task; version at capture |
| MediaAnimal | MediaAssetId, AnimalId, OperationRecordId?, AllocationSnapshotRef, LinkedAtUtc | U asset+animal; multiple assets per animal; exact operation-time scope |
| MediaShare | MediaAssetId, ShareId, AllocationEventId?, SourceOperationRecordId?, LinkState, LinkedBy, LinkedAtUtc | U asset+share; derive from reviewed actual operation snapshot; no donor name matching; reject link outside valid scope |
| MediaStage | MediaAssetId, WaterStageId, LinkedAtUtc | U asset+stage; task/project scope |
| MediaContribution | MediaAssetId, WaterContributionId, LinkState, LinkedBy, LinkedAtUtc | U asset+contribution, same water project approved/paid |
| MediaPublication | MediaAssetId, Version, Purpose, ReviewedBy, ReviewedAtUtc, ApprovedAtUtc?, PublishedAtUtc?, WithdrawnAtUtc?, PrivacyReviewRef?, ReviewStatus, RedactedVariantKey? | U asset+version; approved before publish; withdrawal revokes all serving grants; stream authorization at request; approved access projection |

**Kritik medya modeli:** Byte içeriği tekrar eklenmez. Bir video N hisse için N adet *yalnız link satırı*; bir bağışçı N video görebilir. MediaPublication ve ilgili MediaShare/Contribution link state, donor ownership ve consent/legal review geçmeden servis erişim izni vermez. Bir hayvana bağlı raw video, o hayvanın her bir hissesinin owner'ına otomatik olarak public olmaz. Publish command açık link snapshot'ını doğrular, yeni allocation sonra eski videoyu sahiplenmez. Fotoğraf/video personal data ise redaksiyon veya yayın reddi; kanıt ile kamuya paylaşım ayrı. Media asset'leri soft withdrawal, fiziksel purge retention + no legal hold ile; audit ve mali referanslar korunur.

### 4.6. Telegram, job, sync, mesaj ve denetim (M19–M21 M25–M27)

| Tablo | Ek kolonlar | İlişki ve kısıt |
|---|---|---|
| TelegramUpdateInbox | BotId, UpdateId long, ReceivedAtUtc, Type, MinimalPayloadRef?, Status, AttemptCount, ProcessedAtUtc? | U tenant+bot+update id; authenticated webhook input; no token/PII log; short retention for raw payload |
| TelegramFileRef | BotId, FileId, FileUniqueId?, UpdateInboxId?, MessageId?, UploadSessionId?, MediaAssetId?, ReceivedAtUtc | U tenant+bot+message/update/file context; FileId provider identifier (bot-bound), unique file id dedupe hint; bytes hash verified; direct upload no fake FileId |
| SyncOperation | ClientOperationId, ActorIdentityId, DeviceIdHash?, TaskId?, ExpectedRevision, RequestHash, Status, ResultRef?, ReceivedAtUtc, CompletedAtUtc? | U tenant+actor+client op id; replay same hash returns original; different hash conflict; no trust device clock |
| NotificationTemplate | EventKind, Channel, Locale, Version, Subject?, Body, Status, ApprovedBy? | U tenant+event/channel/locale/version; safe variables/approved templates, immutable |
| Notification | EventId, RecipientKind, DonorId?, StaffIdentityId?, UserId?, Channel, TemplateId, DedupeKey, Status, NextAttemptUtc?, SuppressionReason?, PublicationId?, RelatedEntityType/Id | recipient XOR, U tenant+dedupe key; actual recipient revalidate, no secret, no unnecessary payload |
| DeliveryAttempt | NotificationId, AttemptNumber, ProviderMessageRef?, AttemptedAtUtc, Result, ErrorCode?, NextAttemptUtc? | A; U notification+attempt; provider acknowledgement state distinct actual delivery/read; no response raw secret |
| Outbox | EventId GUID, AggregateType, AggregateId, EventType, AggregateRevision, CorrelationId, PayloadSchemaVersion, MinimalPayload, OccurredAtUtc, Status, Attempt, LeaseOwner?, LeaseUntilUtc?, NextAttemptUtc? | U tenant+eventId; index status+nextattempt+lease; same transaction domain events; immutable payload |
| CommandReceipt | ActorScopeKey, CommandName, IdempotencyKey, RequestHash, ResultEntityId?, Status, CompletedAtUtc?, ExpiresAtUtc? | U tenant+actor+command+key; payload mismatch 409; finance retention of key tied to durable external unique constraints |
| ConsumerInbox | ConsumerName, EventId, ProcessedAtUtc, Result | U tenant+consumer+event; consumer processed state atomic with effects |
| ReportJob | ReportKind, ScopeFilter, CreatedBy, Status, SourceAsOfUtc?, ResultStorageKey?, ExpiresAtUtc?, ErrorCode? | tenant/role report scope; private export; no unbounded data |
| ReportSnapshot | ReportJobId?, ProjectionKind, ProjectionVersion, AsOfUtc, ScopeKey, MetricsJson (structured versioned text; provider-neutral), SourceWatermark | U tenant+kind+scope+version; derived only, not money source |
| AuditDetail | AuditLogEntryId, ActorUserId?, StaffIdentityId?, ActorKind, EventType, EntityType, EntityId, EntityRevision?, CorrelationId, ReasonCode?, Result, RedactedDiff?, OccurredAtUtc | A; audit tenant equals ERP AuditLogEntry tenant; I tenant+entity+occurred, correlation; no secrets/PII in diff |
| StateEvent | EntityType, EntityId, EntityRevision, EventType, ActorRef?, OccurredAtUtc, ReceivedAtUtc, CorrelationId, ReasonCode? | A generic event only where typed event absent; U tenant+entitytype+id+revision; avoid duplicating existing typed events |

## 5. Veritabanı invariants (transaction ve eşzamanlılık)

| Kural | DB / command koruması |
|---|---|
| Tenant izolasyonu | Composite FK + explicit tenant/actor filter + reject null tenant; global API ayrı |
| Aynı hisse tek aktif slot | Allocation unique Tenant+ShareId |
| Aynı slot tek aktif hisse | Allocation unique Tenant+AnimalSlotId |
| Hayvan kapasitesi | Slot kayıt sayısı CapacitySnapshot; slot aralığı, unique; kapasite değişimi active slot varsa engellenir |
| Ödeme tek kayda uygulanır | PaymentAllocation unique DonationId; ERP unique payment ref/finance account ve status transaction |
| Paid ≠ Pending | Confirmed ERP Donation status+cashflow evidence; paid only net exact; no approval on unconfirmed data |
| Rezervasyon sınırı | Serializable/row revision, reservation ledger counts, TTL worker same lock; expiry vs payment atomik |
| Aktif grup tek | GroupAnimal unique Tenant+AnimalId; önce geçmiş olayı sonra current removal |
| Vekâlet uygunluğu | Verify at allocation/commit/start record, transaction; revoke changes revision and invalidates draft |
| Plan commit | Stale input/rows revision validation, per-batch atomic, unique command/item; outbox writes same tx |
| Video bir dosya, çok pay | MediaAsset hash/source uniqueness, MediaShare unique(asset,share), individual access check |
| Water funding | Order/currency and project ownership; total confirmed minus reversals, target/units capacity guards |
| Finans işlem silmeme | Reversal ledger/financial event, no cascade delete; actual reversal confirmation before status |
| Kapalı dönem | ERP AccountingService.EnsureOpenAsync check; no retroactive register/ledger overwrites |

Eşzamanlılık modeli: EF serializable tx veya provider-neutral revision+unique conflict ve sınırlı retry. Yan etkiler commit sonrasında outbox. Medya işlem transaction'ı sadece metadata, dış storage yazısı staging ve finalize. Legacy veri düzeltmeleri LegacyLink ile doğrulanır; txn hatasında yeni entity'ler rollback.

## 6. Migration ve legacy geçiş sıralaması

1. Read-only profiling: tenant/type/duplicates/orphan counts (kişisel veri çıktısı yok), eski QurbaniRecord ve Donation.QurbaniRecordId linkleri, gerçek ödeme kanıtı, old receipt/project data. Legacy kayıtların tümüne paid/verified atama yapılmaz.
2. Ana tablolarda tenant composite alternate key hazırlığı; mevcut orphan/duplicates karantinaya al ve raporla. Existing app behavior değişikliği minimize edilir.
3. Yeni TenantSettings (default disabled), konum/role/season/product/price/order, financial event/outbox ve scope tabloları; PostgreSQL migration; dev/test fresh install ve upgrade.
4. Hisse/vekalet/animal/slot/group/plan/field/task/QR ve state history; constraints; concurrency integration tests.
5. Medya metadata/junction + upload jobs; mevcut TelegramVideo ve EvidenceDocument binary kaydı referanslanır; gerekiyorsa media storage migration ayrı plan.
6. Water project/stage/contribution, notification/inbox/sync/report/audit; no destructive rename.
7. Legacy bridge: sağlam ID ve confirmed evidence eşleşmesi → deterministic link; belirsiz → review, eski görünüm readonly. Batch migration idempotent/transactional per tenant, progress reconciliation; rollback feature flag (mali veri silinmez).
8. Pilot tenant enable sonrası eski kurban yazma surface yönlendirme; dual writing yok. Eski veri ve yeni veri rapor ayrımı, release review.

## 7. Depolama ve kapasite

- İlk pilot: mevcut 50 MiB TelegramVideo ve 5 MiB EvidenceDocument sınırları korunur; byte[] DB yalnız düşük hacimli eski işlev. Yüksek video hacmi için private object storage veya güvenli sunucu dosya deposu adapter'ı (seçim deployment ADR), DB yalnız metadata. Üretim yükü için büyük blob transaction/backup ve stream yükünü azalt. Dosya yolu user input'tan alınmaz.
- Örnek 5.000 pay, 1 video her uygun hayvana, değişken kapasite. Storage tüketimi gerçek video sayısı × ortalama dosya büyüklüğü + thumbnail/transcode + yedek; pay link sayısı storage byte multiplies değil. Örneğin 1.000 × 30 MiB ≈ 29,3 GiB raw, yayın varyant/backup hariç; hacim pilot ölçümüyle.
- Aktif quota per tenant, retention, cleanup staging, backup/restore ve integrity checks. Hash global tenant bilgisi açığa çıkarmaz. Media ACL talep bazlı, short-lived private URLs veya authorized streaming; raw file erişimi ayrı yetki. Audit log / event retention hukuki dayanakla, PII redaction.
- Rapor projection ve indeksler: campaign/region/status/due, donor/order, share allocation, task active assigned, media processing/review, notification pending, outbox queue, sync. Paging server-side; list endpoint blob içeriği dönmez.

## 8. Veri test kapısı

Her migration gerçek PostgreSQL engine üzerinde doğrulanmadan release yok. İki tenant örneği, orphan FK, çapraz tenant fk, race slot, duplicate payment, expired reservation, concurrent approve/commit, rollback, foreign source/region mismatch, eski record migration dry-run, media many-to-many, su kuyusu çok donor ve idempotent outbox dahil. Test senaryoları [DEVELOPMENT-PLAN.md](DEVELOPMENT-PLAN.md)'de.


## Uygulama durumu — Kampanya operasyonu (mevcut otomasyon)

İlk migration'larda tasarımdaki kampanya uzantısının adı `CampaignOperations` olarak uygulanmıştır. `Campaigns` tablosu ve finans ilişkileri tek kaynak olarak korunur. Yeni tablo: Id, TenantId, CampaignId, AidKind, StartUtc, EndUtc, CapacityUnits, Status, CreatedBy, ApprovedBy, ApprovedAtUtc, ApprovalEvidenceId, CloseReason, Revision ve ortak entity alanları. Campaigns(TenantId,Id) alternate key, CampaignOperations(TenantId,CampaignId) unique FK/index; silme Restrict, Revision optimistic concurrency. PostgreSQL için additive migration mevcut. Sezon/ürün ve kalan tasarım tabloları bu değişiklikte henüz üretilmemiştir.

### CampaignCatalog migration
CampaignSeasons, CampaignProducts ve CampaignPrices tabloları eklendi; CampaignOperations.SeasonId nullable. Bütün ilişkiler TenantId + Id composite key üzerinden, delete restrict. Fiyat miktarı decimal(18,2), status ve Revision. Fiyat onayında ortak ürün ve kampanya revision değişikliği paralel yazımları engeller. Ücret teklif kaydı bir tahsilat değildir; geçmiş ödeme ve sipariş snapshot entegrasyonu sonraki fazın kapsamıdır.

2026-12-11: Yeni şema değişikliği yok. Kampanya oluşturma/düzenlemesi bağlı dönem revision'ını; ürün düzenleme/aktiflik değişimi kampanya revision'ını; fiyat taslağı oluşturma ürün ve kampanya revision'larını değiştirir. Bu ortak optimistic concurrency kontrolleri aynı transaction içindeki SaveChanges ile uygulanır. Gerçek PostgreSQL yarış testi sonrasında başarıyla doğrulandı.

### CampaignCreationIntegrity ve OperationRegionCatalog

- `CampaignOperations.CreationHash` nullable 64 karakterlik oluşturma komutu SHA-256 özeti. Eski kayıtlar null bırakılır; özgün komut içeriği tahmin edilmez.
- `OperationRegions`: tenant, ülke ISO kodu, üst bölge, ad, normalize edilmiş aynı dal adı ve IANA saat dilimi. Tenant/ülke/üst bölge composite FK, tenant/ülke/normalize yol unique index, silme Restrict. Üst bölge oluşturma sonrasında değiştirilmediği için yeni kayıtlarla çevrim oluşmaz.
- `CampaignOperations.RegionId` nullable tenant composite FK. Eski kampanyaların metin konumları korunur; otomatik, doğrulanmamış eşleştirme yapılmaz.
- PostgreSQL additive migration, fresh install ve gerçek FK ihlali testi geçti. Canlı veriye migration uygulanmadı.

### OperationSitesAndOutbox

`OperationSites` bölge ve opsiyonel Branch ile tenant composite FK (Restrict); bölge/normalize ad unique, IANA saat dilimi, Active ve optimistic Revision.
`OperationEvents` işlem tenant'ı, aggregate ID, revision, kind, actor ID, işlenme zamanı ve attempts; event dedupe anahtarı (TenantId,AggregateId,Revision,Kind). Kayıt aynı SaveChanges transaction'ındadır; henüz worker işleme veya harici gönderim yapmaz. Yeni PostgreSQL migration additive; eski kampanyalar için uydurma event backfill yapılmaz.

### Faz 2 — DonorRegistryIntegrityAndRelationships / DonorMemberTenantConstraint

- Mevcut `Donors` tek sicil olarak korunur. Revision optimistic concurrency ve CreationHash nullable; yeni kayıtlar komut id ile idempotent. Tenant+MemberId ve Tenant+Country+IdentityNumber non-null unique. Tenant+MemberId composite FK, Restrict; diğer domain bağlantıları değişmedi.
- `DonorAccessRequests`: donor/evidence tenant composite FK, kanal, hazırlayan, contact revision, revision, durum Prepared/Revoked; aynı donor/kanal için tek açık hazırlık. Dış gönderim, token veya aktif oturum içermez. İptal tarihi/actor saklanır.
- `DonorCrmLinks`: donor, CRM ve evidence composite tenant FK; aktif CRM kaydı yalnız bir donor'a bağlanır. İptal geçmişi saklanır; aktif olmayan bağlantı tekrar kullanılmaz.
- Migration'larda legacy duplicate üye/kimlik grupları ve hatalı tenant/üye ilişkileri için yalnız sayısal ön kontrol vardır; problem varsa işlem durur, veri silinmez, birleştirilmez veya kişisel bilgi raporlanmaz. Eski creation hash bilinmiyorsa null. PostgreSQL disposable fresh, geriye dönüş/upgrade, unique/FK kabulü başarılı.

### Faz 3 — CampaignOrdersAndPayments, OrderRefundCurrencyDifference, OrderRefundCancellation

- CampaignOrders: tenant/Donor/CampaignOperation composite FK, currency, total, status, version, immutable creation command hash. CampaignOrderLines: tenant/order/operation/product/price composite FK, quantity/unit/line total ve ürün snapshot. Check >0 ve line total hesabı.
- CampaignOrderPayments: ERP Donation (unique per tenant), order, creator; mali tutar/status ayrı kopyalanmaz. Ödeme CashflowEntry/Ledger mevcut ERP akışından kaydedilir. CampaignOrderRefunds: original payment + outgoing CashflowEntry unique composite FK, request, durum, gerekçe, cancellation history, ReversedOriginalTry.
- İade orijinal kayıtlı geliri orantılı azaltır; gerçekleşen nakit TL karşılığı ERP Cashflow'da saklanır. Fark varsa belgeli onaylı PostingPurpose.FxDifference eşlemesi zorunlu. İlk ledger hesapları ters çevrilir ve fark hesabı dengeler; orijinal Donation, ledger ve resmî belge geçmişi silinmez/değiştirilmez. İptal yalnız bekleyen mali hareket için ayrı durumdur.
- Outbox: order create, pending/confirmed payment, cancel, refund requested/confirmed/cancelled, aynı transaction/audit. PostgreSQL additive migration; legacy bağış/sipariş ilişkisi uydurulmaz.

### Faz 4 — ProxyAuthorizationAndShareIdentities

`CampaignShares` sipariş/satır tenant composite FK, pozitif birim sıra numarası ve unique line/number, Revision, ActiveProxyId aynı tenant/order FK. İlk aşamada yalnız taslak birim kimliği.
`ProxyAuthorizations`: order, tenant evidence/review/revoke evidence FK, grantor reference, kısa kapsam, tarihler, state, aktör/revision ve immutable create hash. `ProxyShares`: same-order composite FK ve unique proxy/share; revokeler geçmişi silmez. Review birim pointer'ları, order revision, audit ve outbox ile atomic. Yeni additive PostgreSQL migration; belirsiz legacy kayıtlar otomatik eşleştirilmez.

### Faz 5 — ShareReservationsAndHistory

CampaignProduct.CapacityUnits nullable pozitif, CampaignShare.Status (önceki taslak kimlikleri Draft); CampaignShareEvents append-only state/history ve unique tenant/share/change. CapacityReservations: exact composite order/line/operation/product FK, pozitif adet/TTL check, command reference, active/converted partial unique index, expiry/release, revision. Kampanya ve ürün revision'ları aynı transaction'da güncellenerek son kapasite yarışı engellenir. Expired-by-clock kapasite sayımından düşer; gerçek Expired state komutla audit/event olarak kaydedilir. Eski kayıtlar yeni hisselere otomatik bağlanmaz.

### Faz 6 — ApprovedRulesAndShareFunding

CampaignSpeciesRules tenant/species/version unique, pozitif sürüm ve kapasite, arşiv ve inceleme kanıtlarına composite tenant FK; revision, creator/approver/retirement. CampaignProducts, CampaignPrices ve CampaignOrderLines tenant-rule FK; fiyat onay/emeklilik kanıtı ve değişmez sipariş snapshot. Sipariş ShareFundingIssue ve hisse FundingIssue durumu. Additive PostgreSQL migration, fresh/rollback/upgrade doğrulandı; eski kayıtlar için sahte kural veya kanıt oluşturulmaz.

### Faz 7 — CampaignEvidenceReviews (kısmi)

CampaignEvidenceReviews: tenant/campaign composite FK, tenant arşiv ve inceleme kanıtı composite FK, tenant/operation/reference unique; bağımsız aktör, UTC inceleme zamanı ve concurrency revision. Pending/Reviewed/Rejected durumları sadece arşiv incelemesini gösterir. Additive PostgreSQL migration; gerçek disposable DB fresh/rollback/upgrade başarılı.

### Faz 7–17 PostgreSQL geçişleri

Hayvan incelemesi, grup, slot ve bölge yetkisi `AnimalReviewSlotsAndGroups` ile `CampaignRegistryIntegrity` arasındaki migration’larla eklendi. Plan ve etiket sicili `CampaignAllocationPlans` ve `OperationTrackingLabels` içinde yer alır. Ekip, davet, görev ve olaylar `FieldStaffGrantsAndTeams`, `OperationFieldTasks`, `FieldTelegramInboxDelivery` ve `FieldLocationBasis` ile oluşturuldu.

`FieldTaskPrivateMedia` parça, işlenmiş dosya ve hisse bağlantılarını tutar. `DonorVerifiedSessions` davet ve oturum özetlerini saklar. `WaterProjectsAndStageTasks` mevcut ERP projesini aşama, görev ve katkılarla ilişkilendirir. `OperationReportExports` kısa ömürlü dışa aktarımları saklar. `NotificationTemplatesAndPrivacyReview` sürümlü şablon, gönderim denemesi ve ayrı gizlilik inceleme belgesi ekler. Finansal hareketler mevcut bağış ve nakit akışı kayıtlarından okunur.

İzole PostgreSQL üzerinde son model ve yedekten geri yükleme sonuçları DEVELOPMENT-PLAN.md dosyasındaki 11 Aralık 2026 tesliminde kayıtlıdır.

FieldMediaDecisionHistory, yeni medya kararlarını ayrı satırlar halinde tutar. Her satırda önceki durum, karar, aktör, sunucu zamanı, giriş revizyonu ve arşiv belgesi vardır. Karar ve güncel medya durumu aynı transaction’da kaydedilir. Dernek ve medya kimliğiyle birlikte giriş revizyonu benzersizdir. Medya ve belge için dernek kapsamlı bileşik yabancı anahtar kullanılır.

### Doğrudan kurban kaydı, numaralı pay ve tahsilat · 29 Aralık 2026

Bu düzeltme yeni tablo, sütun, seed veya migration gerektirmez. Çalışma alanındaki mevcut PostgreSQL migration zinciri kullanılır. Üretim verisinde güncelleme ve eski siciller arasında otomatik birleştirme yapılmaz.

| Kaynak | Benzersizlik, doğrulama ve hesaplama |
|---|---|
| `QurbaniRecord` | Yeni kayıtta toplam pozitif, iki ondalık basamaklı TRY, hisse adedi 1–50.000 aralığında ve her hisse en az bir kuruştur. Sertifika aynı dernekte boşluk ve harf farklılığı giderildikten sonra kontrol edilir. Bu kontrol eski belgelerde benzersiz indeks varsaymaz. |
| `QurbaniShareGroupMember` | Mevcut `(TenantId, QurbaniRecordId, ShareNumber)` benzersizdir. Kayıt ve grup ilişkisi dernek anahtarını da içerir. Pay 1'den başlar. Üst sınır belgedeki hisse adedidir. Grup kapasitesi mevcut kurallarda küçükbaşta 1, büyükbaşta 7 olup bağlı kampanyanın onaylı kuralı ayrıca denetlenir. |
| `QurbaniSplit` | Toplam kuruş `K`, hisse sayısı `N` ise her sıra `floor(K/N)` kuruş alır. İlk `K mod N` sıra birer kuruş daha alır. Bedel sıra numarasına bağlıdır. Gruplar arası taşıma ve tekrar hesaplama toplamı değiştirmez. `LinkedToField` ve `RequiresReview` yalnız okuma modelinde hesaplanır. |
| `Donation` ve `CampaignOrderPayment` | `QurbaniRecordId` ile mevcut bağış, `(TenantId, DonationId)` benzersiz ödeme ilişkisiyle sipariş bulunur. Birden fazla etkin tahsilat ilişkilendirilmez. İptal ve yerine geçirilmiş geçerli kayıt tek etkin bağış olarak okunur. Bağlantısız eski belge için mali bağlantı uydurulmaz. |
| `CampaignShare` ve `CampaignAllocationItem` | Sipariş satırının birim numarası, doğrudan belgede pay numarasını korur. Kesinleşmiş satırlarda mevcut filtreli benzersiz indeksler hisse ve yeri korur. Planın ve hayvanın aynı operasyona ve derneğe ait olması gerekir. |
| `CampaignOrderRefund` | Onaylı iadede bağış toplamından `ReversedOriginalTry` düşülür. Döviz farkı muhasebe kaydında kalır. Beklemedeki veya iptal edilen iade net bağışı azaltmaz. Belgesiz döviz karşılığı tahmin edilmez. |
| `CashflowEntry` | Ödenmemiş üye için aynı dernek, üye, gelir yönü ve aidat kategorisinde tek açık talep seri hale getirilebilir işlem içinde aranır. Birden fazla açık kayıt veya farklı tutar varsa inceleme gerekir. Onaysız talep üyeyi ödenmiş duruma geçirmez. |

#### Saha bağlantısı öncesi mali kontrol

`CampaignOrderPayments` tablosundaki benzersizlik, aynı bağışa birden fazla `CashflowEntries` satırı bağlanmasını engellemez. Hareket sayısını durum, tutar veya kanıt filtresinden önce belirleyin. Bir hareketin üye alanı boş olabilir. Doluysa bağışın üyesiyle aynı olmalıdır. Onaylı kayıtta iki ödeme hesabı referansının, hareketin işaret ettiği aynı derneğe ait finans hesabıyla eşleşmesi gerekir.

Aşağıdaki salt okunur PostgreSQL sorgusu yetkili inceleme için hazırlanmıştır. `psql` içindeki `tenant_id` değişkeni inceleme yetkisi doğrulanmış tek derneğin UUID değeri olmalıdır. Sorgu yalnız onaylı doğrudan kurban bağışlarını tarar. Kişisel veri, belge numarası veya hesap bilgisi döndürmeden her bağışı ilk eşleşen sorun altında bir kez sayar. Boş sonuç diğer ödeme, vekâlet veya plan koşullarını doğrulamaz.

```sql
WITH review AS (
    SELECT d."Id",
           CASE
             WHEN count(c."Id") = 0 THEN 'MISSING_MOVEMENT'
             WHEN count(c."Id") > 1 THEN 'MULTIPLE_MOVEMENTS'
             WHEN bool_or(c."MemberId" IS NOT NULL AND c."MemberId" IS DISTINCT FROM d."MemberId")
               THEN 'MEMBER_MISMATCH'
             WHEN bool_or(a."Id" IS NULL OR d."PaymentAccount" IS DISTINCT FROM a."Id"::text
                            OR c."PaymentAccount" IS DISTINCT FROM a."Id"::text)
               THEN 'ACCOUNT_MISMATCH'
             WHEN bool_or(e."Id" IS NULL OR nullif(btrim(d."PaymentReference"), '') IS NULL
                            OR c."PaymentReference" IS DISTINCT FROM d."PaymentReference")
               THEN 'PAYMENT_PROOF_MISMATCH'
           END AS issue
    FROM "Donations" d
    LEFT JOIN "CashflowEntries" c
      ON c."TenantId" = d."TenantId" AND c."DonationId" = d."Id"
    LEFT JOIN "FinanceAccounts" a
      ON a."TenantId" = d."TenantId" AND a."Id" = c."FinanceAccountId"
    LEFT JOIN "EvidenceDocuments" e
      ON e."TenantId" = d."TenantId" AND e."Id" = c."PaymentEvidenceDocumentId"
    WHERE d."TenantId" = :'tenant_id'::uuid
      AND d."QurbaniRecordId" IS NOT NULL AND d."Status" = 'Approved'
    GROUP BY d."Id"
)
SELECT issue, count(*) AS donations
FROM review WHERE issue IS NOT NULL GROUP BY issue ORDER BY issue;
```

Yedi ayrı sentetik PostgreSQL örneğinde sorgu mükerrer hareketi, yanlış üyeyi, hesap farkını, eksik kanıtı ve farklı ödeme referansını doğru sınıflandırdı. Uyumlu kayıtta ve yalnız başka bir dernekte ek hareket bulunduğunda sonuç boştu. Sorgu hiçbir kaydı düzeltmez. İnceleme sonucunda gerekirse yetkili mali düzeltme süreci işletilir.

**Geri dönüş ve eski veriler.** Uygulama sürümünü geri almak, bu sürümde yapılmış bağlantıları çözmez. Önce yeni bağlantı ve kesinleştirme komutlarını durdurun. Belge, ödeme, sipariş, rezervasyon, hisse ve görev sayıları ile net tahsilatı aynı dernek bazında karşılaştırın. Önceki sürüm bağlı belgeleri çift sayabilir. Onaylı hareketleri silmeden yetkili düzeltme veya mevcut plan ters işlem akışını kullanın. Aktif saha görevi, medya veya muhasebe bağı varsa düzeltme öncesi ilgili birimlerden doğrulama gerekir.
