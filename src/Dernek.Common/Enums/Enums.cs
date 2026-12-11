namespace Dernek.Common.Enums;

/// <summary>Para birimi. DB.de enum adi (string) olarak saklanir; provider-bagimsiz.</summary>
public enum CurrencyCode
{
    /// <summary>Türk lirası.</summary>
    TRY = 0,
    /// <summary>ABD doları.</summary>
    USD = 1,
    /// <summary>Euro.</summary>
    EUR = 2,
    /// <summary>İngiliz sterlini.</summary>
    GBP = 3,
}

/// <summary>Uc parca / uc rol: Platform Admin (SaaS), Dernek yoneticisi (Merchant), Uye (User).</summary>
public enum UserRole
{
    /// <summary>Platform Admin.</summary>
    PlatformAdmin = 0,
    /// <summary>Dernek Yöneticisi.</summary>
    TenantAdmin = 1,
    /// <summary>Üye.</summary>
    Member = 2,
}

public enum TenantStatus
{
    /// <summary>Aktif.</summary>
    Active = 0,
    /// <summary>İncelemede.</summary>
    UnderReview = 1,
}
public enum TenantPlan
{
    /// <summary>Kurumsal Plus.</summary>
    EnterprisePlus = 0,
    /// <summary>Standart STK.</summary>
    StandardNonprofit = 1,
}

public enum MemberType
{
    /// <summary>Bireysel.</summary>
    Individual = 0,
    /// <summary>Kurumsal.</summary>
    Corporate = 1,
    /// <summary>Onursal.</summary>
    Honorary = 2,
    /// <summary>Gönüllü.</summary>
    Volunteer = 3,
}
public enum DuesStatus
{
    /// <summary>Ödendi.</summary>
    Paid = 0,
    /// <summary>Gecikmiş.</summary>
    Overdue = 1,
    /// <summary>Bekliyor.</summary>
    Pending = 2,
}
public enum DuesPeriod
{
    /// <summary>Yıllık.</summary>
    Annual = 0,
    /// <summary>Aylık Otomatik.</summary>
    AutomaticMonthly = 1,
}

public enum BranchType
{
    /// <summary>Genel Merkez.</summary>
    Headquarters = 0,
    /// <summary>Şube.</summary>
    Branch = 1,
    /// <summary>Temsilcilik.</summary>
    RepresentativeOffice = 2,
    /// <summary>Ülke Ofisi.</summary>
    CountryOffice = 3,
}
public enum BranchStatus
{
    /// <summary>Aktif.</summary>
    Active = 0,
    /// <summary>Kurulumda.</summary>
    InSetup = 1,
}

public enum CashflowCategory
{
    /// <summary>Aidat Geliri.</summary>
    DuesIncome = 0,
    /// <summary>Bağış Geliri.</summary>
    DonationIncome = 1,
    /// <summary>Hibe.</summary>
    Grant = 2,
    /// <summary>Nakdi Yardım.</summary>
    CashAid = 3,
    /// <summary>Operasyon Gideri.</summary>
    OperatingExpense = 4,
    /// <summary>Bağış iadesi.</summary>
    DonationRefund = 5,
}
public enum FlowDirection
{
    /// <summary>Giriş.</summary>
    In = 0,
    /// <summary>Çıkış.</summary>
    Out = 1,
}
public enum MovementStatus
{
    /// <summary>Onaylandı.</summary>
    Approved = 0,
    /// <summary>Beklemede.</summary>
    Pending = 1,
    Cancelled = 2,
}

public enum ProjectKind
{
    /// <summary>Proje.</summary>
    Project = 0,
    /// <summary>Etkinlik.</summary>
    Event = 1,
    /// <summary>Genel Kurul.</summary>
    GeneralAssembly = 2,
}
public enum ProjectStatus
{
    /// <summary>Devam Ediyor.</summary>
    InProgress = 0,
    /// <summary>Planlandı.</summary>
    Planned = 1,
    /// <summary>Tamamlandı.</summary>
    Completed = 2,
}
public enum FundingModel
{
    /// <summary>Sabit.</summary>
    Fixed = 0,
    /// <summary>Esnek.</summary>
    Flexible = 1,
    /// <summary>Karma.</summary>
    Hybrid = 2,
}
public enum FundingMode
{
    /// <summary>Sabit.</summary>
    Fixed = 0,
    /// <summary>Esnek.</summary>
    Flexible = 1,
}

public enum DonationChannel
{
    /// <summary>Online POS.</summary>
    OnlinePos = 0,
    /// <summary>Havale / EFT.</summary>
    BankTransfer = 1,
    /// <summary>Mobil Uygulama.</summary>
    MobileApp = 2,
    /// <summary>Düzenli Talimat.</summary>
    StandingOrder = 3,
    /// <summary>Nakit tahsilat.</summary>
    Cash = 4,
}
public enum DonationRestriction
{
    /// <summary>Şartsız.</summary>
    Unrestricted = 0,
    /// <summary>Şartlı (Proje Bazlı).</summary>
    Restricted = 1,
}
public enum DonationStatus
{
    /// <summary>Onaylandı.</summary>
    Approved = 0,
    /// <summary>Mutabakat Bekliyor.</summary>
    PendingReconciliation = 1,
    Cancelled = 2,
}

public enum QurbaniPeriod
{
    /// <summary>Kurban Bayramı.</summary>
    EidAlAdha = 0,
    /// <summary>Yıl İçi Kurban.</summary>
    YearRound = 1,
}
public enum QurbaniType
{
    /// <summary>Vacip.</summary>
    Obligatory = 0,
    /// <summary>Adak.</summary>
    Votive = 1,
    /// <summary>Akika.</summary>
    NewbornSacrifice = 2,
    /// <summary>Şükür.</summary>
    Thanksgiving = 3,
    /// <summary>Nafile.</summary>
    Voluntary = 4,
}
public enum SlaughterStatus
{
    /// <summary>Kesim Tamamlandı.</summary>
    SlaughterCompleted = 0,
    /// <summary>Vekalet Onaylı.</summary>
    ProxyApproved = 1,
    /// <summary>Planlandı.</summary>
    Planned = 2,
}
public enum MediaStatus
{
    /// <summary>Gönderildi.</summary>
    Sent = 0,
    /// <summary>Hazır.</summary>
    Ready = 1,
    /// <summary>Bekleniyor.</summary>
    Awaiting = 2,
}

public enum AidKind
{
    /// <summary>Nakdi Yardım.</summary>
    CashAid = 0,
    /// <summary>Ayni Yardım.</summary>
    InKindAid = 1,
    /// <summary>Sürdürülebilir.</summary>
    Sustainable = 2,
}
public enum ProofStatus
{
    /// <summary>Teslim Edildi.</summary>
    Delivered = 0,
    /// <summary>Dağıtımda.</summary>
    InDistribution = 1,
    /// <summary>Onay Bekliyor.</summary>
    PendingApproval = 2,
}

public enum CashAidProgram
{
    /// <summary>Eğitim Bursu.</summary>
    EducationScholarship = 0,
    /// <summary>Kira & Barınma.</summary>
    RentAndHousing = 1,
    /// <summary>Sağlık Desteği.</summary>
    HealthcareSupport = 2,
    /// <summary>Acil Nakdi Yardım.</summary>
    EmergencyCashAid = 3,
}
public enum CashAidFrequency
{
    /// <summary>Aylık Düzenli.</summary>
    RecurringMonthly = 0,
    /// <summary>Tek Seferlik.</summary>
    OneTime = 1,
}
public enum CashAidStatus
{
    /// <summary>Ödendi.</summary>
    Paid = 0,
    /// <summary>Onay Bekliyor.</summary>
    PendingApproval = 1,
    /// <summary>İncelemede.</summary>
    UnderReview = 2,
}

public enum InventoryCategory
{
    /// <summary>Gıda Kolisi.</summary>
    FoodParcel = 0,
    /// <summary>Giyim & Tekstil.</summary>
    ClothingAndTextiles = 1,
    /// <summary>Medikal Malzeme.</summary>
    MedicalSupplies = 2,
    /// <summary>Eğitim Seti.</summary>
    EducationKit = 3,
}
public enum InventoryStatus
{
    /// <summary>Yeterli.</summary>
    Sufficient = 0,
    /// <summary>Kritik Stok.</summary>
    CriticalStock = 1,
}

public enum SustainableModel
{
    /// <summary>Mikro Kredi.</summary>
    Microcredit = 0,
    /// <summary>Yetim Sponsorluğu.</summary>
    OrphanSponsorship = 1,
    /// <summary>Su Kuyusu & Altyapı.</summary>
    WaterWellAndInfrastructure = 2,
    /// <summary>Mesleki Eğitim.</summary>
    VocationalTraining = 3,
}
public enum SustainableStatus
{
    /// <summary>Aktif.</summary>
    Active = 0,
    /// <summary>Kaynak Aranıyor.</summary>
    SeekingFunding = 1,
}

public enum CampaignStatus
{
    /// <summary>Yayında.</summary>
    Live = 0,
    /// <summary>Hedef Tamamlandı.</summary>
    GoalReached = 1,
}

public enum ArticleChannel
{
    /// <summary>Web Blog.</summary>
    WebBlog = 0,
    /// <summary>Faaliyet Raporu.</summary>
    ActivityReport = 1,
    /// <summary>Duyuru.</summary>
    Announcement = 2,
    /// <summary>E-Bülten.</summary>
    Newsletter = 3,
}
public enum ArticleLanguage
{
    /// <summary>Türkçe.</summary>
    TR = 0,
    /// <summary>İngilizce.</summary>
    EN = 1,
    /// <summary>Almanca.</summary>
    DE = 2,
    /// <summary>Arapça.</summary>
    AR = 3,
}
public enum ArticleStatus
{
    /// <summary>Yayında.</summary>
    Published = 0,
    /// <summary>Taslak.</summary>
    Draft = 1,
}

public enum DigitalPlatform
{
    /// <summary>Web Portal.</summary>
    WebPortal = 0,
    /// <summary>iOS & Android.</summary>
    MobileApp = 1,
    /// <summary>Online Ödeme.</summary>
    OnlinePayment = 2,
    /// <summary>SEO Motoru.</summary>
    SeoEngine = 3,
}

public enum LedgerFundType
{
    /// <summary>Kısıtlı Fon.</summary>
    RestrictedFund = 0,
    /// <summary>Serbest Fon.</summary>
    UnrestrictedFund = 1,
}
public enum DerbisSyncStatus
{
    /// <summary>Hazır.</summary>
    Ready = 0,
    /// <summary>Kontrol Gerekli.</summary>
    ReviewRequired = 1,
}

public enum CrmStage
{
    /// <summary>İlk Temas.</summary>
    InitialContact = 0,
    /// <summary>Teklif / Protokol.</summary>
    ProposalAgreement = 1,
    /// <summary>Aktif Partner.</summary>
    ActivePartner = 2,
    /// <summary>Yenileme.</summary>
    Renewal = 3,
}

public enum HrContractType
{
    /// <summary>Tam Zamanlı.</summary>
    FullTime = 0,
    /// <summary>Saha Sözleşmeli.</summary>
    FieldContractor = 1,
    /// <summary>Gönüllü Koordinatör.</summary>
    VolunteerCoordinator = 2,
    /// <summary>Yönetim kurulu üyesi.</summary>
    BoardMember = 3,
    /// <summary>Gönüllü.</summary>
    Volunteer = 4,
    /// <summary>Yarı zamanlı.</summary>
    PartTime = 5,
}
public enum HrStatus
{
    /// <summary>Aktif.</summary>
    Active = 0,
    /// <summary>İzinde.</summary>
    OnLeave = 1,
    /// <summary>Pasif / ayrılmış.</summary>
    Inactive = 2,
}

public enum IntegrationCategory
{
    /// <summary>Ödeme Altyapısı.</summary>
    PaymentInfrastructure = 0,
    /// <summary>Bankacılık & TCMB.</summary>
    BankingAndCentralBank = 1,
    /// <summary>Resmi & Mevzuat.</summary>
    GovernmentAndRegulation = 2,
    /// <summary>İletişim & CRM.</summary>
    CommunicationAndCrm = 3,
}

public enum TaskPriority
{
    /// <summary>Yüksek.</summary>
    High = 0,
    /// <summary>Normal.</summary>
    Normal = 1,
}

public enum FontScale
{
    /// <summary>Standart.</summary>
    Standard = 0,
    /// <summary>Büyük.</summary>
    Large = 1,
    /// <summary>Çok büyük.</summary>
    XLarge = 2,
}
