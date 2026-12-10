import React, { useState } from 'react';
import { Calendar, MapPin, Search, Users } from 'lucide-react';
import { CurrencyCode, ErpDataset } from '../../types/erp';
import {
  convertCurrency,
  filterByCountry,
  filterRecords,
  formatMoney,
  summarizeFundingSplit,
} from '../../utils/erpLogic';
import { SegmentedControl } from '../IosControls';
import { StatusLabel } from '../StatusLabel';
import { TactileButton } from '../TactileButton';

interface ProjectsEventsModuleProps {
  data: ErpDataset;
  currency: CurrencyCode;
  onIncrementParticipant: (projectId: string) => void;
  onContributeProject: (projectId: string, amountTRY: number, mode: 'Sabit' | 'Esnek') => void;
}

export const ProjectsEventsModule: React.FC<ProjectsEventsModuleProps> = ({
  data,
  currency,
  onIncrementParticipant,
  onContributeProject,
}) => {
  const [query, setQuery] = useState('');
  const [kindFilter, setKindFilter] = useState('Tümü');
  const [countryFilter, setCountryFilter] = useState('Tümü');
  const [flexAmounts, setFlexAmounts] = useState<Record<string, string>>({});
  const rates = data.organization.exchangeRatesFromTRY;

  const countries = [
    'Tümü',
    ...Array.from(new Set(data.projectsEvents.map((p) => p.country || 'Türkiye'))),
  ];

  const byCountry = filterByCountry(data.projectsEvents, countryFilter, (p) => p.country);
  const filtered = filterRecords(
    byCountry,
    query,
    kindFilter,
    (p) => [p.title, p.branch, p.lead, p.country || 'Türkiye', p.region || ''],
    (p) => p.kind
  );

  return (
    <div className="space-y-5">
      <div>
        <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
          Proje & Etkinlik Yönetimi
        </h1>
        <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
          Ülke/bölge projeleri, sabit ve esnek bağış fonlaması, Genel Kurul ve etkinlik kapasitesi
        </p>
      </div>

      <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3">
        <div className="flex flex-col sm:flex-row gap-3 flex-1">
          <div className="relative flex-1 max-w-md">
            <Search
              className="w-4 h-4 absolute left-3.5 top-1/2 -translate-y-1/2 text-[#8E8E93]"
              aria-hidden="true"
            />
            <input
              type="search"
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              aria-label="Proje veya etkinlik ara"
              placeholder="Proje, ülke, şube veya koordinatör ara..."
              className="w-full pl-10 pr-4 py-2.5 rounded-[12px] text-ui-base bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.1] text-[#1C1C1E] dark:text-white focus:outline-none focus:ring-2 focus:ring-[#007AFF]/45"
            />
          </div>
          <select
            aria-label="Proje ülke filtresi"
            value={countryFilter}
            onChange={(e) => setCountryFilter(e.target.value)}
            className="rounded-[12px] px-3.5 py-2.5 text-ui-base bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.1] text-[#1C1C1E] dark:text-white font-medium"
          >
            {countries.map((c) => (
              <option key={c} value={c}>
                {c === 'Tümü' ? 'Tüm Ülkeler & Bölgeler' : c}
              </option>
            ))}
          </select>
        </div>

        <SegmentedControl
          ariaLabel="Proje türü filtresi"
          value={kindFilter}
          onChange={setKindFilter}
          options={[
            { id: 'Tümü', label: 'Tümü' },
            { id: 'Proje', label: 'Proje' },
            { id: 'Etkinlik', label: 'Etkinlik' },
            { id: 'Genel Kurul', label: 'Genel Kurul' },
          ]}
        />
      </div>

      {filtered.length === 0 ? (
        <div className="p-10 text-center rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] space-y-3">
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Kriterlere uygun proje veya etkinlik bulunamadı.
          </p>
          <TactileButton
            variant="secondary"
            size="sm"
            onClick={() => {
              setQuery('');
              setKindFilter('Tümü');
              setCountryFilter('Tümü');
            }}
          >
            Filtreyi Temizle
          </TactileButton>
        </div>
      ) : (
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-5">
          {filtered.map((item) => {
            const budgetConv = convertCurrency(item.budgetTRY, 'TRY', currency, rates);
            const spentConv = convertCurrency(item.spentTRY, 'TRY', currency, rates);
            const split = summarizeFundingSplit(
              item.fixedRaisedTRY ?? item.spentTRY,
              item.flexibleRaisedTRY ?? 0
            );
            const fixedUnitTRY = item.fixedPackageTRY || 2500;
            const flexDraft = flexAmounts[item.id] || '2000';

            return (
              <div
                key={item.id}
                className="p-5 rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] space-y-4"
              >
                <div className="flex items-start justify-between gap-3">
                  <div className="space-y-1">
                    <div className="flex flex-wrap items-center gap-2 text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                      <span className="inline-flex items-center gap-1 font-medium text-[#007AFF] dark:text-[#409CFF]">
                        <MapPin className="w-4 h-4 shrink-0" />
                        {item.country || 'Türkiye'} · {item.region || item.branch}
                      </span>
                      <span>·</span>
                      <span>{item.fundingModel || 'Karma'} Fonlama</span>
                    </div>
                    <h2 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                      {item.title}
                    </h2>
                  </div>
                  <StatusLabel status={item.status} />
                </div>

                {/* Progress */}
                <div className="space-y-1.5">
                  <div className="flex justify-between text-ui-base font-mono-num">
                    <span className="text-[#6E6E73] dark:text-[#98989D]">Toplanan / Hedef</span>
                    <span className="font-bold text-[#1C1C1E] dark:text-white">
                      {formatMoney(spentConv, currency)} / {formatMoney(budgetConv, currency)} (%{item.progressPct})
                    </span>
                  </div>
                  <div className="w-full h-2 rounded-full bg-[#ECEEF2] dark:bg-[#2C2C2E] overflow-hidden">
                    <div
                      className="h-full rounded-full bg-[#007AFF] dark:bg-[#0A84FF]"
                      style={{ width: `${item.progressPct}%` }}
                    />
                  </div>
                </div>

                {/* Sabit & Esnek Bağış Ayrımı */}
                <div className="p-3.5 rounded-[14px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.06] dark:border-transparent grid grid-cols-1 sm:grid-cols-2 gap-3 text-ui-base">
                  <div>
                    <div className="text-[#6E6E73] dark:text-[#98989D]">
                      Sabit Bağış (%{split.fixedPct})
                    </div>
                    <div className="font-mono-num font-bold text-[#1C1C1E] dark:text-white">
                      {formatMoney(
                        convertCurrency(split.fixedRaisedTRY, 'TRY', currency, rates),
                        currency
                      )}
                    </div>
                  </div>
                  <div>
                    <div className="text-[#6E6E73] dark:text-[#98989D]">
                      Esnek Bağış (%{split.flexiblePct})
                    </div>
                    <div className="font-mono-num font-bold text-[#1C1C1E] dark:text-white">
                      {formatMoney(
                        convertCurrency(split.flexibleRaisedTRY, 'TRY', currency, rates),
                        currency
                      )}
                    </div>
                  </div>
                </div>

                {/* Sabit & Esnek Bağış Ekleme */}
                <div className="space-y-2.5 pt-2 border-t border-black/[0.06] dark:border-white/[0.08]">
                  <div className="flex flex-col sm:flex-row items-stretch sm:items-center gap-2">
                    <TactileButton
                      variant="soft"
                      size="sm"
                      onClick={() => onContributeProject(item.id, fixedUnitTRY, 'Sabit')}
                    >
                      + {item.fixedPackageLabel || `Sabit Paket (${formatMoney(fixedUnitTRY, 'TRY')})`}
                    </TactileButton>

                    {item.fundingModel !== 'Sabit' && (
                      <div className="flex items-center gap-2 flex-1">
                        <input
                          type="number"
                          min="100"
                          value={flexDraft}
                          aria-label={`${item.title} esnek bağış tutarı`}
                          onChange={(e) =>
                            setFlexAmounts((prev) => ({ ...prev, [item.id]: e.target.value }))
                          }
                          className="w-full font-mono-num rounded-[10px] px-3 py-2 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white"
                        />
                        <TactileButton
                          variant="primary"
                          size="sm"
                          onClick={() => {
                            const val = Number(flexDraft) || 0;
                            if (val > 0) onContributeProject(item.id, val, 'Esnek');
                          }}
                        >
                          Esnek Bağış
                        </TactileButton>
                      </div>
                    )}
                  </div>

                  <div className="flex flex-wrap items-center justify-between gap-3 pt-2 text-ui-base text-[#6E6E73] dark:text-[#AEAEB2]">
                    <span className="inline-flex items-center gap-1.5">
                      <Calendar className="w-4 h-4 shrink-0" aria-hidden="true" />
                      <span>
                        {item.dateRange} · {item.lead}
                      </span>
                    </span>
                    <div className="flex items-center gap-2.5">
                      <span className="inline-flex items-center gap-1.5 font-mono-num font-semibold text-[#1C1C1E] dark:text-white">
                        <Users className="w-4 h-4 shrink-0" aria-hidden="true" />
                        {item.participants}/{item.capacity}
                      </span>
                      {item.participants < item.capacity && (
                        <TactileButton
                          variant="secondary"
                          size="sm"
                          onClick={() => onIncrementParticipant(item.id)}
                        >
                          Katılımcı Ekle
                        </TactileButton>
                      )}
                    </div>
                  </div>
                </div>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
};
