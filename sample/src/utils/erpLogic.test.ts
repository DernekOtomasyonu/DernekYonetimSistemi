import test from 'node:test';
import assert from 'node:assert/strict';
import {
  calculateCampaignProgress,
  calculateDuesCompliance,
  computeCashflowSummary,
  convertCurrency,
  filterByCountry,
  filterRecords,
  summarizeFundingSplit,
  summarizeQurbani,
  validateDetailedMember,
  validateNewDonation,
  validateNewMember,
} from './erpLogic';
import { CashflowEntry, CurrencyCode, MemberRecord, QurbaniRecord } from '../types/erp';

const RATES: Record<CurrencyCode, number> = {
  TRY: 1,
  USD: 0.025, // 1 USD = 40 TRY
  EUR: 0.02,  // 1 EUR = 50 TRY
  GBP: 0.02,
};

test('convertCurrency converts accurately across TRY, USD, and EUR', () => {
  assert.equal(convertCurrency(4000, 'TRY', 'USD', RATES), 100);
  assert.equal(convertCurrency(100, 'USD', 'TRY', RATES), 4000);
  assert.equal(convertCurrency(100, 'EUR', 'USD', RATES), 125);
  assert.equal(convertCurrency(250, 'TRY', 'TRY', RATES), 250);
});

test('calculateDuesCompliance computes accurate member counts and percentage', () => {
  const sampleMembers: MemberRecord[] = [
    {
      id: '1',
      fullName: 'Ali Veli',
      email: 'ali@test.org',
      phone: '555',
      memberType: 'Bireysel',
      branch: 'İstanbul',
      duesStatus: 'Ödendi',
      annualDuesAmount: 1000,
      currency: 'TRY',
      joinedDate: '2024-01-01',
      lastPaymentDate: '2026-01-01',
      votingEligible: true,
    },
    {
      id: '2',
      fullName: 'Ayşe Yılmaz',
      email: 'ayse@test.org',
      phone: '555',
      memberType: 'Bireysel',
      branch: 'Ankara',
      duesStatus: 'Gecikmiş',
      annualDuesAmount: 1000,
      currency: 'TRY',
      joinedDate: '2024-01-01',
      lastPaymentDate: '2025-01-01',
      votingEligible: false,
    },
  ];
  const res = calculateDuesCompliance(sampleMembers);
  assert.equal(res.totalMembers, 2);
  assert.equal(res.paidCount, 1);
  assert.equal(res.overdueCount, 1);
  assert.equal(res.compliancePct, 50);
  assert.equal(res.votingEligibleCount, 1);
});

test('calculateCampaignProgress caps between 0 and 100', () => {
  assert.equal(calculateCampaignProgress(500, 1000), 50);
  assert.equal(calculateCampaignProgress(1500, 1000), 100);
  assert.equal(calculateCampaignProgress(100, 0), 0);
});

test('summarizeFundingSplit breaks down fixed vs flexible crowdfunding donations', () => {
  const split = summarizeFundingSplit(75000, 25000);
  assert.equal(split.totalRaisedTRY, 100000);
  assert.equal(split.fixedPct, 75);
  assert.equal(split.flexiblePct, 25);

  const empty = summarizeFundingSplit(0, 0);
  assert.equal(empty.totalRaisedTRY, 0);
  assert.equal(empty.fixedPct, 0);
});

test('summarizeQurbani separates Kurban Bayramı vs Yıl İçi, types, countries, and media status', () => {
  const sampleQurbani: QurbaniRecord[] = [
    {
      id: 'QRB-1',
      donorName: 'Ahmet Selim Karahan',
      donorPhone: '+90 532 000 00 01',
      period: 'Kurban Bayramı',
      qurbaniType: 'Vacip',
      country: 'Tanzanya',
      region: 'Doğu Afrika',
      shares: 2,
      amountTRY: 11000,
      currency: 'TRY',
      slaughterDate: '2026-06-06',
      slaughterStatus: 'Kesim Tamamlandı',
      mediaStatus: 'Gönderildi',
      mediaTitle: 'Tanzanya Kurban Kesim & Dağıtım',
      mediaVideoDuration: '01:24',
      mediaPhotoCount: 6,
      mediaSentAt: '2026-06-07 14:20',
      fieldTeam: 'Darüsselam Ekibi',
      certificateNo: 'KBN-2026-101',
    },
    {
      id: 'QRB-2',
      donorName: 'Zeynep Demirci',
      donorPhone: '+90 533 000 00 02',
      period: 'Yıl İçi Kurban',
      qurbaniType: 'Adak',
      country: 'Bangladeş',
      region: 'Güney Asya',
      shares: 1,
      amountTRY: 5500,
      currency: 'TRY',
      slaughterDate: '2026-12-07',
      slaughterStatus: 'Kesim Tamamlandı',
      mediaStatus: 'Hazır',
      mediaTitle: 'Bangladeş Adak Kesimi',
      mediaVideoDuration: '00:58',
      mediaPhotoCount: 4,
      fieldTeam: 'Dakka Ekibi',
      certificateNo: 'KBN-2026-102',
    },
  ];
  const summary = summarizeQurbani(sampleQurbani);
  assert.equal(summary.totalShares, 3);
  assert.equal(summary.bayramShares, 2);
  assert.equal(summary.yearRoundShares, 1);
  assert.equal(summary.byType.Vacip, 2);
  assert.equal(summary.byType.Adak, 1);
  assert.equal(summary.countriesCount, 2);
  assert.equal(summary.mediaSentCount, 1);
  assert.equal(summary.mediaPendingCount, 1);

  assert.equal(filterByCountry(sampleQurbani, 'Tanzanya', (r) => r.country).length, 1);
  assert.equal(filterByCountry(sampleQurbani, 'Tümü', (r) => r.country).length, 2);
});

test('computeCashflowSummary aggregates multi-currency inflows and outflows', () => {
  const entries: CashflowEntry[] = [
    {
      id: '1',
      date: '2026-12-01',
      description: 'Aidat',
      category: 'Aidat Geliri',
      direction: 'in',
      amount: 100,
      currency: 'USD', // 4000 TRY
      branch: 'Merkez',
      status: 'Onaylandı',
    },
    {
      id: '2',
      date: '2026-12-02',
      description: 'Burs',
      category: 'Nakdi Yardım',
      direction: 'out',
      amount: 1500,
      currency: 'TRY',
      branch: 'Merkez',
      status: 'Onaylandı',
    },
  ];
  const summary = computeCashflowSummary(entries, 'TRY', RATES);
  assert.equal(summary.totalIn, 4000);
  assert.equal(summary.totalOut, 1500);
  assert.equal(summary.netBalance, 2500);
});

test('filterRecords matches Turkish case-insensitive search and status', () => {
  const rows = [
    { name: 'İstanbul Şubesi', status: 'Aktif' },
    { name: 'Ankara Ofisi', status: 'Kurulumda' },
  ];
  const filtered = filterRecords(
    rows,
    'istanbul',
    'Aktif',
    (r) => [r.name],
    (r) => r.status
  );
  assert.equal(filtered.length, 1);
  assert.equal(filtered[0].name, 'İstanbul Şubesi');
});

test('validation rules reject invalid donations and members', () => {
  assert.equal(validateNewDonation(0, 'Ahmet', 'Kış Fonu').valid, false);
  assert.equal(validateNewDonation(500, '', 'Kış Fonu').valid, false);
  assert.equal(validateNewDonation(500, 'Ahmet', 'Kış Fonu').valid, true);

  assert.equal(validateNewMember('Al', 'a@b.com', 100).valid, false);
  assert.equal(validateNewMember('Ali Kaya', 'invalid', 100).valid, false);
  assert.equal(validateNewMember('Ali Kaya', 'ali@dernekotomasyonu.org', 1200).valid, true);

  assert.equal(
    validateDetailedMember({
      fullName: 'Caner Aktaş',
      email: 'caner@dernekotomasyonu.org.tr',
      phone: '+90 532 123 45 67',
      tcOrTaxId: '123',
      city: 'İstanbul',
      address: 'Kadıköy',
      annualDuesAmount: 2400,
      kvkkConsent: true,
      bylawConsent: true,
    }).valid,
    false
  );
  assert.equal(
    validateDetailedMember({
      fullName: 'Caner Aktaş',
      email: 'caner@dernekotomasyonu.org.tr',
      phone: '+90 532 123 45 67',
      tcOrTaxId: '24819044182',
      city: 'İstanbul',
      address: 'Moda Cad. No: 12',
      annualDuesAmount: 2400,
      kvkkConsent: true,
      bylawConsent: true,
    }).valid,
    true
  );
});
