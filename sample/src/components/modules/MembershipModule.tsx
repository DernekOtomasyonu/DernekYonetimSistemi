import React, { useState } from 'react';
import { QrCode, Search, UserPlus } from 'lucide-react';
import {
  CurrencyCode,
  ErpDataset,
  MemberRecord,
  ModuleId,
  NewMemberPayload,
} from '../../types/erp';
import {
  calculateDuesCompliance,
  computeCashflowSummary,
  convertCurrency,
  filterRecords,
  formatMoney,
} from '../../utils/erpLogic';
import { DetailDrawer } from '../DetailDrawer';
import { SegmentedControl } from '../IosControls';
import { StatusLabel } from '../StatusLabel';
import { TactileButton } from '../TactileButton';
import { MemberRegistrationView } from './MemberRegistrationView';

interface MembershipModuleProps {
  activeModule: Extract<
    ModuleId,
    'uye-aidat' | 'uye-bagisci' | 'sube-temsilcilik' | 'aidat-nakit'
  >;
  data: ErpDataset;
  currency: CurrencyCode;
  showNewMemberForm: boolean;
  onSelectModule: (id: ModuleId) => void;
  onCollectDues: (memberId: string) => void;
  onOpenNewMember: () => void;
  onCancelNewMember: () => void;
  onSubmitNewMember: (payload: NewMemberPayload) => void;
  onApproveCashflow: (cashflowId: string) => void;
}

export const MembershipModule: React.FC<MembershipModuleProps> = ({
  activeModule,
  data,
  currency,
  showNewMemberForm,
  onSelectModule,
  onCollectDues,
  onOpenNewMember,
  onCancelNewMember,
  onSubmitNewMember,
  onApproveCashflow,
}) => {
  const [query, setQuery] = useState('');
  const [statusFilter, setStatusFilter] = useState('Tümü');
  const [inspectedMember, setInspectedMember] = useState<MemberRecord | null>(null);
  const rates = data.organization.exchangeRatesFromTRY;

  const duesCompliance = calculateDuesCompliance(data.members);
  const cashSummary = computeCashflowSummary(data.cashflow, currency, rates);

  const memberSheet = showNewMemberForm ? (
    <MemberRegistrationView
      branches={data.branches.map((b) => b.name)}
      onCancel={onCancelNewMember}
      onSubmitMember={onSubmitNewMember}
    />
  ) : null;

  const hubNav = (
    <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 pb-1">
      <SegmentedControl
        ariaLabel="Üye ve Operasyon Alt Modülleri"
        value={activeModule}
        onChange={(id) => {
          setQuery('');
          setStatusFilter('Tümü');
          onSelectModule(id);
        }}
        options={[
          { id: 'uye-aidat', label: 'Üye & Aidat' },
          { id: 'uye-bagisci', label: 'Bağışçılar' },
          { id: 'sube-temsilcilik', label: 'Şubeler' },
          { id: 'aidat-nakit', label: 'Nakit Akışı' },
        ]}
      />
      {(activeModule === 'uye-aidat' || activeModule === 'uye-bagisci') && (
        <TactileButton variant="primary" size="sm" onClick={onOpenNewMember}>
          <UserPlus className="w-4 h-4" aria-hidden="true" />
          <span>Yeni Üye Ekle</span>
        </TactileButton>
      )}
    </div>
  );

  if (activeModule === 'uye-aidat') {
    const filteredMembers = filterRecords(
      data.members,
      query,
      statusFilter,
      (m) => [m.fullName, m.email, m.branch, m.id],
      (m) => m.duesStatus
    );

    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Üye & Aidat Yönetimi
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Üye sicil kayıtları, Genel Kurul oy yeterliliği ve yıllık aidat tahsilatı
          </p>
        </div>

        {hubNav}

        {/* iOS Metric Strip */}
        <div className="grid grid-cols-2 lg:grid-cols-4 gap-3.5">
          <div className="p-4 rounded-[18px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08]">
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Kayıtlı Üye</div>
            <div className="mt-1 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
              {duesCompliance.totalMembers}
            </div>
          </div>
          <div className="p-4 rounded-[18px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08]">
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Aidat Tahsil Oranı</div>
            <div className="mt-1 font-mono-num text-ui-xl font-bold text-[#248A3D] dark:text-[#30D158]">
              %{duesCompliance.compliancePct}
            </div>
          </div>
          <div className="p-4 rounded-[18px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08]">
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Geciken Aidat</div>
            <div className="mt-1 font-mono-num text-ui-xl font-bold text-[#D70015] dark:text-[#FF453A]">
              {duesCompliance.overdueCount}
            </div>
          </div>
          <div className="p-4 rounded-[18px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08]">
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Oy Kullanabilir</div>
            <div className="mt-1 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
              {duesCompliance.votingEligibleCount}
            </div>
          </div>
        </div>

        {/* Search & Filter Bar */}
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
              aria-label="Üye ara"
              placeholder="İsim, sicil no, şube veya e-posta ara..."
              className="w-full pl-10 pr-4 py-2.5 rounded-[12px] text-ui-base bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.1] text-[#1C1C1E] dark:text-white focus:outline-none focus:ring-2 focus:ring-[#007AFF]/45"
            />
          </div>
          <SegmentedControl
            ariaLabel="Aidat durum filtresi"
            value={statusFilter}
            onChange={setStatusFilter}
            options={[
              { id: 'Tümü', label: 'Tümü' },
              { id: 'Ödendi', label: 'Ödendi' },
              { id: 'Gecikmiş', label: 'Gecikmiş' },
              { id: 'Bekliyor', label: 'Bekliyor' },
            ]}
          />
        </div>

        {/* Members Table */}
        <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
          {filteredMembers.length === 0 ? (
            <div className="p-10 text-center space-y-3">
              <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                Arama kriterlerinize uygun üye kaydı bulunamadı.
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
              <table className="w-full min-w-[740px] text-left border-collapse">
                <thead>
                  <tr className="border-b border-black/[0.06] dark:border-white/[0.08] text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                    <th className="py-3.5 px-5 font-medium">Üye & İletişim</th>
                    <th className="py-3.5 px-3 font-medium">Üyelik Tipi</th>
                    <th className="py-3.5 px-3 font-medium">Şube</th>
                    <th className="py-3.5 px-3 font-medium text-right">Yıllık Aidat</th>
                    <th className="py-3.5 px-3 font-medium">Durum</th>
                    <th className="py-3.5 px-5 font-medium text-right">İşlem</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                  {filteredMembers.map((member) => {
                    const duesConv = convertCurrency(
                      member.annualDuesAmount,
                      member.currency,
                      currency,
                      rates
                    );
                    return (
                      <tr
                        key={member.id}
                        className="hover:bg-black/[0.02] dark:hover:bg-white/[0.03] transition-colors"
                      >
                        <td className="py-4 px-5">
                          <div className="font-semibold text-[#1C1C1E] dark:text-white">
                            {member.fullName}
                          </div>
                          <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                            {member.id} · {member.email}
                          </div>
                        </td>
                        <td className="py-4 px-3 text-[#6E6E73] dark:text-[#AEAEB2]">
                          {member.memberType}
                        </td>
                        <td className="py-4 px-3 text-[#6E6E73] dark:text-[#AEAEB2]">
                          {member.branch}
                        </td>
                        <td className="py-3.5 px-3 text-right font-mono-num font-semibold text-[#1C1C1E] dark:text-white">
                          {formatMoney(duesConv, currency)}
                        </td>
                        <td className="py-3.5 px-3">
                          <StatusLabel status={member.duesStatus} />
                        </td>
                        <td className="py-3.5 px-5 text-right">
                          <div className="inline-flex items-center gap-2">
                            <TactileButton
                              variant="secondary"
                              size="sm"
                              onClick={() => setInspectedMember(member)}
                            >
                              İncele
                            </TactileButton>
                            {member.duesStatus !== 'Ödendi' && (
                              <TactileButton
                                variant="soft"
                                size="sm"
                                onClick={() => onCollectDues(member.id)}
                              >
                                Tahsil Et
                              </TactileButton>
                            )}
                          </div>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          )}
        </div>

        {/* Member Inspector Drawer */}
        <DetailDrawer
          open={Boolean(inspectedMember)}
          title={inspectedMember?.fullName || ''}
          subtitle={inspectedMember ? `${inspectedMember.id} · ${inspectedMember.branch}` : ''}
          onClose={() => setInspectedMember(null)}
        >
          {inspectedMember && (
            <div className="space-y-5">
              <div className="p-4 rounded-[16px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.07] dark:border-white/[0.08] flex items-center gap-4">
                <div className="w-12 h-12 rounded-[12px] bg-[#007AFF]/12 text-[#007AFF] dark:text-[#0A84FF] flex items-center justify-center shrink-0">
                  <QrCode className="w-6 h-6" />
                </div>
                <div>
                  <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white">
                    Dijital QR Üye Kimliği
                  </div>
                  <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                    Genel Kurul Oy Hakkı: {inspectedMember.votingEligible ? 'Aktif' : 'Askıda'}
                  </div>
                </div>
              </div>

              <div className="rounded-[16px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.07] dark:border-white/[0.08] divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                <div className="px-4 py-3 flex justify-between gap-2">
                  <span className="text-[#6E6E73] dark:text-[#98989D]">Üyelik Tipi</span>
                  <span className="font-medium text-[#1C1C1E] dark:text-white">
                    {inspectedMember.memberType}
                  </span>
                </div>
                {inspectedMember.tcOrTaxId && (
                  <div className="px-4 py-3 flex justify-between gap-2">
                    <span className="text-[#6E6E73] dark:text-[#98989D]">T.C. / Vergi No</span>
                    <span className="font-mono-num text-[#1C1C1E] dark:text-white">
                      {inspectedMember.tcOrTaxId}
                    </span>
                  </div>
                )}
                {inspectedMember.profession && (
                  <div className="px-4 py-3 flex justify-between gap-2">
                    <span className="text-[#6E6E73] dark:text-[#98989D]">Meslek</span>
                    <span className="text-[#1C1C1E] dark:text-white text-right">
                      {inspectedMember.profession}
                    </span>
                  </div>
                )}
                <div className="px-4 py-3 flex justify-between gap-2">
                  <span className="text-[#6E6E73] dark:text-[#98989D]">Telefon</span>
                  <span className="font-mono-num text-[#1C1C1E] dark:text-white">
                    {inspectedMember.phone}
                  </span>
                </div>
                {inspectedMember.address && (
                  <div className="px-4 py-3 space-y-1">
                    <span className="text-[#6E6E73] dark:text-[#98989D] block">Adres</span>
                    <span className="text-[#1C1C1E] dark:text-white block">
                      {inspectedMember.address} · {inspectedMember.district}/{inspectedMember.city}
                    </span>
                  </div>
                )}
                {inspectedMember.commission && (
                  <div className="px-4 py-3 flex justify-between gap-2">
                    <span className="text-[#6E6E73] dark:text-[#98989D]">Komisyon</span>
                    <span className="text-[#1C1C1E] dark:text-white text-right">
                      {inspectedMember.commission}
                    </span>
                  </div>
                )}
                {inspectedMember.boardDecisionNo && (
                  <div className="px-4 py-3 flex justify-between gap-2">
                    <span className="text-[#6E6E73] dark:text-[#98989D]">YK Karar No</span>
                    <span className="font-mono-num text-[#1C1C1E] dark:text-white">
                      {inspectedMember.boardDecisionNo} ({inspectedMember.boardDecisionDate})
                    </span>
                  </div>
                )}
                <div className="px-4 py-3 flex justify-between gap-2">
                  <span className="text-[#6E6E73] dark:text-[#98989D]">Kayıt Tarihi</span>
                  <span className="font-mono-num text-[#1C1C1E] dark:text-white">
                    {inspectedMember.joinedDate}
                  </span>
                </div>
                <div className="px-4 py-3 flex justify-between items-center gap-2">
                  <span className="text-[#6E6E73] dark:text-[#98989D]">Aidat Durumu</span>
                  <StatusLabel status={inspectedMember.duesStatus} />
                </div>
              </div>

              <div className="rounded-[16px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.07] dark:border-white/[0.08] divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                <div className="px-4 py-3 flex justify-between">
                  <span className="text-[#6E6E73] dark:text-[#98989D]">KVKK Açık Rıza</span>
                  <span className="font-semibold text-[#248A3D] dark:text-[#30D158]">
                    {inspectedMember.kvkkConsent !== false ? 'Onaylı' : 'Bekleniyor'}
                  </span>
                </div>
                <div className="px-4 py-3 flex justify-between">
                  <span className="text-[#6E6E73] dark:text-[#98989D]">Tüzük & Etik Beyan</span>
                  <span className="font-semibold text-[#248A3D] dark:text-[#30D158]">
                    {inspectedMember.bylawConsent !== false ? 'Kabul Edildi' : 'Bekleniyor'}
                  </span>
                </div>
                <div className="px-4 py-3 flex justify-between">
                  <span className="text-[#6E6E73] dark:text-[#98989D]">Dijital E-Tebligat</span>
                  <span className="font-medium text-[#1C1C1E] dark:text-white">
                    {inspectedMember.digitalNoticeConsent ? 'Aktif' : 'Kapalı'}
                  </span>
                </div>
              </div>

              {inspectedMember.duesStatus !== 'Ödendi' && (
                <TactileButton
                  variant="primary"
                  size="lg"
                  className="w-full"
                  onClick={() => {
                    onCollectDues(inspectedMember.id);
                    setInspectedMember({
                      ...inspectedMember,
                      duesStatus: 'Ödendi',
                      votingEligible: true,
                    });
                  }}
                >
                  Aidatı Tahsil Et ve Oy Hakkını Aç
                </TactileButton>
              )}
            </div>
          )}
        </DetailDrawer>
        {memberSheet}
      </div>
    );
  }

  if (activeModule === 'uye-bagisci') {
    const filteredDonors = filterRecords(
      data.donors,
      query,
      statusFilter,
      (d) => [d.name, d.preferredCampaign, d.type],
      (d) => d.tier
    );

    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Üye & Bağışçı Yönetimi
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Bireysel, kurumsal ve uluslararası destekçi yaşam boyu değeri ve KVKK izinleri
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
              aria-label="Bağışçı ara"
              placeholder="Bağışçı veya kampanya ara..."
              className="w-full pl-10 pr-4 py-2.5 rounded-[12px] text-ui-base bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.1] text-[#1C1C1E] dark:text-white focus:outline-none focus:ring-2 focus:ring-[#007AFF]/45"
            />
          </div>
          <SegmentedControl
            ariaLabel="Bağışçı segment filtresi"
            value={statusFilter}
            onChange={setStatusFilter}
            options={[
              { id: 'Tümü', label: 'Tümü' },
              { id: 'Ana Bağışçı', label: 'Ana Bağışçı' },
              { id: 'Düzenli', label: 'Düzenli' },
              { id: 'Tek Seferlik', label: 'Tek Seferlik' },
            ]}
          />
        </div>

        <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
          {filteredDonors.length === 0 ? (
            <div className="p-10 text-center space-y-3">
              <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                Kriterlere uygun bağışçı bulunamadı.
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
              <table className="w-full min-w-[740px] text-left border-collapse">
                <thead>
                  <tr className="border-b border-black/[0.06] dark:border-white/[0.08] text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                    <th className="py-3.5 px-5 font-medium">Bağışçı / Fon</th>
                    <th className="py-3.5 px-3 font-medium">Segment</th>
                    <th className="py-3.5 px-3 font-medium">Tercih Edilen Kampanya</th>
                    <th className="py-3.5 px-3 font-medium text-right">İşlem</th>
                    <th className="py-3.5 px-3 font-medium text-right">Yaşam Boyu Değer</th>
                    <th className="py-3.5 px-5 font-medium text-right">KVKK</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                  {filteredDonors.map((donor) => (
                    <tr
                      key={donor.id}
                      className="hover:bg-black/[0.02] dark:hover:bg-white/[0.03] transition-colors"
                    >
                      <td className="py-4 px-5">
                        <div className="font-semibold text-[#1C1C1E] dark:text-white">
                          {donor.name}
                        </div>
                        <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                          {donor.type} · Son bağış {donor.lastDonationDate}
                        </div>
                      </td>
                      <td className="py-4 px-3 text-[#6E6E73] dark:text-[#AEAEB2]">
                        {donor.tier}
                      </td>
                      <td className="py-4 px-3 text-[#6E6E73] dark:text-[#AEAEB2]">
                        {donor.preferredCampaign}
                      </td>
                      <td className="py-4 px-3 text-right font-mono-num text-[#1C1C1E] dark:text-white">
                        {donor.donationCount}
                      </td>
                      <td className="py-4 px-3 text-right font-mono-num font-bold text-[#1C1C1E] dark:text-white">
                        {formatMoney(
                          convertCurrency(donor.totalDonatedTRY, 'TRY', currency, rates),
                          currency
                        )}
                      </td>
                      <td className="py-4 px-5 text-right font-medium text-[#248A3D] dark:text-[#30D158]">
                        {donor.consentKvkk ? 'Onaylı' : 'Yok'}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
        {memberSheet}
      </div>
    );
  }

  if (activeModule === 'sube-temsilcilik') {
    const filteredBranches = filterRecords(
      data.branches,
      query,
      statusFilter,
      (b) => [b.name, b.city, b.country, b.manager],
      (b) => b.status
    );

    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Şube & Temsilcilikler
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Genel merkez, yurt içi şubeler ve uluslararası ülke ofisleri ağı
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
              aria-label="Şube veya temsilcilik ara"
              placeholder="Şube, şehir, ülke veya yönetici ara..."
              className="w-full pl-10 pr-4 py-2.5 rounded-[12px] text-ui-base bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.1] text-[#1C1C1E] dark:text-white focus:outline-none focus:ring-2 focus:ring-[#007AFF]/45"
            />
          </div>
          <SegmentedControl
            ariaLabel="Şube durum filtresi"
            value={statusFilter}
            onChange={setStatusFilter}
            options={[
              { id: 'Tümü', label: 'Tümü' },
              { id: 'Aktif', label: 'Aktif' },
              { id: 'Kurulumda', label: 'Kurulumda' },
            ]}
          />
        </div>

        <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-4">
          {filteredBranches.map((branch) => (
            <div
              key={branch.id}
              className="p-5 rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] space-y-4"
            >
              <div className="flex items-start justify-between gap-3">
                <div>
                  <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                    {branch.type} · {branch.country}
                  </div>
                  <h2 className="mt-0.5 font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                    {branch.name}
                  </h2>
                </div>
                <StatusLabel status={branch.status} />
              </div>

              <div className="grid grid-cols-2 gap-3 pt-3 border-t border-black/[0.06] dark:divide-white/[0.08] dark:border-white/[0.08] text-ui-base">
                <div>
                  <div className="text-[#6E6E73] dark:text-[#98989D]">Yönetici</div>
                  <div className="mt-0.5 font-medium text-[#1C1C1E] dark:text-white">
                    {branch.manager}
                  </div>
                </div>
                <div>
                  <div className="text-[#6E6E73] dark:text-[#98989D]">Kayıtlı Üye</div>
                  <div className="mt-0.5 font-mono-num font-semibold text-[#1C1C1E] dark:text-white">
                    {branch.memberCount.toLocaleString('tr-TR')}
                  </div>
                </div>
                <div className="col-span-2">
                  <div className="text-[#6E6E73] dark:text-[#98989D]">Aylık Operasyon Bütçesi</div>
                  <div className="mt-0.5 font-mono-num text-ui-md font-bold text-[#1C1C1E] dark:text-white">
                    {formatMoney(
                      convertCurrency(branch.monthlyBudgetTRY, 'TRY', currency, rates),
                      currency
                    )}
                  </div>
                </div>
              </div>
            </div>
          ))}
        </div>
        {memberSheet}
      </div>
    );
  }

  // aidat-nakit
  const filteredCashflow = filterRecords(
    data.cashflow,
    query,
    statusFilter,
    (c) => [c.description, c.category, c.branch],
    (c) => c.status
  );

  return (
    <div className="space-y-5">
      <div>
        <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
          Aidat & Nakit Akışı
        </h1>
        <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
          Çoklu para birimi nakit giriş-çıkış defteri, banka mutabakatı ve şube onayları
        </p>
      </div>

      {hubNav}

      <div className="grid grid-cols-1 sm:grid-cols-3 gap-3.5">
        <div className="p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08]">
          <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Toplam Giriş</div>
          <div className="mt-1 font-mono-num text-ui-xl font-bold text-[#248A3D] dark:text-[#30D158]">
            +{formatMoney(cashSummary.totalIn, currency)}
          </div>
        </div>
        <div className="p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08]">
          <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Toplam Çıkış</div>
          <div className="mt-1 font-mono-num text-ui-xl font-bold text-[#D70015] dark:text-[#FF453A]">
            -{formatMoney(cashSummary.totalOut, currency)}
          </div>
        </div>
        <div className="p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08]">
          <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Net Nakit Pozisyonu</div>
          <div className="mt-1 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
            {formatMoney(cashSummary.netBalance, currency)}
          </div>
        </div>
      </div>

      <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[740px] text-left border-collapse">
            <thead>
              <tr className="border-b border-black/[0.06] dark:border-white/[0.08] text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                <th className="py-3.5 px-5 font-medium">Tarih & Açıklama</th>
                <th className="py-3.5 px-3 font-medium">Kategori</th>
                <th className="py-3.5 px-3 font-medium">Şube</th>
                <th className="py-3.5 px-3 font-medium text-right">Tutar</th>
                <th className="py-3.5 px-3 font-medium">Durum</th>
                <th className="py-3.5 px-5 font-medium text-right">İşlem</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
              {filteredCashflow.map((row) => (
                <tr
                  key={row.id}
                  className="hover:bg-black/[0.02] dark:hover:bg-white/[0.03] transition-colors"
                >
                  <td className="py-4 px-5">
                    <div className="font-medium text-[#1C1C1E] dark:text-white">
                      {row.description}
                    </div>
                    <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D] font-mono-num">
                      {row.id} · {row.date}
                    </div>
                  </td>
                  <td className="py-4 px-3 text-[#6E6E73] dark:text-[#AEAEB2]">
                    {row.category}
                  </td>
                  <td className="py-4 px-3 text-[#6E6E73] dark:text-[#AEAEB2]">
                    {row.branch}
                  </td>
                  <td
                    className={`py-4 px-3 text-right font-mono-num font-bold ${
                      row.direction === 'in'
                        ? 'text-[#248A3D] dark:text-[#30D158]'
                        : 'text-[#1C1C1E] dark:text-white'
                    }`}
                  >
                    {row.direction === 'in' ? '+' : '-'}
                    {formatMoney(
                      convertCurrency(row.amount, row.currency, currency, rates),
                      currency
                    )}
                  </td>
                  <td className="py-4 px-3">
                    <StatusLabel status={row.status} />
                  </td>
                  <td className="py-4 px-5 text-right">
                    {row.status === 'Beklemede' ? (
                      <TactileButton
                        variant="soft"
                        size="sm"
                        onClick={() => onApproveCashflow(row.id)}
                      >
                        Onayla
                      </TactileButton>
                    ) : (
                      <span className="text-[#8E8E93]">Defterde</span>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
      {memberSheet}
    </div>
  );
};
