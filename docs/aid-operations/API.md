# Dernek ERP — Merkezi API Sözleşmesi

Bu belge mevcut modüllere ait API sözleşmelerini ve planlanan uçları içerir. Uygulanan rotalar belgenin teslim bölümlerinde belirtilir.

## 1. Mevcut ve yeni API ayrımı

Mevcut ERP web Blazor InteractiveServer → DI Business servislerini kullanır. Minimal endpoint'ler /auth/*, /telegram/{slug} ve /telegram/{slug}/upload, /association/telegram/videos/{videoId}, /association/team/photos/{staffId}. Bunlar [ANALYSIS](ANALYSIS.md#6-mevcut-api-ve-servis-mimarisi) içindedir. Yeni API'ler mevcut servisleri çağıran tek uygulama komut/sorgu katmanına bağlanır. Mevcut API'ler geçişte korunur; eski genel upload bir görev bağlanmadan share yayını yapmaz. ERP finans veya Donor için paralel yeni sahiplik oluşturulmaz.

## 2. Ortak sözleşme

- API uçları ilgili kaynak altında gruplanır. Uygulanan örnekler `/api/v1/campaign-operations`, `/api/v1/orders`, `/api/v1/shares` ve `/api/v1/donors` gruplarıdır. Aşağıdaki tasarım tablolarındaki kısa yollar ilgili kaynağın işlevini tanımlar. Kullanıcılar işlemlere mevcut dernek, üye ve saha ekranlarından erişir.
- Authentication: ERP cookie (aynı origin yönetim/üye, antiforgery header required for mutations), Mini App short-lived scoped session (TG03), donor linked scoped session (DP01), webhook bot authenticity. Bearer/token yalnız TLS, hiçbir query URL içinde kimlik secret olmaz. Yeni route tenant veya actor bilgisi body olarak güvenilir kabul edilmez. Platform impersonation explicit tenant authorization.
- Authorization: [ARCHITECTURE](ARCHITECTURE.md#2-çok-kiracılılık-ve-roller) rol kısaltmaları TA, OM, FM, RM, FL, FS, MR, DR, AU, PA. Her action tenant, permission, object scope, status, actor active, ownership/assignment kontrolü. Kimliği doğrulanmamış 401, yetki yok 403, başka tenant veya erişilmeyen nesne 404 (resource enumeration azaltılır). PA global scope ayrı, yardım operasyonları tenant API'de explicit tenant zorunlu.
- Input: GUID IDs, decimal money string (örn. "1500.00") + currency, integer count, date UTC ISO8601, local date yyyy-MM-dd + zone. Enum English string. Idempotency-Key (UUID/opaque ≤128) write command, server scoped request hash; same key same payload returns original; mismatch 409. Finans/stage/plan dış id ayrıca business unique.
- Update: If-Match revision veya expectedVersion payload (birini sözleşmeyle standardize, ikisi çelişemez). 409 STATE_CONFLICT veya STALE_VERSION; son durum/versiyon ve retry guidance, kişisel veri değil. POST lifecycle action, generic status değiştirme endpoint'i yok. PATCH yalnız taslak metadata.
- List: pageSize default 25 max 100, cursor, sort allowlist, filter allowed per endpoint, stable ordering, nextCursor. Server-side pagination, tenant/auth query first. Response DTO yalnız gereken alan; EF entities ve byte[] listeye serileştirilmez.
- Command response: 201 Location/id/version (create), 200 id/version/status/affected summary, 202 job id/status for async, 204 allowed no-content. Correlation-Id response/header. Streaming/file output ayrı; 206 range where supported. Accepted ≠ completed.
- Error: RFC7807-style problem (type, title, status, code, traceId, fieldErrors[], retryable, currentVersion?). 400 format, 401 auth, 403 policy, 404 resource, 409 invariant, 413 quota, 415 unsupported type, 422 domain prerequisites, 429 throttle, 503 provider unavailable; no stack/secret. User friendly messages TR/EN.
- Audit: actor/tenant/correlation/entity/version/reason; server fields recalculated. Receipt/export/review auth separate. Redact sensitive inputs.
- API docs in development: OpenAPI from DTOs, route-specific auth policy, idempotency, example errors; contract version additive changes only or /v2.

### Ortak DTO alanları

| DTO | Alanlar |
|---|---|
| PageResult<T> | items, nextCursor?, count? (scope), asOfUtc, correlationId |
| CommandResult | id, status, version, correlationId, warnings[] |
| AsyncJobResult | jobId, jobStatus, progress?, issueCount?, correlationId |
| Money | amount, currency (TRY/USD/EUR etc existing enum), confirmedTry? (server only) |
| ReviewCommand | approved bool, reasonCode, reasonText?, evidenceId?, expectedVersion |
| FieldEventCommand | clientOperationId, expectedVersion, occurredAtUtc, note?, evidenceIds?, location? (permission/purpose) |
| Error | status, code, title, traceId, fieldErrors, retryable, currentVersion? |

## 3. Endpoint kataloğu

Her kod ARCHITECTURE modül kataloğuna bağlanır. Kapsam tüm rotalarda tenant-scoped. Role listesi başlangıç izinleri, gerçek grant/scope kontrolü ayrıca. Review/post işlemlerinde kanıt ve ayrık actor kuralları geçerlidir. “Async” yazılan işlemler durable job oluşturur.

### M01 — Kampanya / sezon
| ID | Method + path | Request → response | Rol / kural |
|---|---|---|---|
| C01 | GET /campaigns | kind, seasonId, regionId, status, cursor → CampaignSummary page | TA/OM/FM/RM scope; DR publicly published summary via donor API |
| C02 | POST /campaigns | existingCampaignId? ya da ERP campaign create DTO, seasonId?, aidKind, dates, scope, capacity, evidence? → id/version | TA/OM; tek Campaign kaynağı, create varsa ERP service genişlet |
| C03 | PATCH /campaigns/{id} | draft metadata, expectedVersion → version | TA/OM; published fiyat/ödeme değiştirme yok |
| C04 | POST /campaigns/{id}/approve | ReviewCommand → approved/active | ayrı TA/OM approval; ERP permit check |
| C05 | POST /campaigns/{id}/close | reason, evidenceId, version → closed veya issues | TA/FM; açık sipariş/görev/ödeme blokları |
| Q01 | GET /seasons | status/year → page | TA/OM/RM |
| Q02 | POST /seasons | name, startDate/endDate, period, zone, policyVersion → id | TA/OM |
| Q03 | POST /seasons/{id}/approve | ReviewCommand → status | TA/OM ayrı actor |
| Q04 | GET /seasons/{id}/overview | campaign/region filter → metrics/plan | TA/OM/RM scope |
| Q05 | POST /seasons/{id}/close | evidence, version → status/issues | TA/OM; gerçek tamamlanma kontrolü |

### M02 — Bağışçı
| ID | Method + path | Request → response | Rol / kural |
|---|---|---|---|
| D01 | GET /donors | search/cursor/type → minimal DonorSummary | TA/FM permission, scope; no raw identity/export by default |
| D02 | GET /donors/{id} | → authorized DonorDetail | TA/FM; DR own via DP |
| D03 | POST /donors | validated existing DonorProfileDto → ERP donor id | TA/FM, MemberService reused, identity duplicate checks |
| D04 | PATCH /donors/{id} | permitted CRM/contact updates + version → status | TA/FM and privacy; audit |
| D05 | POST /donors/{id}/access-invitations | verified contact channel/method → invite status, secret only authorized channel | TA/FM; no raw token in logs |

### M03/M07/M08 — Sipariş, ödeme, pay, ürün fiyatı
| ID | Method + path | Request → response | Rol / kural |
|---|---|---|---|
| O01 | POST /orders | donorId, campaignId, currency, waterProjectId?, lines[{productId,priceVersionId,quantity,waterProjectId?,flexibleAmount?}] → order+quote totals+expiry | FM or DR own published products; server price/availability, txn; tek su projesi, karışık yardım türü yok |
| O02 | GET /orders | donor/campaign/status/paging → summary | TA/FM/OM scoped; DR via DP |
| O03 | GET /orders/{id} | → lines, payment status, share IDs, issues | FM/OM scope; no sensitive bank for OM/DR |
| O04 | POST /orders/{id}/payments | amount, currency, channel, payment intent/evidence ref/source country if known → ERP pending Donation and allocation | FM or authorized DR intent; no auto approval by client |
| O05 | POST /orders/{id}/payments/{allocationId}/confirm | financeAccountId, provider/dekont ref, actual date, evidenceId, sourceCountry, foreignNoticeId?, confirmedTry → ERP confirmation state | FM Finance.Post; existing ConfirmDonation; idempotent |
| O06 | POST /orders/{id}/cancel | reason, expectedVersion → cancel/release or blocked | FM/OM; paid needs refund path, started op not cancel |
| O07 | POST /orders/{id}/refunds | paymentAllocationId, amount, reason, evidenceId → refund pending/info | FM with independent review; ERP reversal workflow then event; no deletion |
| S01 | GET /shares | order/donor/campaign/status/region filters → minimal share page | FM/OM/RM scope; FS task only minimal, DR DP |
| S02 | GET /shares/{id} | → state/timeline/eligible causes | authorized scope/owner |
| S03 | POST /shares/{id}/reassignment-proposals | proposed slotId, reason, version → draft PlanItem | OM/RM; never direct current overwrite, no started |
| S04 | GET /shares/{id}/history | → events page (redacted) | TA/OM/AU/DR own view |
| PR01 | GET /products | campaign/region/type/date → active products and quote availability | TA/OM/FM/DR published scope |
| PR02 | POST /products/{id}/prices | currency, amount, region?, validFrom/To, evidence → draft version | OM/FM |
| PR03 | POST /prices/{id}/publish | review/evidence/expectedVersion → version | separate TA/authorized pricing approval; no overlap |
| PR04 | GET /products/{id}/quote | currency, region,date,quantity → priceVersion, unit total, validity | authorized FM/DR; quote not payment |
| PR05 | POST /campaigns/{id}/products | kind, ruleId?, waterProjectId?, capacity, title → draft product | TA/OM; tenant scope and XOR |
| PR06 | PATCH /products/{id} | permitted metadata, capacity, active, expectedVersion → product | TA/OM; historical terms immutable, capacity not below committed |

### M04 — Vekâlet
| ID | Method + path | Request → response | Rol / kural |
|---|---|---|---|
| V01 | GET /orders/{id}/proxies | → status/covered shares | TA/FM/OM, DR own summary |
| V02 | POST /orders/{id}/proxies | covered share IDs, type/scope, evidenceId, grant date/expiry → pending authorization | FM/OM or DR own request; no auto verify |
| V03 | POST /proxies/{id}/verify | ReviewCommand → verified/rejected | authorized TA/OM, evidence and owner check |
| V04 | POST /proxies/{id}/revoke | reason, evidence?, version → revoked/issue | authorized TA/OM/DR own request; start sonrası exception workflow |

### M06/M09 — Tür, hayvan ve slot
| ID | Method + path | Request → response | Rol / kural |
|---|---|---|---|
| SP01 | GET /species-rules | kind/status → rules | TA/OM/RM |
| SP02 | POST /species-rules | speciesKind, capacity, version, evidence → draft | OM/TA; approved rule evidence |
| SP03 | POST /species-rules/{id}/publish | ReviewCommand → published | TA authorized; immutable afterward |
| A01 | GET /animals | campaign/site/product/status/cursor → summary | OM/RM/FL scope; FS task only |
| A02 | POST /animals | campaignId, productId, speciesRuleId, siteId, tag, evidence → draft | OM/RM; no auto suitability |
| A03 | POST /animals/{id}/approve | ReviewCommand → status/slot count | authorized reviewer; approved rule and evidence; slots atomic |
| A04 | GET /animals/{id}/slots | → slots and anonymized occupancy | OM/RM; FS own task minimal, no donor PII |
| A05 | POST /animals/{id}/availability-change | status reason/evidence/version → issue/replan | OM/RM; started operation not silently reassigned |
| A06 | PATCH /animals/{id} | draft tag/site/evidence, expectedVersion → revised animal | OM/RM; approved operational history immutable |

### M10/M11 — Plan ve grup
| ID | Method + path | Request → response | Rol / kural |
|---|---|---|---|
| PL01 | POST /plans | campaignId, seasonId?, regionId?, ruleVersion, candidate scope → 202 draft job | OM/TA; no side effects |
| PL02 | GET /plans/{id} | cursor/issues/batches → proposed matches, errors, input revision | TA/OM/RM scope |
| PL03 | PATCH /plans/{id}/items/{itemId} | proposed slot/group/team reference, reason, version → draft revision | OM/RM valid scope |
| PL04 | POST /plans/{id}/approve | review, expectedVersion/inputHash → approved or stale | independent approver TA/OM |
| PL05 | POST /plans/{id}/commit | expectedVersion, approval reference, batch option → 202; repeat same idempotency | TA/OM authorized; revalidate per batch; no external call in transaction |
| G01 | GET /groups | season/campaign/site/status → summary | TA/OM/RM/FL scope |
| G02 | POST /groups | draft metadata, animal IDs/proposal → id | OM/RM; actual assignment only approval/commit |
| G03 | POST /groups/{id}/approve | ReviewCommand → group active or issues | TA/OM and scope; no duplicate active animal |
| G04 | GET /groups/{id}/overview | → animals/pays count/task status (redacted by role) | OM/RM/FL/FS assigned; no peer donor details |
| G05 | PATCH /groups/{id} | draft metadata, proposal revision → draft group | OM/RM; active membership change via plan |
| G06 | POST /groups/{id}/cancel | reason, expectedVersion → cancelled or review issue | OM/TA; no started work cancellation |

### M12–M14 — Bölge, personel ve ekip
| ID | Method + path | Request → response | Rol / kural |
|---|---|---|---|
| L01 | GET /countries | → ISO reference list | authenticated tenant |
| L02 | GET /regions | country/parent/status → tenant tree | scoped role |
| L03 | POST /regions | country, parent?, name, zone → id | TA/OM; no cycle |
| L04 | POST /sites | region, branch?, name, optional geo/zone → id | TA/OM/RM valid scope |
| L05 | GET /sites | region/status/cursor → scoped sites | authenticated authorized scoped role |
| L06 | PATCH /regions/{id} or /sites/{id} | metadata, active, expectedVersion → updated | TA/OM; no cycles, archive blocked by active dependencies |
| F01 | GET /staff | region/team/status → minimal ERP HrStaff + field identity | TA/OM/RM; no sensitive profile data for FS |
| F02 | POST /staff/{hrStaffId}/field-access | proposed permission/region/status → identity | TA/OM grant; existing HrStaff |
| F03 | POST /staff/{id}/invitations | identity binding method, scope, expiry → invite created | TA/OM; one-time |
| F04 | POST /staff/{id}/deactivate | reason/version → revoke session and task exceptions | TA/OM; no history delete |
| FT01 | GET /field-teams | season/region/site → page | TA/OM/RM/FL scope |
| FT02 | POST /field-teams | organizationTeamId, site/region, season, lead, capacity → id | OM/RM; existing OrganizationTeam |
| FT03 | POST /field-teams/{id}/members | staffIdentityId, role, dates → membership | OM/RM/FL delegated permission |
| FT04 | POST /field-teams/{id}/members/{membershipId}/release | reason/version → history, reassign issues | OM/RM; work in progress handled |

### M15/M16/M17 — Görev, QR, operasyon kayıtları
| ID | Method + path | Request → response | Rol / kural |
|---|---|---|---|
| T01 | GET /tasks | status/site/assignee/cursor → summaries | TA/OM/RM/FL scope, FS own only |
| T02 | POST /tasks | targetKind/targetId, due, typed task metadata → draft | OM/RM |
| T03 | POST /tasks/{id}/assign | staff/team assignment and version → assignment/outbox | OM/RM/FL delegated; current scope |
| T04 | GET /tasks/{id} | → eligible target metadata, steps, evidence status | own current assignment or authorized supervisor |
| T05 | POST /tasks/{id}/accept | FieldEventCommand → state | assigned FS/FL |
| T06 | POST /tasks/{id}/submit | FieldEventCommand → submitted; evidence pending | assigned FS; no self approve |
| T07 | POST /tasks/{id}/review | ReviewCommand → approved/needs correction | independent OM/RM/authorized FL |
| QR01 | POST /tracking-codes | target kind/id, expectedVersion → token label/format | OM/RM only; no PII |
| QR02 | POST /tracking-codes/resolve | scanned opaque token, taskId? → permitted target metadata | signed FS/FL assigned, OM scope; QR not auth |
| QR03 | POST /tracking-codes/{id}/revoke | reason/version → revoked | OM/RM |
| QR04 | GET /tracking-codes/{id}/label | → authorized printable label | OM/RM/FL scope |
| OP01 | GET /tasks/{id}/operations | → allowed administrative operation status | assigned FS/FL or supervisor |
| OP02 | POST /operations/{id}/record-start | FieldEventCommand → RecordedInOperation | authorized assigned FS; paid/verified proxy/readiness evidence checked; records event only |
| OP03 | POST /operations/{id}/record-completion | FieldEventCommand with evidence refs → Submitted | assigned FS; human record, no procedural instructions |
| OP04 | POST /operations/{id}/review | ReviewCommand + evidenceIds → verified/needs correction/exception | independent OM/RM; operation not auto approved by video upload |

### M18 — Medya
| ID | Method + path | Request → response | Rol / kural |
|---|---|---|---|
| M01 | POST /uploads | taskId?, file metadata, expectedBytes/hash, clientUploadId → session + limits | assigned FS or authorized MR/OM; context verified |
| M02 | PUT /uploads/{id}/parts/{number} | binary, offset, checksum → part ack | session owner; bounded part size, resumable; idempotent |
| M03 | GET /uploads/{id} | → received parts/bytes/expiry | session owner or authorized supervisor |
| M04 | POST /uploads/{id}/complete | expectedHash, version → 202 media processing job | session owner; full hash/size check, task revalidate |
| M05 | GET /media | task/animal/share/project/reviewStatus filter → metadata page | MR/OM scope; FS own tasks; DR own published via DP |
| M06 | POST /media/{id}/link-proposals | explicit task/animal/share/stage refs or deriveFromOperation → proposal | MR/OM; validate operation snapshot, never arbitrary share |
| M07 | POST /media/{id}/review | ReviewCommand, privacy evidence, approved links → approved/rejected | MR, distinct reviewer if policy |
| M08 | POST /media/{id}/publish | publication intent, approved link count/version → publication + notification event | MR/OM publish permission; consent/visibility, idempotent |
| M09 | GET /media/{id}/content | range or short-lived private URL → binary | authorized task reviewer, or DR own published link (verify every access) |
| M10 | POST /media/{id}/withdraw | reason, expectedVersion → withdrawn/revoked links | MR/TA; no silent delete; suppress unsent notifications |

### M19/M20 — Telegram bot ve Mini App
| ID | Method + path | Request → response | Rol / kural |
|---|---|---|---|
| TG01 | POST /telegram/webhook/{botId} | provider update, configured secret header → ACK/inbox | Telegram provider only; bot->tenant server resolution, no user context trust; rate limit |
| TG02 | POST /telegram/configuration/verify | existing settings configured, no raw secrets response → bot/menu status | TA Access.Manage; reuse TelegramService |
| TG03 | POST /telegram/sessions | slug/botId + signed initData (short lifetime) → scoped session, expiresAt, field profile | linked active staff/donor, verifies signature/time/bot/tenant; no ERP admin cookie |
| TG04 | GET /telegram/me | scoped session → own actor, assigned regions/team, capabilities | authenticated scoped FS/FL/DR; minimal |
| TG05 | POST /telegram/link-invitations/confirm | one-time invite proof + signed session verification → linked actor | invite purpose, tenant, two-step verification; CRM-only intake no field permission |
| SY01 | GET /sync?cursor=... | → updates, revocations/tombstones, nextCursor | scoped field session; cannot fetch donor PII |
| SY02 | POST /sync | ordered list[{clientOperationId,taskId,expectedVersion,kind,payload,occurredAtUtc,attachmentRefs}] → per-item ack/conflict | assigned FS, server recheck on each action; no financial/approval off-line commits |

Mevcut /telegram/{slug}/upload eski CRM video endpoint'i korunur. Saha belgelerinin yükleme oturumları M01–M04 ve scope ile ayrı; native Telegram attachment TG01 üzerinden inbox/ref. Mevcut token server-side; yeni bağlantıda bot token başka tenant'a verilmez. Gerçek webhooks ve bot bildirimleri provider adapter ile, yönetici ve personel talebi dışında otomatik dış mesaj yok.

### M21 — Bağışçı portalı
| ID | Method + path | Request → response | Rol / kural |
|---|---|---|---|
| DP01 | POST /donor/access/verify | verified one-time access proof → scoped donor session | own DonorAccess; rate-limited, no account enumeration |
| DP02 | GET /donor/me/orders | paging/status → own order summary | DR own only or Member verified linkage |
| DP03 | GET /donor/me/shares | campaign/status → own units/state | DR only, peer PII yok |
| DP04 | GET /donor/me/contributions | project/status → own water contributions and public-safe milestones | DR only |
| DP05 | GET /donor/me/proofs | shareId/contributionId → authorized published media metadata/limited access href | owner+approved link+publication; M09 streaming policy |

### M22–M24 — Su kuyusu, pay ve aşama
| ID | Method + path | Request → response | Rol / kural |
|---|---|---|---|
| W01 | GET /water-projects | region/status/campaign → page | OM/RM/FM scope; DR approved summary |
| W02 | POST /water-projects | ERP project id or create DTO, campaign/site, target/currency/capacity/mode → draft | OM/RM; reuse ProjectEvent |
| W03 | POST /water-projects/{id}/approve | evidence/version → status | TA/OM authorized review, funding distinct |
| W04 | GET /water-projects/{id}/funding | → verified amounts, pending, target, contributions counts | FM/OM scope, DR own only via DP04 |
| W05 | GET /water-projects/{id}/products | → published fixed/flexible options | FM/OM/DR |
| W06 | POST /water-projects/{id}/contribution-orders | donorId?, productId, priceVersion/quantity or flexible amount, currency → order | same O01 handler; FM/DR own, no duplicate finance |
| W07 | GET /water-projects/{id}/contributions | paging/status → contribution metadata | FM/OM scoped; DR own only |
| W08 | POST /water-projects/{id}/stages | stage code, weight, prerequisites, due, evidence requirements → id | OM/RM; no cycle |
| W09 | GET /water-projects/{id}/stages | → stage timeline, derived status | scoped FS task, OM/RM, DR approved summary |
| W10 | POST /water-stages/{id}/report | FieldEventCommand, taskId, evidence refs → submitted | assigned FS |
| W11 | POST /water-stages/{id}/review | ReviewCommand → approved/needs correction | independent OM/RM, prerequisites and evidence |
| W12 | POST /water-projects/{id}/deliver | acceptance evidence, version, notes → delivery record | TA/OM independent; all required stages approved, technical evaluation evidence |
| W13 | POST /water-projects/{id}/close | version, reason, evidence → closed | TA/FM/OM, unresolved finance/ops blocked |

### M25/M26/M27 — Bildirim, rapor, denetim
| ID | Method + path | Request → response | Rol / kural |
|---|---|---|---|
| N01 | GET /notifications | recipient/status/event/channel/cursor → limited history | TA/OM/FM/AU scope; DR/FS own |
| N02 | POST /notification-templates | event kind/channel/locale/body/version → draft | TA/OM approval policy |
| N03 | POST /notifications/{id}/retry | expectedVersion/reason → queued | authorized admin; no duplicate provider submission, reconcile unknown |
| N04 | GET /notifications/{id}/attempts | → sanitized attempts/status | TA/OM/AU own scope |
| N05 | POST /notifications/{id}/suppress | reason/consent change → suppressed | permission/privacy, not delivered cannot revoke physical message |
| R01 | GET /reports/overview | campaign/site/date/region → approved metrics + freshness | TA/OM/FM/RM scope |
| R02 | GET /reports/funding | period/currency → confirmed totals, pending separately | FM/AU/TA finance permission |
| R03 | POST /reports/exports | report kind/filter/format → 202 report job | authorized export, audit |
| R04 | GET /reports/exports/{jobId} | → status/file access link (owner/scope/expiry) | authorized actor |
| AU01 | GET /audit | object/module/date/actor/correlation, cursor → redacted events | AU/TA permission and scope |
| AU02 | GET /audit/entities/{kind}/{id} | → entity timeline + correction references | authorized audit scope |
| AU03 | POST /audit/exports | filters/reason → job | audit export permission, PII/redaction checks |

## 4. End-to-end command örnekleri (sözleşme; çalışan kod değil)

**Sipariş** O01: donor=verified donor X; campaign=approved campaign Y; currency=TRY; lines=[{productId:Q,priceVersionId:V,quantity:3}]. Server PriceVersion tutarını bulur; response OrderId, lineIds, ShareIds (3), quote total, reservation expiry, version. Client unitPrice veya confirmedAmount gönderip override edemez.

**Ödeme** O04: amount "4500.00", channel BankTransfer, reference/evidence. Response PendingReconciliation; O05 yetkili ERP finance onayıyla gerçek transfer date ve evidence doğrular. Event PaymentConfirmed. Bir siparişte 2×2250 ödeme varsa 4500 net onay gelince eligible; iki farklı DonorId için aynı Donation kullanılamaz. Kasada/ekstreden gerçek işlem kanıtı yoksa 422.

**Plan** PL01: campaignId, regionId, ruleVersion, selectionFilter. Response 202 jobId; PL02 preview ve issue, PL04 independent approval; PL05 commit 202. 409 stale input alınırsa yeniden preview; commit işlerini körü körüne tekrarlama. Plan hiçbir video yayını/ödeme veya fiziksel işlem yapmaz.

**Medya** M01: taskId, file size/hash/content type, clientUploadId. Server session auth ve quota. M02 part checksum, M03 progress, M04 completion→processing. M06 derived link proposal operation snapshot üzerinden. M07/M08 review/publish, DP05 kendi onaylı linkine erişir. Hash duplicate aynı tenant/bağlamda tekrarlanan binary yazımı engeller; farklı görev bağlantısı ayrıca yetkiyle yapılır.

**Sync** SY02: [{clientOperationId,taskId,expectedVersion,kind:"SubmitTaskReport",occurredAtUtc,payload:{notes,evidenceRefs}}]. Response item statuses Accepted/AlreadyApplied/Conflict/Rejected/Retryable. Sunucu onayı olmadan ekran "tamamlandı" değil; session scope değiştiyse revoke ve tekrar auth, conflict yöneticiye yönelir.

## 5. Hata kodları ve client davranışı

| Kod | HTTP | UI / retry |
|---|---|---|
| TENANT_REQUIRED / UNAUTHENTICATED | 401/403 | login / tenant context; hiçbir işlem |
| NOT_FOUND_SCOPE | 404 | bilgi sızdırmadan görünmez |
| DUPLICATE_PAYMENT / PAYMENT_PENDING | 409/422 | mevcut ref/işlem gösterme sadece yetkili; yeni ref uydurma yok |
| PERIOD_CLOSED / PERMIT_REQUIRED | 409/422 | finance/compliance incelemesi |
| CAPACITY_EXCEEDED / SLOT_OCCUPIED | 409 | havuzu yenile, taslak tekrar |
| PROXY_REQUIRED / PROXY_REVOKED | 422 | eligibility issue, belge/kontrol |
| STALE_VERSION / PLAN_STALE | 409 | current version + rerun/manual resolve |
| IDEMPOTENCY_MISMATCH | 409 | farklı payload için yeni key ve onay; existing results unchanged |
| ASSIGNMENT_REVOKED / SESSION_EXPIRED | 403/401 | offline queue tutulur ancak gönderim engelli, auth/review |
| UPLOAD_TOO_LARGE / QUOTA_EXCEEDED | 413 | dosya boyutu / depolama limiti |
| UNSUPPORTED_MEDIA / HASH_MISMATCH | 415/422 | yeniden yükle; mevcut asset publish olmaz |
| MEDIA_NOT_READY / PRIVACY_REVIEW_REQUIRED | 422 | inceleme/işleme bekleniyor |
| PROVIDER_RATE_LIMIT / TEMPORARY_UNAVAILABLE | 429/503 | backoff, retry-after; provider error body maskeli |
| DELIVERY_UNKNOWN | 409 | reconciliation; kör resend yok |

## 6. Sözleşme testleri ve yayına çıkış

- Her endpoint için role+object-scope+tenant matrix: doğru tenant, yanlış tenant id, aynı isim/QR, inactive actor, yetkisiz mutation. Server-side claim doğrulanmadan tenant scope açılmaz.
- Pagination bounds, idempotency/revision conflict, multi-provider transactions, DTO validation, cancellation, rate-limit, file access ACL.
- OpenAPI/endpoint registry test: tüm C,D,O,V,Q,SP,S,PR,A,PL,G,L,F,FT,T,QR,OP,M,TG,SY,DP,W,N,R,AU rotaları dokumentasyon ile uyumlu.
- API contract version kontrolü CI; generated client veya ortak DTO'lar ile UI çağrıları. Gerçek API ve DB entegrasyon testleri, mock yalnız dış provider hatasını simüle etmek için. Mini App external HTTPS, actual Telegram client ve ağ kesintisi UAT ayrıca.


## Uygulanan ilk kampanya işlemleri (mevcut otomasyon)

Kampanya işlemleri mevcut otomasyonun kampanya ekranına ve kaynak bazlı API uçlarına bağlanır.
Mevcut `/association/modules/campaigns-funding` ekranı ve ortak Business servisi kullanılır.

Gerçek API tabanı: `/api/v1/campaign-operations`. Cookie ile dernek yöneticisi veya dernek kapsamına geçmiş platform yöneticisi; aktif tenant, Finance yetkisi, onayda ayrıca Compliance yetkisi. Mutasyonlarda antiforgery token zorunlu (varsayılan RequestVerificationToken header).

| İşlem | Uygulanan sözleşme |
|---|---|
| GET /request-token | `{token}` ve antiforgery cookie |
| GET / | tenant kapsamındaki CampaignOperationRow listesi |
| POST / | CampaignOperationInput, commandId UUID; mevcut CampaignId isteğe bağlı, Title, AidKind, UTC Start/End, Country, Region, TargetTry, CapacityUnits; `{id}` |
| PATCH /{id}?revision={uuid} | aynı input, yalnız taslak; 204 |
| POST /{id}/approve | revision, evidenceId, reason; bağımsız onaylayan ve geçerli izin; 204 |
| POST /{id}/close | revision, evidenceId, reason; açık mutabakat bloklanır; 204 |

Hatalar: 400 antiforgery/geçersiz JSON, 403 yetki, 404 bulunamayan kapsam içi kayıt, 409 iş kuralı veya concurrency. Mevcut izin değerlendirme servisi kullanılır. Ödeme modülü tamamlanmadan yeni operasyonlara bağış yazılmaz. Tasarımda bulunan sezon, ürün, bölge katalogları ve ek yetki ayrımları henüz uygulanmış değildir.

### Kampanya dönemleri, ürün ve fiyat kataloğu — uygulandı
Aynı `/api/v1/campaign-operations` yetki ve antiforgery sözleşmeleri:
- GET /catalog: seasons, products, prices.
- POST /seasons: SeasonInput; PATCH /seasons/{id}?revision=... yalnız taslak.
- POST /seasons/{id}/approve ve /close: CatalogRevision; ayrı onaylayan, açık kampanya varsa kapanış yasak.
- POST /products: ProductInput; PATCH /products/{id}?revision=...; POST /products/{id}/enabled?revision=...&enabled=...
- POST /prices: PriceInput; PATCH /prices/{id}?revision=... yalnız taslak; POST /prices/{id}/publish: CatalogRevision, bağımsız onay ve tarih çakışması kontrolü.
- GET /products/{id}/quote?currency=TRY&quantity=1: ProductQuote, yalnız aktif kampanya/dönem, etkin ürün ve geçerli yayınlanmış fiyat; ödeme oluşturmaz.
- CampaignOperationInput ve row isteğe bağlı SeasonId içerir.

2026-12-11: Kampanya API'sinde anonim erişim 401, yetki reddi 403; sayfa yönlendirmesi ve HTML hata sayfası uygulanmaz. Quote, aktif kampanya ve varsa aktif dönemin UTC tarih aralığını kontrol eder. Yerel gerçek HTTP GET ve POST anonim 401 testi başarılı; authenticated contract/antiforgery matrisi henüz açık.

### Bölge sicili ve kampanya oluşturma bütünlüğü

- `POST /api/v1/campaign-operations/regions`: `{commandId, countryCode, name, parentId?, timeZoneId}`. ISO ülke kodu ve IANA saat dilimi doğrulanır; üst bölge aynı tenant ve ülke içinde olmalıdır. Aynı komut ve içerik aynı id'yi döndürür, çakışma 409. `GET /catalog` artık `regions` koleksiyonunu da içerir.
- Kampanya create/update girişine isteğe bağlı `regionId` eklendi. Seçildiğinde ülke ve bölge gösterim alanları sicilden türetilir; eski serbest metin alanları geriye uyumluluk için korunur. Başka tenant bölge id'si kabul edilmez.
- Kampanya create komutunun değişmeyen özeti saklanır; aynı komutla içerik değiştirme 409. İlk migration'dan gelen özeti olmayan kayıtlar için geçmiş komut doğrulanamıyorsa tekrar oluşturma reddedilir; veri uydurulmaz.
- İzin değerlendirmesi kampanya draft revision'ını değiştirir. Onaylanmış kampanyanın izni, ayrı yeniden onay akışı geliştirilene kadar doğrudan değiştirilemez.

### Faz 0 ortak saha sicili

- `POST /api/v1/campaign-operations/sites`: `{commandId, regionId, branchId?, name, timeZoneId?}`. Bölge/şube aynı tenant; saat dilimi boşsa bölgeden devralınır. Aynı komut aynı sonucu döndürür.
- `POST /api/v1/campaign-operations/sites/{id}/status`: `{revision,active}`. Eski revision 409; başarılı işlem 204. `GET /catalog` saha ve şube seçeneklerini de döndürür. Yetki ve CSRF kuralları kampanya kataloğuyla aynıdır.
- Kampanya ve saha durum olayları transaction içinde outbox kaydına eklenir. Bu sürümde dış servis çağrısı/teslim durumu yoktur.

### Faz 2 — Bağışçı sicili (gerçek uygulama sözleşmesi)

Taban `/api/v1/donors`, cookie yönetici yetkisi, tenant scope, request-token ve mutasyonlarda RequestVerificationToken. Liste Membership/Finance/Privacy yetkilerinden biri; ayrıntı ve profil yazımı Membership + Privacy; ilişki hazırlığı ayrıca AccessManagement + Archive. 401/403/404 ve stale/duplicate 409. Dış alıcılara gönderim yapılmaz.

| Method / relative path | Girdi ve çıktı |
|---|---|
| GET / | search, type, offset, limit (1–100) → minimal summary; kimlik/telefon/e-posta yok |
| GET /{id} | Yetkili kişiye profil ve revision; creation hash dönmez |
| POST / | {commandId,profile:DonorProfileDto} → {id}; replay aynı içerikte aynı id |
| PATCH /{id} | {revision,profile} → 204; güncel sürüm zorunlu |
| GET /{id}/relationships | Erişim hazırlıkları, CRM bağları ve tenant belge/CRM seçenekleri |
| POST /{id}/access-invitations | {commandId,channel,evidenceId} → {id,status:"Prepared",sent:false} |
| POST /{id}/access-invitations/{requestId}/revoke | {revision} → 204; yeniden kullanılamaz |
| POST /{id}/crm-links | {commandId,crmContactId,evidenceId} → {id} |
| POST /{id}/crm-links/{linkId}/revoke | {revision} → 204; geçmiş kayıt korunur |

D05 bu fazda doğrulama belgesi ve geçerli kayıtlı kanal ile **hazırlık** sağlar; token üretim/teslim, identity redemption ve gerçek donor session Faz 15 kapsamındadır. İletişim bilgileri değişince hazırlık yeniden doğrulanmalıdır. CRM bağlantısı portal yetkisi vermez.

### Faz 3 — Sipariş ve tahsilat (gerçek uygulama)

Taban `/api/v1/orders`; yönetici cookie, tenant/Finance scope, request-token ve CSRF. Liste offset/limit (1–500). Dönen order summary net onaylı, pending, pending refund ve revision içerir. Fiyat ve tutar sunucuda onaylı katalogdan snapshot alınır.

| Method / relative path | Girdi / çıktı |
|---|---|
| POST / | {commandId, donorId, operationId, currency, lines:[{productId,priceId,quantity,flexibleAmount?}]} → {id} |
| GET /{id} | Sipariş, immutable satır, ERP ödeme/ters kayıt özetleri |
| POST /{id}/payments | {commandId,revision,amount,currency,channel} → {id}; Pending ERP Donation/Cashflow |
| POST /{id}/payments/{paymentId}/confirm | {accountId,reference,evidenceId,sourceCountry,paymentDate,confirmedTry?,foreignNoticeId?} → 204; farklı yönetici/ERP ConfirmDonation |
| POST /{id}/cancel | {revision,reason} → 204; net alınan tutar sıfır olmalı |
| POST /{id}/refunds | {commandId,revision,paymentId,amount,reason,evidenceId} → {id}; pending outgoing cashflow |
| POST /{id}/refunds/{refundId}/confirm | {accountId,reference,evidenceId,paymentDate,confirmedTry?} → 204; bağımsız belgeli mutabakat, ters kayıt |
| POST /{id}/refunds/{refundId}/cancel | {revision,reason} → 204; yalnız bekleyen iade |

Ödemede sıra, sipariş revision ve finans tekil referanslarıyla korunur. Tutarlar gerçek tahsilat onayı olmadan net funding'e sayılmaz. Sabit ve serbest katkılar ayrı sipariş; serbest satır miktarı 1, açık tutar ve geçerli yayınlı fiyat referansı. Bu faz genel yardım kampanyalarında gerçek iç tahsilat kaydı sağlar. Kurban ve su kuyusu satış aktivasyonu ilgili Faz 6 ve Faz 16 kuralları tamamlanana kadar kapalıdır; sipariş taslağı/metadata operasyon izni değildir.

### Faz 4 — Vekâlet ve taslak birim kimliği

`/api/v1/orders/{id}` altında, aynı tenant/order, Finance scope, inceleme/iptalde ayrıca Compliance yetkisi, CSRF.

- GET /proxies: order revision, taslak birimler, doğrulanmış ve süresi geçmemiş belge kapsamı, belge geçmişi.
- POST /share-units/prepare: {revision} → 204. Siparişin sabit satır adedinden birim kimlikleri hazırlanır, idempotent. Bu kayıtlar tahsilat/operasyon uygunluğu değildir.
- POST /proxies: {commandId,orderRevision,shareIds,evidenceId,grantorReference,kind,scopeText,grantedAtUtc,validUntilUtc?} → {id}. 1–5000 aynı order birimi, pending belge.
- POST /proxies/{proxyId}/review: {revision,evidenceId,approve,reason} → 204, bağımsız inceleyen; süresi dolmuş veya etkin başka kapsam varsa 409.
- POST /proxies/{proxyId}/revoke: {revision,reason,evidenceId?} → 204; aktif kapsam pointer'ı kaldırılır, geçmiş korunur.

### Faz 5 — Hisse sicili ve kapasite rezervasyonu

- GET /api/v1/orders/{id}/reservations: order revision, tanımlı kampanya kapasitesi, geçmiş ve clock-expiry durumu.
- POST /api/v1/orders/{id}/reservations: {commandId,revision,ttlMinutes} → 204. 5–1440 dakika, ürün ve kampanya kapasitesi, aktif fiyat snapshot, hazır birimler ve ortak concurrency. Süre gerçek kampanya/fiyat bitişine kadar kısaltılabilir.
- POST /api/v1/orders/{id}/reservations/release veya /expire: {revision,reason} → 204; hesaplanan expiry olmadan expire reddedilir.
- GET /api/v1/shares?orderId=&offset=&limit=: minimal tenant sicili, state, valid proxy ve reservation expiry/clock flag; GET /{id}/history: append-only durum olayları.
- Bu faz rezervasyon ve sicil kaydıdır; kurban tahsilat/eligible aktivasyonu Faz 6'nın fiyat ve kural kapısı olmadan açık değildir.

### Faz 6 — Fiyat ve kural sürümleri

Katalog GET yanıtında rules; POST /api/v1/campaign-operations/rules (commandId, species, capacityUnitsPerRecord, evidenceId), POST /rules/{id}/review (revision, evidenceId), POST /rules/{id}/retire (revision). İzinli aktör ve tenant doğrulanır, kendi taslağını onaylama veya stale revision reddedilir. Ürün ve fiyat speciesRuleId bağlantısı; fiyat yayınlama/emeklilikte evidenceId, quote için güncel onaylı sürüm. Sipariş satırı immutable rule snapshot, tahsilat sonrası gerektiğinde FundingIssue; gecikmiş gerçek ödeme finans sicilinde korunur.

### Faz 7 — Kampanya arşiv incelemesi (kısmi)

GET /api/v1/campaign-operations/evidence-reviews; POST aynı rota (commandId, operationId, evidenceId, reference); POST /evidence-reviews/{id}/review (revision, reviewEvidenceId, accepted). Mevcut tenant admin ve Finance yetkisi gerekir; tekrar komutu aynı kayıtla sonuçlanır, bağımsız aktör ve güncel revision zorunlu. Reviewed yalnız belge incelemesidir, fiziksel işlem yetkisi değildir.

### Faz 7 taslak hayvan sicili

Mevcut kampanya API'si altında iki uç uygulanmıştır.

| Uç | Sözleşme |
|---|---|
| GET /api/v1/campaign-operations/animals?operationId={id} | Seçili dernekteki kampanyanın taslak kayıtlarını etiket sırasıyla döndürür. |
| POST /api/v1/campaign-operations/animals | commandId, operationId, productId, speciesRuleId, siteId, evidenceId ve tag alır. Etiketi normalize eder. Aynı aktör ve aynı içerikle tekrarlandığında aynı id döner. |

Kayıt için aktif kurban kampanyası, kampanyaya bağlı etkin ürün, ürüne bağlı onaylı kural, kampanya bölgesinde etkin saha ve aynı derneğe ait belge gerekir. Taslak kayıt slot oluşturmaz. Mevcut uygulamada özel erişim profili bulunmayan dernek yöneticisi bu sicile erişebilir. Bölgesel ve görev bazlı erişim henüz uygulanmamıştır.

### Faz 7–17 uygulama yolları

| Taban | Uygulanan işlemler |
|---|---|
| `/api/v1/campaign-operations` | `animals`, `groups`, `plans` ve `tracking-codes` üzerinden sicil, onay, slotlar, plan satırı düzeltmesi, kesinleştirme, geri alma, basım ve kod çözme |
| `/api/v1/field-operations` | Ekipler, davetler, üyelik iptali, görevler, görev komutları ve hatırlatmalar. Medya listeleme, özel önizleme, yeniden işleme ve inceleme. Bildirim şablonu taslağı ve bağımsız onay, deneme geçmişi ve gönderimi durdurma |
| `/telegram/{slug}/field` | `claim`, `tasks`, `scan`, görev komutları ve parçalı medya yükleme. Her istekte imzalı Telegram kullanıcı bilgisi, etkin üyelik ve atama denetlenir. |
| `/telegram/{slug}/updates` | Telegram webhook isteği, gizli başlık doğrulaması ve bot/güncelleme numarasıyla tekrar önleme |
| `/api/v1/donor` | `access/verify`, `access/logout`, `me`, `me/proofs/{id}`. Üye veya belgeli dış bağışçı kendi kayıtlarına erişir. |
| `/api/v1/water-projects` | Proje, katkı ürünü, güncel finansman, aşama ve belgeli karar işlemleri |
| `/api/v1/operation-reports` | `overview`, `exports`, `audit`, `audit/exports`. Denetim okuması sicil değişiklikleri, kampanya olayları, görev ve proje kararları için kayıt kimliği, tarih, kampanya ve saha süzgeçlerini destekler. CSV yalnız hazırlayan kullanıcının geçerli yetkisi ve bölgesiyle bir saat indirilebilir. |

Yönetim uçları mevcut dernek oturumu ve değişiklik isteklerinde antiforgery doğrulaması kullanır. Saha personelinin işlediği komut için sunucudan onay dönene kadar cihazdaki işlem beklemede gösterilir. Medya yüklemesinin tamamlanması, gizlilik ve yayın kararlarından önce gelir.

Bağışçı davetini göndermek için `POST /api/v1/donors/{id}/access-invitations/{requestId}/send` çağrısı güncel `revision` alır. Belgeli alıcı, kanal izni ve derneğe özel yapılandırma gereklidir. HTTP 202 kuyruk kabulünü bildirir. Son sağlayıcı durumu bağışçı ilişkileri yanıtındaki `deliveryState` alanında görünür. Sunucu yapılandırmasında `DonorDelivery:{tenantId}:Email` için Host, Port, From ve gerekiyorsa Username/Password; `DonorDelivery:{tenantId}:Sms` için AccountSid, Token ve From kullanılır. Gizli değerler sunucunun secret store’unda tutulur. SMS entegrasyonu [Twilio Messages API](https://www.twilio.com/docs/messaging/api/message-resource) ile çalışır. E-posta ve SMS sağlayıcısı kabul ettiğinde durum `Accepted` olur. Alıcının kodu kullandığı zaman ayrıca kaydedilir.

Mini App saha uçlarında geçersiz veya süresi dolmuş imzalı oturum HTTP 401 döndürür. Kimliği doğrulanmış kullanıcının saha üyeliği yoksa görev listesi HTTP 403 döndürür. İstemci bu iki durum için farklı kuyruk işlemleri uygular. Kampanya planlarında eşzamanlı kesinleştirme çakışması HTTP 409 ile bildirilir.

Belgeli davet için `POST /api/v1/donors/{id}/access-invitations/{requestId}/issue` güncel `revision` alır. Yetkili yönetici geçerli kodu yalnız bu yanıtta alır. Üye portalının giriş ve çıkış formları istek doğrulama belirteci taşır. Hatalı kodla HTML form gönderimi açıklamalı giriş ekranına döner. API istemcisinde geçersiz kod HTTP 401 döndürür.

`GET /api/v1/field-operations/media/{id}/decisions` yetkili görev kapsamı ve gizlilik iznini denetler, kararları tarih ve dayanak belgesi başlığıyla getirir. Bağışçı kanıt indirmesinde güncel yayın durumu ve sipariş/hisse sahipliği dosyayı okuyan SQL sorgusunda denetlenir. Yetkili video istekleri HTTP Range destekler.

### Telegram görev listesindeki saha grubu

`GET /telegram/{slug}/field/tasks` yanıtındaki her görev mevcut alanlarına ek olarak onaylı aktif bir kurban saha grubuna bağlıysa `group: { id, name }` taşır. Kuyu aşamasında aynı alan projenin kimliğini ve başlığını içerir. Gruplanmamış görevlerde değer null olabilir. Atama ve imzalı Telegram personel doğrulaması sunucuda uygulanır. Grup taraması kişinin atanmış işlerini açar. Medya yükleme önceki gibi seçili görevin `taskId` değeriyle yapılır. Grubu görmek diğer personelin görevlerine erişim sağlamaz.

Etiket oluşturma komutunda `animalId`, `groupId`, `shareId` ve `waterProjectId` alanlarından tam biri gönderilir. `revision` seçilen kaydın sürümüdür. Basılı etiket her iki sembolde de aynı sayısal kodu taşır. Telegram saha sorgusu hisse için kesinleşen plan ve hayvan görevini, kuyu için atanmış proje aşamasını doğrular. Çözümleme sonucu hisse için `shareId`, kuyu için `waterProjectId` içerir. Kod tek başına bağışçı oturumu veya video erişimi sağlamaz.

Atanmış hayvan görevinin `shares` dizisi her kesinleşmiş yer için `position` (hayvandaki hisse sırası), `donor` (bağışçı adı), `shareCode` ve `eligible` taşır. Liste görevdeki hayvan, saha ve kesinleşmiş plan ile sınırlandırılır. Hayvan görevinin yerleri doğrulanamazsa veya bir hisse uygunluğunu kaybederse `requiresReview` değeri `true` olur. Kuyu görevinde boş hisse listesi olağandır. Mini App oturum önbelleğine hissedar listesini yazmaz. Saha personeli seçili görev için birden fazla fotoğraf ve video yükleyebilir.

Kurban planı satırları `draftGroupNumber` ve `product` alanlarını taşır. Küpesi henüz atanmayan satırlarda `animalTag` boş kalır. Grup diğer hisseleri beklerken `GROUP_PENDING`, finans veya yetkilendirme koşulları tamamlanmamış hisse için `SHARE_INELIGIBLE` döner.

### Doğrudan kurban bağışından saha siparişine

**29 Aralık 2026 · Mali kontrol.** Onaylı bağışa aynı dernekte yalnızca bir kasa veya banka hareketi bağlı olmalıdır. İkinci bir hareket beklemede olsa bile belge `Conflicts` listesine girer. Üye bilgisi girilmişse bağışla eşleşmelidir. İki ödeme hesabı referansı aynı dernekteki finans hesabıyla uyuşmalı, ödeme belgesi ve işlem referansı doğrulanmalıdır. Sorunlu bir belgeye bağlı tüm gruplarda `RequiresReview` değeri `true` olur. Önizleme ve bağlantı komutu, grubun hangi belgesinden başlatılırsa başlatılsın `InvalidOperationException` ile durur. [Kabul testleri](DEVELOPMENT-PLAN.md#mali-hareket-kabul-testleri) geçerli önizleme sonrasında oluşan değişiklikleri de kapsar.

Dernek portalı aşağıdaki işlemleri Blazor sunucusundan ortak uygulama servisleriyle yürütür. Bu metotlar için ayrıca HTTP rotası açılmadı. Dernek ve kullanıcı oturumdan alınır. Kayıt ve grup işlemlerinde finans yetkisi, saha bağlantısında ayrıca etkin yönetici hesabı ve ilgili sicil bölgesine erişim aranır.

| Uygulama çağrısı | Girdi ve sonuç |
|---|---|
| `IAidService.AddQurbaniAsync(NewQurbaniDto)` | Sicildeki `DonorId`, dönem, tür, ülke, bölge, hisse adedi, TL toplamı ve kanal alınır. Tekrar denemede aynı `CommandId` gönderilir. 1–50.000 hisse, en çok iki ondalık basamak ve hisse başına en az bir kuruş gerekir. Sonuç belge kimliğidir. Bağış ve nakit hareketi mutabakat bekler. |
| `IAidService.QurbaniGroupsAsync()` | `Records`, `Groups`, `Pending`, `Donations`, `Conflicts` ve `Orders` döner. Bekleyen payın adedi ve tutarı `Available` ve `AvailableTry` alanlarındadır. İnceleme nedenleri belge kimliğine göre okunur. |
| `SaveQurbaniGroupAsync(QurbaniGroupInput)` ve `DeleteQurbaniGroupAsync(groupId, revision)` | Yeni grupta `Revision` boştur. Düzenleme ve dağıtma güncel sürümü kullanır. `Shares` her belge kimliğini o belgeden alınacak adede eşler. Küçükbaşta bir, büyükbaşta en çok yedi hisse seçilir. Saha siparişine bağlanan üyelikler değiştirilemez. |
| `QurbaniFieldService.PreviewAsync(recordId)` | Belgeyle doğrudan ve diğer gruplar üzerinden bağlantılı tüm belgeleri kapsar. `Sources` belge ve tahsilatları, `GroupNames` ve `GroupRevisions` grupları, `Offers` seçilebilir kampanya, ürün ve fiyatları taşır. Tüm paylar gruplanmış olmalı ve her belge için adet × birim fiyat belge toplamına eşit olmalıdır. Önizleme kapasite ayırmaz. |
| `QurbaniFieldService.LinkAsync(QurbaniFieldInput)` | `CommandId`, başlangıçtaki `RecordId`, seçilen `PriceId`, önizlemedeki sırayla `GroupRevisions` ve `Sources` içinden aynı sırayla alınan `DonationIds` gönderilir. Bağlantı yeniden denetlenir. Her belge için bir sipariş oluşturulur. Dönen kimlik başlangıç belgesinin siparişidir ve `CommandId` ile aynıdır. Diğer siparişler grup sorgusundan okunur. |

İstemci gösterim için sıraladığı tablodan kimlik dizilerini yeniden üretmemelidir. Sürüm veya fiyat değişirse önizleme yenilenir. Kapasite yetersizliğinde işlemin tamamı geri alınır. Yanıt kaybolduğunda aynı kullanıcı aynı içerikle aynı komutu tekrarlayabilir. Yeni bağış, tahsilat veya yevmiye oluşturulmaz. Vekâlet, plan onayı ve kesinleştirme ayrı komutlardır.

### Bağışçı ve saha istemcilerinde okuma ve tekrar

- `GET /api/v1/donor/me` tek yanıtta `orders`, `shares`, `water` ve `direct` döndürür. Siparişe aktarılmamış belgelerde `direct[].groups[]` yalnız sahibine ait `numbers`, bunların toplamı `amount` ve kısa `reference` alanlarını içerir. Aktarılan belge `orders[].certificate` üzerinden izlenir ve `direct` içinde tekrarlanmaz. `orders[].confirmed` onaylı iadeler düşüldükten sonraki tutardır. `pending`, `refunded` ve `refundPending` ayrıca gösterilir.
- `shares[].unit` belgedeki birimi, `animalSlot` kesinleşmiş hayvan sırasını belirtir. `verifiedProxy`, `fieldStatus` ve `media` ayrı alanlardır. `GET /api/v1/donor/me/proofs/{id}` her okumada sahipliği ve yayın durumunu denetler. Oturum açmış bir portal kullanıcısı, tarayıcıda kalmış başka bir bağışçı oturumuna geçemez.
- `POST /telegram/{slug}/field/tasks/{id}/commands` için istemci `commandId`, görev `revision` değeri ve hedef `state` değerini gönderir. Sunucu güncel atamayı ve geçişi denetler. Kabul edilen komut ve eşdeğer tekrar HTTP 204 döndürür. Görev komutunda 403, 404 veya 409 alan kayıt incelemeye ayrılır. İlk görev listesi isteğinde 401 alınırsa kuyruk korunur. Aynı istekte 403 alınırsa ilgili hesabın yerel görev, komut ve medya kayıtları temizlenir.
- `/telegram/{slug}/field/media` altında yükleme `POST` ile başlar. İstemci `GET /{id}` ile alınan `parts` dizisindeki parçaları atlar, kalanları sıfırdan başlayan `PUT /{id}/parts/{number}` ile gönderir. Son parça hariç parça boyutu 1 MiB, dosya üst sınırı 50 MiB'dir. JPEG, PNG, MP4 ve WebM kabul edilir. `POST /{id}/complete` eksiksiz yüklemeyi işleme kuyruğuna alır. Yayın ve bağışçıya bildirim ayrı izlenir.

### Portal komutları ve ödeme kontrolleri · 29 Aralık 2026

Bu değişiklikler mevcut Blazor portalının uygulama servislerini kullanır. Yeni HTTP uç noktası veya veritabanı alanı eklenmedi.

| İşlem | Sunucu sözleşmesi |
| --- | --- |
| Bağış hedefi | Yönetim formu `IFinanceService.ListFundingTargetsAsync`, üye formu `ListMemberFundingCampaignsAsync` çağırır. Yalnız açık, yayında olan ve operasyon siparişine bağlı olmayan hedefler sunulur. İzne tabi hedefte belge aynı dernekte olmalı ve tarih aralığı geçerli olmalıdır. `ListCampaignsAsync` finans yetkisiyle tarihçeyi de getirir. |
| İzin ve kapanış | `SetCampaignPermitAsync` finans ve mevzuat yetkisini, `CloseCampaignAsync` finans yetkisini doğrular. Kapanış aynı dernekteki arşiv belgesini gerektirir. Bekleyen tahsilat kapanışı engeller. Operasyon kampanyası kendi iş akışında kapatılır. |
| Ödeme ve iade | `ConfirmDonationAsync` ödeme tarihini, seçilen kanalı ve hesabı doğrular. Nakit için kasa, havale ve düzenli talimat için banka, çevrimiçi POS ve mobil uygulama için banka veya ödeme kuruluşu kullanılır. Yurt dışı kaynaklı ödeme için banka ve ilgili tamamlanmış bildirim incelemesi gerekir. İade, ilk ödemeye ait tekil hareket, hesap ve arşiv belgesiyle eşleşir. |
| Nakdi yardım | `ApproveCashAidAsync` incelemedeki dosyaya bir bekleyen TL çıkışı bağlar. `ConfirmExpenseAsync` ayrı yönetici, yardım belgesi, ödeme kanıtı, dosya durumu, tutar ve tekil bağlantıyı doğrulamadan dosyayı ödendi yapmaz. |
| Stok | `DispatchStockAsync` isteğe bağlı `commandId` alır. Portal her yeni sevk formunda bir kimlik üretir. Aynı dernek, kullanıcı, ürün, miktar ve hedefle tekrar gönderimde aynı hareket korunur. Farklı içerik reddedilir. Tarih ve rezerv kontrolü stok düşüm koşulunda da uygulanır. |
| Sosyal yardım | `AssignCaseworkerAsync(id, previous, staffId)` yalnız açık kayıtta önceki sorumlu değişmemişse etkin personel atar. `ConfirmSocialAidAsync` güncel atamayı, tarihi ve benzersiz belge referansını kontrol eder. Tekrar onay yeni hareket veya denetim kaydı üretmez. |
| Takvim ve görevler | `SetTaskCompletedAsync(id, completed)` hedef durumu alır. Aynı hedef durumu tekrar göndermek görevi tersine çevirmez. Dijital kanal tercihlerinde `SetChannelEnabledAsync` kullanılır. Her iki işlem değişiklik olduğunda denetim kaydı oluşturur. |
| Ekip ve profil | `GET /association/team/photos/{staffId}` oturumun etkin derneği ve aktörü ile `ITeamService.GetPhotoAsync` çağırır. Yetkisiz veya bulunamayan kayıtta 404 döner. Fotoğraf yanıtı özel ve önbelleğe kapalıdır. Ekip, profil, CRM ve görevlerde mevcut `AccessManagement` yetkisi uygulanır. Hazır bağış tutarları finans yetkisiyle yönetilir. |

### Platformdan finans incelemesi ve nakit raporları · 29 Aralık 2026

- Mevcut `POST /auth/admin-enter-tenant/{tenantId:guid}` isteği isteğe bağlı `payment` sorgu parametresi kabul eder. Etkin platform yetkisi yoksa 403, dernek yoksa veya etkin değilse 404 döner. Parametre verilmemişse dernek ana ekranı açılır.
- Geçersiz, başka derneğe ait, bulunamayan veya artık beklemeyen hareket için oturumun derneği değiştirilmeden yönetici hareket listesine dönülür. Geçerli istek `/association/modules/dues-cashflow?payment={id}` adresine yönlendirilir. Finans ekranı yetkili kullanıcının bekleyen kayıtlarını tekrar okur. Yönlendirme mali kayıt oluşturmaz veya onaylamaz.
- `IAdminService.SetTenantStatusAsync(tenantId, status)` durum değişimini ve denetim kaydını aynı işlemde gerçekleştirir. Önceki tersine çevirme ve her zaman hata döndüren doğrudan onay metotları kaldırıldı. Genel raporlar, mali hareketler, bağışlar, bağışçılar, denetim ve otomasyon için etkin platform yöneticisi gerekir.
- `IFinanceService.CashflowSummaryAsync(target)` sonucundaki `ReviewIds` o raporun kapsamına giren ve ödeme belgesi veya tutarı doğrulanamayan onaylı hareketlerin kimlikleridir. `TenantDashboard.CashflowReviewCount` TL raporunun dışarıda bıraktığı kayıt sayısıdır. TL özeti kayıtlı TL tutarını, diğer özetler seçili dövizin kendi tutarını kullanır. Bekleyen ve iptal edilen hareketler toplama veya bu inceleme listesine girmez.

### Oturum ve saha erişimi · 29 Aralık 2026

| İstek | Davranış |
| --- | --- |
| `POST /auth/admin-login`, `/auth/association-login`, `/auth/member-login` | Portalın ürettiği form çerezi ve doğrulama alanı gerekir. Geçersiz form 400 döndürür. Üç giriş yolu aynı uygulama örneğinde IP başına dakikada toplam 30 istek kabul eder. Limit aşımında 429 döner. |
| `POST /auth/logout`, `/auth/admin-enter-tenant/{tenantId:guid}`, `/auth/exit-impersonation` | Form doğrulaması zorunludur. GET ile çıkış yapılmaz. Yönetici geçişleri etkin platform hesabına bağlıdır. Sonraki HTTP isteklerinde çerezdeki kimlik ve rol, dernek ve varsa üye bağı veritabanından tekrar doğrulanır. |
| `GET /health/ready` | Etkin platform yöneticisi ve etkin derneğe bağlı en az bir etkin dernek yöneticisi okunabiliyorsa 204, aksi halde 503 döner. Gövde boş tutulur ve yanıt önbelleğe alınmaz. Sağlayıcı bağlantıları, parolaların geçerliliği ve kapasite bu kontrole dahil değildir. |
| `POST /telegram/{slug}/field/claim` | Doğrulanmış Telegram kimliği kendisine ait süreli daveti bir kez kabul edebilir. Etkin ve ileri tarihli operasyonda önceden kimlik doğrulanabilir. Görev, bildirim ve medya erişimi operasyon ve varsa sezon tarih aralığı açılınca başlar. |
| `GET /telegram/{slug}/field/tasks` | 401 durumunda görevler gizlenir, yerel kuyruk korunur. İmzalı kimlik için görev listesine 403 dönmesi halinde bu kullanıcı ve derneğin yerel görev, komut ve medya kayıtları temizlenir. Tekil komut reddi ise ilgili kayıtta gösterilir. |
| `POST /telegram/{slug}/field/media`, `PUT …/media/{id}/parts/{number}`, `POST …/media/{id}/complete` | Aynı kapsam ve içerikle tekrarlanan yükleme tek kayda bağlanır. Çelişen parça ve başarısız, reddedilmiş veya geri çekilmiş kayıt için tamamlama isteği 409 döndürür. Tamamlama sonrası işleme ve özel inceleme sürer. Yayın için ayrıca izin gerekir. |

Saha istemcisi v16, 60 saniyeyi aşan isteği durdurur. Ağ hatası, 429 ve 5xx için çevrimiçi olduğunda 5 saniyeden başlayıp 60 saniyeye kadar artan aralıklarla yeniden dener. Görev durumu yalnız sunucu teyidiyle kesinleşir. Medya için JPEG, PNG, MP4 ve WebM dosyaları en fazla 50 MiB ve 1 MiB parçalar halinde kabul edilir.
