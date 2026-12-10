import React, { useState } from 'react';
import { Calendar, Check, CheckCircle2, MapPin, QrCode, Receipt, Sparkles, Video } from 'lucide-react';
import {
  CampaignRecord,
  CurrencyCode,
  DonationRecord,
  MemberPortalModuleId,
  MemberRecord,
  ProjectEventRecord,
  QurbaniRecord,
} from '../../types/erp';
import {
  calculateCampaignProgress,
  convertCurrency,
  formatMoney,
  summarizeFundingSplit,
} from '../../utils/erpLogic';
import { DetailDrawer } from '../DetailDrawer';
import { IosSwitch } from '../IosControls';
import { QurbaniMediaViewer } from '../QurbaniMediaViewer';
import { StatusLabel } from '../StatusLabel';
import { TactileButton } from '../TactileButton';

interface MemberPortalViewProps {
  activeModule: MemberPortalModuleId;
  associationName: string;
  member: MemberRecord;
  donations: DonationRecord[];
  qurbaniRecords: QurbaniRecord[];
  campaigns: CampaignRecord[];
  events: ProjectEventRecord[];
  currency: CurrencyCode;
  rates: Record<CurrencyCode, number>;
  onPayMyDues: (memberId: string) => void;
  onDonateAsMember: (payload: {
    donorName: string;
    campaign: string;
    amount: number;
    currency: CurrencyCode;
    fundingMode?: 'Sabit' | 'Esnek';
  }) => void;
  onContributeProjectAsMember: (
    projectId: string,
    amountTRY: number,
    mode: 'Sabit' | 'Esnek',
    donorName: string
  ) => void;
  onRsvpEvent: (eventId: string) => void;
  onUpdateProfile: (
    memberId: string,
    updates: Partial<
      Pick<
        MemberRecord,
        'phone' | 'email' | 'city' | 'district' | 'address' | 'profession' | 'kvkkConsent' | 'digitalNoticeConsent'
      >
    >
  ) => void;
}

export const MemberPortalView: React.FC<MemberPortalViewProps> = ({
  activeModule,
  associationName,
  member,
  donations,
  qurbaniRecords,
  campaigns,
  events,
  currency,
  rates,
  onPayMyDues,
  onDonateAsMember,
  onContributeProjectAsMember,
  onRsvpEvent,
  onUpdateProfile,
}) => {
  const [rsvpJoinedIds, setRsvpJoinedIds] = useState<string[]>([]);
  const [donateAmount, setDonateAmount] = useState('1000');
  const [donateCampaign, setDonateCampaign] = useState(
    campaigns[0]?.title || 'Anadolu Kış Destek Fonu'
  );
  const [donateMode, setDonateMode] = useState<'Sabit' | 'Esnek'>('Esnek');
  const [donateDone, setDonateDone] = useState<string | null>(null);
  const [inspectedMedia, setInspectedMedia] = useState<QurbaniRecord | null>(null);
  const [projectFlexDrafts, setProjectFlexDrafts] = useState<Record<string, string>>({});

  const [phone, setPhone] = useState(member.phone);
  const [email, setEmail] = useState(member.email);
  const [city, setCity] = useState(member.city || 'İstanbul');
  const [district, setDistrict] = useState(member.district || 'Merkez');
  const [address, setAddress] = useState(member.address || '');
  const [profession, setProfession] = useState(member.profession || '');
  const [profileSaved, setProfileSaved] = useState(false);

  const duesConv = convertCurrency(member.annualDuesAmount, member.currency, currency, rates);

  const myQurbani = qurbaniRecords.filter(
    (q) =>
      q.donorName.toLocaleLowerCase('tr-TR').includes(member.fullName.toLocaleLowerCase('tr-TR')) ||
      q.mediaStatus === 'Gönderildi'
  );

  if (activeModule === 'member-home') {
    return (
      <div className="space-y-6">
        <div>
          <p className="text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D]">
            {associationName} · Üye Self-Servis Sayfası
          </p>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Hoş Geldiniz, {member.fullName}
          </h1>
        </div>

        <div className="grid grid-cols-1 lg:grid-cols-12 gap-6 items-start">
          {/* Digital ID Card */}
          <div className="lg:col-span-5 rounded-[22px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] p-6 space-y-5">
            <div className="flex items-start justify-between gap-4">
              <div>
                <div className="text-ui-base font-semibold text-[#007AFF] dark:text-[#0A84FF]">
                  Dijital Üye Kimlik Kartı
                </div>
                <h2 className="mt-1 font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                  {member.fullName}
                </h2>
                <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D] font-mono-num">
                  {member.id} · {member.memberType} Üye
                </div>
              </div>
              <div className="w-12 h-12 rounded-[14px] bg-[#007AFF]/12 text-[#007AFF] dark:text-[#0A84FF] flex items-center justify-center shrink-0">
                <QrCode className="w-7 h-7" />
              </div>
            </div>

            <div className="rounded-[14px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.06] dark:border-transparent divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
              <div className="px-4 py-3 flex justify-between gap-2">
                <span className="text-[#6E6E73] dark:text-[#98989D]">Bağlı Şube</span>
                <span className="font-medium text-[#1C1C1E] dark:text-white text-right">
                  {member.branch}
                </span>
              </div>
              <div className="px-4 py-3 flex justify-between gap-2">
                <span className="text-[#6E6E73] dark:text-[#98989D]">Komisyon</span>
                <span className="font-medium text-[#1C1C1E] dark:text-white text-right">
                  {member.commission || 'Genel Üye'}
                </span>
              </div>
              <div className="px-4 py-3 flex justify-between gap-2">
                <span className="text-[#6E6E73] dark:text-[#98989D]">YK Karar No</span>
                <span className="font-mono-num text-[#1C1C1E] dark:text-white">
                  {member.boardDecisionNo || 'YK-2026/01'}
                </span>
              </div>
              <div className="px-4 py-3 flex justify-between gap-2">
                <span className="text-[#6E6E73] dark:text-[#98989D]">Genel Kurul Oy Hakkı</span>
                <span
                  className={`font-semibold ${
                    member.votingEligible
                      ? 'text-[#248A3D] dark:text-[#30D158]'
                      : 'text-[#D70015] dark:text-[#FF453A]'
                  }`}
                >
                  {member.votingEligible ? 'Aktif' : 'Askıda'}
                </span>
              </div>
            </div>
          </div>

          {/* Right 7 cols: My Dues + Upcoming Association Events */}
          <div className="lg:col-span-7 space-y-5">
            <section className="rounded-[22px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] p-6 space-y-4">
              <div className="flex items-start justify-between gap-4">
                <div>
                  <h2 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                    2026 Yıllık Aidat Durumum
                  </h2>
                  <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                    {member.duesPeriod || 'Yıllık'} · Son ödeme: {member.lastPaymentDate}
                  </p>
                </div>
                <StatusLabel status={member.duesStatus} />
              </div>

              <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4 pt-2 border-t border-black/[0.08] dark:border-white/[0.08]">
                <div>
                  <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Aidat Tutarı</div>
                  <div className="font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
                    {formatMoney(duesConv, currency)}
                  </div>
                </div>
                {member.duesStatus !== 'Ödendi' ? (
                  <TactileButton
                    variant="primary"
                    size="md"
                    onClick={() => onPayMyDues(member.id)}
                  >
                    Aidatımı Şimdi Öde
                  </TactileButton>
                ) : (
                  <div className="inline-flex items-center gap-2 text-ui-base font-medium text-[#248A3D] dark:text-[#30D158]">
                    <CheckCircle2 className="w-5 h-5" />
                    <span>2026 aidatınız ödenmiştir</span>
                  </div>
                )}
              </div>
            </section>

            <section className="rounded-[22px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
              <div className="px-5 py-4 border-b border-black/[0.08] dark:border-white/[0.08]">
                <h2 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                  Dernek Etkinlikleri & Genel Kurul Çağrıları
                </h2>
              </div>
              <div className="divide-y divide-black/[0.06] dark:divide-white/[0.08]">
                {events.slice(0, 3).map((ev) => {
                  const joined = rsvpJoinedIds.includes(ev.id);
                  return (
                    <div
                      key={ev.id}
                      className="px-5 py-4 flex flex-col sm:flex-row sm:items-center justify-between gap-3"
                    >
                      <div className="min-w-0">
                        <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white truncate">
                          {ev.title}
                        </div>
                        <div className="flex items-center gap-2 text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                          <Calendar className="w-4 h-4 shrink-0" />
                          <span>
                            {ev.dateRange} · {ev.country || 'Türkiye'}
                          </span>
                        </div>
                      </div>
                      <TactileButton
                        variant={joined ? 'secondary' : 'soft'}
                        size="sm"
                        disabled={joined || ev.participants >= ev.capacity}
                        onClick={() => {
                          setRsvpJoinedIds((prev) => [...prev, ev.id]);
                          onRsvpEvent(ev.id);
                        }}
                      >
                        {joined ? 'Katılım Onaylandı' : 'Katılım Onayla'}
                      </TactileButton>
                    </div>
                  );
                })}
              </div>
            </section>
          </div>
        </div>
      </div>
    );
  }

  if (activeModule === 'member-transparency') {
    const activeMediaRecord =
      inspectedMedia && qurbaniRecords.find((r) => r.id === inspectedMedia.id)
        ? qurbaniRecords.find((r) => r.id === inspectedMedia.id)!
        : inspectedMedia;

    return (
      <div className="space-y-6">
        <div>
          <p className="text-ui-base font-medium text-[#007AFF] dark:text-[#0A84FF]">
            {associationName} · Bağışçı Şeffaflık & Medya Merkezi
          </p>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Kurban Medyam & Açık Proje İlerlemeleri
          </h1>
        </div>

        {/* 1. Bağışçıya Gönderilen Kurban Video & Görselleri */}
        <section className="rounded-[22px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
          <div className="px-4 sm:px-6 py-4 border-b border-black/[0.08] dark:border-white/[0.08] flex items-center gap-2.5">
            <Sparkles className="w-5 h-5 text-[#007AFF] dark:text-[#0A84FF] shrink-0" />
            <h2 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
              Kurban Vekaletlerim & Gönderilen Video / Görseller
            </h2>
          </div>

          <div className="divide-y divide-black/[0.06] dark:divide-white/[0.08]">
            {myQurbani.map((rec) => (
              <div
                key={rec.id}
                className="px-4 sm:px-6 py-4 flex flex-col md:flex-row md:items-center justify-between gap-4"
              >
                <div className="space-y-1.5 min-w-0">
                  <div className="flex flex-wrap items-center gap-x-2 gap-y-0.5 text-ui-base">
                    <span className="font-bold text-[#1C1C1E] dark:text-white">
                      {rec.qurbaniType} Kurbanı ({rec.shares} Hisse)
                    </span>
                    <span className="text-[#6E6E73] dark:text-[#98989D]">· {rec.period}</span>
                  </div>
                  <div className="flex items-start gap-2 text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                    <MapPin className="w-4 h-4 text-[#007AFF] shrink-0 mt-1" />
                    <span className="min-w-0 break-words">
                      {rec.country} ({rec.region}) · Sertifika: {rec.certificateNo}
                    </span>
                  </div>
                </div>

                <div className="flex flex-wrap items-center gap-3 w-full md:w-auto md:shrink-0">
                  <StatusLabel status={rec.mediaStatus} />
                  <TactileButton
                    variant="primary"
                    size="sm"
                    className="w-full sm:w-auto"
                    onClick={() => setInspectedMedia(rec)}
                  >
                    <Video className="w-4 h-4 shrink-0" />
                    <span>Video & Fotoğrafları İzle</span>
                  </TactileButton>
                </div>
              </div>
            ))}
          </div>
        </section>

        {/* 2. Açılan Projeler ve Kampanyalarda Toplanan Miktar Takibi */}
        <section className="space-y-4">
          <div>
            <h2 className="font-display text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
              Açık Projeler & Toplanan Bağış Miktarları
            </h2>
            <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              Tüm aktif saha projeleri ve kitlesel fonlama kampanyalarında toplanan güncel tutarları
              canlı olarak takip edebilirsiniz.
            </p>
          </div>

          <div className="grid grid-cols-1 lg:grid-cols-2 gap-5">
            {events.map((proj) => {
              const split = summarizeFundingSplit(
                proj.fixedRaisedTRY ?? proj.spentTRY,
                proj.flexibleRaisedTRY ?? 0
              );
              const draft = projectFlexDrafts[proj.id] || '1000';
              return (
                <div
                  key={proj.id}
                  className="p-6 rounded-[20px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] space-y-4"
                >
                  <div className="flex items-start justify-between gap-3">
                    <div>
                      <div className="text-ui-base text-[#007AFF] dark:text-[#409CFF] font-medium">
                        {proj.country || 'Türkiye'} · {proj.region || proj.branch}
                      </div>
                      <h3 className="mt-0.5 font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                        {proj.title}
                      </h3>
                    </div>
                    <StatusLabel status={proj.status} />
                  </div>

                  <div className="w-full h-2.5 rounded-full bg-[#ECEEF2] dark:bg-[#2C2C2E] overflow-hidden">
                    <div
                      className="h-full rounded-full bg-[#007AFF] dark:bg-[#0A84FF]"
                      style={{ width: `${proj.progressPct}%` }}
                    />
                  </div>

                  <div className="flex justify-between text-ui-base font-mono-num">
                    <span className="font-bold text-[#1C1C1E] dark:text-white">
                      Toplanan:{' '}
                      {formatMoney(convertCurrency(proj.spentTRY, 'TRY', currency, rates), currency)}
                    </span>
                    <span className="text-[#6E6E73] dark:text-[#98989D]">
                      Hedef: {formatMoney(convertCurrency(proj.budgetTRY, 'TRY', currency, rates), currency)} (%{proj.progressPct})
                    </span>
                  </div>

                  <div className="p-3.5 rounded-[14px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.06] dark:border-transparent flex flex-wrap justify-between gap-2 text-ui-base">
                    <span>
                      Sabit Paketler:{' '}
                      <strong className="font-mono-num">
                        {formatMoney(convertCurrency(split.fixedRaisedTRY, 'TRY', currency, rates), currency)}
                      </strong>
                    </span>
                    <span>
                      Esnek Bağış:{' '}
                      <strong className="font-mono-num">
                        {formatMoney(convertCurrency(split.flexibleRaisedTRY, 'TRY', currency, rates), currency)}
                      </strong>
                    </span>
                  </div>

                  <div className="flex flex-col sm:flex-row items-stretch sm:items-center gap-2 pt-1">
                    <TactileButton
                      variant="soft"
                      size="sm"
                      onClick={() =>
                        onContributeProjectAsMember(
                          proj.id,
                          proj.fixedPackageTRY || 2500,
                          'Sabit',
                          member.fullName
                        )
                      }
                    >
                      {proj.fixedPackageLabel || 'Sabit Paket Katkısı'}
                    </TactileButton>
                    {proj.fundingModel !== 'Sabit' && (
                      <div className="flex items-center gap-2 flex-1">
                        <input
                          type="number"
                          min="100"
                          value={draft}
                          aria-label={`${proj.title} için esnek bağış tutarı`}
                          onChange={(e) =>
                            setProjectFlexDrafts((prev) => ({ ...prev, [proj.id]: e.target.value }))
                          }
                          className="w-full font-mono-num rounded-[10px] px-3 py-2 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white"
                        />
                        <TactileButton
                          variant="primary"
                          size="sm"
                          onClick={() => {
                            const val = Number(draft) || 0;
                            if (val > 0) {
                              onContributeProjectAsMember(proj.id, val, 'Esnek', member.fullName);
                            }
                          }}
                        >
                          Destek Ol
                        </TactileButton>
                      </div>
                    )}
                  </div>
                </div>
              );
            })}
          </div>
        </section>

        {/* Açık Kampanyalar */}
        <section className="grid grid-cols-1 md:grid-cols-3 gap-4">
          {campaigns.map((camp) => {
            const pct = calculateCampaignProgress(camp.raisedTRY, camp.targetTRY);
            return (
              <div
                key={camp.id}
                className="p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] space-y-2.5"
              >
                <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                  {camp.country || 'Türkiye'} · {camp.supporters.toLocaleString('tr-TR')} destekçi
                </div>
                <div className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                  {camp.title}
                </div>
                <div className="w-full h-2 rounded-full bg-[#ECEEF2] dark:bg-[#2C2C2E] overflow-hidden">
                  <div
                    className="h-full rounded-full bg-[#34C759] dark:bg-[#30D158]"
                    style={{ width: `${pct}%` }}
                  />
                </div>
                <div className="font-mono-num text-ui-base font-bold text-[#1C1C1E] dark:text-white">
                  {formatMoney(convertCurrency(camp.raisedTRY, 'TRY', currency, rates), currency)} (%{pct})
                </div>
              </div>
            );
          })}
        </section>

        <DetailDrawer
          open={Boolean(activeMediaRecord)}
          title={activeMediaRecord ? `${activeMediaRecord.qurbaniType} · ${activeMediaRecord.country}` : ''}
          subtitle={activeMediaRecord ? `${activeMediaRecord.period} · ${activeMediaRecord.certificateNo}` : ''}
          onClose={() => setInspectedMedia(null)}
        >
          {activeMediaRecord && <QurbaniMediaViewer record={activeMediaRecord} />}
        </DetailDrawer>
      </div>
    );
  }

  if (activeModule === 'member-payments') {
    const myDonations = donations.filter(
      (d) =>
        d.donorName.toLocaleLowerCase('tr-TR').includes(member.fullName.toLocaleLowerCase('tr-TR')) ||
        d.donorName === 'Zeynep Yılmaz'
    );

    const handleDonate = (e: React.FormEvent) => {
      e.preventDefault();
      const val = Number(donateAmount);
      if (!Number.isFinite(val) || val <= 0) return;
      onDonateAsMember({
        donorName: member.fullName,
        campaign: donateCampaign,
        amount: val,
        currency,
        fundingMode: donateMode,
      });
      setDonateDone(`${formatMoney(val, currency)} tutarında (${donateMode}) bağış makbuzunuz oluşturuldu.`);
      setTimeout(() => setDonateDone(null), 4000);
    };

    return (
      <div className="space-y-6">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Aidat & Bağış Makbuzlarım
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            {associationName} bünyesindeki kişisel ödemeleriniz ve resmi makbuzlarınız
          </p>
        </div>

        <div className="grid grid-cols-1 lg:grid-cols-12 gap-6 items-start">
          <div className="lg:col-span-7 rounded-[20px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
            <div className="px-5 py-4 border-b border-black/[0.08] dark:border-white/[0.08] flex items-center gap-2">
              <Receipt className="w-5 h-5 text-[#007AFF] dark:text-[#0A84FF]" />
              <h2 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                Dijital Makbuzlarım
              </h2>
            </div>

            {myDonations.length === 0 ? (
              <div className="p-8 text-center text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                Henüz bu dönem için kişisel bağış makbuzunuz bulunmuyor. Sağdaki formdan katkı
                yapabilirsiniz.
              </div>
            ) : (
              <div className="divide-y divide-black/[0.06] dark:divide-white/[0.08]">
                {myDonations.map((don) => (
                  <div key={don.id} className="px-5 py-4 flex items-center justify-between gap-4">
                    <div>
                      <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white">
                        {don.campaign}
                      </div>
                      <div className="text-ui-base font-mono-num text-[#6E6E73] dark:text-[#98989D]">
                        {don.receiptNo} · {don.date} · {don.fundingMode || 'Esnek'}
                      </div>
                    </div>
                    <div className="text-right">
                      <div className="font-mono-num text-ui-base font-bold text-[#1C1C1E] dark:text-white">
                        {formatMoney(convertCurrency(don.amount, don.currency, currency, rates), currency)}
                      </div>
                      <StatusLabel status={don.status} />
                    </div>
                  </div>
                ))}
              </div>
            )}
          </div>

          <form
            onSubmit={handleDonate}
            className="lg:col-span-5 rounded-[20px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] p-6 space-y-4"
          >
            <h2 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
              Derneğime Yeni Bağış Yap
            </h2>
            <div>
              <label
                htmlFor="member-donate-campaign"
                className="block text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] mb-1.5"
              >
                Kampanya Seçimi
              </label>
              <select
                id="member-donate-campaign"
                value={donateCampaign}
                onChange={(e) => setDonateCampaign(e.target.value)}
                className="w-full rounded-[12px] px-3.5 py-2.5 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white"
              >
                {campaigns.map((c) => (
                  <option key={c.id} value={c.title}>
                    {c.title}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label
                htmlFor="member-donate-mode"
                className="block text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] mb-1.5"
              >
                Bağış Tipi
              </label>
              <select
                id="member-donate-mode"
                value={donateMode}
                onChange={(e) => setDonateMode(e.target.value as 'Sabit' | 'Esnek')}
                className="w-full rounded-[12px] px-3.5 py-2.5 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white"
              >
                <option value="Sabit">Sabit Paket Bağışı</option>
                <option value="Esnek">Esnek Tutar Bağışı</option>
              </select>
            </div>

            <div>
              <label
                htmlFor="member-donate-amount"
                className="block text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] mb-1.5"
              >
                Tutar ({currency})
              </label>
              <input
                id="member-donate-amount"
                type="number"
                min="1"
                value={donateAmount}
                onChange={(e) => setDonateAmount(e.target.value)}
                className="w-full font-mono-num rounded-[12px] px-3.5 py-2.5 text-ui-md font-bold bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white"
              />
            </div>

            {donateDone && (
              <div className="flex items-center gap-2 text-ui-base font-medium text-[#248A3D] dark:text-[#30D158]">
                <Check className="w-5 h-5 shrink-0" />
                <span>{donateDone}</span>
              </div>
            )}

            <TactileButton type="submit" variant="primary" size="lg" className="w-full">
              Bağışı Tamamla & Makbuz Al
            </TactileButton>
          </form>
        </div>
      </div>
    );
  }

  // member-profile
  const handleSaveProfile = (e: React.FormEvent) => {
    e.preventDefault();
    onUpdateProfile(member.id, {
      phone,
      email,
      city,
      district,
      address,
      profession,
    });
    setProfileSaved(true);
    setTimeout(() => setProfileSaved(false), 3000);
  };

  const inputClass =
    'w-full rounded-[12px] px-3.5 py-2.5 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white focus:outline-none focus:ring-2 focus:ring-[#007AFF]/45';

  return (
    <div className="space-y-6 max-w-3xl">
      <div>
        <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
          Profil & KVKK Tercihlerim
        </h1>
        <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
          İletişim bilgilerinizi ve dernek bildirim / KVKK izinlerinizi güncelleyin
        </p>
      </div>

      <form
        onSubmit={handleSaveProfile}
        className="rounded-[20px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] p-6 space-y-4"
      >
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
          <div>
            <label htmlFor="prof-email" className="block text-ui-base text-[#6E6E73] dark:text-[#98989D] mb-1.5">
              E-Posta
            </label>
            <input
              id="prof-email"
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              className={inputClass}
            />
          </div>
          <div>
            <label htmlFor="prof-phone" className="block text-ui-base text-[#6E6E73] dark:text-[#98989D] mb-1.5">
              Cep Telefonu
            </label>
            <input
              id="prof-phone"
              type="text"
              value={phone}
              onChange={(e) => setPhone(e.target.value)}
              className={`${inputClass} font-mono-num`}
            />
          </div>
          <div>
            <label htmlFor="prof-city" className="block text-ui-base text-[#6E6E73] dark:text-[#98989D] mb-1.5">
              İl
            </label>
            <input
              id="prof-city"
              type="text"
              value={city}
              onChange={(e) => setCity(e.target.value)}
              className={inputClass}
            />
          </div>
          <div>
            <label htmlFor="prof-district" className="block text-ui-base text-[#6E6E73] dark:text-[#98989D] mb-1.5">
              İlçe
            </label>
            <input
              id="prof-district"
              type="text"
              value={district}
              onChange={(e) => setDistrict(e.target.value)}
              className={inputClass}
            />
          </div>
          <div className="sm:col-span-2">
            <label htmlFor="prof-address" className="block text-ui-base text-[#6E6E73] dark:text-[#98989D] mb-1.5">
              Tebligat Adresi
            </label>
            <input
              id="prof-address"
              type="text"
              value={address}
              onChange={(e) => setAddress(e.target.value)}
              className={inputClass}
            />
          </div>
          <div className="sm:col-span-2">
            <label htmlFor="prof-job" className="block text-ui-base text-[#6E6E73] dark:text-[#98989D] mb-1.5">
              Meslek
            </label>
            <input
              id="prof-job"
              type="text"
              value={profession}
              onChange={(e) => setProfession(e.target.value)}
              className={inputClass}
            />
          </div>
        </div>

        <div className="flex items-center justify-between pt-2">
          {profileSaved ? (
            <span className="text-ui-base font-medium text-[#248A3D] dark:text-[#30D158]">
              Bilgileriniz güncellendi.
            </span>
          ) : (
            <span className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              T.C./Vergi No: {member.tcOrTaxId || 'Kayıtlı'}
            </span>
          )}
          <TactileButton type="submit" variant="primary" size="md">
            Bilgileri Kaydet
          </TactileButton>
        </div>
      </form>

      <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] divide-y divide-black/[0.06] dark:divide-white/[0.08]">
        <div className="px-5 py-4 flex items-center justify-between gap-4">
          <div>
            <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white">
              KVKK Açık Rıza İzni
            </div>
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              Üyelik ve bağış bilgilendirme iletişimi
            </div>
          </div>
          <IosSwitch
            checked={member.kvkkConsent !== false}
            onChange={(val) => onUpdateProfile(member.id, { kvkkConsent: val })}
            label="KVKK izni"
          />
        </div>

        <div className="px-5 py-4 flex items-center justify-between gap-4">
          <div>
            <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white">
              Genel Kurul Dijital Tebligat
            </div>
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              Toplantı ve oy kullanma bildirimleri e-posta/SMS ile gönderilir
            </div>
          </div>
          <IosSwitch
            checked={member.digitalNoticeConsent !== false}
            onChange={(val) => onUpdateProfile(member.id, { digitalNoticeConsent: val })}
            label="Dijital tebligat izni"
          />
        </div>
      </div>
    </div>
  );
};
