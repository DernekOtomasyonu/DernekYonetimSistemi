export type CurrencyCode = 'TRY' | 'USD' | 'EUR' | 'GBP';
export type FontScale = 'standard' | 'large' | 'xlarge';

export type UserRole = 'admin' | 'association' | 'member';
export type AppViewMode = 'landing' | 'login' | 'portal';

export type AdminModuleId =
  | 'admin-overview'
  | 'admin-associations'
  | 'admin-movements'
  | 'admin-automation';

export type MemberPortalModuleId =
  | 'member-home'
  | 'member-transparency'
  | 'member-payments'
  | 'member-profile';

export type QurbaniPeriod = 'Kurban Bayramı' | 'Yıl İçi Kurban';
export type QurbaniType = 'Vacip' | 'Adak' | 'Akika' | 'Şükür' | 'Nafile';
export type FundingModel = 'Sabit' | 'Esnek' | 'Karma';

export interface QurbaniRecord {
  id: string;
  donorName: string;
  donorPhone: string;
  period: QurbaniPeriod;
  qurbaniType: QurbaniType;
  country: string;
  region: string;
  shares: number;
  amountTRY: number;
  currency: CurrencyCode;
  slaughterDate: string;
  slaughterStatus: 'Kesim Tamamlandı' | 'Vekalet Onaylı' | 'Planlandı';
  mediaStatus: 'Gönderildi' | 'Hazır' | 'Bekleniyor';
  mediaTitle: string;
  mediaVideoDuration: string;
  mediaPhotoCount: number;
  mediaSentAt?: string;
  fieldTeam: string;
  certificateNo: string;
}

export interface SocialAidTrackingRecord {
  id: string;
  aidKind: 'Nakdi Yardım' | 'Ayni Yardım' | 'Sürdürülebilir';
  beneficiaryOrGroup: string;
  programName: string;
  country: string;
  region: string;
  quantityOrAmountLabel: string;
  amountTRY: number;
  deliveredDate: string;
  caseworker: string;
  receiptNo: string;
  proofStatus: 'Teslim Edildi' | 'Dağıtımda' | 'Onay Bekliyor';
}

export interface AssociationTenant {
  id: string;
  name: string;
  derbisCode: string;
  city: string;
  president: string;
  memberCount: number;
  branchCount: number;
  monthlyVolumeTRY: number;
  duesCompliancePct: number;
  plan: 'Kurumsal Plus' | 'Standart STK';
  status: 'Aktif' | 'İncelemede';
  lastSync: string;
}

export interface GlobalMovementRecord {
  id: string;
  associationId: string;
  associationName: string;
  date: string;
  type: 'Bağış' | 'Aidat' | 'Nakdi Yardım' | 'Hibe' | 'Üye Kaydı';
  description: string;
  amountTRY: number;
  direction: 'in' | 'out' | 'neutral';
  status: 'Onaylandı' | 'Beklemede';
}

export type ModuleId =
  | 'overview'
  | 'uye-aidat'
  | 'uye-bagisci'
  | 'sube-temsilcilik'
  | 'aidat-nakit'
  | 'proje-etkinlik'
  | 'bagis-yardim'
  | 'kurban-organizasyonu'
  | 'bagis-yonetimi'
  | 'nakdi-yardim'
  | 'ayni-yardim'
  | 'surdurulebilir-yardim'
  | 'kampanya-fonlama'
  | 'web-mobil'
  | 'online-bagis'
  | 'icerik-yonetimi'
  | 'ozel-mobil'
  | 'bagis-portali'
  | 'web-seo'
  | 'muhasebe'
  | 'crm'
  | 'insan-kaynaklari'
  | 'entegrasyonlar'
  | 'verimlilik'
  | 'ayarlar';

export interface NavModuleItem {
  id: ModuleId;
  label: string;
  group: 'genel' | 'uye-operasyon' | 'bagis-yardim' | 'dijital' | 'kurumsal';
  shortDesc: string;
}

export interface MemberRecord {
  id: string;
  fullName: string;
  email: string;
  phone: string;
  memberType: 'Bireysel' | 'Kurumsal' | 'Onursal' | 'Gönüllü';
  branch: string;
  duesStatus: 'Ödendi' | 'Gecikmiş' | 'Bekliyor';
  annualDuesAmount: number;
  currency: CurrencyCode;
  joinedDate: string;
  lastPaymentDate: string;
  votingEligible: boolean;
  tcOrTaxId?: string;
  birthDate?: string;
  nationality?: string;
  profession?: string;
  city?: string;
  district?: string;
  address?: string;
  commission?: string;
  duesPeriod?: 'Yıllık' | 'Aylık Otomatik';
  boardDecisionNo?: string;
  boardDecisionDate?: string;
  referenceMember?: string;
  kvkkConsent?: boolean;
  bylawConsent?: boolean;
  digitalNoticeConsent?: boolean;
}

export interface NewMemberPayload {
  fullName: string;
  email: string;
  phone: string;
  memberType: 'Bireysel' | 'Kurumsal' | 'Onursal' | 'Gönüllü';
  branch: string;
  annualDuesAmount: number;
  currency: CurrencyCode;
  tcOrTaxId: string;
  birthDate: string;
  nationality: string;
  profession: string;
  city: string;
  district: string;
  address: string;
  commission: string;
  duesPeriod: 'Yıllık' | 'Aylık Otomatik';
  collectNow: boolean;
  boardDecisionNo: string;
  boardDecisionDate: string;
  referenceMember: string;
  kvkkConsent: boolean;
  bylawConsent: boolean;
  digitalNoticeConsent: boolean;
}

export interface DonorRecord {
  id: string;
  name: string;
  type: 'Bireysel' | 'Kurumsal' | 'Uluslararası Fon';
  tier: 'Ana Bağışçı' | 'Düzenli' | 'Tek Seferlik';
  totalDonatedTRY: number;
  donationCount: number;
  lastDonationDate: string;
  preferredCampaign: string;
  consentKvkk: boolean;
}

export interface BranchRecord {
  id: string;
  name: string;
  city: string;
  country: string;
  type: 'Genel Merkez' | 'Şube' | 'Temsilcilik' | 'Ülke Ofisi';
  manager: string;
  memberCount: number;
  monthlyBudgetTRY: number;
  status: 'Aktif' | 'Kurulumda';
}

export interface CashflowEntry {
  id: string;
  date: string;
  description: string;
  category: 'Aidat Geliri' | 'Bağış Geliri' | 'Hibe' | 'Nakdi Yardım' | 'Operasyon Gideri';
  direction: 'in' | 'out';
  amount: number;
  currency: CurrencyCode;
  branch: string;
  status: 'Onaylandı' | 'Beklemede';
}

export interface ProjectEventRecord {
  id: string;
  title: string;
  kind: 'Proje' | 'Etkinlik' | 'Genel Kurul';
  branch: string;
  country?: string;
  region?: string;
  lead: string;
  budgetTRY: number;
  spentTRY: number;
  fundingModel?: FundingModel;
  fixedPackageLabel?: string;
  fixedPackageTRY?: number;
  fixedRaisedTRY?: number;
  flexibleRaisedTRY?: number;
  supporters?: number;
  progressPct: number;
  dateRange: string;
  participants: number;
  capacity: number;
  status: 'Devam Ediyor' | 'Planlandı' | 'Tamamlandı';
}

export interface DonationRecord {
  id: string;
  donorName: string;
  campaign: string;
  channel: 'Online POS' | 'Havale / EFT' | 'Mobil Uygulama' | 'Düzenli Talimat';
  restriction: 'Şartsız' | 'Şartlı (Proje Bazlı)';
  fundingMode?: 'Sabit' | 'Esnek';
  country?: string;
  region?: string;
  amount: number;
  currency: CurrencyCode;
  date: string;
  receiptNo: string;
  status: 'Onaylandı' | 'Mutabakat Bekliyor';
}

export interface CashAidRecord {
  id: string;
  beneficiaryName: string;
  householdSize: number;
  aidProgram: 'Eğitim Bursu' | 'Kira & Barınma' | 'Sağlık Desteği' | 'Acil Nakdi Yardım';
  city: string;
  country?: string;
  region?: string;
  amountTRY: number;
  frequency: 'Aylık Düzenli' | 'Tek Seferlik';
  caseworker: string;
  status: 'Ödendi' | 'Onay Bekliyor' | 'İncelemede';
}

export interface InKindInventoryRecord {
  id: string;
  itemName: string;
  warehouse: string;
  country?: string;
  region?: string;
  category: 'Gıda Kolisi' | 'Giyim & Tekstil' | 'Medikal Malzeme' | 'Eğitim Seti';
  stockQty: number;
  unit: string;
  reservedQty: number;
  lotCode: string;
  expiryDate: string;
  status: 'Yeterli' | 'Kritik Stok';
}

export interface SustainableProgramRecord {
  id: string;
  title: string;
  country?: string;
  region: string;
  model: 'Mikro Kredi' | 'Yetim Sponsorluğu' | 'Su Kuyusu & Altyapı' | 'Mesleki Eğitim';
  beneficiaryCount: number;
  monthlyCommitmentTRY: number;
  fundedPct: number;
  status: 'Aktif' | 'Kaynak Aranıyor';
}

export interface CampaignRecord {
  id: string;
  title: string;
  category: string;
  country?: string;
  region?: string;
  fundingModel?: FundingModel;
  fixedPackageLabel?: string;
  fixedPackageTRY?: number;
  fixedRaisedTRY?: number;
  flexibleRaisedTRY?: number;
  targetTRY: number;
  raisedTRY: number;
  supporters: number;
  daysLeft: number;
  isFeatured: boolean;
  status: 'Yayında' | 'Hedef Tamamlandı';
}

export interface ContentArticleRecord {
  id: string;
  title: string;
  channel: 'Web Blog' | 'Faaliyet Raporu' | 'Duyuru' | 'E-Bülten';
  author: string;
  language: 'TR' | 'EN' | 'DE' | 'AR';
  publishedDate: string;
  views: number;
  seoScore: number;
  status: 'Yayında' | 'Taslak';
}

export interface DigitalChannelMetric {
  id: string;
  channelName: string;
  platform: 'Web Portal' | 'iOS & Android' | 'Online Ödeme' | 'SEO Motoru';
  activeUsers: number;
  conversionRatePct: number;
  uptimePct: number;
  primaryFeature: string;
  enabled: boolean;
}

export interface LedgerEntryRecord {
  id: string;
  voucherNo: string;
  date: string;
  accountCode: string;
  accountName: string;
  fundType: 'Kısıtlı Fon' | 'Serbest Fon';
  debitTRY: number;
  creditTRY: number;
  derbisSync: 'Hazır' | 'Kontrol Gerekli';
}

export interface CrmContactRecord {
  id: string;
  contactName: string;
  organization: string;
  stage: 'İlk Temas' | 'Teklif / Protokol' | 'Aktif Partner' | 'Yenileme';
  owner: string;
  estimatedValueTRY: number;
  nextFollowUp: string;
}

export interface HrStaffRecord {
  id: string;
  fullName: string;
  role: string;
  department: string;
  branch: string;
  contractType: 'Tam Zamanlı' | 'Saha Sözleşmeli' | 'Gönüllü Koordinatör';
  leaveBalanceDays: number;
  status: 'Aktif' | 'İzinde';
}

export interface IntegrationItem {
  id: string;
  name: string;
  category: 'Ödeme Altyapısı' | 'Bankacılık & TCMB' | 'Resmi & Mevzuat' | 'İletişim & CRM';
  description: string;
  connected: boolean;
  lastSync: string;
  endpointHint: string;
}

export interface ProductivityTaskRecord {
  id: string;
  title: string;
  workflow: string;
  assignee: string;
  dueDate: string;
  priority: 'Yüksek' | 'Normal';
  completed: boolean;
}

export interface AutomationRule {
  id: string;
  title: string;
  trigger: string;
  actionSummary: string;
  enabled: boolean;
  lastRun: string;
  executionsCount: number;
}

export interface AuditLogEntry {
  id: string;
  timestamp: string;
  actor: string;
  action: string;
  moduleLabel: string;
}

export interface ErpDataset {
  organization: {
    name: string;
    legalTitle: string;
    taxId: string;
    derbisCode: string;
    functionalCurrency: CurrencyCode;
    exchangeRatesFromTRY: Record<CurrencyCode, number>;
  };
  members: MemberRecord[];
  donors: DonorRecord[];
  branches: BranchRecord[];
  cashflow: CashflowEntry[];
  projectsEvents: ProjectEventRecord[];
  donations: DonationRecord[];
  qurbaniRecords?: QurbaniRecord[];
  socialAidTrackings?: SocialAidTrackingRecord[];
  cashAids: CashAidRecord[];
  inKindInventory: InKindInventoryRecord[];
  sustainablePrograms: SustainableProgramRecord[];
  campaigns: CampaignRecord[];
  articles: ContentArticleRecord[];
  digitalChannels: DigitalChannelMetric[];
  ledgerEntries: LedgerEntryRecord[];
  crmContacts: CrmContactRecord[];
  hrStaff: HrStaffRecord[];
  integrations: IntegrationItem[];
  productivityTasks: ProductivityTaskRecord[];
  associations?: AssociationTenant[];
  globalMovements?: GlobalMovementRecord[];
}
