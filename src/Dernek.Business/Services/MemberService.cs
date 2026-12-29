using System.Security.Cryptography;
using System.Text.Json;
using Dernek.Business.Dtos;
using Dernek.Common.Enums;
using Dernek.Common.Logic;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public interface IMemberService
{
    Task<List<Member>> ListAsync(CancellationToken ct = default);
    Task<DonorRegistry> GetDonorRegistryAsync(CancellationToken ct = default);
    Task<List<Donor>> ListDonorsAsync(CancellationToken ct = default);
    Task<Guid> SaveDonorProfileAsync(Guid? donorId, DonorProfileDto dto, CancellationToken ct = default, Guid? expectedRevision = null, Guid? commandId = null);
    Task<Donor> GetDonorAsync(Guid donorId, CancellationToken ct = default);
    Task<List<DonorSummaryRow>> SearchDonorsAsync(string? search, string? type, int offset, int limit, CancellationToken ct = default);
    Task<DonationDonor?> FindDonationDonorAsync(Guid donorId, CancellationToken ct = default);
    Task<List<Branch>> ListBranchesAsync(CancellationToken ct = default);
    Task AddBranchAsync(NewBranchDto dto, CancellationToken ct = default);
    Task<DuesComplianceSummary> ComplianceAsync(CancellationToken ct = default);
    Task AddAsync(NewMemberDto dto, CancellationToken ct = default);
    Task<List<Member>> ListLifecycleAsync(CancellationToken ct = default);
    Task DecideApplicationAsync(Guid memberId, bool accept, string decisionNo, DateTime decisionDate, Guid documentId, string reason, CancellationToken ct = default);
    Task TerminateMembershipAsync(Guid memberId, DateTime ended, string reason, Guid documentId, CancellationToken ct = default);
    Task RecordMembershipNoticeAsync(Guid memberId, DateTime date, Guid documentId, CancellationToken ct = default);
    Task<Guid?> CollectDuesAsync(Guid memberId, CancellationToken ct = default);
    Task UpdateProfileAsync(Guid memberId, string phone, string email, string city, string district, string address, string profession, bool kvkk, bool digital, CancellationToken ct = default);
}

public sealed record DonorSummaryRow(Guid Id, string Code, string Name, string Type, bool MemberLinked, string? Country, string Tier, int DonationCount, Guid Revision);
public sealed record DonationDonor(Guid Id, string Code, string Name, string Type, string? ContactPhone);

public sealed class MemberService : IMemberService
{
    private readonly DernekDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ICurrentUserContext _user;
    public MemberService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user)
    { _db = db; _tenant = tenant; _user = user; }

    public async Task<List<Member>> ListAsync(CancellationToken ct = default)
    {
        var (tenantId, _) = await LifecycleActorAsync(ct);
        var db = _db;
        return await db.Members.AsNoTracking().Where(m => m.TenantId == tenantId && m.MembershipStatus == MembershipStatus.Active).OrderByDescending(m => m.JoinedDate).ToListAsync(ct);
    }

    private async Task<(Guid Tenant, Guid Actor)> DonorScopeAsync(bool write, CancellationToken ct)
    {
        var tenantId = _tenant.TenantId ?? throw new UnauthorizedAccessException();
        var actor = _user.UserId ?? throw new UnauthorizedAccessException();
        if (!await _db.Tenants.AnyAsync(t => t.Id == tenantId && t.Status == TenantStatus.Active, ct))
            throw new UnauthorizedAccessException();
        try { await PermissionPolicy.EnsureAsync(_db, tenantId, actor, PermissionArea.Membership, ct); }
        catch (UnauthorizedAccessException) when (!write)
        {
            try { await PermissionPolicy.EnsureAsync(_db, tenantId, actor, PermissionArea.Finance, ct); }
            catch (UnauthorizedAccessException) { await PermissionPolicy.EnsureAsync(_db, tenantId, actor, PermissionArea.Privacy, ct); }
        }
        return (tenantId, actor);
    }

    private Task<List<Donor>> DonorsAsync(Guid tenantId, CancellationToken ct, bool details = false)
    {
        var rows = _db.Donors.AsNoTracking().Where(d => d.TenantId == tenantId)
            .OrderByDescending(d => d.TotalDonatedTry).ThenBy(d => d.Id);
        if (details) return rows.ToListAsync(ct);
        // Seçim listelerine kimlik, iletişim, adres veya onay metni taşınmaz.
        return rows.Select(d => new Donor
        {
            TenantId = d.TenantId, Id = d.Id, Code = d.Code, Name = d.Name, Type = d.Type, Tier = d.Tier,
            Country = d.Country, MemberId = d.MemberId, Revision = d.Revision, TotalDonatedTry = d.TotalDonatedTry,
            DonationCount = d.DonationCount, LastDonationDate = d.LastDonationDate, PreferredCampaign = d.PreferredCampaign
        }).ToListAsync(ct);
    }

    public async Task<List<Donor>> ListDonorsAsync(CancellationToken ct = default)
    {
        var (tenantId, _) = await DonorScopeAsync(false, ct);
        return await DonorsAsync(tenantId, ct);
    }

    public async Task<DonorRegistry> GetDonorRegistryAsync(CancellationToken ct = default)
    {
        var (tenantId, actor) = await DonorScopeAsync(false, ct);
        var profile = await _db.TenantAccessProfiles.AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.UserId == actor, ct);
        var canEdit = profile == null || profile.Membership && profile.Privacy;
        var rows = await DonorsAsync(tenantId, ct, details: canEdit);
        return new DonorRegistry(rows, canEdit ? DonorProfileRules.FindMatches(rows) : new Dictionary<Guid, DonorMatch>(),
            canEdit, profile?.Finance ?? true, canEdit && (profile == null || profile.AccessManagement && profile.Archive));
    }

    public async Task<List<DonorSummaryRow>> SearchDonorsAsync(string? search, string? type, int offset, int limit, CancellationToken ct = default)
    {
        var (tenantId, _) = await DonorScopeAsync(false, ct);
        if (offset < 0 || limit is < 1 or > 100 || search?.Length > 200 || type?.Length > 64)
            throw new InvalidOperationException("Geçerli arama ve sayfalama parametreleri giriniz.");
        var query = _db.Donors.AsNoTracking().Where(d => d.TenantId == tenantId);
        var term = search?.Trim().Replace('İ', 'I').Replace('ı', 'i').ToUpperInvariant() ?? "";
        if (term.Length > 0)
        {
            query = query.Where(d => d.Name.Replace("İ", "I").Replace("ı", "i").ToUpper().Contains(term) ||
                                     d.Code.Replace("İ", "I").Replace("ı", "i").ToUpper().Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(type)) query = query.Where(d => d.Type == type);
        return await query.OrderByDescending(d => term != "" && d.Code.Replace("İ", "I").Replace("ı", "i").ToUpper() == term)
            .ThenBy(d => d.Name).ThenBy(d => d.Id).Skip(offset).Take(limit)
            .Select(d => new DonorSummaryRow(d.Id, d.Code, d.Name, d.Type, d.MemberId.HasValue, d.Country, d.Tier, d.DonationCount, d.Revision))
            .ToListAsync(ct);
    }

    public async Task<DonationDonor?> FindDonationDonorAsync(Guid donorId, CancellationToken ct = default)
    {
        var (tenantId, _) = await DonorScopeAsync(false, ct);
        return await _db.Donors.AsNoTracking().Where(d => d.TenantId == tenantId && d.Id == donorId)
            .Select(d => new DonationDonor(d.Id, d.Code, d.Name, d.Type, d.ContactPhone))
            .SingleOrDefaultAsync(ct);
    }

    public async Task<Donor> GetDonorAsync(Guid donorId, CancellationToken ct=default)
    {
        var (tenantId, actor) = await DonorScopeAsync(true, ct);
        await PermissionPolicy.EnsureAsync(_db,tenantId,actor,PermissionArea.Privacy,ct);
        return await _db.Donors.AsNoTracking().SingleOrDefaultAsync(d => d.TenantId==tenantId && d.Id==donorId,ct)
            ?? throw new KeyNotFoundException();
    }

    public Task<Guid> SaveDonorProfileAsync(Guid? donorId, DonorProfileDto dto, CancellationToken ct = default,
        Guid? expectedRevision = null, Guid? commandId = null) =>
        CommandTransaction.RunAsync(_db, donorId.HasValue ? null : commandId,
            () => SaveDonorCoreAsync(donorId, dto, ct, expectedRevision, commandId), ct);

    private async Task<Guid> SaveDonorCoreAsync(Guid? donorId, DonorProfileDto dto, CancellationToken ct, Guid? expectedRevision, Guid? commandId)
    {
        var (tenantId, actor) = await DonorScopeAsync(true, ct);
        await PermissionPolicy.EnsureAsync(_db,tenantId,actor,PermissionArea.Privacy,ct);
        var hash=commandId.HasValue?Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(dto))):null;
        if(commandId==Guid.Empty)throw new InvalidOperationException("İşlem referansı geçersiz.");
        if(donorId is null && commandId is { } command)
        {
            var prior=await _db.Donors.AsNoTracking().SingleOrDefaultAsync(d=>d.TenantId==tenantId&&d.Id==command,ct);
            if(prior is not null)
            {
                if(prior.RegisteredByUserId!=actor||prior.CreationHash!=hash)throw new InvalidOperationException("İşlem referansı başka bir kayıt için kullanılmış.");
                return prior.Id;
            }
        }
        var existing = donorId.HasValue
            ? await _db.Donors.FirstOrDefaultAsync(d => d.TenantId == tenantId && d.Id == donorId, ct)
                ?? throw new KeyNotFoundException("Bağışçı kaydı bulunamadı.")
            : null;
        if (existing is not null && existing.Revision != expectedRevision)
            throw new InvalidOperationException("Bağışçı kaydı değişmiş. Listeyi yenileyiniz.");
        if (existing?.MemberId is { } existingMemberId && existingMemberId != dto.MemberId)
            throw new InvalidOperationException("Bağışçının mevcut üye bağlantısı değiştirilemez.");

        var member = dto.MemberId is { } memberId
            ? await _db.Members.AsNoTracking().FirstOrDefaultAsync(m => m.TenantId == tenantId && m.Id == memberId, ct)
                ?? throw new InvalidOperationException("Seçilen üye bu dernekte bulunamadı.")
            : null;
        if (member is not null && await _db.Donors.AnyAsync(d => d.TenantId == tenantId && d.MemberId == member.Id && d.Id != donorId, ct))
            throw new InvalidOperationException("Bu üye zaten bağışçı sicilinde kayıtlıdır. Mevcut kaydı düzenleyiniz.");

        // A linked member's name and legal type always come from the authoritative membership record.
        var name = DonorProfileRules.CleanName(member?.FullName ?? dto.Name ?? "");
        var type = member is not null ? DonorProfileRules.TypeOf(member) : dto.Type;
        if (name.Length < 2 || name.Length > 256 || Donor.IsLegacyPlaceholder(name)) throw new InvalidOperationException("Geçerli bir kişi veya kurum adı giriniz.");
        if (type is not (DonorProfileRules.Individual or DonorProfileRules.Organization or DonorProfileRules.InternationalFund))
            throw new InvalidOperationException("Bağışçı türünü seçiniz.");

        static string? Optional(string? text, int maxLength, string label)
        {
            var value = text?.Trim();
            if (string.IsNullOrWhiteSpace(value)) return null;
            if (value.Length > maxLength) throw new InvalidOperationException($"{label} çok uzun.");
            return value;
        }
        var country = Optional(dto.Country, 128, "Ülke") ?? throw new InvalidOperationException("Ülke bilgisi zorunludur.");
        var domestic = DonorProfileRules.IsTurkey(country);
        if (domestic) country = "Türkiye";
        var identity = DonorProfileRules.NormalizeIdentity(dto.IdentityNumber);
        var memberIdentity = DonorProfileRules.NormalizeIdentity(member?.TcOrTaxId);
        if (member is not null && !string.IsNullOrEmpty(memberIdentity))
        {
            if (identity.Length > 0 && identity != memberIdentity) throw new InvalidOperationException("Kimlik veya vergi numarası üye siciliyle eşleşmelidir.");
            // Populate member's identity only when it is needed for the donor/receipt profile.
            if (dto.RequireReceiptDetails) identity = memberIdentity;
        }
        var identityValue = Optional(identity, 64, "Kimlik / vergi numarası");
        var phone = Optional(dto.Phone, 40, "Telefon");
        var email = Optional(dto.Email, 256, "E-posta");
        if (identityValue is not null && domestic && !DonorProfileRules.IsDomesticIdentityValid(identityValue, type))
            throw new InvalidOperationException(type == DonorProfileRules.Individual ? "T.C. kimlik numarası 11 rakam olmalıdır." : "Vergi kimlik numarası 10 rakam olmalıdır.");
        if (phone is not null && !DonorProfileRules.IsPhoneValid(phone))
            throw new InvalidOperationException("Geçerli bir telefon numarası giriniz.");
        if (email is not null && !System.Net.Mail.MailAddress.TryCreate(email, out var address))
            throw new InvalidOperationException("Geçerli bir e-posta adresi giriniz.");
        if (dto.RequireReceiptDetails && (!DonorProfileRules.IsDomesticIdentityValid(identityValue, type) || !DonorProfileRules.IsPhoneValid(phone)))
            throw new InvalidOperationException("e-Alındı bilgilerini tamamlamak için uygun T.C. kimlik/vergi numarası ve cep telefonu gereklidir.");
        if (dto.EmailCommunicationConsent && email is null) throw new InvalidOperationException("E-posta iletişim tercihi için e-posta adresi gereklidir.");
        if (dto.SmsCommunicationConsent && phone is null) throw new InvalidOperationException("SMS iletişim tercihi için cep telefonu gereklidir.");

        if (identityValue is not null && await _db.Donors.AnyAsync(d => d.TenantId == tenantId && d.Id != donorId && d.IdentityNumber == identityValue && d.Country == country, ct))
            throw new InvalidOperationException("Bu kimlik/vergi numarasıyla kayıt var. Mevcut bağışçıyı düzenleyiniz.");
        if (member is null && identityValue is null && (existing == null || existing.Type != type ||
            DonorProfileRules.NameKey(existing.Name) != DonorProfileRules.NameKey(name) || existing.IdentityNumber is not null))
        {
            var key = DonorProfileRules.NameKey(name);
            // İlk filtre veritabanında, Türkçe harf ve boşluk karşılaştırması ortak kuralla yapılır.
            var length = key.Replace(" ", "").Length;
            var candidates = await _db.Donors.AsNoTracking()
                .Where(d => d.TenantId == tenantId && d.Id != donorId && d.Type == type &&
                            d.Name.Replace(" ", "").Replace("\t", "").Length == length)
                .Select(d => d.Name).ToListAsync(ct);
            if (candidates.Any(x => DonorProfileRules.NameKey(x) == key))
                throw new InvalidOperationException("Bu ad ve türde kayıt var. Mevcut bağışçıyı seçiniz veya doğrulanmış kimlik bilgisiyle ayırt ediniz.");
        }
        if (existing is not null && existing.MemberId is null && member is not null)
        {
            if (DonorProfileRules.NameKey(existing.Name) != DonorProfileRules.NameKey(name) || existing.Type != type)
                throw new InvalidOperationException("Üye, bağışçının mevcut adı ve türüyle eşleşmelidir.");
            if (!string.IsNullOrEmpty(existing.IdentityNumber) && !string.IsNullOrEmpty(memberIdentity) && existing.IdentityNumber != memberIdentity)
                throw new InvalidOperationException("Mevcut bağışçının kimliği seçilen üye ile eşleşmiyor.");
        }
        var tier = dto.Tier is "Ana Bağışçı" or "Düzenli" or "Tek Seferlik" ? dto.Tier : throw new InvalidOperationException("Geçerli bir bağışçı grubu seçiniz.");
        var noticeReference = dto.PrivacyNoticeProvided ? Optional(dto.PrivacyNoticeReference, 256, "Aydınlatma metni referansı") : null;
        var noticeMethod = dto.PrivacyNoticeProvided ? Optional(dto.PrivacyNoticeMethod, 32, "Aydınlatma yöntemi") : null;
        if (dto.PrivacyNoticeProvided && (noticeReference is null || noticeMethod is not ("Yazılı" or "Elektronik" or "Sözlü")))
            throw new InvalidOperationException("Aydınlatma metni referansı ve bildirim yöntemi gereklidir.");
        if ((dto.EmailCommunicationConsent || dto.SmsCommunicationConsent) && !dto.PrivacyNoticeProvided)
            throw new InvalidOperationException("İsteğe bağlı iletişim tercihinden önce aydınlatmanın yapıldığını kaydediniz.");
        var anyConsent = dto.EmailCommunicationConsent || dto.SmsCommunicationConsent;
        var consentReference = anyConsent ? Optional(dto.CommunicationConsentReference, 256, "İletişim onayı referansı") : null;
        var consentMethod = anyConsent ? Optional(dto.CommunicationConsentMethod, 32, "İletişim onayı yöntemi") : null;
        if (anyConsent && (consentReference is null || consentMethod is not ("Yazılı" or "Elektronik" or "Sözlü")))
            throw new InvalidOperationException("İsteğe bağlı iletişim onayı için ayrı referans ve yöntem giriniz.");

        var donor = existing ?? new Donor { Id=commandId??Guid.NewGuid(), CreationHash=hash, TenantId = tenantId, Code = $"BGC-{Guid.NewGuid():N}",
            LastDonationDate = DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc), RegisteredByUserId = _user.UserId, RegisteredByName = _user.UserName };
        // Validate every field before mutating the tracked entity.
        var city = Optional(dto.City, 128, "İl");
        var district = Optional(dto.District, 128, "İlçe");
        var postalAddress = Optional(dto.Address, 512, "Adres");
        var taxOffice = type != DonorProfileRules.Individual ? Optional(dto.TaxOffice, 128, "Vergi dairesi") : null;
        var contactPerson = type != DonorProfileRules.Individual ? Optional(dto.ContactPerson, 256, "Yetkili kişi") : null;
        var preferredCampaign = Optional(dto.PreferredCampaign, 256, "Tercih edilen kampanya");

        donor.MemberId = member?.Id; donor.Name = name; donor.Type = type; donor.Tier = tier;
        donor.IdentityNumber = identityValue; donor.ContactPhone = phone; donor.ContactEmail = email;
        donor.Country = country; donor.City = city; donor.District = district; donor.Address = postalAddress;
        donor.TaxOffice = taxOffice; donor.ContactPerson = contactPerson; donor.PreferredCampaign = preferredCampaign;
        var now = DateTime.UtcNow;
        if (dto.PrivacyNoticeProvided)
        {
            if (donor.PrivacyNoticeProvidedAtUtc is null || donor.PrivacyNoticeReference != noticeReference || donor.PrivacyNoticeMethod != noticeMethod)
                donor.PrivacyNoticeProvidedAtUtc = now;
            donor.PrivacyNoticeReference = noticeReference; donor.PrivacyNoticeMethod = noticeMethod;
        }
        else { donor.PrivacyNoticeProvidedAtUtc = null; donor.PrivacyNoticeReference = null; donor.PrivacyNoticeMethod = null; }
        var evidenceChanged = anyConsent && (donor.CommunicationConsentReference != consentReference || donor.CommunicationConsentMethod != consentMethod);
        if (donor.EmailCommunicationConsent != dto.EmailCommunicationConsent || (dto.EmailCommunicationConsent && evidenceChanged)) donor.EmailConsentUpdatedAtUtc = now;
        if (donor.SmsCommunicationConsent != dto.SmsCommunicationConsent || (dto.SmsCommunicationConsent && evidenceChanged)) donor.SmsConsentUpdatedAtUtc = now;
        if (anyConsent) { donor.CommunicationConsentReference = consentReference; donor.CommunicationConsentMethod = consentMethod; }
        donor.EmailCommunicationConsent = dto.EmailCommunicationConsent;
        donor.SmsCommunicationConsent = dto.SmsCommunicationConsent;

        donor.Revision=Guid.NewGuid();
        if (existing is null) _db.Donors.Add(donor);
        AuditHelper.Append(_db, _tenant, _user, $"Bağışçı sicili {(existing is null ? "oluşturuldu" : "güncellendi")}: {donor.Code}", "Bağışçılar");
        await _db.SaveChangesAsync(ct);
        return donor.Id;
    }

    public async Task<List<Branch>> ListBranchesAsync(CancellationToken ct = default)
    {
        var db = _db;
        var (tenantId, _) = await DonorScopeAsync(false, ct);
        return await db.Branches.AsNoTracking().Where(b => b.TenantId == tenantId).OrderBy(b => b.Name).ToListAsync(ct);
    }

    public async Task AddBranchAsync(NewBranchDto dto, CancellationToken ct = default)
    {
        var (tenantId, _) = await LifecycleActorAsync(ct);
        var name = dto.Name.Trim();
        var country = dto.Country.Trim();
        var city = dto.City.Trim();
        var manager = dto.Manager.Trim();
        if (name.Length < 2 || name.Length > 256) throw new InvalidOperationException("Geçerli bir şube adı giriniz.");
        if (string.IsNullOrWhiteSpace(country) || string.IsNullOrWhiteSpace(city)) throw new InvalidOperationException("Ülke ve şehir zorunludur.");
        if (country.Length > 128 || city.Length > 128 || manager.Length > 256) throw new InvalidOperationException("Ülke, şehir veya sorumlu bilgisi çok uzun.");
        if (!Enum.IsDefined(dto.Type) || !Enum.IsDefined(dto.Status)) throw new InvalidOperationException("Geçersiz şube türü veya durumu.");
        if (dto.MonthlyBudgetTry < 0 || dto.MonthlyBudgetTry > 9999999999999999m || decimal.Round(dto.MonthlyBudgetTry, 2) != dto.MonthlyBudgetTry)
            throw new InvalidOperationException("Geçerli bir aylık bütçe giriniz.");
        var branches = await _db.Branches.Where(b => b.TenantId == tenantId).AsNoTracking().ToListAsync(ct);
        var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
        if (branches.Any(b => tr.CompareInfo.Compare(b.Name.Trim(), name, System.Globalization.CompareOptions.IgnoreCase) == 0))
            throw new InvalidOperationException("Bu isimde bir şube zaten kayıtlı.");
        var branch = new Branch
        {
            TenantId = tenantId, Code = CodeHelper.New("SUB"),
            Name = name, Country = country, City = city, Type = dto.Type, Manager = manager,
            MonthlyBudgetTry = dto.MonthlyBudgetTry, MemberCount = 0, Status = dto.Status
        };
        _db.Branches.Add(branch);
        AuditHelper.Append(_db, _tenant, _user, $"Yeni şube kaydedildi: {name} ({branch.Code})", "Şubeler");
        await _db.SaveChangesAsync(ct);
    }

    public async Task<DuesComplianceSummary> ComplianceAsync(CancellationToken ct = default)
    {
        var members = await ListAsync(ct);
        return DuesComplianceSummary.From(members.Select(m => (m.DuesStatus, m.VotingEligible)));
    }

    public async Task AddAsync(NewMemberDto dto, CancellationToken ct = default)
    {
        var (tenantId, actor) = await LifecycleActorAsync(ct);
        var v = ErpLogic.ValidateDetailedMember(dto.FullName, dto.Email, dto.Phone, dto.TcOrTaxId, dto.City, dto.Address, dto.AnnualDuesAmount, dto.KvkkConsent, dto.BylawConsent);
        if (!v.Valid) throw new InvalidOperationException(v.Error);

        if (!Enum.IsDefined(dto.MemberType) || !Enum.IsDefined(dto.Currency) || !Enum.IsDefined(dto.DuesPeriod))
            throw new InvalidOperationException("Geçersiz üyelik veya aidat bilgisi.");
        if (dto.AnnualDuesAmount > 9999999999999999m || decimal.Round(dto.AnnualDuesAmount, 2) != dto.AnnualDuesAmount)
            throw new InvalidOperationException("Geçerli bir aidat tutarı giriniz.");
        var db = _db;
        var today = DateTime.UtcNow.Date;
        if (dto.BirthDate?.Date > today || dto.BoardDecisionDate?.Date > today)
            throw new InvalidOperationException("Doğum tarihi ve yönetim kurulu karar tarihi gelecekte olamaz.");
        var branch = await db.Branches.FirstOrDefaultAsync(b => b.TenantId == tenantId && b.Name == dto.Branch, ct)
            ?? throw new InvalidOperationException("Geçerli bir şube seçiniz.");
        var identity = System.Text.RegularExpressions.Regex.Replace(dto.TcOrTaxId, @"\s+", "");
        if (await db.Members.AnyAsync(m => m.TenantId == tenantId && m.TcOrTaxId == identity, ct))
            throw new InvalidOperationException("Bu kimlik veya vergi numarasına sahip üye zaten kayıtlı.");
        if (dto.PendingApplication)
        {
            if (!dto.ApplicationDate.HasValue || dto.ApplicationDate.Value.Date > today || !dto.ApplicationDocumentId.HasValue ||
                !await db.EvidenceDocuments.AnyAsync(x => x.Id == dto.ApplicationDocumentId && x.TenantId == tenantId, ct))
                throw new InvalidOperationException("Başvuru tarihi ve arşivdeki başvuru belgesi zorunludur.");
        }
        var member = new Member
        {
            MembershipStatus = dto.PendingApplication ? MembershipStatus.PendingApplication : MembershipStatus.Active,
            ApplicationDateUtc = dto.ApplicationDate.HasValue ? DateTime.SpecifyKind(dto.ApplicationDate.Value.Date, DateTimeKind.Utc) : null,
            ApplicationDocumentId = dto.ApplicationDocumentId, ApplicationRecordedByUserId = actor,
            TenantId = tenantId, Code = CodeHelper.New("UYE"),
            FullName = dto.FullName.Trim(), Email = dto.Email.Trim(), Phone = dto.Phone.Trim(), MemberType = dto.MemberType, Branch = branch.Name,
            DuesStatus = DuesStatus.Pending, AnnualDuesAmount = dto.AnnualDuesAmount, Currency = dto.Currency,
            JoinedDate = today, LastPaymentDate = DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc), VotingEligible = false,
            TcOrTaxId = identity, BirthDate = dto.BirthDate.HasValue ? DateTime.SpecifyKind(dto.BirthDate.Value.Date, DateTimeKind.Utc) : null, Nationality = dto.Nationality, Profession = dto.Profession,
            City = dto.City, District = dto.District, Address = dto.Address, Commission = dto.Commission, DuesPeriod = dto.DuesPeriod,
            BoardDecisionNo = dto.BoardDecisionNo, BoardDecisionDate = dto.BoardDecisionDate.HasValue ? DateTime.SpecifyKind(dto.BoardDecisionDate.Value.Date, DateTimeKind.Utc) : null, ReferenceMember = dto.ReferenceMember,
            KvkkConsent = dto.KvkkConsent, BylawConsent = dto.BylawConsent, DigitalNoticeConsent = dto.DigitalNoticeConsent
        };
        db.Members.Add(member);

        if (!dto.PendingApplication && dto.CollectNow && dto.AnnualDuesAmount > 0)
        {
            db.CashflowEntries.Add(DuesRequest(member, actor));
        }
        if (!dto.PendingApplication) branch.MemberCount++;
        AuditHelper.Append(db, _tenant, _user, $"Yeni üye kaydedildi ({member.Code})", "Üye & Aidat");
        await db.SaveChangesAsync(ct);
    }

    private Task<(Guid Tenant, Guid Actor)> LifecycleActorAsync(CancellationToken ct) =>
        PermissionPolicy.ScopeAsync(_db, _tenant, _user, PermissionArea.Membership, ct);

    public async Task<List<Member>> ListLifecycleAsync(CancellationToken ct = default)
    {
        var (tenantId, _) = await LifecycleActorAsync(ct);
        return await _db.Members.AsNoTracking().Where(m => m.TenantId == tenantId).OrderByDescending(m => m.CreatedAtUtc).ToListAsync(ct);
    }
    public async Task DecideApplicationAsync(Guid memberId, bool accept, string decisionNo, DateTime decisionDate, Guid documentId, string reason, CancellationToken ct = default)
    {
        var (tenantId, actor) = await LifecycleActorAsync(ct);
        var m = await _db.Members.SingleAsync(x => x.Id == memberId && x.TenantId == tenantId, ct);
        if (m.MembershipStatus != MembershipStatus.PendingApplication || m.ApplicationRecordedByUserId == actor)
            throw new InvalidOperationException("Başvuruyu kaydeden kişiden farklı bir yetkili karar vermelidir.");
        if (decisionDate == default || decisionDate.Date > DateTime.UtcNow.Date || decisionDate.Date < m.ApplicationDateUtc ||
            string.IsNullOrWhiteSpace(decisionNo) || decisionNo.Length > 150 || !accept && string.IsNullOrWhiteSpace(ArticleContent.PlainText(reason)) ||
            !await _db.EvidenceDocuments.AnyAsync(x => x.Id == documentId && x.TenantId == tenantId, ct))
            throw new InvalidOperationException("Geçerli kurul kararı ve karar belgesi zorunludur.");
        m.MembershipStatus = accept ? MembershipStatus.Active : MembershipStatus.Rejected;
        m.BoardDecisionNo = decisionNo.Trim(); m.BoardDecisionDate = DateTime.SpecifyKind(decisionDate.Date, DateTimeKind.Utc);
        m.DecisionDocumentId = documentId; m.DecisionByUserId = actor; m.LifecycleReason = ArticleContent.Normalize(reason, "Gerekçe");
        if (accept)
        {
            m.JoinedDate = m.BoardDecisionDate.Value;
            var branch = await _db.Branches.SingleAsync(x => x.TenantId == tenantId && x.Name == m.Branch, ct);
            branch.MemberCount++;
        }
        AuditHelper.Append(_db, _tenant, _user, $"{m.Code} üyelik başvurusu karara bağlandı", "Üye Yönetimi");
        await _db.SaveChangesAsync(ct);
    }
    public async Task TerminateMembershipAsync(Guid memberId, DateTime ended, string reason, Guid documentId, CancellationToken ct = default)
    {
        var (tenantId, _) = await LifecycleActorAsync(ct);
        var m = await _db.Members.SingleAsync(x => x.Id == memberId && x.TenantId == tenantId, ct);
        if (m.MembershipStatus != MembershipStatus.Active || ended.Date < m.JoinedDate.Date || ended.Date > DateTime.UtcNow.Date || string.IsNullOrWhiteSpace(ArticleContent.PlainText(reason)) ||
            !await _db.EvidenceDocuments.AnyAsync(x => x.Id == documentId && x.TenantId == tenantId, ct))
            throw new InvalidOperationException("Sona erme tarihi, gerekçesi ve belge zorunludur.");
        m.MembershipStatus = MembershipStatus.Terminated; m.VotingEligible = false; m.EndedAtUtc = DateTime.SpecifyKind(ended.Date, DateTimeKind.Utc);
        m.LifecycleReason = ArticleContent.Normalize(reason, "Gerekçe"); m.TerminationDocumentId = documentId; m.NoticeDateUtc = null; m.NoticeDocumentId = null;
        var branch = await _db.Branches.FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Name == m.Branch, ct);
        if (branch is not null) branch.MemberCount = Math.Max(0, branch.MemberCount - 1);
        foreach (var login in await _db.Users.Where(x => x.TenantId == tenantId && x.MemberId == m.Id).ToListAsync(ct)) login.IsActive = false;
        AuditHelper.Append(_db, _tenant, _user, $"{m.Code} üyeliği sona erdi", "Üye Yönetimi");
        await _db.SaveChangesAsync(ct);
    }
    public async Task RecordMembershipNoticeAsync(Guid memberId, DateTime date, Guid documentId, CancellationToken ct = default)
    {
        var (tenantId, _) = await LifecycleActorAsync(ct);
        var m = await _db.Members.SingleAsync(x => x.Id == memberId && x.TenantId == tenantId, ct);
        if (m.MembershipStatus == MembershipStatus.PendingApplication || date == default || date.Date > DateTime.UtcNow.Date || m.NoticeDateUtc.HasValue ||
            !await _db.EvidenceDocuments.AnyAsync(x => x.Id == documentId && x.TenantId == tenantId, ct))
            throw new InvalidOperationException("Geçerli bildirim tarihi ve kanıt belgesi zorunludur.");
        m.NoticeDateUtc = DateTime.SpecifyKind(date.Date, DateTimeKind.Utc); m.NoticeDocumentId = documentId;
        AuditHelper.Append(_db, _tenant, _user, $"{m.Code} üyelik bildirim kanıtı kaydedildi", "Üye Yönetimi");
        await _db.SaveChangesAsync(ct);
    }

    private static CashflowEntry DuesRequest(Member member, Guid actor) => new()
    {
        TenantId = member.TenantId, RecordedByUserId = actor, MemberId = member.Id, Code = CodeHelper.New("NKT"),
        Date = DateTime.UtcNow.Date, Description = $"{member.Code} Aidat Talebi",
        Category = CashflowCategory.DuesIncome, Direction = FlowDirection.In, Amount = member.AnnualDuesAmount,
        Currency = member.Currency, Branch = member.Branch, Status = MovementStatus.Pending
    };

    internal static IQueryable<CashflowEntry> PendingDues(DernekDbContext db, Guid tenantId, Guid memberId) =>
        db.CashflowEntries.AsNoTracking().Where(c => c.TenantId == tenantId && c.MemberId == memberId &&
            c.Category == CashflowCategory.DuesIncome && c.Direction == FlowDirection.In && c.Status == MovementStatus.Pending);

    public Task<Guid?> CollectDuesAsync(Guid memberId, CancellationToken ct = default) =>
        CommandTransaction.RunAsync<Guid?>(_db, memberId, async () =>
        {
            var tenantId = _tenant.TenantId ?? throw new UnauthorizedAccessException();
            var actor = _user.UserId ?? throw new UnauthorizedAccessException();
            if (!await PermissionPolicy.MemberAccount(_db, tenantId, actor).AnyAsync(m => m.Id == memberId, ct))
                await LifecycleActorAsync(ct);
            var member = await _db.Members.AsNoTracking().SingleOrDefaultAsync(m => m.Id == memberId && m.TenantId == tenantId, ct)
                ?? throw new KeyNotFoundException("Üye bulunamadı.");
            if (member.MembershipStatus != MembershipStatus.Active) throw new InvalidOperationException("Üyelik aktif değil.");
            if (member.DuesStatus == DuesStatus.Paid) return null;
            if (member.AnnualDuesAmount <= 0) throw new InvalidOperationException("Pozitif aidat tutarı bulunamadı.");

            var pending = await PendingDues(_db, tenantId, memberId).OrderBy(c => c.Id).Take(2).ToListAsync(ct);
            if (pending.Count > 1 || pending.Any(x => x.Amount != member.AnnualDuesAmount || x.Currency != member.Currency))
                throw new InvalidOperationException("Bekleyen aidat talepleri mutabakat gerektiriyor.");
            if (pending.Count == 1) return pending[0].Id;

            var request = DuesRequest(member, actor);
            _db.CashflowEntries.Add(request);
            AuditHelper.Append(_db, _tenant, _user, $"{member.Code} aidat talebi kaydedildi", "Üye & Aidat");
            await _db.SaveChangesAsync(ct);
            return request.Id;
        }, ct);

    public async Task UpdateProfileAsync(Guid memberId, string phone, string email, string city, string district, string address, string profession, bool kvkk, bool digital, CancellationToken ct = default)
    {
        var db = _db;
        var tenantId = await PermissionPolicy.MemberOwnerAsync(db, _tenant, _user, memberId, ct);
        var member = await db.Members.SingleAsync(m => m.TenantId == tenantId && m.Id == memberId &&
            m.MembershipStatus == MembershipStatus.Active, ct);
        var contact = ErpLogic.ValidateMemberContact(email, phone, city, address);
        if (!contact.Valid) throw new InvalidOperationException(contact.Error);
        member.Phone = phone.Trim(); member.Email = email.Trim(); member.City = city.Trim(); member.District = district.Trim();
        member.Address = address.Trim(); member.Profession = profession.Trim(); member.KvkkConsent = kvkk; member.DigitalNoticeConsent = digital;
        AuditHelper.Append(db, _tenant, _user, $"Üye profil ve KVKK tercihleri güncellendi ({member.Code})", "Üye Portalı", member.Code);
        await db.SaveChangesAsync(ct);
    }
}
