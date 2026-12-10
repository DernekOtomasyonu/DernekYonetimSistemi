import {
  CashflowEntry,
  CurrencyCode,
  MemberRecord,
  QurbaniRecord,
  QurbaniType,
} from '../types/erp';

/**
 * Converts an amount from one currency to another using rates relative to TRY.
 * Rates represent: 1 TRY = rates[currency] units of currency.
 */
export function convertCurrency(
  amount: number,
  fromCurrency: CurrencyCode,
  toCurrency: CurrencyCode,
  ratesFromTRY: Record<CurrencyCode, number>
): number {
  if (!Number.isFinite(amount) || amount === 0) return 0;
  if (fromCurrency === toCurrency) return Math.round(amount * 100) / 100;

  const fromRate = ratesFromTRY[fromCurrency] || 1;
  const toRate = ratesFromTRY[toCurrency] || 1;

  // Convert source -> TRY -> target
  const amountInTRY = amount / fromRate;
  const converted = amountInTRY * toRate;
  return Math.round(converted * 100) / 100;
}

export function formatMoney(amount: number, currency: CurrencyCode): string {
  const symbols: Record<CurrencyCode, string> = {
    TRY: '₺',
    USD: '$',
    EUR: '€',
    GBP: '£',
  };
  const formatted = new Intl.NumberFormat('tr-TR', {
    minimumFractionDigits: 0,
    maximumFractionDigits: 2,
  }).format(amount);
  return `${symbols[currency]}${formatted}`;
}

export interface DuesComplianceSummary {
  totalMembers: number;
  paidCount: number;
  overdueCount: number;
  pendingCount: number;
  compliancePct: number;
  votingEligibleCount: number;
}

export function calculateDuesCompliance(members: MemberRecord[]): DuesComplianceSummary {
  const totalMembers = members.length;
  if (totalMembers === 0) {
    return {
      totalMembers: 0,
      paidCount: 0,
      overdueCount: 0,
      pendingCount: 0,
      compliancePct: 0,
      votingEligibleCount: 0,
    };
  }

  let paidCount = 0;
  let overdueCount = 0;
  let pendingCount = 0;
  let votingEligibleCount = 0;

  for (const m of members) {
    if (m.duesStatus === 'Ödendi') paidCount += 1;
    else if (m.duesStatus === 'Gecikmiş') overdueCount += 1;
    else pendingCount += 1;

    if (m.votingEligible) votingEligibleCount += 1;
  }

  const compliancePct = Math.round((paidCount / totalMembers) * 100);
  return {
    totalMembers,
    paidCount,
    overdueCount,
    pendingCount,
    compliancePct,
    votingEligibleCount,
  };
}

export function calculateCampaignProgress(raised: number, target: number): number {
  if (target <= 0) return 0;
  const raw = Math.round((raised / target) * 100);
  return Math.max(0, Math.min(100, raw));
}

export interface FundingSplitSummary {
  fixedRaisedTRY: number;
  flexibleRaisedTRY: number;
  totalRaisedTRY: number;
  fixedPct: number;
  flexiblePct: number;
}

export function summarizeFundingSplit(
  fixedRaisedTRY: number,
  flexibleRaisedTRY: number
): FundingSplitSummary {
  const fixed = Math.max(0, Number.isFinite(fixedRaisedTRY) ? fixedRaisedTRY : 0);
  const flexible = Math.max(0, Number.isFinite(flexibleRaisedTRY) ? flexibleRaisedTRY : 0);
  const totalRaisedTRY = fixed + flexible;
  if (totalRaisedTRY === 0) {
    return {
      fixedRaisedTRY: 0,
      flexibleRaisedTRY: 0,
      totalRaisedTRY: 0,
      fixedPct: 0,
      flexiblePct: 0,
    };
  }
  const fixedPct = Math.round((fixed / totalRaisedTRY) * 100);
  const flexiblePct = 100 - fixedPct;
  return {
    fixedRaisedTRY: fixed,
    flexibleRaisedTRY: flexible,
    totalRaisedTRY,
    fixedPct,
    flexiblePct,
  };
}

export interface QurbaniSummary {
  totalShares: number;
  bayramShares: number;
  yearRoundShares: number;
  mediaSentCount: number;
  mediaPendingCount: number;
  countriesCount: number;
  byType: Record<QurbaniType, number>;
}

export function summarizeQurbani(records: QurbaniRecord[]): QurbaniSummary {
  const byType: Record<QurbaniType, number> = {
    Vacip: 0,
    Adak: 0,
    Akika: 0,
    Şükür: 0,
    Nafile: 0,
  };
  const countries = new Set<string>();
  let totalShares = 0;
  let bayramShares = 0;
  let yearRoundShares = 0;
  let mediaSentCount = 0;
  let mediaPendingCount = 0;

  for (const r of records) {
    totalShares += r.shares;
    if (r.period === 'Kurban Bayramı') bayramShares += r.shares;
    else yearRoundShares += r.shares;

    byType[r.qurbaniType] = (byType[r.qurbaniType] || 0) + r.shares;
    countries.add(r.country);

    if (r.mediaStatus === 'Gönderildi') mediaSentCount += 1;
    else mediaPendingCount += 1;
  }

  return {
    totalShares,
    bayramShares,
    yearRoundShares,
    mediaSentCount,
    mediaPendingCount,
    countriesCount: countries.size,
    byType,
  };
}

export function filterByCountry<T>(
  items: T[],
  countryFilter: string,
  getCountry: (item: T) => string | undefined
): T[] {
  if (!countryFilter || countryFilter === 'Tümü') return items;
  return items.filter((item) => (getCountry(item) || 'Türkiye') === countryFilter);
}

export function filterRecords<T>(
  items: T[],
  query: string,
  statusFilter: string,
  getSearchFields: (item: T) => string[],
  getStatus?: (item: T) => string
): T[] {
  const normalizedQuery = query.trim().toLocaleLowerCase('tr-TR');
  return items.filter((item) => {
    if (statusFilter !== 'Tümü' && getStatus && getStatus(item) !== statusFilter) {
      return false;
    }
    if (!normalizedQuery) return true;
    return getSearchFields(item).some((field) =>
      field.toLocaleLowerCase('tr-TR').includes(normalizedQuery)
    );
  });
}

export interface CashflowSummary {
  totalIn: number;
  totalOut: number;
  netBalance: number;
}

export function computeCashflowSummary(
  entries: CashflowEntry[],
  targetCurrency: CurrencyCode,
  ratesFromTRY: Record<CurrencyCode, number>
): CashflowSummary {
  let totalIn = 0;
  let totalOut = 0;

  for (const entry of entries) {
    const val = convertCurrency(entry.amount, entry.currency, targetCurrency, ratesFromTRY);
    if (entry.direction === 'in') totalIn += val;
    else totalOut += val;
  }

  return {
    totalIn: Math.round(totalIn * 100) / 100,
    totalOut: Math.round(totalOut * 100) / 100,
    netBalance: Math.round((totalIn - totalOut) * 100) / 100,
  };
}

export interface ValidationResult {
  valid: boolean;
  error?: string;
}

export function validateNewDonation(
  amount: number,
  donorName: string,
  campaign: string
): ValidationResult {
  if (!donorName.trim()) {
    return { valid: false, error: 'Bağışçı adı zorunludur.' };
  }
  if (!campaign.trim()) {
    return { valid: false, error: 'Kampanya veya fon seçimi zorunludur.' };
  }
  if (!Number.isFinite(amount) || amount <= 0) {
    return { valid: false, error: 'Bağış tutarı 0’dan büyük olmalıdır.' };
  }
  return { valid: true };
}

export function validateNewMember(
  fullName: string,
  email: string,
  duesAmount: number
): ValidationResult {
  if (fullName.trim().length < 3) {
    return { valid: false, error: 'Ad Soyad en az 3 karakter olmalıdır.' };
  }
  if (!email.includes('@') || !email.includes('.')) {
    return { valid: false, error: 'Geçerli bir e-posta adresi giriniz.' };
  }
  if (!Number.isFinite(duesAmount) || duesAmount < 0) {
    return { valid: false, error: 'Aidat tutarı negatif olamaz.' };
  }
  return { valid: true };
}

export function validateDetailedMember(payload: {
  fullName: string;
  email: string;
  phone: string;
  tcOrTaxId: string;
  city: string;
  address: string;
  annualDuesAmount: number;
  kvkkConsent: boolean;
  bylawConsent: boolean;
}): ValidationResult {
  const base = validateNewMember(payload.fullName, payload.email, payload.annualDuesAmount);
  if (!base.valid) return base;

  const digits = payload.tcOrTaxId.replace(/\s+/g, '');
  if (!/^\d{10,11}$/.test(digits)) {
    return { valid: false, error: 'T.C. Kimlik No (11 hane) veya Vergi No (10 hane) geçerli olmalıdır.' };
  }
  if (payload.phone.trim().length < 7) {
    return { valid: false, error: 'Geçerli bir telefon numarası giriniz.' };
  }
  if (!payload.city.trim() || !payload.address.trim()) {
    return { valid: false, error: 'DERBİS üye defteri için il ve adres bilgisi zorunludur.' };
  }
  if (!payload.kvkkConsent || !payload.bylawConsent) {
    return { valid: false, error: 'KVKK aydınlatma ve Dernek Tüzüğü onayları zorunludur.' };
  }
  return { valid: true };
}
