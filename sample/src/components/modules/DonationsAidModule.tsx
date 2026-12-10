import React, { useState } from 'react';
import {
  Camera,
  CheckCircle2,
  MapPin,
  PackageCheck,
  Plus,
  Search,
  Send,
  Video,
} from 'lucide-react';
import {
  CurrencyCode,
  DonationRecord,
  ErpDataset,
  ModuleId,
  QurbaniPeriod,
  QurbaniRecord,
  QurbaniType,
} from '../../types/erp';
import {
  calculateCampaignProgress,
  convertCurrency,
  filterByCountry,
  filterRecords,
  formatMoney,
  summarizeFundingSplit,
  summarizeQurbani,
} from '../../utils/erpLogic';
import { DetailDrawer } from '../DetailDrawer';
import { SegmentedControl } from '../IosControls';
import { QurbaniMediaViewer } from '../QurbaniMediaViewer';
import { StatusLabel } from '../StatusLabel';
import { TactileButton } from '../TactileButton';

interface DonationsAidModuleProps {
  activeModule: Extract<
    ModuleId,
    | 'kurban-organizasyonu'
    | 'bagis-yardim'
    | 'bagis-yonetimi'
    | 'nakdi-yardim'
    | 'ayni-yardim'
    | 'surdurulebilir-yardim'
    | 'kampanya-fonlama'
  >;
  data: ErpDataset;
  currency: CurrencyCode;
  onSelectModule: (id: ModuleId) => void;
  onOpenNewDonation: () => void;
  onOpenNewQurbani: () => void;
  onOpenNewCashAid: () => void;
  onApproveCashAid: (aidId: string) => void;
  onDispatchStock: (itemId: string, qty: number) => void;
  onBoostCampaign: (campaignId: string, amountTRY: number, mode: 'Sabit' | 'Esnek') => void;
  onSendQurbaniMedia: (qurbaniId: string) => void;
  onConfirmSocialAid: (trackingId: string) => void;
}

export const DonationsAidModule: React.FC<DonationsAidModuleProps> = ({
  activeModule,
  data,
  currency,
  onSelectModule,
  onOpenNewDonation,
  onOpenNewQurbani,
  onOpenNewCashAid,
  onApproveCashAid,
  onDispatchStock,
  onBoostCampaign,
  onSendQurbaniMedia,
  onConfirmSocialAid,
}) => {
  const [query, setQuery] = useState('');
  const [statusFilter, setStatusFilter] = useState('Tümü');
  const [countryFilter, setCountryFilter] = useState('Tümü');
  const [periodFilter, setPeriodFilter] = useState<'Tümü' | QurbaniPeriod>('Tümü');
  const [typeFilter, setTypeFilter] = useState<'Tümü' | QurbaniType>('Tümü');
  const [aidKindFilter, setAidKindFilter] = useState('Tümü');
  const [flexibleAmounts, setFlexibleAmounts] = useState<Record<string, string>>({});

  const [inspectedDonation, setInspectedDonation] = useState<DonationRecord | null>(null);
  const [inspectedQurbani, setInspectedQurbani] = useState<QurbaniRecord | null>(null);

  const rates = data.organization.exchangeRatesFromTRY;
  const qurbaniList = data.qurbaniRecords || [];
  const socialTrackings = data.socialAidTrackings || [];

  const hubNav = (
    <div className="flex flex-col xl:flex-row xl:items-center justify-between gap-3 pb-1">
      <SegmentedControl
        ariaLabel="Kurban, Bağış ve Sosyal Yardım Alt Modülleri"
        value={activeModule}
        onChange={(id) => {
          setQuery('');
          setStatusFilter('Tümü');
          setCountryFilter('Tümü');
          onSelectModule(id);
        }}
        options={[
          { id: 'kurban-organizasyonu', label: 'Kurban' },
          { id: 'bagis-yardim', label: 'Sosyal Yardım Takibi' },
          { id: 'kampanya-fonlama', label: 'Kitlesel Fonlama' },
          { id: 'bagis-yonetimi', label: 'Makbuzlar' },
          { id: 'nakdi-yardim', label: 'Nakdi' },
          { id: 'ayni-yardim', label: 'Ayni Depo' },
          { id: 'surdurulebilir-yardim', label: 'Sürdürülebilir' },
        ]}
      />
      <div className="flex items-center gap-2 shrink-0">
        {activeModule === 'nakdi-yardim' ? (
          <TactileButton variant="primary" size="sm" onClick={onOpenNewCashAid}>
            <Plus className="w-4 h-4" aria-hidden="true" />
            <span>Yeni Nakdi Yardım</span>
          </TactileButton>
        ) : activeModule === 'kurban-organizasyonu' ? (
          <TactileButton variant="primary" size="sm" onClick={onOpenNewQurbani}>
            <Plus className="w-4 h-4" aria-hidden="true" />
            <span>Yeni Kurban Kaydı</span>
          </TactileButton>
        ) : (
          <TactileButton variant="primary" size="sm" onClick={onOpenNewDonation}>
            <Plus className="w-4 h-4" aria-hidden="true" />
            <span>Bağış Kaydet</span>
          </TactileButton>
        )}
      </div>
    </div>
  );

  if (activeModule === 'kurban-organizasyonu') {
    const summary = summarizeQurbani(qurbaniList);
    const countries = ['Tümü', ...Array.from(new Set(qurbaniList.map((r) => r.country)))];

    const filteredQurbani = filterByCountry(qurbaniList, countryFilter, (r) => r.country).filter(
      (r) => {
        if (periodFilter !== 'Tümü' && r.period !== periodFilter) return false;
        if (typeFilter !== 'Tümü' && r.qurbaniType !== typeFilter) return false;
        const q = query.trim().toLocaleLowerCase('tr-TR');
        if (!q) return true;
        return (
          r.donorName.toLocaleLowerCase('tr-TR').includes(q) ||
          r.country.toLocaleLowerCase('tr-TR').includes(q) ||
          r.region.toLocaleLowerCase('tr-TR').includes(q) ||
          r.qurbaniType.toLocaleLowerCase('tr-TR').includes(q) ||
          r.certificateNo.toLocaleLowerCase('tr-TR').includes(q)
        );
      }
    );

    const activeInspected =
      inspectedQurbani && qurbaniList.find((item) => item.id === inspectedQurbani.id)
        ? qurbaniList.find((item) => item.id === inspectedQurbani.id)!
        : inspectedQurbani;

    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Kurban Organizasyon Yönetimi
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Kurban Bayramı & Yıl İçi dönem takibi, tür ayrımı (Vacip, Adak, Akika, Şükür, Nafile),
            ülke/bölge dağılımı ve bağışçıya video/görsel gönderimi
          </p>
        </div>

        {hubNav}

        {/* Dönem & Medya Özeti KPI Kartları */}
        <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-3.5">
          <div className="p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08]">
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              Kurban Bayramı Hissesi
            </div>
            <div className="mt-1 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
              {summary.bayramShares} Hisse
            </div>
            <div className="mt-1 text-ui-base text-[#007AFF] dark:text-[#409CFF]">
              Bayram dönemi ayrı takip
            </div>
          </div>

          <div className="p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08]">
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              Yıl İçi Kurban Hissesi
            </div>
            <div className="mt-1 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
              {summary.yearRoundShares} Hisse
            </div>
            <div className="mt-1 text-ui-base text-[#248A3D] dark:text-[#30D158]">
              Adak, Akika, Şükür & Nafile
            </div>
          </div>

          <div className="p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08]">
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              Video & Görsel İletimi
            </div>
            <div className="mt-1 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
              {summary.mediaSentCount} / {qurbaniList.length}
            </div>
            <div className="mt-1 text-ui-base text-[#B25000] dark:text-[#FF9F0A]">
              {summary.mediaPendingCount} kayıt gönderim bekliyor
            </div>
          </div>

          <div className="p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08]">
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              Aktif Ülke & Bölge
            </div>
            <div className="mt-1 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
              {summary.countriesCount} Ülke
            </div>
            <div className="mt-1 text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              Türkiye, Afrika, Asya, Ortadoğu
            </div>
          </div>
        </div>

        {/* Dönem, Tür ve Ülke Filtreleri */}
        <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] p-5 space-y-4">
          <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3">
            <div className="space-y-1.5">
              <div className="text-ui-base font-semibold text-[#6E6E73] dark:text-[#98989D]">
                Organizasyon Dönemi
              </div>
              <SegmentedControl
                ariaLabel="Kurban dönemi filtresi"
                value={periodFilter}
                onChange={setPeriodFilter}
                options={[
                  { id: 'Tümü', label: 'Tümü' },
                  { id: 'Kurban Bayramı', label: 'Kurban Bayramı' },
                  { id: 'Yıl İçi Kurban', label: 'Yıl İçi Kurban' },
                ]}
              />
            </div>

            <div className="space-y-1.5">
              <div className="text-ui-base font-semibold text-[#6E6E73] dark:text-[#98989D]">
                Kurban Türü ({Object.entries(summary.byType).map(([k, v]) => `${k}: ${v}`).join(' · ')})
              </div>
              <SegmentedControl
                ariaLabel="Kurban türü filtresi"
                value={typeFilter}
                onChange={setTypeFilter}
                options={[
                  { id: 'Tümü', label: 'Tümü' },
                  { id: 'Vacip', label: 'Vacip' },
                  { id: 'Adak', label: 'Adak' },
                  { id: 'Akika', label: 'Akika' },
                  { id: 'Şükür', label: 'Şükür' },
                  { id: 'Nafile', label: 'Nafile' },
                ]}
              />
            </div>
          </div>

          <div className="flex flex-col md:flex-row md:items-center justify-between gap-3 pt-2 border-t border-black/[0.06] dark:border-white/[0.08]">
            <div className="relative flex-1 max-w-md">
              <Search
                className="w-4 h-4 absolute left-3.5 top-1/2 -translate-y-1/2 text-[#8E8E93]"
                aria-hidden="true"
              />
              <input
                type="search"
                value={query}
                onChange={(e) => setQuery(e.target.value)}
                aria-label="Kurban kaydı ara"
                placeholder="Bağışçı, ülke, bölge veya sertifika no ara..."
                className="w-full pl-10 pr-4 py-2.5 rounded-[12px] text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white focus:outline-none focus:ring-2 focus:ring-[#007AFF]/45"
              />
            </div>

            <div className="flex items-center gap-2.5">
              <label
                htmlFor="qurbani-country-filter"
                className="text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] whitespace-nowrap"
              >
                Ülke / Bölge:
              </label>
              <select
                id="qurbani-country-filter"
                value={countryFilter}
                onChange={(e) => setCountryFilter(e.target.value)}
                className="rounded-[12px] px-3.5 py-2.5 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white font-medium"
              >
                {countries.map((c) => (
                  <option key={c} value={c}>
                    {c === 'Tümü' ? 'Tüm Ülkeler & Bölgeler' : c}
                  </option>
                ))}
              </select>
            </div>
          </div>
        </div>

        {/* Kurban Tablosu */}
        <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[820px] text-left border-collapse">
              <thead>
                <tr className="border-b border-black/[0.06] dark:border-white/[0.08] text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                  <th className="py-3.5 px-5 font-medium">Bağışçı & Sertifika</th>
                  <th className="py-3.5 px-3 font-medium">Dönem & Tür</th>
                  <th className="py-3.5 px-3 font-medium">Ülke & Bölge</th>
                  <th className="py-3.5 px-3 font-medium text-right">Hisse / Tutar</th>
                  <th className="py-3.5 px-3 font-medium">Medya Durumu</th>
                  <th className="py-3.5 px-5 font-medium text-right">Video & Görsel</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                {filteredQurbani.map((rec) => (
                  <tr
                    key={rec.id}
                    className="hover:bg-black/[0.02] dark:hover:bg-white/[0.03] transition-colors"
                  >
                    <td className="py-4 px-5">
                      <div className="font-semibold text-[#1C1C1E] dark:text-white">
                        {rec.donorName}
                      </div>
                      <div className="font-mono-num text-[#6E6E73] dark:text-[#98989D]">
                        {rec.certificateNo} · {rec.slaughterDate}
                      </div>
                    </td>
                    <td className="py-4 px-3">
                      <div className="font-semibold text-[#1C1C1E] dark:text-white">
                        {rec.qurbaniType}
                      </div>
                      <div className="text-[#6E6E73] dark:text-[#98989D]">{rec.period}</div>
                    </td>
                    <td className="py-4 px-3">
                      <div className="font-medium text-[#1C1C1E] dark:text-white flex items-center gap-1.5">
                        <MapPin className="w-4 h-4 text-[#007AFF] shrink-0" />
                        <span>{rec.country}</span>
                      </div>
                      <div className="text-[#6E6E73] dark:text-[#98989D]">{rec.region}</div>
                    </td>
                    <td className="py-4 px-3 text-right font-mono-num">
                      <div className="font-bold text-[#1C1C1E] dark:text-white">
                        {rec.shares} Hisse
                      </div>
                      <div className="text-[#6E6E73] dark:text-[#98989D]">
                        {formatMoney(convertCurrency(rec.amountTRY, 'TRY', currency, rates), currency)}
                      </div>
                    </td>
                    <td className="py-4 px-3">
                      <StatusLabel status={rec.mediaStatus} />
                      <div className="text-[#6E6E73] dark:text-[#98989D] mt-0.5">
                        {rec.mediaPhotoCount > 0
                          ? `${rec.mediaVideoDuration} video · ${rec.mediaPhotoCount} fotoğraf`
                          : 'Kesim bekleniyor'}
                      </div>
                    </td>
                    <td className="py-4 px-5 text-right">
                      <div className="inline-flex items-center gap-2">
                        <TactileButton
                          variant="secondary"
                          size="sm"
                          onClick={() => setInspectedQurbani(rec)}
                        >
                          <Video className="w-4 h-4" />
                          <span>Önizle</span>
                        </TactileButton>
                        {rec.mediaStatus === 'Hazır' && (
                          <TactileButton
                            variant="primary"
                            size="sm"
                            onClick={() => onSendQurbaniMedia(rec.id)}
                          >
                            <Send className="w-4 h-4" />
                            <span>Gönder</span>
                          </TactileButton>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>

        <DetailDrawer
          open={Boolean(activeInspected)}
          title={activeInspected ? `${activeInspected.donorName} — ${activeInspected.qurbaniType}` : ''}
          subtitle={
            activeInspected
              ? `${activeInspected.period} · ${activeInspected.country} (${activeInspected.region})`
              : ''
          }
          onClose={() => setInspectedQurbani(null)}
        >
          {activeInspected && (
            <QurbaniMediaViewer
              record={activeInspected}
              canSend
              onSendMedia={(id) => onSendQurbaniMedia(id)}
            />
          )}
        </DetailDrawer>
      </div>
    );
  }

  if (activeModule === 'bagis-yardim') {
    const countries = ['Tümü', ...Array.from(new Set(socialTrackings.map((t) => t.country)))];
    const filteredTrackings = filterByCountry(socialTrackings, countryFilter, (t) => t.country).filter(
      (t) => {
        if (aidKindFilter !== 'Tümü' && t.aidKind !== aidKindFilter) return false;
        const q = query.trim().toLocaleLowerCase('tr-TR');
        if (!q) return true;
        return (
          t.beneficiaryOrGroup.toLocaleLowerCase('tr-TR').includes(q) ||
          t.programName.toLocaleLowerCase('tr-TR').includes(q) ||
          t.region.toLocaleLowerCase('tr-TR').includes(q) ||
          t.caseworker.toLocaleLowerCase('tr-TR').includes(q)
        );
      }
    );

    const deliveredCount = socialTrackings.filter((t) => t.proofStatus === 'Teslim Edildi').length;

    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Sosyal Yardımlar & Saha Teslimat Takibi
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Nakdi, ayni ve sürdürülebilir yardımlarda hane bazlı tutanak, ülke/bölge ve teslimat takibi
          </p>
        </div>

        {hubNav}

        {/* 3 Yardım Türü Hızlı Geçiş Kartları */}
        <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
          <button
            type="button"
            onClick={() => onSelectModule('nakdi-yardim')}
            className="ios-press-card text-left p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] border border-black/[0.06] dark:border-white/[0.08] cursor-pointer space-y-1.5"
          >
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Nakdi Yardımlar</div>
            <div className="font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
              {formatMoney(
                convertCurrency(
                  data.cashAids.reduce((s, a) => s + a.amountTRY, 0),
                  'TRY',
                  currency,
                  rates
                ),
                currency
              )}
            </div>
            <div className="text-ui-base text-[#007AFF] dark:text-[#409CFF]">
              {data.cashAids.length} aktif hane dosyası →
            </div>
          </button>

          <button
            type="button"
            onClick={() => onSelectModule('ayni-yardim')}
            className="ios-press-card text-left p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] border border-black/[0.06] dark:border-white/[0.08] cursor-pointer space-y-1.5"
          >
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Ayni Yardım & Depo</div>
            <div className="font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
              {data.inKindInventory.reduce((s, i) => s + i.stockQty, 0).toLocaleString('tr-TR')} Birim
            </div>
            <div className="text-ui-base text-[#007AFF] dark:text-[#409CFF]">
              Stok ve saha sevkiyatına git →
            </div>
          </button>

          <button
            type="button"
            onClick={() => onSelectModule('surdurulebilir-yardim')}
            className="ios-press-card text-left p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] border border-black/[0.06] dark:border-white/[0.08] cursor-pointer space-y-1.5"
          >
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              Teslimat Kanıtı Tamamlanan
            </div>
            <div className="font-mono-num text-ui-xl font-bold text-[#248A3D] dark:text-[#30D158]">
              {deliveredCount} / {socialTrackings.length} Dağıtım
            </div>
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              Sürdürülebilir projeleri aç →
            </div>
          </button>
        </div>

        {/* Filtreler */}
        <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] p-5 flex flex-col lg:flex-row lg:items-center justify-between gap-3">
          <div className="flex flex-col sm:flex-row gap-3 flex-1">
            <div className="relative flex-1 max-w-sm">
              <Search className="w-4 h-4 absolute left-3.5 top-1/2 -translate-y-1/2 text-[#8E8E93]" />
              <input
                type="search"
                value={query}
                onChange={(e) => setQuery(e.target.value)}
                placeholder="İhtiyaç sahibi, program, uzman ara..."
                className="w-full pl-10 pr-4 py-2.5 rounded-[12px] text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white"
              />
            </div>
            <select
              aria-label="Ülke filtresi"
              value={countryFilter}
              onChange={(e) => setCountryFilter(e.target.value)}
              className="rounded-[12px] px-3.5 py-2.5 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white font-medium"
            >
              {countries.map((c) => (
                <option key={c} value={c}>
                  {c === 'Tümü' ? 'Tüm Ülkeler' : c}
                </option>
              ))}
            </select>
          </div>
          <SegmentedControl
            ariaLabel="Yardım türü filtresi"
            value={aidKindFilter}
            onChange={setAidKindFilter}
            options={[
              { id: 'Tümü', label: 'Tümü' },
              { id: 'Nakdi Yardım', label: 'Nakdi Yardım' },
              { id: 'Ayni Yardım', label: 'Ayni Yardım' },
              { id: 'Sürdürülebilir', label: 'Sürdürülebilir' },
            ]}
          />
        </div>

        {/* Birleşik Sosyal Yardım Teslimat Takip Tablosu */}
        <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[820px] text-left border-collapse">
              <thead>
                <tr className="border-b border-black/[0.06] dark:border-white/[0.08] text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                  <th className="py-3.5 px-5 font-medium">Yararlanıcı & Program</th>
                  <th className="py-3.5 px-3 font-medium">Ülke & Bölge</th>
                  <th className="py-3.5 px-3 font-medium">Tür & İçerik</th>
                  <th className="py-3.5 px-3 font-medium">Tutanak / Sorumlu</th>
                  <th className="py-3.5 px-3 font-medium">Durum</th>
                  <th className="py-3.5 px-5 font-medium text-right">İşlem</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                {filteredTrackings.map((item) => (
                  <tr
                    key={item.id}
                    className="hover:bg-black/[0.02] dark:hover:bg-white/[0.03] transition-colors"
                  >
                    <td className="py-4 px-5">
                      <div className="font-semibold text-[#1C1C1E] dark:text-white">
                        {item.beneficiaryOrGroup}
                      </div>
                      <div className="text-[#6E6E73] dark:text-[#98989D]">{item.programName}</div>
                    </td>
                    <td className="py-4 px-3">
                      <div className="font-medium text-[#1C1C1E] dark:text-white">{item.country}</div>
                      <div className="text-[#6E6E73] dark:text-[#98989D]">{item.region}</div>
                    </td>
                    <td className="py-4 px-3">
                      <div className="font-medium text-[#1C1C1E] dark:text-white">{item.aidKind}</div>
                      <div className="text-[#6E6E73] dark:text-[#98989D]">
                        {item.quantityOrAmountLabel}
                      </div>
                    </td>
                    <td className="py-4 px-3">
                      <div className="font-mono-num text-[#1C1C1E] dark:text-white">
                        {item.receiptNo}
                      </div>
                      <div className="text-[#6E6E73] dark:text-[#98989D]">
                        {item.caseworker} · {item.deliveredDate}
                      </div>
                    </td>
                    <td className="py-4 px-3">
                      <StatusLabel status={item.proofStatus} />
                    </td>
                    <td className="py-4 px-5 text-right">
                      {item.proofStatus !== 'Teslim Edildi' ? (
                        <TactileButton
                          variant="soft"
                          size="sm"
                          onClick={() => onConfirmSocialAid(item.id)}
                        >
                          <CheckCircle2 className="w-4 h-4" />
                          <span>Teslimatı Onayla</span>
                        </TactileButton>
                      ) : (
                        <span className="inline-flex items-center gap-1.5 text-[#248A3D] dark:text-[#30D158] font-medium">
                          <Camera className="w-4 h-4" />
                          <span>Kanıt Arşivli</span>
                        </span>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      </div>
    );
  }

  if (activeModule === 'bagis-yonetimi') {
    const filteredDonations = filterRecords(
      data.donations,
      query,
      statusFilter,
      (d) => [d.donorName, d.campaign, d.receiptNo, d.channel, d.country || 'Türkiye'],
      (d) => d.status
    );

    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Bağış Yönetimi & Makbuzlar
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Şartlı/şartsız ve sabit/esnek bağış defteri, dijital makbuz numaralandırma
          </p>
        </div>

        {hubNav}

        <div className="flex flex-col md:flex-row md:items-center justify-between gap-3">
          <div className="relative flex-1 max-w-md">
            <Search
              className="w-4 h-4 absolute left-3.5 top-1/2 -translate-y-1/2 text-[#8E8E93]"
              aria-hidden="true"
            />
            <input
              type="search"
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              aria-label="Bağış ara"
              placeholder="Bağışçı, makbuz no veya kampanya ara..."
              className="w-full pl-10 pr-4 py-2.5 rounded-[12px] text-ui-base bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.1] text-[#1C1C1E] dark:text-white focus:outline-none focus:ring-2 focus:ring-[#007AFF]/45"
            />
          </div>
          <SegmentedControl
            ariaLabel="Bağış durum filtresi"
            value={statusFilter}
            onChange={setStatusFilter}
            options={[
              { id: 'Tümü', label: 'Tümü' },
              { id: 'Onaylandı', label: 'Onaylandı' },
              { id: 'Mutabakat Bekliyor', label: 'Mutabakat Bekliyor' },
            ]}
          />
        </div>

        <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
          {filteredDonations.length === 0 ? (
            <div className="p-10 text-center space-y-3">
              <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                Eşleşen bağış kaydı bulunamadı.
              </p>
              <TactileButton
                variant="secondary"
                size="sm"
                onClick={() => {
                  setQuery('');
                  setStatusFilter('Tümü');
                }}
              >
                Filtreyi Temizle
              </TactileButton>
            </div>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full min-w-[760px] text-left border-collapse">
                <thead>
                  <tr className="border-b border-black/[0.06] dark:border-white/[0.08] text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                    <th className="py-3.5 px-5 font-medium">Makbuz & Bağışçı</th>
                    <th className="py-3.5 px-3 font-medium">Kampanya / Fon</th>
                    <th className="py-3.5 px-3 font-medium">Ülke & Fon Tipi</th>
                    <th className="py-3.5 px-3 font-medium text-right">Tutar</th>
                    <th className="py-3.5 px-3 font-medium">Durum</th>
                    <th className="py-3.5 px-5 font-medium text-right">Detay</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                  {filteredDonations.map((don) => (
                    <tr
                      key={don.id}
                      className="hover:bg-black/[0.02] dark:hover:bg-white/[0.03] transition-colors"
                    >
                      <td className="py-4 px-5">
                        <div className="font-semibold text-[#1C1C1E] dark:text-white">
                          {don.donorName}
                        </div>
                        <div className="text-[#6E6E73] dark:text-[#98989D] font-mono-num">
                          {don.receiptNo} · {don.date}
                        </div>
                      </td>
                      <td className="py-4 px-3 text-[#1C1C1E] dark:text-white">{don.campaign}</td>
                      <td className="py-4 px-3 text-[#6E6E73] dark:text-[#AEAEB2]">
                        {don.country || 'Türkiye'} · {don.fundingMode || 'Esnek'} Bağış · {don.channel}
                      </td>
                      <td className="py-4 px-3 text-right font-mono-num font-bold text-[#1C1C1E] dark:text-white">
                        {formatMoney(
                          convertCurrency(don.amount, don.currency, currency, rates),
                          currency
                        )}
                      </td>
                      <td className="py-4 px-3">
                        <StatusLabel status={don.status} />
                      </td>
                      <td className="py-4 px-5 text-right">
                        <TactileButton
                          variant="secondary"
                          size="sm"
                          onClick={() => setInspectedDonation(don)}
                        >
                          Makbuz
                        </TactileButton>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>

        <DetailDrawer
          open={Boolean(inspectedDonation)}
          title={inspectedDonation?.receiptNo || ''}
          subtitle={
            inspectedDonation ? `${inspectedDonation.donorName} · ${inspectedDonation.date}` : ''
          }
          onClose={() => setInspectedDonation(null)}
        >
          {inspectedDonation && (
            <div className="space-y-5">
              <div className="p-4 rounded-[16px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.07] dark:border-white/[0.08] space-y-1">
                <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                  Tahsil Edilen Tutar
                </div>
                <div className="font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
                  {formatMoney(
                    convertCurrency(
                      inspectedDonation.amount,
                      inspectedDonation.currency,
                      currency,
                      rates
                    ),
                    currency
                  )}
                </div>
              </div>
              <div className="rounded-[16px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.07] dark:border-white/[0.08] divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                <div className="px-4 py-3 flex justify-between gap-2">
                  <span className="text-[#6E6E73] dark:text-[#98989D]">Kampanya</span>
                  <span className="font-medium text-[#1C1C1E] dark:text-white text-right">
                    {inspectedDonation.campaign}
                  </span>
                </div>
                <div className="px-4 py-3 flex justify-between gap-2">
                  <span className="text-[#6E6E73] dark:text-[#98989D]">Bağış Modeli</span>
                  <span className="font-medium text-[#1C1C1E] dark:text-white">
                    {inspectedDonation.fundingMode || 'Esnek'} Bağış
                  </span>
                </div>
                <div className="px-4 py-3 flex justify-between gap-2">
                  <span className="text-[#6E6E73] dark:text-[#98989D]">Kısıt Türü</span>
                  <span className="font-medium text-[#1C1C1E] dark:text-white">
                    {inspectedDonation.restriction}
                  </span>
                </div>
                <div className="px-4 py-3 flex justify-between gap-2">
                  <span className="text-[#6E6E73] dark:text-[#98989D]">Kanal</span>
                  <span className="font-medium text-[#1C1C1E] dark:text-white">
                    {inspectedDonation.channel}
                  </span>
                </div>
              </div>
            </div>
          )}
        </DetailDrawer>
      </div>
    );
  }

  if (activeModule === 'nakdi-yardim') {
    const countries = ['Tümü', ...Array.from(new Set(data.cashAids.map((a) => a.country || 'Türkiye')))];
    const filteredAids = filterByCountry(data.cashAids, countryFilter, (a) => a.country).filter(
      (a) =>
        filterRecords(
          [a],
          query,
          statusFilter,
          (x) => [x.beneficiaryName, x.aidProgram, x.city, x.caseworker],
          (x) => x.status
        ).length > 0
    );

    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Nakdi Yardımlar
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Sosyal inceleme dosyaları, burslar, kira desteği ve çok aşamalı ödeme onayları
          </p>
        </div>

        {hubNav}

        <div className="flex flex-col md:flex-row md:items-center justify-between gap-3">
          <div className="relative flex-1 max-w-md">
            <Search className="w-4 h-4 absolute left-3.5 top-1/2 -translate-y-1/2 text-[#8E8E93]" />
            <input
              type="search"
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              placeholder="İhtiyaç sahibi, şehir veya program ara..."
              className="w-full pl-10 pr-4 py-2.5 rounded-[12px] text-ui-base bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.1] text-[#1C1C1E] dark:text-white"
            />
          </div>
          <select
            aria-label="Ülke filtresi"
            value={countryFilter}
            onChange={(e) => setCountryFilter(e.target.value)}
            className="rounded-[12px] px-3.5 py-2.5 text-ui-base bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.1] text-[#1C1C1E] dark:text-white"
          >
            {countries.map((c) => (
              <option key={c} value={c}>
                {c === 'Tümü' ? 'Tüm Ülkeler' : c}
              </option>
            ))}
          </select>
        </div>

        <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[740px] text-left border-collapse">
              <thead>
                <tr className="border-b border-black/[0.06] dark:border-white/[0.08] text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                  <th className="py-3.5 px-5 font-medium">İhtiyaç Sahibi / Hane</th>
                  <th className="py-3.5 px-3 font-medium">Program & Periyot</th>
                  <th className="py-3.5 px-3 font-medium">Saha Uzmanı</th>
                  <th className="py-3.5 px-3 font-medium text-right">Tutar</th>
                  <th className="py-3.5 px-3 font-medium">Durum</th>
                  <th className="py-3.5 px-5 font-medium text-right">İşlem</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                {filteredAids.map((aid) => (
                  <tr
                    key={aid.id}
                    className="hover:bg-black/[0.02] dark:hover:bg-white/[0.03] transition-colors"
                  >
                    <td className="py-4 px-5">
                      <div className="font-semibold text-[#1C1C1E] dark:text-white">
                        {aid.beneficiaryName}
                      </div>
                      <div className="text-[#6E6E73] dark:text-[#98989D]">
                        {aid.country || 'Türkiye'} · {aid.city} · {aid.householdSize} kişilik hane
                      </div>
                    </td>
                    <td className="py-4 px-3 text-[#6E6E73] dark:text-[#AEAEB2]">
                      {aid.aidProgram} · {aid.frequency}
                    </td>
                    <td className="py-4 px-3 text-[#6E6E73] dark:text-[#AEAEB2]">
                      {aid.caseworker}
                    </td>
                    <td className="py-4 px-3 text-right font-mono-num font-bold text-[#1C1C1E] dark:text-white">
                      {formatMoney(convertCurrency(aid.amountTRY, 'TRY', currency, rates), currency)}
                    </td>
                    <td className="py-4 px-3">
                      <StatusLabel status={aid.status} />
                    </td>
                    <td className="py-4 px-5 text-right">
                      {aid.status !== 'Ödendi' ? (
                        <TactileButton
                          variant="soft"
                          size="sm"
                          onClick={() => onApproveCashAid(aid.id)}
                        >
                          Onayla
                        </TactileButton>
                      ) : (
                        <span className="text-[#6E6E73] dark:text-[#98989D]">Tamamlandı</span>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      </div>
    );
  }

  if (activeModule === 'ayni-yardim') {
    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Ayni Yardımlar & Depo Yönetimi
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Lojistik depolar, ülke/bölge koridorları, lot/SKT takibi ve saha sevkiyat çıkışı
          </p>
        </div>

        {hubNav}

        <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[760px] text-left border-collapse">
              <thead>
                <tr className="border-b border-black/[0.06] dark:border-white/[0.08] text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                  <th className="py-3.5 px-5 font-medium">Malzeme & Depo</th>
                  <th className="py-3.5 px-3 font-medium">Lot / SKT</th>
                  <th className="py-3.5 px-3 font-medium text-right">Mevcut Stok</th>
                  <th className="py-3.5 px-3 font-medium text-right">Rezerve</th>
                  <th className="py-3.5 px-3 font-medium">Durum</th>
                  <th className="py-3.5 px-5 font-medium text-right">Sevkiyat</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                {data.inKindInventory.map((item) => (
                  <tr
                    key={item.id}
                    className="hover:bg-black/[0.02] dark:hover:bg-white/[0.03] transition-colors"
                  >
                    <td className="py-4 px-5">
                      <div className="font-semibold text-[#1C1C1E] dark:text-white">
                        {item.itemName}
                      </div>
                      <div className="text-[#6E6E73] dark:text-[#98989D]">
                        {item.warehouse} · {item.country || 'Türkiye'} ({item.region || 'Merkez'})
                      </div>
                    </td>
                    <td className="py-4 px-3 font-mono-num text-[#6E6E73] dark:text-[#AEAEB2]">
                      {item.lotCode} · {item.expiryDate}
                    </td>
                    <td className="py-4 px-3 text-right font-mono-num font-bold text-[#1C1C1E] dark:text-white">
                      {item.stockQty} {item.unit}
                    </td>
                    <td className="py-4 px-3 text-right font-mono-num text-[#6E6E73] dark:text-[#98989D]">
                      {item.reservedQty} {item.unit}
                    </td>
                    <td className="py-4 px-3">
                      <StatusLabel status={item.status} />
                    </td>
                    <td className="py-4 px-5 text-right">
                      <TactileButton
                        variant="secondary"
                        size="sm"
                        disabled={item.stockQty < 10}
                        onClick={() => onDispatchStock(item.id, 10)}
                      >
                        <PackageCheck className="w-4 h-4" aria-hidden="true" />
                        <span>10 {item.unit} Sevk Et</span>
                      </TactileButton>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      </div>
    );
  }

  if (activeModule === 'surdurulebilir-yardim') {
    const countries = ['Tümü', ...Array.from(new Set(data.sustainablePrograms.map((p) => p.country || 'Türkiye')))];
    const filteredProgs = filterByCountry(data.sustainablePrograms, countryFilter, (p) => p.country);

    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Sürdürülebilir Yardımlar
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Ülke ve bölge bazlı mikro üretim, yetim eğitim sponsorluğu ve kalıcı altyapı projeleri
          </p>
        </div>

        {hubNav}

        <div className="flex justify-end">
          <select
            aria-label="Ülke filtresi"
            value={countryFilter}
            onChange={(e) => setCountryFilter(e.target.value)}
            className="rounded-[12px] px-3.5 py-2.5 text-ui-base bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.1] text-[#1C1C1E] dark:text-white"
          >
            {countries.map((c) => (
              <option key={c} value={c}>
                {c === 'Tümü' ? 'Tüm Ülkeler & Bölgeler' : c}
              </option>
            ))}
          </select>
        </div>

        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
          {filteredProgs.map((prog) => (
            <div
              key={prog.id}
              className="p-5 rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] space-y-4"
            >
              <div className="flex items-start justify-between gap-3">
                <div>
                  <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                    {prog.model} · {prog.country || 'Türkiye'} ({prog.region})
                  </div>
                  <h2 className="mt-0.5 font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                    {prog.title}
                  </h2>
                </div>
                <StatusLabel status={prog.status} />
              </div>

              <div className="space-y-1.5">
                <div className="flex justify-between text-ui-base font-mono-num">
                  <span className="text-[#6E6E73] dark:text-[#98989D]">Düzenli Fonlama</span>
                  <span className="font-semibold text-[#1C1C1E] dark:text-white">
                    %{prog.fundedPct}
                  </span>
                </div>
                <div className="w-full h-2 rounded-full bg-[#ECEEF2] dark:bg-[#2C2C2E] overflow-hidden">
                  <div
                    className="h-full rounded-full bg-[#007AFF] dark:bg-[#0A84FF]"
                    style={{ width: `${prog.fundedPct}%` }}
                  />
                </div>
              </div>

              <div className="flex items-center justify-between pt-3 border-t border-black/[0.06] dark:border-white/[0.08] text-ui-base">
                <div>
                  <span className="text-[#6E6E73] dark:text-[#98989D]">Yararlanıcı: </span>
                  <span className="font-mono-num font-bold text-[#1C1C1E] dark:text-white">
                    {prog.beneficiaryCount.toLocaleString('tr-TR')} kişi
                  </span>
                </div>
                <div className="font-mono-num font-semibold text-[#1C1C1E] dark:text-white">
                  Aylık{' '}
                  {formatMoney(
                    convertCurrency(prog.monthlyCommitmentTRY, 'TRY', currency, rates),
                    currency
                  )}
                </div>
              </div>
            </div>
          ))}
        </div>
      </div>
    );
  }

  // kampanya-fonlama (Kitlesel Fonlama + Sabit vs Esnek Bağış Takibi)
  const campCountries = ['Tümü', ...Array.from(new Set(data.campaigns.map((c) => c.country || 'Türkiye')))];
  const filteredCampaigns = filterByCountry(data.campaigns, countryFilter, (c) => c.country);

  const totalFixedTRY = data.campaigns.reduce((s, c) => s + (c.fixedRaisedTRY ?? c.raisedTRY), 0);
  const totalFlexTRY = data.campaigns.reduce((s, c) => s + (c.flexibleRaisedTRY ?? 0), 0);
  const globalSplit = summarizeFundingSplit(totalFixedTRY, totalFlexTRY);

  return (
    <div className="space-y-5">
      <div>
        <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
          Kampanya ve Kitlesel Fonlama
        </h1>
        <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
          Sabit paket bağışları ve esnek tutarlı kitlesel fonlama kampanyalarının ülke bazlı takibi
        </p>
      </div>

      {hubNav}

      {/* Kitlesel Fonlama Sabit vs Esnek Özet Şeridi */}
      <div className="grid grid-cols-1 md:grid-cols-3 gap-3.5">
        <div className="p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08]">
          <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Sabit Paket Bağışları (%{globalSplit.fixedPct})
          </div>
          <div className="mt-1 font-mono-num text-ui-xl font-bold text-[#007AFF] dark:text-[#409CFF]">
            {formatMoney(convertCurrency(globalSplit.fixedRaisedTRY, 'TRY', currency, rates), currency)}
          </div>
        </div>
        <div className="p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08]">
          <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Esnek Tutar Bağışları (%{globalSplit.flexiblePct})
          </div>
          <div className="mt-1 font-mono-num text-ui-xl font-bold text-[#248A3D] dark:text-[#30D158]">
            {formatMoney(convertCurrency(globalSplit.flexibleRaisedTRY, 'TRY', currency, rates), currency)}
          </div>
        </div>
        <div className="p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] flex items-center justify-between gap-3">
          <div>
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Ülke / Bölge</div>
            <select
              aria-label="Kampanya ülke filtresi"
              value={countryFilter}
              onChange={(e) => setCountryFilter(e.target.value)}
              className="mt-1 rounded-[10px] px-3 py-1.5 text-ui-base font-semibold bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white"
            >
              {campCountries.map((c) => (
                <option key={c} value={c}>
                  {c === 'Tümü' ? 'Tüm Ülkeler' : c}
                </option>
              ))}
            </select>
          </div>
        </div>
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-3 gap-5">
        {filteredCampaigns.map((camp) => {
          const pct = calculateCampaignProgress(camp.raisedTRY, camp.targetTRY);
          const split = summarizeFundingSplit(
            camp.fixedRaisedTRY ?? camp.raisedTRY,
            camp.flexibleRaisedTRY ?? 0
          );
          const fixedAmount = camp.fixedPackageTRY || 2500;
          const flexDraft = flexibleAmounts[camp.id] || '1500';

          return (
            <div
              key={camp.id}
              className="p-5 rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] flex flex-col justify-between gap-5"
            >
              <div className="space-y-3">
                <div className="flex items-center justify-between gap-2">
                  <span className="text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D]">
                    {camp.country || 'Türkiye'} · {camp.fundingModel || 'Karma'} Fon
                  </span>
                  <StatusLabel status={camp.status} />
                </div>
                <h2 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                  {camp.title}
                </h2>
                <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                  {camp.region || 'Genel'} · {camp.supporters.toLocaleString('tr-TR')} destekçi
                </div>

                {/* Progress Bar */}
                <div className="w-full h-2.5 rounded-full bg-[#ECEEF2] dark:bg-[#2C2C2E] overflow-hidden">
                  <div
                    className="h-full rounded-full bg-[#007AFF] dark:bg-[#0A84FF] transition-all duration-300"
                    style={{ width: `${pct}%` }}
                  />
                </div>
                <div className="flex justify-between text-ui-base font-mono-num">
                  <span className="font-bold text-[#1C1C1E] dark:text-white">
                    {formatMoney(convertCurrency(camp.raisedTRY, 'TRY', currency, rates), currency)}
                  </span>
                  <span className="text-[#6E6E73] dark:text-[#98989D]">
                    / {formatMoney(convertCurrency(camp.targetTRY, 'TRY', currency, rates), currency)} (%{pct})
                  </span>
                </div>

                {/* Sabit vs Esnek Dağılımı */}
                <div className="p-3.5 rounded-[14px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.06] dark:border-transparent space-y-1.5 text-ui-base">
                  <div className="flex justify-between">
                    <span className="text-[#6E6E73] dark:text-[#98989D]">Sabit Bağış (%{split.fixedPct})</span>
                    <span className="font-mono-num font-semibold text-[#1C1C1E] dark:text-white">
                      {formatMoney(convertCurrency(split.fixedRaisedTRY, 'TRY', currency, rates), currency)}
                    </span>
                  </div>
                  <div className="flex justify-between">
                    <span className="text-[#6E6E73] dark:text-[#98989D]">Esnek Bağış (%{split.flexiblePct})</span>
                    <span className="font-mono-num font-semibold text-[#1C1C1E] dark:text-white">
                      {formatMoney(convertCurrency(split.flexibleRaisedTRY, 'TRY', currency, rates), currency)}
                    </span>
                  </div>
                </div>
              </div>

              {/* Sabit Paket + Esnek Tutar Aksiyonları */}
              <div className="pt-4 border-t border-black/[0.06] dark:border-white/[0.08] space-y-2.5">
                <TactileButton
                  variant="soft"
                  size="sm"
                  className="w-full"
                  onClick={() => onBoostCampaign(camp.id, fixedAmount, 'Sabit')}
                >
                  Sabit Paket: {camp.fixedPackageLabel || `+₺${fixedAmount.toLocaleString('tr-TR')}`}
                </TactileButton>

                {camp.fundingModel !== 'Sabit' && (
                  <div className="flex items-center gap-2">
                    <input
                      type="number"
                      min="100"
                      value={flexDraft}
                      aria-label={`${camp.title} esnek bağış tutarı`}
                      onChange={(e) =>
                        setFlexibleAmounts((prev) => ({ ...prev, [camp.id]: e.target.value }))
                      }
                      className="w-full font-mono-num rounded-[10px] px-3 py-2 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white"
                    />
                    <TactileButton
                      variant="primary"
                      size="sm"
                      onClick={() => {
                        const val = Number(flexDraft) || 0;
                        if (val > 0) onBoostCampaign(camp.id, val, 'Esnek');
                      }}
                    >
                      Esnek Ekle
                    </TactileButton>
                  </div>
                )}
              </div>
            </div>
          );
        })}
      </div>
    </div>
  );
};
