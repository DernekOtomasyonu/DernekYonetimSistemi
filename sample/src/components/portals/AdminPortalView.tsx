import React, { useState } from 'react';
import {
  ArrowDownLeft,
  ArrowRight,
  ArrowUpRight,
  Play,
  Search,
  ShieldCheck,
} from 'lucide-react';
import {
  AdminModuleId,
  AssociationTenant,
  AuditLogEntry,
  AutomationRule,
  CurrencyCode,
  GlobalMovementRecord,
} from '../../types/erp';
import { convertCurrency, filterRecords, formatMoney } from '../../utils/erpLogic';
import { DetailDrawer } from '../DetailDrawer';
import { IosSwitch, SegmentedControl } from '../IosControls';
import { StatusLabel } from '../StatusLabel';
import { TactileButton } from '../TactileButton';

interface AdminPortalViewProps {
  activeModule: AdminModuleId;
  associations: AssociationTenant[];
  movements: GlobalMovementRecord[];
  automations: AutomationRule[];
  auditLog: AuditLogEntry[];
  currency: CurrencyCode;
  rates: Record<CurrencyCode, number>;
  onSelectModule: (id: AdminModuleId) => void;
  onEnterAssociation: (associationId: string) => void;
  onToggleAssociationStatus: (associationId: string) => void;
  onApproveGlobalMovement: (movementId: string) => void;
  onToggleAutomation: (ruleId: string) => void;
  onRunAutomation: (ruleId: string) => void;
}

export const AdminPortalView: React.FC<AdminPortalViewProps> = ({
  activeModule,
  associations,
  movements,
  automations,
  auditLog,
  currency,
  rates,
  onSelectModule,
  onEnterAssociation,
  onToggleAssociationStatus,
  onApproveGlobalMovement,
  onToggleAutomation,
  onRunAutomation,
}) => {
  const [query, setQuery] = useState('');
  const [statusFilter, setStatusFilter] = useState('Tümü');
  const [assocFilter, setAssocFilter] = useState('Tümü');
  const [inspectedAssoc, setInspectedAssoc] = useState<AssociationTenant | null>(null);

  const totalMembers = associations.reduce((s, a) => s + a.memberCount, 0);
  const totalVolumeConverted = convertCurrency(
    associations.reduce((s, a) => s + a.monthlyVolumeTRY, 0),
    'TRY',
    currency,
    rates
  );
  const avgCompliance = associations.length
    ? Math.round(associations.reduce((s, a) => s + a.duesCompliancePct, 0) / associations.length)
    : 0;
  const pendingMovementsCount = movements.filter((m) => m.status === 'Beklemede').length;

  if (activeModule === 'admin-overview') {
    return (
      <div className="space-y-6">
        <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-4">
          <div>
            <p className="text-ui-base font-medium text-[#007AFF] dark:text-[#0A84FF]">
              Süper Yönetici · Tüm Dernekler & Sistem Geneli Denetim
            </p>
            <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
              Platform Yönetim Merkezi
            </h1>
          </div>
          <TactileButton
            variant="soft"
            size="sm"
            onClick={() => onSelectModule('admin-movements')}
          >
            Tüm Dernek Hareketleri ({movements.length})
          </TactileButton>
        </div>

        {/* 4 Global Platform KPIs */}
        <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-3.5">
          <div className="p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08]">
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Kayıtlı Dernek / Vakıf</div>
            <div className="mt-2 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
              {associations.length}
            </div>
            <div className="mt-1 text-ui-base text-[#248A3D] dark:text-[#30D158]">
              {associations.filter((a) => a.status === 'Aktif').length} aktif lisans
            </div>
          </div>

          <div className="p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08]">
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Sistem Geneli Üye</div>
            <div className="mt-2 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
              {totalMembers.toLocaleString('tr-TR')}
            </div>
            <div className="mt-1 text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              Ortalama aidat uyumu %{avgCompliance}
            </div>
          </div>

          <div className="p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08]">
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Aylık Toplam Fon Hacmi</div>
            <div className="mt-2 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
              {formatMoney(totalVolumeConverted, currency)}
            </div>
            <div className="mt-1 text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              Tüm bağlı dernekler toplamı
            </div>
          </div>

          <div className="p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08]">
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Onay Bekleyen İşlem</div>
            <div className="mt-2 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
              {pendingMovementsCount}
            </div>
            <div className="mt-1 text-ui-base text-[#B25000] dark:text-[#FF9F0A]">
              Sistem geneli mutabakat
            </div>
          </div>
        </div>

        {/* Split: Associations Summary + Cross-Association Movements */}
        <div className="grid grid-cols-1 xl:grid-cols-12 gap-6 items-start">
          <section className="xl:col-span-7 rounded-[20px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
            <div className="px-5 py-4 flex items-center justify-between border-b border-black/[0.06] dark:border-white/[0.08]">
              <h2 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                Bağlı Dernek & Vakıflar
              </h2>
              <button
                type="button"
                onClick={() => onSelectModule('admin-associations')}
                className="text-ui-base font-semibold text-[#007AFF] dark:text-[#0A84FF] cursor-pointer"
              >
                Tümü
              </button>
            </div>

            <div className="divide-y divide-black/[0.06] dark:divide-white/[0.08]">
              {associations.map((assoc) => (
                <div
                  key={assoc.id}
                  className="px-5 py-3.5 flex flex-col sm:flex-row sm:items-center justify-between gap-3"
                >
                  <div className="min-w-0">
                    <div className="flex items-center gap-2">
                      <span className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white truncate">
                        {assoc.name}
                      </span>
                    </div>
                    <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D] font-mono-num">
                      DERBİS {assoc.derbisCode} · {assoc.city} · {assoc.memberCount.toLocaleString('tr-TR')} üye
                    </div>
                  </div>
                  <div className="flex items-center gap-2.5 shrink-0">
                    <StatusLabel status={assoc.status} />
                    <TactileButton
                      variant="soft"
                      size="sm"
                      onClick={() => onEnterAssociation(assoc.id)}
                    >
                      <span>Panele Geç</span>
                      <ArrowRight className="w-4 h-4" />
                    </TactileButton>
                  </div>
                </div>
              ))}
            </div>
          </section>

          <section className="xl:col-span-5 rounded-[20px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
            <div className="px-5 py-4 flex items-center justify-between border-b border-black/[0.06] dark:border-white/[0.08]">
              <h2 className="font-display text-ui-md font-bold text-[#1C1C1E] dark:text-white">
                Son Dernekler Arası Hareketler
              </h2>
              <button
                type="button"
                onClick={() => onSelectModule('admin-movements')}
                className="text-ui-base font-semibold text-[#007AFF] dark:text-[#0A84FF] cursor-pointer"
              >
                Defter
              </button>
            </div>
            <div className="divide-y divide-black/[0.06] dark:divide-white/[0.08]">
              {movements.slice(0, 5).map((mov) => (
                <div key={mov.id} className="px-5 py-3.5 flex items-center justify-between gap-3">
                  <div className="flex items-center gap-3 min-w-0">
                    <div
                      className={`w-9 h-9 rounded-[10px] flex items-center justify-center shrink-0 ${
                        mov.direction === 'in'
                          ? 'bg-[#34C759]/12 text-[#248A3D] dark:text-[#30D158]'
                          : 'bg-[#FF3B30]/12 text-[#D70015] dark:text-[#FF453A]'
                      }`}
                    >
                      {mov.direction === 'in' ? (
                        <ArrowDownLeft className="w-4 h-4" />
                      ) : (
                        <ArrowUpRight className="w-4 h-4" />
                      )}
                    </div>
                    <div className="min-w-0">
                      <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white truncate">
                        {mov.description}
                      </div>
                      <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D] truncate">
                        {mov.associationName} · {mov.date}
                      </div>
                    </div>
                  </div>
                  <span className="font-mono-num text-ui-base font-semibold text-[#1C1C1E] dark:text-white shrink-0">
                    {formatMoney(convertCurrency(mov.amountTRY, 'TRY', currency, rates), currency)}
                  </span>
                </div>
              ))}
            </div>
          </section>
        </div>
      </div>
    );
  }

  if (activeModule === 'admin-associations') {
    const filtered = filterRecords(
      associations,
      query,
      statusFilter,
      (a) => [a.name, a.city, a.derbisCode, a.president],
      (a) => a.status
    );

    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Tüm Dernek & Vakıflar
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Platformdaki tüm STK kiracıları, DERBİS sicilleri, lisans planları ve yönetici erişimi
          </p>
        </div>

        <div className="flex flex-col md:flex-row md:items-center justify-between gap-3">
          <div className="relative flex-1 max-w-md">
            <Search className="w-4 h-4 absolute left-3.5 top-1/2 -translate-y-1/2 text-[#8E8E93]" />
            <input
              type="search"
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              placeholder="Dernek adı, DERBİS kodu, şehir veya başkan ara..."
              className="w-full pl-10 pr-4 py-2.5 rounded-[12px] text-ui-base bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.1] text-[#1C1C1E] dark:text-white"
            />
          </div>
          <SegmentedControl
            ariaLabel="Dernek durum filtresi"
            value={statusFilter}
            onChange={setStatusFilter}
            options={[
              { id: 'Tümü', label: 'Tümü' },
              { id: 'Aktif', label: 'Aktif' },
              { id: 'İncelemede', label: 'İncelemede' },
            ]}
          />
        </div>

        <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[780px] text-left border-collapse">
              <thead>
                <tr className="border-b border-black/[0.06] dark:border-white/[0.08] text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                  <th className="py-3.5 px-5 font-medium">Dernek & Başkan</th>
                  <th className="py-3.5 px-3 font-medium">DERBİS & Plan</th>
                  <th className="py-3.5 px-3 font-medium text-right">Üye</th>
                  <th className="py-3.5 px-3 font-medium text-right">Aylık Hacim</th>
                  <th className="py-3.5 px-3 font-medium">Durum</th>
                  <th className="py-3.5 px-5 font-medium text-right">Erişim</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                {filtered.map((assoc) => (
                  <tr key={assoc.id} className="hover:bg-black/[0.02] dark:hover:bg-white/[0.03]">
                    <td className="py-4 px-5">
                      <div className="font-semibold text-[#1C1C1E] dark:text-white">{assoc.name}</div>
                      <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                        {assoc.president} · {assoc.city}
                      </div>
                    </td>
                    <td className="py-4 px-3 text-[#6E6E73] dark:text-[#AEAEB2]">
                      <div className="font-mono-num">{assoc.derbisCode}</div>
                      <div>{assoc.plan}</div>
                    </td>
                    <td className="py-4 px-3 text-right font-mono-num font-semibold text-[#1C1C1E] dark:text-white">
                      {assoc.memberCount.toLocaleString('tr-TR')}
                    </td>
                    <td className="py-4 px-3 text-right font-mono-num font-bold text-[#1C1C1E] dark:text-white">
                      {formatMoney(convertCurrency(assoc.monthlyVolumeTRY, 'TRY', currency, rates), currency)}
                    </td>
                    <td className="py-4 px-3">
                      <StatusLabel status={assoc.status} />
                    </td>
                    <td className="py-4 px-5 text-right">
                      <div className="inline-flex items-center gap-2">
                        <TactileButton
                          variant="secondary"
                          size="sm"
                          onClick={() => setInspectedAssoc(assoc)}
                        >
                          İncele
                        </TactileButton>
                        <TactileButton
                          variant="soft"
                          size="sm"
                          onClick={() => onEnterAssociation(assoc.id)}
                        >
                          Panele Geç
                        </TactileButton>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>

        <DetailDrawer
          open={Boolean(inspectedAssoc)}
          title={inspectedAssoc?.name || ''}
          subtitle={inspectedAssoc ? `DERBİS ${inspectedAssoc.derbisCode} · ${inspectedAssoc.city}` : ''}
          onClose={() => setInspectedAssoc(null)}
        >
          {inspectedAssoc && (
            <div className="space-y-5">
              <div className="rounded-[16px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.07] dark:border-white/[0.08] divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                <div className="px-4 py-3 flex justify-between">
                  <span className="text-[#6E6E73] dark:text-[#98989D]">Dernek Başkanı</span>
                  <span className="font-medium text-[#1C1C1E] dark:text-white">{inspectedAssoc.president}</span>
                </div>
                <div className="px-4 py-3 flex justify-between">
                  <span className="text-[#6E6E73] dark:text-[#98989D]">Şube Sayısı</span>
                  <span className="font-mono-num font-medium text-[#1C1C1E] dark:text-white">
                    {inspectedAssoc.branchCount}
                  </span>
                </div>
                <div className="px-4 py-3 flex justify-between">
                  <span className="text-[#6E6E73] dark:text-[#98989D]">Aidat Uyum Oranı</span>
                  <span className="font-mono-num font-semibold text-[#1C1C1E] dark:text-white">
                    %{inspectedAssoc.duesCompliancePct}
                  </span>
                </div>
                <div className="px-4 py-3 flex justify-between">
                  <span className="text-[#6E6E73] dark:text-[#98989D]">Lisans Planı</span>
                  <span className="font-medium text-[#1C1C1E] dark:text-white">{inspectedAssoc.plan}</span>
                </div>
              </div>

              <div className="space-y-2.5">
                <TactileButton
                  variant="primary"
                  size="lg"
                  className="w-full"
                  onClick={() => {
                    const id = inspectedAssoc.id;
                    setInspectedAssoc(null);
                    onEnterAssociation(id);
                  }}
                >
                  Bu Derneğin ERP Paneline Geç
                </TactileButton>
                <TactileButton
                  variant="secondary"
                  size="md"
                  className="w-full"
                  onClick={() => {
                    onToggleAssociationStatus(inspectedAssoc.id);
                    setInspectedAssoc({
                      ...inspectedAssoc,
                      status: inspectedAssoc.status === 'Aktif' ? 'İncelemede' : 'Aktif',
                    });
                  }}
                >
                  {inspectedAssoc.status === 'Aktif' ? 'İnceleme Moduna Al' : 'Lisansı Aktifleştir'}
                </TactileButton>
              </div>
            </div>
          )}
        </DetailDrawer>
      </div>
    );
  }

  if (activeModule === 'admin-movements') {
    const filteredMovements = movements.filter((m) => {
      if (assocFilter !== 'Tümü' && m.associationId !== assocFilter) return false;
      if (statusFilter !== 'Tümü' && m.status !== statusFilter) return false;
      const q = query.trim().toLocaleLowerCase('tr-TR');
      if (!q) return true;
      return (
        m.description.toLocaleLowerCase('tr-TR').includes(q) ||
        m.associationName.toLocaleLowerCase('tr-TR').includes(q) ||
        m.type.toLocaleLowerCase('tr-TR').includes(q)
      );
    });

    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Tüm Dernek Hareketleri
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Sisteme bağlı tüm dernek ve vakıfların bağış, aidat, hibe ve nakdi yardım hareketleri
          </p>
        </div>

        <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3">
          <div className="flex flex-col sm:flex-row gap-3 flex-1">
            <div className="relative flex-1 max-w-sm">
              <Search className="w-4 h-4 absolute left-3.5 top-1/2 -translate-y-1/2 text-[#8E8E93]" />
              <input
                type="search"
                value={query}
                onChange={(e) => setQuery(e.target.value)}
                placeholder="Hareket, dernek veya tür ara..."
                className="w-full pl-10 pr-4 py-2.5 rounded-[12px] text-ui-base bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.1] text-[#1C1C1E] dark:text-white"
              />
            </div>
            <select
              aria-label="Derneğe göre filtrele"
              value={assocFilter}
              onChange={(e) => setAssocFilter(e.target.value)}
              className="rounded-[12px] px-3.5 py-2.5 text-ui-base bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.1] text-[#1C1C1E] dark:text-white"
            >
              <option value="Tümü">Tüm Dernekler</option>
              {associations.map((a) => (
                <option key={a.id} value={a.id}>
                  {a.name}
                </option>
              ))}
            </select>
          </div>
          <SegmentedControl
            ariaLabel="Hareket durum filtresi"
            value={statusFilter}
            onChange={setStatusFilter}
            options={[
              { id: 'Tümü', label: 'Tümü' },
              { id: 'Onaylandı', label: 'Onaylandı' },
              { id: 'Beklemede', label: 'Beklemede' },
            ]}
          />
        </div>

        <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[780px] text-left border-collapse">
              <thead>
                <tr className="border-b border-black/[0.06] dark:border-white/[0.08] text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                  <th className="py-3.5 px-5 font-medium">Tarih & Açıklama</th>
                  <th className="py-3.5 px-3 font-medium">Dernek / Vakıf</th>
                  <th className="py-3.5 px-3 font-medium">Tür</th>
                  <th className="py-3.5 px-3 font-medium text-right">Tutar</th>
                  <th className="py-3.5 px-3 font-medium">Durum</th>
                  <th className="py-3.5 px-5 font-medium text-right">İşlem</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                {filteredMovements.map((mov) => (
                  <tr key={mov.id} className="hover:bg-black/[0.02] dark:hover:bg-white/[0.03]">
                    <td className="py-4 px-5">
                      <div className="font-semibold text-[#1C1C1E] dark:text-white">{mov.description}</div>
                      <div className="text-ui-base font-mono-num text-[#6E6E73] dark:text-[#98989D]">
                        {mov.id} · {mov.date}
                      </div>
                    </td>
                    <td className="py-4 px-3 text-[#6E6E73] dark:text-[#AEAEB2]">
                      {mov.associationName}
                    </td>
                    <td className="py-4 px-3 text-[#6E6E73] dark:text-[#AEAEB2]">
                      {mov.type}
                    </td>
                    <td
                      className={`py-4 px-3 text-right font-mono-num font-bold ${
                        mov.direction === 'in'
                          ? 'text-[#248A3D] dark:text-[#30D158]'
                          : 'text-[#1C1C1E] dark:text-white'
                      }`}
                    >
                      {mov.direction === 'in' ? '+' : mov.direction === 'out' ? '-' : ''}
                      {formatMoney(convertCurrency(mov.amountTRY, 'TRY', currency, rates), currency)}
                    </td>
                    <td className="py-4 px-3">
                      <StatusLabel status={mov.status} />
                    </td>
                    <td className="py-4 px-5 text-right">
                      {mov.status === 'Beklemede' ? (
                        <TactileButton
                          variant="soft"
                          size="sm"
                          onClick={() => onApproveGlobalMovement(mov.id)}
                        >
                          Onayla
                        </TactileButton>
                      ) : (
                        <span className="text-[#8E8E93]">Kayıtlı</span>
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

  // admin-automation
  return (
    <div className="space-y-5">
      <div>
        <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
          Sistem Geneli Otomasyon & Denetim
        </h1>
        <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
          Tüm dernek kiracıları için çalışan zamanlanmış görevler ve güvenlik denetim kayıtları
        </p>
      </div>

      <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] divide-y divide-black/[0.06] dark:divide-white/[0.08]">
        {automations.map((rule) => (
          <div
            key={rule.id}
            className="px-5 py-4 flex flex-col sm:flex-row sm:items-center justify-between gap-3"
          >
            <div className="space-y-0.5">
              <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white">{rule.title}</div>
              <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                {rule.trigger} · {rule.actionSummary} · Son: {rule.lastRun} ({rule.executionsCount} işlem)
              </div>
            </div>
            <div className="flex items-center gap-3 shrink-0">
              <TactileButton
                variant="soft"
                size="sm"
                disabled={!rule.enabled}
                onClick={() => onRunAutomation(rule.id)}
              >
                <Play className="w-4 h-4" />
                <span>Çalıştır</span>
              </TactileButton>
              <IosSwitch
                checked={rule.enabled}
                onChange={() => onToggleAutomation(rule.id)}
                label={`${rule.title} otomasyonunu aç/kapat`}
              />
            </div>
          </div>
        ))}
      </div>

      <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] p-5 space-y-3">
        <div className="flex items-center gap-2 text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
          <ShieldCheck className="w-5 h-5 text-[#007AFF] dark:text-[#0A84FF]" />
          <span>Sistem Denetim Kayıtları</span>
        </div>
        <div className="divide-y divide-black/[0.06] dark:divide-white/[0.08]">
          {auditLog.slice(0, 6).map((log) => (
            <div key={log.id} className="py-3 flex items-center justify-between gap-4 text-ui-base">
              <div className="min-w-0">
                <div className="font-medium text-[#1C1C1E] dark:text-white truncate">{log.action}</div>
                <div className="text-[#6E6E73] dark:text-[#98989D]">
                  {log.moduleLabel} · {log.actor}
                </div>
              </div>
              <span className="font-mono-num text-[#8E8E93] shrink-0">{log.timestamp}</span>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
};
