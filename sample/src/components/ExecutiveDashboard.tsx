import React, { useState } from 'react';
import {
  ArrowDownLeft,
  ArrowUpRight,
  CheckCircle2,
  ChevronRight,
  Play,
  UserPlus,
  Zap,
} from 'lucide-react';
import {
  AutomationRule,
  CashflowEntry,
  CurrencyCode,
  ErpDataset,
  ModuleId,
} from '../types/erp';
import {
  calculateCampaignProgress,
  calculateDuesCompliance,
  computeCashflowSummary,
  convertCurrency,
  formatMoney,
} from '../utils/erpLogic';
import { DetailDrawer } from './DetailDrawer';
import { IosSwitch } from './IosControls';
import { StatusLabel } from './StatusLabel';
import { TactileButton } from './TactileButton';

interface ExecutiveDashboardProps {
  data: ErpDataset;
  currency: CurrencyCode;
  automations: AutomationRule[];
  onToggleAutomation: (id: string) => void;
  onRunAutomation: (id: string) => void;
  onSelectModule: (id: ModuleId) => void;
  onOpenNewMember: () => void;
  onOpenNewDonation: () => void;
  onApproveCashflow: (id: string) => void;
  onApproveCashAid: (id: string) => void;
  onCollectDues: (memberId: string) => void;
}

export const ExecutiveDashboard: React.FC<ExecutiveDashboardProps> = ({
  data,
  currency,
  automations,
  onToggleAutomation,
  onRunAutomation,
  onSelectModule,
  onOpenNewMember,
  onOpenNewDonation,
  onApproveCashflow,
  onApproveCashAid,
  onCollectDues,
}) => {
  const [inspectedCashflow, setInspectedCashflow] = useState<CashflowEntry | null>(null);
  const rates = data.organization.exchangeRatesFromTRY;
  const duesStats = calculateDuesCompliance(data.members);
  const cashflowStats = computeCashflowSummary(data.cashflow, currency, rates);

  const totalDonationsConverted = data.donations.reduce(
    (sum, d) => sum + convertCurrency(d.amount, d.currency, currency, rates),
    0
  );

  const totalBranchMembers = data.branches.reduce((sum, b) => sum + b.memberCount, 0);

  const pendingCashAids = data.cashAids.filter((a) => a.status !== 'Ödendi');
  const overdueMembers = data.members.filter((m) => m.duesStatus === 'Gecikmiş');
  const pendingCashflows = data.cashflow.filter((c) => c.status === 'Beklemede');
  const criticalStocks = data.inKindInventory.filter((i) => i.status === 'Kritik Stok');

  const pendingActionCount =
    pendingCashAids.length +
    overdueMembers.length +
    pendingCashflows.length +
    criticalStocks.length;

  return (
    <div className="space-y-6">
      {/* Clean Apple Large Title Header */}
      <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-4">
        <div className="space-y-0.5">
          <p className="text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D]">
            {data.organization.name} · DERBİS {data.organization.derbisCode}
          </p>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white leading-tight">
            Genel Bakış
          </h1>
        </div>
        <div className="flex items-center gap-2.5 shrink-0">
          <TactileButton variant="secondary" size="sm" onClick={onOpenNewMember}>
            <UserPlus className="w-4 h-4" aria-hidden="true" />
            <span>Yeni Üye Kaydı</span>
          </TactileButton>
          <TactileButton variant="soft" size="sm" onClick={onOpenNewDonation}>
            Yeni Bağış
          </TactileButton>
        </div>
      </div>

      {/* 4 High-Signal Metric Tiles */}
      <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-3.5">
        <button
          type="button"
          onClick={() => onSelectModule('aidat-nakit')}
          className="ios-press-card text-left p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] cursor-pointer"
        >
          <div className="flex items-center justify-between">
            <span className="text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D]">
              Net Fon Bakiyesi
            </span>
            <ChevronRight className="w-4 h-4 text-[#C7C7CC] dark:text-[#48484A]" />
          </div>
          <div className="mt-2 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
            {formatMoney(cashflowStats.netBalance, currency)}
          </div>
          <div className="mt-1 text-ui-base text-[#248A3D] dark:text-[#30D158] font-mono-num">
            Giriş {formatMoney(cashflowStats.totalIn, currency)}
          </div>
        </button>

        <button
          type="button"
          onClick={() => onSelectModule('uye-aidat')}
          className="ios-press-card text-left p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] cursor-pointer"
        >
          <div className="flex items-center justify-between">
            <span className="text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D]">
              Kayıtlı Üye & Aidat Uyumu
            </span>
            <ChevronRight className="w-4 h-4 text-[#C7C7CC] dark:text-[#48484A]" />
          </div>
          <div className="mt-2 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
            {totalBranchMembers.toLocaleString('tr-TR')}
          </div>
          <div className="mt-1 text-ui-base text-[#6E6E73] dark:text-[#98989D] font-mono-num">
            Tahsilat %{duesStats.compliancePct} · {duesStats.overdueCount} gecikmiş
          </div>
        </button>

        <button
          type="button"
          onClick={() => onSelectModule('bagis-yonetimi')}
          className="ios-press-card text-left p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] cursor-pointer"
        >
          <div className="flex items-center justify-between">
            <span className="text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D]">
              Dönem Bağış Hacmi
            </span>
            <ChevronRight className="w-4 h-4 text-[#C7C7CC] dark:text-[#48484A]" />
          </div>
          <div className="mt-2 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
            {formatMoney(totalDonationsConverted, currency)}
          </div>
          <div className="mt-1 text-ui-base text-[#6E6E73] dark:text-[#98989D] font-mono-num">
            {data.donations.length} onaylı makbuz
          </div>
        </button>

        <button
          type="button"
          onClick={() => onSelectModule('nakdi-yardim')}
          className="ios-press-card text-left p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] cursor-pointer"
        >
          <div className="flex items-center justify-between">
            <span className="text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D]">
              Bekleyen Onay & İşlem
            </span>
            <ChevronRight className="w-4 h-4 text-[#C7C7CC] dark:text-[#48484A]" />
          </div>
          <div className="mt-2 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
            {pendingActionCount}
          </div>
          <div className="mt-1 text-ui-base text-[#B25000] dark:text-[#FF9F0A] font-mono-num">
            {pendingCashAids.length} yardım · {criticalStocks.length} kritik stok
          </div>
        </button>
      </div>

      {/* Main Split: Action Queue & Campaigns (Left) + Cashflow & Compact Automations (Right) */}
      <div className="grid grid-cols-1 xl:grid-cols-12 gap-6 items-start">
        <div className="xl:col-span-7 space-y-6">
          {/* Actionable Queue: Only real items needing decision */}
          <section className="rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
            <div className="px-5 py-4 flex items-center justify-between border-b border-black/[0.06] dark:border-white/[0.08]">
              <div>
                <h2 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                  Onay & Aksiyon Bekleyenler
                </h2>
                <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                  Tek tıkla tamamlanabilecek bekleyen yardım, aidat ve mutabakatlar
                </p>
              </div>
              <span className="font-mono-num text-ui-base font-semibold text-[#6E6E73] dark:text-[#98989D] shrink-0">
                {pendingActionCount} kayıt
              </span>
            </div>

            {pendingActionCount === 0 ? (
              <div className="px-5 py-8 flex items-center justify-center gap-2 text-ui-base text-[#248A3D] dark:text-[#30D158]">
                <CheckCircle2 className="w-5 h-5" />
                <span>Tüm bekleyen onaylar ve kritik işlemler tamamlandı.</span>
              </div>
            ) : (
              <div className="divide-y divide-black/[0.06] dark:divide-white/[0.08]">
                {pendingCashAids.slice(0, 2).map((aid) => (
                  <div
                    key={aid.id}
                    className="px-5 py-3.5 flex items-center justify-between gap-4"
                  >
                    <div className="min-w-0">
                      <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white truncate">
                        {aid.beneficiaryName}
                      </div>
                      <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                        {aid.aidProgram} · {formatMoney(convertCurrency(aid.amountTRY, 'TRY', currency, rates), currency)}
                      </div>
                    </div>
                    <TactileButton
                      variant="soft"
                      size="sm"
                      onClick={() => onApproveCashAid(aid.id)}
                    >
                      Ödemeyi Onayla
                    </TactileButton>
                  </div>
                ))}

                {overdueMembers.slice(0, 2).map((member) => (
                  <div
                    key={member.id}
                    className="px-5 py-3.5 flex items-center justify-between gap-4"
                  >
                    <div className="min-w-0">
                      <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white truncate">
                        {member.fullName}
                      </div>
                      <div className="text-ui-base text-[#D70015] dark:text-[#FF453A]">
                        Geciken Aidat · {formatMoney(convertCurrency(member.annualDuesAmount, member.currency, currency, rates), currency)}
                      </div>
                    </div>
                    <TactileButton
                      variant="soft"
                      size="sm"
                      onClick={() => onCollectDues(member.id)}
                    >
                      Aidatı Tahsil Et
                    </TactileButton>
                  </div>
                ))}

                {pendingCashflows.slice(0, 1).map((cf) => (
                  <div
                    key={cf.id}
                    className="px-5 py-3.5 flex items-center justify-between gap-4"
                  >
                    <div className="min-w-0">
                      <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white truncate">
                        {cf.description}
                      </div>
                      <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                        Muhasebe Onayı Bekliyor · {formatMoney(convertCurrency(cf.amount, cf.currency, currency, rates), currency)}
                      </div>
                    </div>
                    <TactileButton
                      variant="soft"
                      size="sm"
                      onClick={() => onApproveCashflow(cf.id)}
                    >
                      Onayla
                    </TactileButton>
                  </div>
                ))}

                {criticalStocks.slice(0, 1).map((item) => (
                  <div
                    key={item.id}
                    className="px-5 py-3.5 flex items-center justify-between gap-4"
                  >
                    <div className="min-w-0">
                      <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white truncate">
                        {item.itemName}
                      </div>
                      <div className="text-ui-base text-[#B25000] dark:text-[#FF9F0A]">
                        Kritik Depo Stoğu · {item.stockQty} {item.unit} kaldı
                      </div>
                    </div>
                    <TactileButton
                      variant="secondary"
                      size="sm"
                      onClick={() => onSelectModule('ayni-yardim')}
                    >
                      Depoyu Aç
                    </TactileButton>
                  </div>
                ))}
              </div>
            )}
          </section>

          {/* Active Campaigns */}
          <section className="rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] p-5 space-y-4">
            <div className="flex items-center justify-between">
              <h2 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                Kampanya & Fon Hedefleri
              </h2>
              <button
                type="button"
                onClick={() => onSelectModule('kampanya-fonlama')}
                className="text-ui-base font-semibold text-[#007AFF] dark:text-[#0A84FF] hover:opacity-80 cursor-pointer"
              >
                Tümü
              </button>
            </div>

            <div className="divide-y divide-black/[0.06] dark:divide-white/[0.08]">
              {data.campaigns.map((camp) => {
                const pct = calculateCampaignProgress(camp.raisedTRY, camp.targetTRY);
                const raisedConv = convertCurrency(camp.raisedTRY, 'TRY', currency, rates);
                const targetConv = convertCurrency(camp.targetTRY, 'TRY', currency, rates);
                return (
                  <div key={camp.id} className="py-3.5 first:pt-0 last:pb-0 space-y-2">
                    <div className="flex items-center justify-between gap-2">
                      <div>
                        <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white">
                          {camp.title}
                        </div>
                        <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                          {camp.category} · {camp.supporters.toLocaleString('tr-TR')} destekçi
                        </div>
                      </div>
                      <StatusLabel status={camp.status} />
                    </div>
                    <div className="w-full h-2 rounded-full bg-[#ECEEF2] dark:bg-[#2C2C2E] overflow-hidden">
                      <div
                        className="h-full rounded-full bg-[#007AFF] dark:bg-[#0A84FF] transition-all duration-300"
                        style={{ width: `${pct}%` }}
                      />
                    </div>
                    <div className="flex items-center justify-between text-ui-base font-mono-num">
                      <span className="font-semibold text-[#1C1C1E] dark:text-white">
                        {formatMoney(raisedConv, currency)}
                      </span>
                      <span className="text-[#6E6E73] dark:text-[#98989D]">
                        Hedef {formatMoney(targetConv, currency)} (%{pct})
                      </span>
                    </div>
                  </div>
                );
              })}
            </div>
          </section>
        </div>

        {/* Right Column: Cashflow Feed + Compact Automation Summary */}
        <div className="xl:col-span-5 space-y-6">
          {/* Interactive Cashflow Feed */}
          <section className="rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
            <div className="px-5 py-3.5 flex items-center justify-between border-b border-black/[0.06] dark:border-white/[0.08]">
              <h2 className="font-display text-ui-md font-bold text-[#1C1C1E] dark:text-white">
                Son Nakit Hareketleri
              </h2>
              <button
                type="button"
                onClick={() => onSelectModule('aidat-nakit')}
                className="text-ui-base font-semibold text-[#007AFF] dark:text-[#0A84FF] hover:opacity-80 cursor-pointer"
              >
                Defteri Aç
              </button>
            </div>
            <div className="divide-y divide-black/[0.06] dark:divide-white/[0.08]">
              {data.cashflow.slice(0, 5).map((entry) => {
                const converted = convertCurrency(entry.amount, entry.currency, currency, rates);
                return (
                  <button
                    key={entry.id}
                    type="button"
                    onClick={() => setInspectedCashflow(entry)}
                    className="w-full px-5 py-3.5 flex items-center justify-between gap-3 text-left hover:bg-black/[0.02] dark:hover:bg-white/[0.03] transition-colors cursor-pointer"
                  >
                    <div className="flex items-center gap-3 min-w-0">
                      <div
                        className={`w-9 h-9 rounded-[10px] flex items-center justify-center shrink-0 ${
                          entry.direction === 'in'
                            ? 'bg-[#34C759]/12 text-[#248A3D] dark:text-[#30D158]'
                            : 'bg-[#FF3B30]/12 text-[#D70015] dark:text-[#FF453A]'
                        }`}
                      >
                        {entry.direction === 'in' ? (
                          <ArrowDownLeft className="w-4 h-4" />
                        ) : (
                          <ArrowUpRight className="w-4 h-4" />
                        )}
                      </div>
                      <div className="min-w-0">
                        <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white truncate">
                          {entry.description}
                        </div>
                        <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                          {entry.category} · {entry.date}
                        </div>
                      </div>
                    </div>
                    <div className="flex items-center gap-1.5 shrink-0">
                      <span
                        className={`font-mono-num text-ui-base font-semibold ${
                          entry.direction === 'in'
                            ? 'text-[#248A3D] dark:text-[#30D158]'
                            : 'text-[#1C1C1E] dark:text-white'
                        }`}
                      >
                        {entry.direction === 'in' ? '+' : '-'}
                        {formatMoney(converted, currency)}
                      </span>
                      <ChevronRight className="w-4 h-4 text-[#C7C7CC] dark:text-[#48484A]" />
                    </div>
                  </button>
                );
              })}
            </div>
          </section>

          {/* Compact Automation Status Card */}
          <section className="rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
            <div className="px-5 py-3.5 flex items-center justify-between border-b border-black/[0.06] dark:border-white/[0.08]">
              <div className="flex items-center gap-2">
                <Zap className="w-4 h-4 text-[#007AFF] dark:text-[#0A84FF]" />
                <h2 className="font-display text-ui-md font-bold text-[#1C1C1E] dark:text-white">
                  Otomatik İş Akışları
                </h2>
              </div>
              <button
                type="button"
                onClick={() => onSelectModule('verimlilik')}
                className="text-ui-base font-semibold text-[#007AFF] dark:text-[#0A84FF] hover:opacity-80 cursor-pointer"
              >
                Yönet
              </button>
            </div>

            <div className="divide-y divide-black/[0.06] dark:divide-white/[0.08]">
              {automations.map((rule) => (
                <div
                  key={rule.id}
                  className="px-5 py-3.5 flex items-center justify-between gap-3"
                >
                  <div className="min-w-0">
                    <div className="text-ui-base font-medium text-[#1C1C1E] dark:text-white truncate">
                      {rule.title}
                    </div>
                    <div className="text-ui-base font-mono-num text-[#6E6E73] dark:text-[#8E8E93]">
                      {rule.trigger} · Son: {rule.lastRun}
                    </div>
                  </div>
                  <div className="flex items-center gap-2 shrink-0">
                    <button
                      type="button"
                      disabled={!rule.enabled}
                      onClick={() => onRunAutomation(rule.id)}
                      aria-label={`${rule.title} kuralını çalıştır`}
                      className="ios-press w-8 h-8 rounded-[8px] bg-[#007AFF]/10 dark:bg-[#0A84FF]/18 text-[#007AFF] dark:text-[#409CFF] flex items-center justify-center disabled:opacity-35 cursor-pointer"
                    >
                      <Play className="w-3.5 h-3.5" />
                    </button>
                    <IosSwitch
                      checked={rule.enabled}
                      onChange={() => onToggleAutomation(rule.id)}
                      label={`${rule.title} otomasyonunu aç/kapat`}
                    />
                  </div>
                </div>
              ))}
            </div>
          </section>
        </div>
      </div>

      {/* Inspector Drawer for Cashflow Entries */}
      <DetailDrawer
        open={Boolean(inspectedCashflow)}
        title={inspectedCashflow?.description || ''}
        subtitle={inspectedCashflow ? `${inspectedCashflow.id} · ${inspectedCashflow.date}` : ''}
        onClose={() => setInspectedCashflow(null)}
      >
        {inspectedCashflow && (
          <div className="space-y-5">
            <div className="p-4 rounded-[16px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.07] dark:border-white/[0.08] space-y-1">
              <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">İşlem Tutarı</div>
              <div className="font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
                {inspectedCashflow.direction === 'in' ? '+' : '-'}
                {formatMoney(
                  convertCurrency(inspectedCashflow.amount, inspectedCashflow.currency, currency, rates),
                  currency
                )}
              </div>
            </div>

            <div className="rounded-[16px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.07] dark:border-white/[0.08] divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
              <div className="px-4 py-3 flex justify-between">
                <span className="text-[#6E6E73] dark:text-[#98989D]">Kategori</span>
                <span className="font-medium text-[#1C1C1E] dark:text-white">
                  {inspectedCashflow.category}
                </span>
              </div>
              <div className="px-4 py-3 flex justify-between">
                <span className="text-[#6E6E73] dark:text-[#98989D]">Şube / Birim</span>
                <span className="font-medium text-[#1C1C1E] dark:text-white">
                  {inspectedCashflow.branch}
                </span>
              </div>
              <div className="px-4 py-3 flex justify-between items-center">
                <span className="text-[#6E6E73] dark:text-[#98989D]">Durum</span>
                <StatusLabel status={inspectedCashflow.status} />
              </div>
            </div>

            {inspectedCashflow.status === 'Beklemede' && (
              <TactileButton
                variant="primary"
                size="lg"
                className="w-full"
                onClick={() => {
                  onApproveCashflow(inspectedCashflow.id);
                  setInspectedCashflow({ ...inspectedCashflow, status: 'Onaylandı' });
                }}
              >
                Muhasebe Onayını Ver
              </TactileButton>
            )}
          </div>
        )}
      </DetailDrawer>
    </div>
  );
};
