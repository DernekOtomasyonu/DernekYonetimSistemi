using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed class ComplianceService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user)
{
    private async Task<(Guid Tenant, Guid Actor)> AuthorizeAsync(CancellationToken ct, PermissionArea area = PermissionArea.Compliance)
    {
        var id = tenant.TenantId ?? throw new InvalidOperationException("Dernek seçilmelidir.");
        var actor = user.UserId ?? throw new UnauthorizedAccessException();
        if (!await db.Users.AnyAsync(u => u.Id == actor && u.IsActive && (u.Role == UserRole.PlatformAdmin || (u.Role == UserRole.TenantAdmin && u.TenantId == id)), ct))
            throw new UnauthorizedAccessException("Yönetici yetkisi gereklidir.");
        await PermissionPolicy.EnsureAsync(db,id,actor,area,ct);
        return (id, actor);
    }
    private static string RequiredArticle(string value, string label)
    {
        var normalized = ArticleContent.Normalize(value, label);
        if (string.IsNullOrWhiteSpace(normalized)) throw new InvalidOperationException($"{label} zorunludur.");
        return normalized;
    }
    private static string Required(string value, int max = 2000)
        => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= max ? value.Trim() : throw new InvalidOperationException("Zorunlu alanları ve uzunluklarını kontrol ediniz.");

    public sealed record EvidenceInfo(Guid Id, string Code, string Title, string FileName, string ContentType, long Size, string Sha256, DateTime CreatedAtUtc);
    public async Task<List<EvidenceInfo>> ListEvidenceAsync(CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct, PermissionArea.Archive);
        return await db.EvidenceDocuments.AsNoTracking().Where(x => x.TenantId == id).OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => new EvidenceInfo(x.Id, x.Code, x.Title, x.FileName, x.ContentType, x.Size, x.Sha256, x.CreatedAtUtc)).ToListAsync(ct);
    }
    public async Task<Guid> AddEvidenceAsync(string title, string fileName, byte[] data, CancellationToken ct = default)
    {
        var (id, actor) = await AuthorizeAsync(ct, PermissionArea.Archive);
        if (data.Length < 8 || data.Length > 5 * 1024 * 1024) throw new InvalidOperationException("Belge en fazla 5 MB olabilir.");
        var mime = data.AsSpan().StartsWith("%PDF-"u8) ? "application/pdf"
            : data.AsSpan().StartsWith(new byte[] {137,80,78,71,13,10,26,10}) ? "image/png"
            : data.AsSpan().StartsWith(new byte[] {255,216,255}) ? "image/jpeg" : throw new InvalidOperationException("PDF, PNG veya JPEG belge yükleyiniz.");
        var safeName = Path.GetFileName(fileName.Replace('\\', '/'));
        var entry = new EvidenceDocument { TenantId = id, Title = Required(title, 200), FileName = Required(safeName, 200),
            ContentType = mime, Content = data, Size = data.Length, Sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data)),
            UploadedByUserId = actor, Code = $"DOC-{Guid.NewGuid():N}" };
        db.EvidenceDocuments.Add(entry);
        AuditHelper.Append(db, tenant, user, $"{entry.Code} belge arşivine eklendi", "Evrak");
        await db.SaveChangesAsync(ct);
        return entry.Id;
    }
    public async Task<EvidenceDocument> GetEvidenceAsync(Guid documentId, CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct, PermissionArea.Archive);
        var document = await db.EvidenceDocuments.AsNoTracking().SingleAsync(x => x.Id == documentId && x.TenantId == id, ct);
        AuditHelper.Append(db, tenant, user, $"{document.Code} belge erişimi", "Evrak");
        await db.SaveChangesAsync(ct);
        return document;
    }

    public sealed record Collector(Guid Id, string Name);
    public async Task<List<Collector>> CollectorsAsync(CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        return await db.Users.AsNoTracking().Where(x => x.TenantId == id && x.IsActive && x.Role == UserRole.TenantAdmin).OrderBy(x => x.FullName)
            .Select(x => new Collector(x.Id, x.FullName)).ToListAsync(ct);
    }
    public async Task<List<CollectionAuthority>> AuthoritiesAsync(CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        return await db.CollectionAuthorities.AsNoTracking().Where(x => x.TenantId == id).OrderByDescending(x => x.StartDateUtc).ToListAsync(ct);
    }
    public async Task GrantAuthorityAsync(Guid collectorId, string decision, DateTime start, DateTime end, Guid evidenceId, CancellationToken ct = default)
    {
        var (id, actor) = await AuthorizeAsync(ct);
        if (start == default || end.Date < start.Date) throw new InvalidOperationException("Yetki tarihleri geçersiz.");
        var collector = await db.Users.AsNoTracking().SingleAsync(x => x.Id == collectorId && x.TenantId == id && x.IsActive && x.Role == UserRole.TenantAdmin, ct);
        if (!await db.EvidenceDocuments.AnyAsync(x => x.Id == evidenceId && x.TenantId == id, ct)) throw new InvalidOperationException("Yönetim kurulu karar belgesi zorunludur.");
        db.CollectionAuthorities.Add(new CollectionAuthority { TenantId = id, Code = $"AUTH-{Guid.NewGuid():N}", CollectorUserId = collectorId,
            CollectorName = collector.FullName, BoardDecisionNumber = Required(decision, 150), StartDateUtc = DateTime.SpecifyKind(start.Date, DateTimeKind.Utc),
            EndDateUtc = DateTime.SpecifyKind(end.Date, DateTimeKind.Utc), EvidenceDocumentId = evidenceId, GrantedByUserId = actor });
        AuditHelper.Append(db, tenant, user, "Belgeli tahsilat yetkisi kaydedildi", "Alındı Belgeleri");
        await db.SaveChangesAsync(ct);
    }
    public async Task RevokeAuthorityAsync(Guid authorityId, CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        var authority = await db.CollectionAuthorities.SingleAsync(x => x.Id == authorityId && x.TenantId == id, ct);
        if (authority.RevokedAtUtc.HasValue) throw new InvalidOperationException("Yetki zaten sona erdirilmiş.");
        authority.RevokedAtUtc = DateTime.UtcNow;
        AuditHelper.Append(db, tenant, user, $"{authority.Code} yetkisi sona erdirildi", "Alındı Belgeleri");
        await db.SaveChangesAsync(ct);
    }
    public async Task<List<ExternalReceipt>> ReceiptsAsync(CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        return await db.ExternalReceipts.AsNoTracking().Where(x => x.TenantId == id).OrderByDescending(x => x.IssueDateUtc).ToListAsync(ct);
    }
    public async Task<List<ExternalReceiptLine>> ReceiptLinesAsync(Guid receiptId, CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        return await db.ExternalReceiptLines.AsNoTracking().Where(x => x.TenantId == id && x.ReceiptId == receiptId).ToListAsync(ct);
    }
    public async Task<Guid?> ReceiptEvidenceForDonationAsync(Guid donationId, CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        return await (
            from movement in db.CashflowEntries.AsNoTracking()
            join line in db.ExternalReceiptLines.AsNoTracking()
                on new { movement.TenantId, MovementId = movement.Id } equals new { line.TenantId, MovementId = line.CashflowEntryId }
            join receipt in db.ExternalReceipts.AsNoTracking()
                on new { line.TenantId, line.ReceiptId } equals new { receipt.TenantId, ReceiptId = receipt.Id }
            where movement.TenantId == id && movement.DonationId == donationId
            select (Guid?)receipt.EvidenceDocumentId).SingleOrDefaultAsync(ct);
    }
    public async Task RecordReceiptAsync(Guid authorityId, Guid evidenceId, string number, DateTime issue, IReadOnlyCollection<Guid> cashflowIds, CancellationToken ct = default)
    {
        var (id, actor) = await AuthorizeAsync(ct);
        var officialNumber = Required(number, 150);
        if (issue == default || issue.Date > DateTime.UtcNow.Date || cashflowIds.Count is < 1 or > 50 || cashflowIds.Distinct().Count() != cashflowIds.Count) throw new InvalidOperationException("Geçerli belge tarihi ve gelir kalemleri gereklidir.");
        issue = DateTime.SpecifyKind(issue.Date, DateTimeKind.Utc);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var authority = await db.CollectionAuthorities.SingleAsync(x => x.TenantId == id && x.Id == authorityId, ct);
        if (issue < authority.StartDateUtc || issue > authority.EndDateUtc || (authority.RevokedAtUtc.HasValue && issue >= authority.RevokedAtUtc.Value.Date))
            throw new InvalidOperationException("Belge tarihinde geçerli tahsilat yetkisi bulunmuyor.");
        if (!await db.EvidenceDocuments.AnyAsync(x => x.Id == evidenceId && x.TenantId == id, ct)) throw new InvalidOperationException("Gerçek resmî belge arşivde bulunamadı.");
        if (await db.ExternalReceipts.AnyAsync(x => x.TenantId == id && x.OfficialNumber == officialNumber, ct) ||
            await db.Donations.AnyAsync(x => x.TenantId == id && x.OfficialReceiptNumber == officialNumber, ct)) throw new InvalidOperationException("Bu belge numarası kayıtlı.");
        if (await db.ExternalReceiptLines.AnyAsync(x => x.TenantId == id && cashflowIds.Contains(x.CashflowEntryId), ct)) throw new InvalidOperationException("Gelir kalemi daha önce belgeye bağlanmış.");
        var cashflows = await db.CashflowEntries.Where(x => x.TenantId == id && cashflowIds.Contains(x.Id) && x.Status == MovementStatus.Approved && x.Direction == FlowDirection.In).ToListAsync(ct);
        if (cashflows.Count != cashflowIds.Count || cashflows.Select(x => x.Currency).Distinct().Count() != 1) throw new InvalidOperationException("Yalnız aynı para birimli onaylı gelirler seçilebilir.");
        string? personKey = null, personName = null;
        var donations = new List<Donation>();
        foreach (var movement in cashflows)
        {
            string key, name;
            if (movement.DonationId is Guid donationId)
            {
                var donation = await db.Donations.SingleAsync(x => x.Id == donationId && x.TenantId == id, ct);
                if (donation.Status != DonationStatus.Approved || donation.OfficialReceiptNumber != null || !donation.DonorId.HasValue) throw new InvalidOperationException("Geçerli ve belgesiz bağış gereklidir.");
                key = donation.MemberId.HasValue ? $"member:{donation.MemberId}" : $"donor:{donation.DonorId}";
                name = donation.DonorName; donations.Add(donation);
            }
            else if (movement.MemberId is Guid memberId)
            {
                var member = await db.Members.SingleAsync(x => x.TenantId == id && x.Id == memberId, ct);
                key = $"member:{memberId}"; name = member.FullName;
            }
            else throw new InvalidOperationException("Gelir sicil bilgisi bulunamadı.");
            if (personKey is not null && key != personKey) throw new InvalidOperationException("Bir belgede yalnız aynı kişiye ait gelirler olabilir.");
            personKey = key; personName = name;
        }
        var receipt = new ExternalReceipt { TenantId = id, Code = $"EXT-{Guid.NewGuid():N}", AuthorityId = authorityId, EvidenceDocumentId = evidenceId,
            OfficialNumber = officialNumber, IssueDateUtc = issue, DonorName = personName!, Currency = cashflows[0].Currency, Total = cashflows.Sum(x => x.Amount), RecordedByUserId = actor };
        db.ExternalReceipts.Add(receipt);
        foreach (var movement in cashflows)
            db.ExternalReceiptLines.Add(new ExternalReceiptLine { TenantId = id, Code = $"LINE-{Guid.NewGuid():N}", ReceiptId = receipt.Id, CashflowEntryId = movement.Id, RevenueDescription = movement.Description, Amount = movement.Amount });
        foreach (var d in donations) { d.OfficialReceiptNumber = officialNumber; d.OfficialReceiptEvidence = receipt.Code; }
        AuditHelper.Append(db, tenant, user, $"{receipt.Code} harici resmî belge ilişkilendirildi", "Alındı Belgeleri");
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    public async Task<List<RegisterBook>> BooksAsync(CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        return await db.RegisterBooks.AsNoTracking().Where(x => x.TenantId == id).OrderByDescending(x => x.Year).ThenBy(x => x.Kind).ToListAsync(ct);
    }
    public async Task CreateBookAsync(RegisterKind kind, string title, int year, string certification, DateTime date, Guid evidenceId, CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        if (!Enum.IsDefined(kind) || year < 1900 || year > DateTime.UtcNow.Year + 1 || date == default || date.Date > DateTime.UtcNow.Date)
            throw new InvalidOperationException("Defter türü ve tasdik tarihi bilgileri geçersiz.");
        if (!await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == evidenceId, ct)) throw new InvalidOperationException("Tasdik belgesi arşivde bulunamadı.");
        db.RegisterBooks.Add(new RegisterBook { TenantId = id, Kind = kind, Title = Required(title, 200), Year = year, CertificationNumber = Required(certification, 150),
            CertificationDateUtc = DateTime.SpecifyKind(date.Date, DateTimeKind.Utc), CertificationEvidenceId = evidenceId, Code = $"REG-{Guid.NewGuid():N}" });
        AuditHelper.Append(db, tenant, user, "Tasdik belgeli defter arşivi açıldı", "Defterler");
        await db.SaveChangesAsync(ct);
    }
    public async Task<List<RegisterEntry>> RegisterEntriesAsync(Guid bookId, CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        return await db.RegisterEntries.AsNoTracking().Where(x => x.TenantId == id && x.BookId == bookId).OrderBy(x => x.Sequence).ToListAsync(ct);
    }
    public async Task AppendRegisterEntryAsync(Guid bookId, DateTime date, string reference, string description, Guid evidenceId, CancellationToken ct = default)
    {
        var (id, actor) = await AuthorizeAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var book = await db.RegisterBooks.SingleAsync(x => x.TenantId == id && x.Id == bookId, ct);
        if (book.ClosedAtUtc.HasValue || date == default || date.Year != book.Year || date.Date > DateTime.UtcNow.Date)
            throw new InvalidOperationException("Defter kapalı veya kayıt tarihi dönem dışında.");
        if (!await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == evidenceId, ct)) throw new InvalidOperationException("Kayıt belgesi arşivde bulunamadı.");
        var last = await db.RegisterEntries.Where(x => x.TenantId == id && x.BookId == bookId).OrderByDescending(x => x.Sequence).FirstOrDefaultAsync(ct);
        if (last is not null && date.Date < last.EntryDateUtc.Date) throw new InvalidOperationException("Defter sıra ve tarih düzeni korunmalıdır.");
        db.RegisterEntries.Add(new RegisterEntry { TenantId = id, BookId = bookId, Code = $"REG-E-{Guid.NewGuid():N}", Sequence = (last?.Sequence ?? 0) + 1,
            EntryDateUtc = DateTime.SpecifyKind(date.Date, DateTimeKind.Utc), Reference = Required(reference, 256), Description = RequiredArticle(description, "Açıklama"),
            EvidenceDocumentId = evidenceId, RecordedByUserId = actor });
        AuditHelper.Append(db, tenant, user, $"{book.Code} defterine belgeli kayıt eklendi", "Defterler");
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task CloseBookAsync(Guid bookId, Guid evidenceId, CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        var book = await db.RegisterBooks.SingleAsync(x => x.TenantId == id && x.Id == bookId, ct);
        if (book.ClosedAtUtc.HasValue || !await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == evidenceId, ct)) throw new InvalidOperationException("Kapanış kanıtı zorunludur.");
        book.ClosedAtUtc = DateTime.UtcNow; book.ClosingEvidenceId = evidenceId;
        AuditHelper.Append(db, tenant, user, $"{book.Code} defterinin arşiv dönemi kapatıldı", "Defterler");
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<GovernanceMeeting>> MeetingsAsync(CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        return await db.GovernanceMeetings.AsNoTracking().Where(m => m.TenantId == id).OrderByDescending(m => m.MeetingDateUtc).ToListAsync(ct);
    }
    public async Task ScheduleMeetingAsync(GovernanceMeetingKind kind, string title, DateTime meeting, DateTime invitation, string location, string agenda, int eligible, int quorum, Guid invitationId, CancellationToken ct = default)
    {
        var (id, actor) = await AuthorizeAsync(ct);
        if (!Enum.IsDefined(kind) || meeting == default || invitation == default || invitation.Date > meeting.Date || eligible <= 0 || quorum <= 0 || quorum > eligible ||
            !await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == invitationId, ct)) throw new InvalidOperationException("Toplantı tarihi, yeter sayı değerlendirmesi ve çağrı kanıtı zorunludur.");
        db.GovernanceMeetings.Add(new GovernanceMeeting { TenantId = id, Kind = kind, Code = $"MTG-{Guid.NewGuid():N}", Title = Required(title, 200),
            MeetingDateUtc = DateTime.SpecifyKind(meeting.Date, DateTimeKind.Utc), InvitationDateUtc = DateTime.SpecifyKind(invitation.Date, DateTimeKind.Utc),
            Location = Required(location, 300), Agenda = RequiredArticle(agenda, "Gündem"), EligibleCount = eligible, RequiredQuorum = quorum, InvitationEvidenceId = invitationId, RecordedByUserId = actor });
        AuditHelper.Append(db, tenant, user, "Belgeli toplantı çağrısı kaydedildi", "Kurumsal Yönetim");
        await db.SaveChangesAsync(ct);
    }
    public async Task RecordMeetingMinutesAsync(Guid meetingId, int attendeeCount, string chair, Guid attendanceId, Guid minutesId, CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        var m = await db.GovernanceMeetings.SingleAsync(x => x.TenantId == id && x.Id == meetingId, ct);
        if (m.MinutesEvidenceId.HasValue || m.MeetingDateUtc.Date > DateTime.UtcNow.Date || attendeeCount < 0 || attendeeCount > m.EligibleCount ||
            !await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == attendanceId, ct) ||
            !await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == minutesId, ct)) throw new InvalidOperationException("Katılım ve tutanak kanıtları zorunludur.");
        m.AttendeeCount = attendeeCount; m.Chair = Required(chair, 200); m.AttendanceEvidenceId = attendanceId; m.MinutesEvidenceId = minutesId;
        AuditHelper.Append(db, tenant, user, $"{m.Code} toplantı tutanağı kaydedildi", "Kurumsal Yönetim");
        await db.SaveChangesAsync(ct);
    }
    public async Task<List<GovernanceDecision>> DecisionsAsync(Guid meetingId, CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        return await db.GovernanceDecisions.AsNoTracking().Where(x => x.TenantId == id && x.MeetingId == meetingId).OrderBy(x => x.CreatedAtUtc).ToListAsync(ct);
    }
    public async Task RecordDecisionAsync(Guid meetingId, string number, string description, int votesFor, int votesAgainst, int abstained, bool adopted, Guid evidenceId, CancellationToken ct = default)
    {
        var (id, actor) = await AuthorizeAsync(ct);
        var m = await db.GovernanceMeetings.SingleAsync(x => x.TenantId == id && x.Id == meetingId, ct);
        if (!m.MinutesEvidenceId.HasValue || m.AttendeeCount < m.RequiredQuorum || m.NoticeEvidenceId.HasValue || votesFor < 0 || votesAgainst < 0 || abstained < 0 || (long)votesFor + votesAgainst + abstained > m.AttendeeCount ||
            !await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == evidenceId, ct))
            throw new InvalidOperationException("Yeter sayılı toplantı, geçerli oy bilgileri ve karar belgesi gerekir.");
        db.GovernanceDecisions.Add(new GovernanceDecision { TenantId = id, MeetingId = meetingId, Code = $"DEC-{Guid.NewGuid():N}", DecisionNumber = Required(number, 150),
            Description = RequiredArticle(description, "Açıklama"), VotesFor = votesFor, VotesAgainst = votesAgainst, Abstained = abstained, Adopted = adopted,
            EvidenceDocumentId = evidenceId, RecordedByUserId = actor });
        AuditHelper.Append(db, tenant, user, $"{m.Code} karar kaydı eklendi", "Kurumsal Yönetim");
        await db.SaveChangesAsync(ct);
    }
    public async Task RecordMeetingNoticeAsync(Guid meetingId, DateTime date, Guid evidenceId, CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        var m = await db.GovernanceMeetings.SingleAsync(x => x.TenantId == id && x.Id == meetingId, ct);
        if (!m.MinutesEvidenceId.HasValue || m.NoticeEvidenceId.HasValue || date.Date < m.MeetingDateUtc.Date || date.Date > DateTime.UtcNow.Date ||
            !await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == evidenceId, ct)) throw new InvalidOperationException("Bildirime ilişkin tarih ve belge zorunludur.");
        m.NoticeEvidenceId = evidenceId; m.NoticeDateUtc = DateTime.SpecifyKind(date.Date, DateTimeKind.Utc);
        AuditHelper.Append(db, tenant, user, $"{m.Code} bildirim kanıtı eklendi", "Kurumsal Yönetim");
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<ComplianceRecord>> ListAsync(CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct);
        return await db.ComplianceRecords.AsNoTracking().Where(x => x.TenantId == id).OrderBy(x => x.DueDateUtc).ToListAsync(ct);
    }
    public async Task CreateAsync(ComplianceKind kind, string title, string subject, string person, string details, DateTime due, CancellationToken ct = default)
    {
        var (id, actor) = await AuthorizeAsync(ct);
        if (!Enum.IsDefined(kind) || due == default) throw new InvalidOperationException("Tür ve tarih zorunludur.");
        var record = new ComplianceRecord { TenantId = id, Kind = kind, Title = Required(title, 200), SubjectReference = Required(subject, 256),
            ResponsiblePerson = Required(person, 200), Details = RequiredArticle(details, "Ayrıntılar"), DueDateUtc = DateTime.SpecifyKind(due.Date, DateTimeKind.Utc),
            CreatedByUserId = actor, Status = ComplianceStatus.Draft, Code = $"CMP-{Guid.NewGuid():N}" };
        db.ComplianceRecords.Add(record);
        AuditHelper.Append(db, tenant, user, $"{record.Code} oluşturuldu", "Mevzuat");
        await db.SaveChangesAsync(ct);
    }
    public async Task CreateAuditChecklistAsync(int year, string responsible, DateTime due, CancellationToken ct = default)
    {
        var (id, actor) = await AuthorizeAsync(ct);
        if (year < 1900 || year > DateTime.UtcNow.Year + 1 || due == default) throw new InvalidOperationException("Denetim dönemi geçersiz.");
        var person = Required(responsible, 200);
        var period = year.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (await db.ComplianceRecords.AnyAsync(x => x.TenantId == id && x.Kind == ComplianceKind.AuditFinding && x.SubjectReference == period, ct))
            throw new InvalidOperationException("Bu dönem için kontrol listesi mevcut.");
        var controls = new (string Title, string Detail)[] {
            ("Üyelik", "Başvurular, kararlar, bildirimler ve üye sicilinin tutarlılığını inceleyin."),
            ("Genel kurul", "Çağrı, gündem, katılım, kararlar ve bildirim kanıtlarını inceleyin."),
            ("Dernek organları", "Yetki, görev süreleri ve yönetim kurulu kararlarını inceleyin."),
            ("Amaç ve faaliyet", "Faaliyetlerin tüzük ve proje amaçlarına uygunluğunu inceleyin."),
            ("Gelir", "Tahsilat yetkisi, ödeme kanıtı ve alındı belgelerini karşılaştırın."),
            ("Gider", "Harcama kararları, belgeler ve ödeme kayıtlarını karşılaştırın."),
            ("Banka ve kasa", "Kasa sayımı, banka ekstreleri, mutabakat ve bakiye kayıtlarını inceleyin."),
            ("Defterler", "Tabi olunan defterlerin tasdik, kayıt, sıra ve muhafaza durumunu inceleyin."),
            ("Ayni yardım", "Teslim ve dağıtım belgeleri ile envanteri karşılaştırın."),
            ("Yurt dışı yardım", "Uygulanabilir bildirimler, banka belgeleri ve kullanım kanıtlarını inceleyin."),
            ("İzne tabi yardım toplama", "Uygulanıyorsa izin, faaliyet dönemi, belgeler ve sonuç hesaplarını inceleyin."),
            ("Beyanname", "Beyanname verileri, mali tablolar ve gönderim belgesini karşılaştırın."),
            ("Şubeler", "Şube kayıtları, yetki ve bildirim durumunu inceleyin."),
            ("Taşınmaz ve tesisler", "Uygulanabilir kayıt ve izinleri inceleyin."),
            ("İktisadi işletme ve sandık", "Varsa ilgili kayıt ve yükümlülükleri inceleyin."),
            ("Projeler ve ortaklıklar", "Protokoller, bütçeler, kullanım kanıtı ve sonuçları inceleyin."),
            ("Önceki bulgular", "Önceki denetim bulgularını ve düzeltici faaliyetleri inceleyin."),
            ("Denetim sonucu", "Bulgular ve öneriler ile imzalı dönem raporunu ilişkilendirin.")
        };
        foreach (var control in controls)
            db.ComplianceRecords.Add(new ComplianceRecord { TenantId = id, Kind = ComplianceKind.AuditFinding, Title = control.Title,
                SubjectReference = period, ResponsiblePerson = person, Details = control.Detail, DueDateUtc = DateTime.SpecifyKind(due.Date, DateTimeKind.Utc),
                Status = ComplianceStatus.Draft, CreatedByUserId = actor, Code = $"AUD-{Guid.NewGuid():N}" });
        AuditHelper.Append(db, tenant, user, $"{period} iç denetim kontrol listesi açıldı", "İç Denetim");
        await db.SaveChangesAsync(ct);
    }

    public async Task AdvanceAsync(Guid recordId, string evidence, ReviewOutcome outcome = ReviewOutcome.Verified, string notes = "", DateTime? followUpDue = null, CancellationToken ct = default)
    {
        var (id, actor) = await AuthorizeAsync(ct);
        var record = await db.ComplianceRecords.SingleAsync(x => x.Id == recordId && x.TenantId == id, ct);
        if (record.Status == ComplianceStatus.Completed) throw new InvalidOperationException("Tamamlanmış kayıt değiştirilemez.");
        if (record.Status == ComplianceStatus.Draft)
            record.Status = ComplianceStatus.UnderReview;
        else
        {
            if (record.CreatedByUserId == actor) throw new InvalidOperationException("Tamamlama farklı bir yönetici tarafından incelenmelidir.");
            if (!Enum.IsDefined(outcome) || outcome != ReviewOutcome.Verified && string.IsNullOrWhiteSpace(ArticleContent.PlainText(notes)) || outcome == ReviewOutcome.Nonconforming && !followUpDue.HasValue)
                throw new InvalidOperationException("İnceleme sonucu, gerekçe ve gerekli takip tarihi belirtilmelidir.");
            var proof = Required(evidence);
            record.EvidenceReference = proof; record.ReviewedByUserId = actor; record.CompletedAtUtc = DateTime.UtcNow; record.Status = ComplianceStatus.Completed;
            record.ReviewOutcome = outcome; record.ReviewNotes = ArticleContent.Normalize(notes, "İnceleme notu");
            if (outcome == ReviewOutcome.Nonconforming)
                db.ComplianceRecords.Add(new ComplianceRecord { TenantId = id, Kind = ComplianceKind.CorrectiveAction, Title = $"Düzeltici faaliyet: {record.Title}"[..Math.Min(200, $"Düzeltici faaliyet: {record.Title}".Length)],
                    RelatedRecordId = record.Id, SubjectReference = record.SubjectReference, ResponsiblePerson = record.ResponsiblePerson, Details = RequiredArticle(notes, "İnceleme notu"),
                    DueDateUtc = DateTime.SpecifyKind(followUpDue!.Value.Date, DateTimeKind.Utc), CreatedByUserId = actor, Status = ComplianceStatus.Draft, Code = $"CMP-{Guid.NewGuid():N}" });
        }
        AuditHelper.Append(db, tenant, user, $"{record.Code}: {record.Status}", "Mevzuat");
        await db.SaveChangesAsync(ct);
    }
    public async Task<List<PrivacyDocument>> ListDocumentsAsync(CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct, PermissionArea.Privacy);
        return await db.PrivacyDocuments.AsNoTracking().Where(x => x.TenantId == id).OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    }
    public async Task PublishAsync(PrivacyDocumentKind kind, string title, string version, string purpose, string basis, string content, string controller = "", string collectionMethod = "", string categories = "", string recipients = "", string rights = "", PrivacyConsentScope? scope = null, CancellationToken ct = default)
    {
        var (id, actor) = await AuthorizeAsync(ct, PermissionArea.Privacy);
        if (!Enum.IsDefined(kind)) throw new InvalidOperationException("Geçersiz metin türü.");
        if (kind == PrivacyDocumentKind.Consent && (!scope.HasValue || !Enum.IsDefined(scope.Value))) throw new InvalidOperationException("Açık rıza kapsamı seçilmelidir.");
        var doc = new PrivacyDocument { TenantId = id, Kind = kind, Title = Required(title, 150), Version = Required(version, 40), Purpose = Required(purpose),
            LegalBasis = Required(basis), Content = RequiredArticle(content, "Metin"), PublishedByUserId = actor,
            Controller = Required(controller), CollectionMethod = kind == PrivacyDocumentKind.Notice ? Required(collectionMethod) : collectionMethod.Trim(),
            DataCategories = Required(categories), Recipients = kind == PrivacyDocumentKind.Notice ? Required(recipients) : recipients.Trim(),
            RightsAndApplicationChannel = kind == PrivacyDocumentKind.Notice ? Required(rights) : rights.Trim(), ConsentScope = kind == PrivacyDocumentKind.Consent ? scope : null, Code = $"PRV-{Guid.NewGuid():N}" };
        if (await db.PrivacyDocuments.AnyAsync(x => x.TenantId == id && x.Kind == kind && x.Title == doc.Title && x.Version == doc.Version, ct))
            throw new InvalidOperationException("Bu sürüm zaten yayınlanmış.");
        db.PrivacyDocuments.Add(doc);
        AuditHelper.Append(db, tenant, user, $"{doc.Code} metin sürümü yayınlandı", "KVKK");
        await db.SaveChangesAsync(ct);
    }
    public async Task<List<PrivacyEvent>> ListEventsAsync(CancellationToken ct = default)
    {
        var (id, _) = await AuthorizeAsync(ct, PermissionArea.Privacy);
        return await db.PrivacyEvents.AsNoTracking().Where(x => x.TenantId == id).OrderByDescending(x => x.OccurredAtUtc).ToListAsync(ct);
    }
    public async Task RecordPrivacyEventAsync(Guid documentId, Guid? memberId, Guid? donorId, bool? consent, string method, string evidence, Guid? evidenceDocumentId = null, CancellationToken ct = default)
    {
        var (id, actor) = await AuthorizeAsync(ct, PermissionArea.Privacy);
        var doc = await db.PrivacyDocuments.SingleAsync(x => x.TenantId == id && x.Id == documentId, ct);
        if ((memberId.HasValue == donorId.HasValue) || (doc.Kind == PrivacyDocumentKind.Notice && consent.HasValue) || (doc.Kind == PrivacyDocumentKind.Consent && !consent.HasValue))
            throw new InvalidOperationException("Kişi ve metin türüne uygun işlem seçiniz.");
        if (memberId.HasValue && !await db.Members.AnyAsync(x => x.TenantId == id && x.Id == memberId, ct) ||
            donorId.HasValue && !await db.Donors.AnyAsync(x => x.TenantId == id && x.Id == donorId, ct))
            throw new InvalidOperationException("Kişi bulunamadı.");
        if (!evidenceDocumentId.HasValue || !await db.EvidenceDocuments.AnyAsync(x => x.TenantId == id && x.Id == evidenceDocumentId, ct))
            throw new InvalidOperationException("Aydınlatma/rıza kanıt belgesi arşivden seçilmelidir.");
        method = Required(method, 100); evidence = Required(evidence);
        var now = DateTime.UtcNow;
        if (donorId.HasValue)
        {
            var donor = await db.Donors.SingleAsync(x => x.TenantId == id && x.Id == donorId, ct);
            if (doc.Kind == PrivacyDocumentKind.Notice)
            {
                donor.PrivacyNoticeProvidedAtUtc = now; donor.PrivacyNoticeReference = doc.Code; donor.PrivacyNoticeMethod = Required(method, 100);
            }
            else if (doc.ConsentScope == PrivacyConsentScope.Email)
            {
                donor.EmailCommunicationConsent = consent!.Value; donor.EmailConsentUpdatedAtUtc = now;
            }
            else if (doc.ConsentScope == PrivacyConsentScope.Sms)
            {
                donor.SmsCommunicationConsent = consent!.Value; donor.SmsConsentUpdatedAtUtc = now;
            }
        }
        db.PrivacyEvents.Add(new PrivacyEvent { TenantId = id, DocumentId = documentId, MemberId = memberId, DonorId = donorId,
            ConsentGranted = consent, Method = Required(method, 100), EvidenceReference = Required(evidence), EvidenceDocumentId = evidenceDocumentId, OccurredAtUtc = now,
            RecordedByUserId = actor, Code = $"PRVE-{Guid.NewGuid():N}" });
        AuditHelper.Append(db, tenant, user, "KVKK metin işlem kaydı eklendi", "KVKK");
        await db.SaveChangesAsync(ct);
    }
}
