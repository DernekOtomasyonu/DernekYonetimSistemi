import React, { useState } from 'react';
import { CheckCircle2, Circle, QrCode, ShieldCheck, X } from 'lucide-react';
import { CurrencyCode, NewMemberPayload } from '../../types/erp';
import { formatMoney, validateDetailedMember } from '../../utils/erpLogic';
import { IosSwitch, SegmentedControl } from '../IosControls';
import { TactileButton } from '../TactileButton';

interface MemberRegistrationViewProps {
  branches: string[];
  onCancel: () => void;
  onSubmitMember: (payload: NewMemberPayload) => void;
}

const DEFAULT_DUES_BY_TYPE: Record<NewMemberPayload['memberType'], string> = {
  Bireysel: '2400',
  Kurumsal: '12000',
  Onursal: '0',
  Gönüllü: '1200',
};

export const MemberRegistrationView: React.FC<MemberRegistrationViewProps> = ({
  branches,
  onCancel,
  onSubmitMember,
}) => {
  const [memberType, setMemberType] = useState<NewMemberPayload['memberType']>('Bireysel');
  const [fullName, setFullName] = useState('');
  const [tcOrTaxId, setTcOrTaxId] = useState('');
  const [birthDate, setBirthDate] = useState('1990-01-15');
  const [nationality, setNationality] = useState('T.C.');
  const [profession, setProfession] = useState('');

  const [email, setEmail] = useState('');
  const [phone, setPhone] = useState('+90 5');
  const [city, setCity] = useState('İstanbul');
  const [district, setDistrict] = useState('');
  const [address, setAddress] = useState('');

  const [branch, setBranch] = useState(branches[0] || 'İstanbul Genel Merkez');
  const [commission, setCommission] = useState('Sosyal Yardım Komisyonu');
  const [duesPeriod, setDuesPeriod] = useState<'Yıllık' | 'Aylık Otomatik'>('Yıllık');
  const [currency, setCurrency] = useState<CurrencyCode>('TRY');
  const [annualDuesAmount, setAnnualDuesAmount] = useState('2400');
  const [collectNow, setCollectNow] = useState(true);
  const [boardDecisionNo, setBoardDecisionNo] = useState('YK-2026/104');
  const [boardDecisionDate, setBoardDecisionDate] = useState('2026-12-09');
  const [referenceMember, setReferenceMember] = useState('');

  const [kvkkConsent, setKvkkConsent] = useState(true);
  const [bylawConsent, setBylawConsent] = useState(true);
  const [digitalNoticeConsent, setDigitalNoticeConsent] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const handleTypeChange = (nextType: NewMemberPayload['memberType']) => {
    setMemberType(nextType);
    setAnnualDuesAmount(DEFAULT_DUES_BY_TYPE[nextType]);
  };

  const duesNum = Number(annualDuesAmount) || 0;
  const idDigitsOk = /^\d{10,11}$/.test(tcOrTaxId.replace(/\s+/g, ''));
  const contactOk =
    email.includes('@') && email.includes('.') && city.trim().length > 0 && address.trim().length > 0;
  const boardOk = boardDecisionNo.trim().length > 0 && boardDecisionDate.trim().length > 0;
  const legalOk = kvkkConsent && bylawConsent;

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);

    const validation = validateDetailedMember({
      fullName,
      email,
      phone,
      tcOrTaxId,
      city,
      address,
      annualDuesAmount: duesNum,
      kvkkConsent,
      bylawConsent,
    });

    if (!validation.valid) {
      setError(validation.error || 'Lütfen zorunlu alanları kontrol ediniz.');
      return;
    }

    onSubmitMember({
      fullName: fullName.trim(),
      email: email.trim(),
      phone: phone.trim(),
      memberType,
      branch,
      annualDuesAmount: duesNum,
      currency,
      tcOrTaxId: tcOrTaxId.replace(/\s+/g, ''),
      birthDate,
      nationality,
      profession: profession.trim() || 'Belirtilmedi',
      city: city.trim(),
      district: district.trim() || 'Merkez',
      address: address.trim(),
      commission,
      duesPeriod,
      collectNow,
      boardDecisionNo: boardDecisionNo.trim(),
      boardDecisionDate,
      referenceMember: referenceMember.trim() || 'Doğrudan Başvuru',
      kvkkConsent,
      bylawConsent,
      digitalNoticeConsent,
    });
  };

  const inputClass =
    'w-full rounded-[12px] px-3.5 py-2.5 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white placeholder:text-[#8E8E93] focus:outline-none focus:ring-2 focus:ring-[#007AFF]/45';
  const labelClass = 'block text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] mb-1.5';

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-labelledby="member-sheet-title"
      className="fixed inset-0 z-50 flex items-center justify-center p-3 sm:p-5 bg-black/45 dark:bg-black/70 backdrop-blur-xs"
    >
      <form
        onSubmit={handleSubmit}
        className="w-full max-w-5xl max-h-[92vh] flex flex-col rounded-[22px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.12] shadow-2xl overflow-hidden"
      >
        {/* Sticky macOS Form Sheet Header */}
        <div className="px-5 sm:px-6 py-4 bg-white/95 dark:bg-[#1C1C1E]/95 border-b border-black/[0.08] dark:border-white/[0.08] flex items-center justify-between gap-4 shrink-0">
          <div>
            <h2
              id="member-sheet-title"
              className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white"
            >
              Yeni Üye Kaydı
            </h2>
            <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              5253 sayılı Dernekler Kanunu ve DERBİS Üye Defteri uyumlu kapsamlı sicil kaydı
            </p>
          </div>
          <button
            type="button"
            onClick={onCancel}
            aria-label="Formu kapat"
            className="ios-press w-9 h-9 rounded-full bg-[#F4F4F6] dark:bg-[#2C2C2E] border border-black/[0.06] dark:border-transparent flex items-center justify-center text-[#6E6E73] dark:text-[#AEAEB2] cursor-pointer shrink-0"
          >
            <X className="w-5 h-5" />
          </button>
        </div>

        {/* Scrollable Sheet Content */}
        <div className="flex-1 overflow-y-auto p-5 sm:p-6">
          <div className="grid grid-cols-1 lg:grid-cols-12 gap-5 items-start">
            {/* Left 8 columns: 4 Structured Apple Inset Grouped Sections */}
            <div className="lg:col-span-8 space-y-4">
              {/* 1. Kimlik & Temel Bilgiler */}
              <section className="rounded-[18px] bg-white dark:bg-[#242426] border border-black/[0.08] dark:border-white/[0.08] p-4 sm:p-5 space-y-4">
                <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 pb-3 border-b border-black/[0.06] dark:border-white/[0.08]">
                  <div>
                    <h3 className="font-display text-ui-md font-bold text-[#1C1C1E] dark:text-white">
                      1. Kimlik & Temel Bilgiler
                    </h3>
                    <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                      Üyelik statüsü ve resmi kimlik doğrulama
                    </p>
                  </div>
                  <SegmentedControl
                    ariaLabel="Üyelik statüsü"
                    value={memberType}
                    onChange={handleTypeChange}
                    options={[
                      { id: 'Bireysel', label: 'Bireysel' },
                      { id: 'Kurumsal', label: 'Kurumsal' },
                      { id: 'Onursal', label: 'Onursal' },
                      { id: 'Gönüllü', label: 'Gönüllü' },
                    ]}
                  />
                </div>

                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3.5">
                  <div>
                    <label htmlFor="reg-fullname" className={labelClass}>
                      {memberType === 'Kurumsal' ? 'Kurum Yetkilisi / Ünvan *' : 'Ad Soyad *'}
                    </label>
                    <input
                      id="reg-fullname"
                      type="text"
                      value={fullName}
                      onChange={(e) => setFullName(e.target.value)}
                      placeholder={
                        memberType === 'Kurumsal' ? 'Örn. Anadolu Lojistik A.Ş.' : 'Örn. Caner Aktaş'
                      }
                      className={inputClass}
                    />
                  </div>

                  <div>
                    <label htmlFor="reg-tc" className={labelClass}>
                      {memberType === 'Kurumsal'
                        ? 'Vergi Kimlik No (10 Hane) *'
                        : 'T.C. Kimlik No (11 Hane) *'}
                    </label>
                    <input
                      id="reg-tc"
                      type="text"
                      inputMode="numeric"
                      maxLength={11}
                      value={tcOrTaxId}
                      onChange={(e) => setTcOrTaxId(e.target.value)}
                      placeholder={memberType === 'Kurumsal' ? '10 haneli vergi no' : '11 haneli T.C. no'}
                      className={`${inputClass} font-mono-num`}
                    />
                  </div>

                  <div>
                    <label htmlFor="reg-birth" className={labelClass}>
                      {memberType === 'Kurumsal' ? 'Kuruluş / Yetki Tarihi' : 'Doğum Tarihi'}
                    </label>
                    <input
                      id="reg-birth"
                      type="date"
                      value={birthDate}
                      onChange={(e) => setBirthDate(e.target.value)}
                      className={`${inputClass} font-mono-num`}
                    />
                  </div>

                  <div>
                    <label htmlFor="reg-nationality" className={labelClass}>
                      Uyruk / Statü
                    </label>
                    <select
                      id="reg-nationality"
                      value={nationality}
                      onChange={(e) => setNationality(e.target.value)}
                      className={inputClass}
                    >
                      <option value="T.C.">Türkiye Cumhuriyeti (T.C.)</option>
                      <option value="Çifte Vatandaş">Çifte Vatandaş</option>
                      <option value="Yabancı Uyruklu">Yabancı Uyruklu (İkamet İzinli)</option>
                    </select>
                  </div>

                  <div className="sm:col-span-2">
                    <label htmlFor="reg-profession" className={labelClass}>
                      Meslek / Faaliyet Sektörü
                    </label>
                    <input
                      id="reg-profession"
                      type="text"
                      value={profession}
                      onChange={(e) => setProfession(e.target.value)}
                      placeholder="Örn. İnşaat Mühendisi, Mali Müşavir, Öğretim Üyesi"
                      className={inputClass}
                    />
                  </div>
                </div>
              </section>

              {/* 2. İletişim & İkametgah Adresi */}
              <section className="rounded-[18px] bg-white dark:bg-[#242426] border border-black/[0.08] dark:border-white/[0.08] p-4 sm:p-5 space-y-4">
                <div className="pb-2.5 border-b border-black/[0.06] dark:border-white/[0.08]">
                  <h3 className="font-display text-ui-md font-bold text-[#1C1C1E] dark:text-white">
                    2. İletişim & Adres Bilgileri
                  </h3>
                  <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                    Resmi tebligat, Genel Kurul çağrısı ve üye defteri ikamet adresi
                  </p>
                </div>

                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3.5">
                  <div>
                    <label htmlFor="reg-email" className={labelClass}>
                      E-Posta Adresi *
                    </label>
                    <input
                      id="reg-email"
                      type="email"
                      value={email}
                      onChange={(e) => setEmail(e.target.value)}
                      placeholder="ad.soyad@kurum.org"
                      className={inputClass}
                    />
                  </div>

                  <div>
                    <label htmlFor="reg-phone" className={labelClass}>
                      Cep Telefonu *
                    </label>
                    <input
                      id="reg-phone"
                      type="tel"
                      value={phone}
                      onChange={(e) => setPhone(e.target.value)}
                      placeholder="+90 532 000 00 00"
                      className={`${inputClass} font-mono-num`}
                    />
                  </div>

                  <div>
                    <label htmlFor="reg-city" className={labelClass}>
                      İl *
                    </label>
                    <input
                      id="reg-city"
                      type="text"
                      value={city}
                      onChange={(e) => setCity(e.target.value)}
                      placeholder="İstanbul"
                      className={inputClass}
                    />
                  </div>

                  <div>
                    <label htmlFor="reg-district" className={labelClass}>
                      İlçe
                    </label>
                    <input
                      id="reg-district"
                      type="text"
                      value={district}
                      onChange={(e) => setDistrict(e.target.value)}
                      placeholder="Örn. Kadıköy"
                      className={inputClass}
                    />
                  </div>

                  <div className="sm:col-span-2">
                    <label htmlFor="reg-address" className={labelClass}>
                      Açık İkametgah / Tebligat Adresi *
                    </label>
                    <input
                      id="reg-address"
                      type="text"
                      value={address}
                      onChange={(e) => setAddress(e.target.value)}
                      placeholder="Mahalle, cadde/sokak, bina ve daire numarası"
                      className={inputClass}
                    />
                  </div>
                </div>
              </section>

              {/* 3. Şube, Yönetim Kurulu & Aidat Planı */}
              <section className="rounded-[18px] bg-white dark:bg-[#242426] border border-black/[0.08] dark:border-white/[0.08] p-4 sm:p-5 space-y-4">
                <div className="pb-2.5 border-b border-black/[0.06] dark:border-white/[0.08]">
                  <h3 className="font-display text-ui-md font-bold text-[#1C1C1E] dark:text-white">
                    3. Şube, Yönetim Kurulu & Aidat Planı
                  </h3>
                  <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                    Üyeliğe kabul kararı, çalışma komisyonu ve yıllık aidat tahakkuku
                  </p>
                </div>

                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3.5">
                  <div>
                    <label htmlFor="reg-branch" className={labelClass}>
                      Bağlı Şube / Temsilcilik
                    </label>
                    <select
                      id="reg-branch"
                      value={branch}
                      onChange={(e) => setBranch(e.target.value)}
                      className={inputClass}
                    >
                      {branches.map((b) => (
                        <option key={b} value={b}>
                          {b}
                        </option>
                      ))}
                    </select>
                  </div>

                  <div>
                    <label htmlFor="reg-commission" className={labelClass}>
                      Çalışma Komisyonu
                    </label>
                    <select
                      id="reg-commission"
                      value={commission}
                      onChange={(e) => setCommission(e.target.value)}
                      className={inputClass}
                    >
                      <option value="Sosyal Yardım Komisyonu">Sosyal Yardım Komisyonu</option>
                      <option value="Eğitim & Burs Komisyonu">Eğitim & Burs Komisyonu</option>
                      <option value="Hukuk & Mevzuat">Hukuk & Mevzuat</option>
                      <option value="Kaynak Geliştirme">Kaynak Geliştirme</option>
                      <option value="Saha Lojistik">Saha Lojistik</option>
                      <option value="Dijital & Teknoloji">Dijital & Teknoloji</option>
                    </select>
                  </div>

                  <div>
                    <label htmlFor="reg-yk-no" className={labelClass}>
                      Yönetim Kurulu Karar No
                    </label>
                    <input
                      id="reg-yk-no"
                      type="text"
                      value={boardDecisionNo}
                      onChange={(e) => setBoardDecisionNo(e.target.value)}
                      className={`${inputClass} font-mono-num`}
                    />
                  </div>

                  <div>
                    <label htmlFor="reg-yk-date" className={labelClass}>
                      YK Kabul Karar Tarihi
                    </label>
                    <input
                      id="reg-yk-date"
                      type="date"
                      value={boardDecisionDate}
                      onChange={(e) => setBoardDecisionDate(e.target.value)}
                      className={`${inputClass} font-mono-num`}
                    />
                  </div>

                  <div>
                    <label htmlFor="reg-dues-period" className={labelClass}>
                      Aidat Periyodu
                    </label>
                    <select
                      id="reg-dues-period"
                      value={duesPeriod}
                      onChange={(e) =>
                        setDuesPeriod(e.target.value as 'Yıllık' | 'Aylık Otomatik')
                      }
                      className={inputClass}
                    >
                      <option value="Yıllık">Yıllık Tek Sefer</option>
                      <option value="Aylık Otomatik">Aylık Otomatik Talimat</option>
                    </select>
                  </div>

                  <div className="grid grid-cols-3 gap-2">
                    <div className="col-span-2">
                      <label htmlFor="reg-dues-amount" className={labelClass}>
                        Aidat Tutarı
                      </label>
                      <input
                        id="reg-dues-amount"
                        type="number"
                        min="0"
                        value={annualDuesAmount}
                        onChange={(e) => setAnnualDuesAmount(e.target.value)}
                        className={`${inputClass} font-mono-num font-semibold`}
                      />
                    </div>
                    <div>
                      <label htmlFor="reg-currency" className={labelClass}>
                        Döviz
                      </label>
                      <select
                        id="reg-currency"
                        value={currency}
                        onChange={(e) => setCurrency(e.target.value as CurrencyCode)}
                        className={`${inputClass} font-mono-num`}
                      >
                        <option value="TRY">TRY</option>
                        <option value="USD">USD</option>
                        <option value="EUR">EUR</option>
                        <option value="GBP">GBP</option>
                      </select>
                    </div>
                  </div>

                  <div className="sm:col-span-2">
                    <label htmlFor="reg-reference" className={labelClass}>
                      Öneren / Referans Üye (Opsiyonel)
                    </label>
                    <input
                      id="reg-reference"
                      type="text"
                      value={referenceMember}
                      onChange={(e) => setReferenceMember(e.target.value)}
                      placeholder="Örn. Kerem Başar"
                      className={inputClass}
                    />
                  </div>
                </div>

                <div className="pt-2 border-t border-black/[0.06] dark:border-white/[0.08] flex items-center justify-between gap-4">
                  <div>
                    <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white">
                      İlk Aidatı Şimdi Tahsil Et & Genel Kurul Oy Hakkını Aç
                    </div>
                    <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                      İşaretlendiğinde nakit defterine gelir kaydı otomatik işlenir
                    </div>
                  </div>
                  <IosSwitch
                    checked={collectNow}
                    onChange={setCollectNow}
                    label="İlk aidatı şimdi tahsil et"
                  />
                </div>
              </section>

              {/* 4. Yasal Onaylar & KVKK */}
              <section className="rounded-[18px] bg-white dark:bg-[#242426] border border-black/[0.08] dark:border-white/[0.08] divide-y divide-black/[0.06] dark:divide-white/[0.08]">
                <div className="px-4 sm:px-5 py-3.5 flex items-center justify-between gap-4">
                  <div>
                    <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white">
                      KVKK Aydınlatma Metni & Açık Rıza Onayı *
                    </div>
                    <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                      6698 sayılı Kanun kapsamında üye kişisel veri işleme izni
                    </div>
                  </div>
                  <IosSwitch checked={kvkkConsent} onChange={setKvkkConsent} label="KVKK onayı" />
                </div>

                <div className="px-4 sm:px-5 py-3.5 flex items-center justify-between gap-4">
                  <div>
                    <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white">
                      Dernek Tüzüğü & Etik Beyan Kabulü *
                    </div>
                    <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                      Üye hak ve yükümlülüklerini içeren dernek tüzüğü onayı
                    </div>
                  </div>
                  <IosSwitch checked={bylawConsent} onChange={setBylawConsent} label="Tüzük kabulü" />
                </div>

                <div className="px-4 sm:px-5 py-3.5 flex items-center justify-between gap-4">
                  <div>
                    <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white">
                      Genel Kurul Dijital Çağrı & Elektronik Tebligat
                    </div>
                    <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                      Toplantı çağrıları ve dijital aidat makbuzları SMS / E-posta ile iletilir
                    </div>
                  </div>
                  <IosSwitch
                    checked={digitalNoticeConsent}
                    onChange={setDigitalNoticeConsent}
                    label="Dijital tebligat izni"
                  />
                </div>
              </section>
            </div>

            {/* Right 4 columns: Live Apple Wallet Member Card & DERBİS Checklist */}
            <div className="lg:col-span-4 lg:sticky lg:top-0 space-y-4">
              <div className="rounded-[18px] bg-white dark:bg-[#242426] border border-black/[0.08] dark:border-white/[0.08] p-4 sm:p-5 space-y-4">
                <div className="flex items-start justify-between gap-3">
                  <div>
                    <div className="text-ui-base font-semibold text-[#007AFF] dark:text-[#0A84FF]">
                      Dijital Üye Kimliği
                    </div>
                    <div className="mt-1 font-display text-ui-md font-bold text-[#1C1C1E] dark:text-white">
                      {fullName.trim() || 'Yeni Üye Adayı'}
                    </div>
                    <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                      {memberType} · {branch}
                    </div>
                  </div>
                  <div className="w-10 h-10 rounded-[10px] bg-[#007AFF]/12 text-[#007AFF] dark:text-[#0A84FF] flex items-center justify-center shrink-0">
                    <QrCode className="w-5 h-5" />
                  </div>
                </div>

                <div className="rounded-[12px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.06] dark:border-transparent divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                  <div className="px-3 py-2.5 flex justify-between gap-2">
                    <span className="text-[#6E6E73] dark:text-[#98989D]">Komisyon</span>
                    <span className="font-medium text-[#1C1C1E] dark:text-white text-right">
                      {commission}
                    </span>
                  </div>
                  <div className="px-3 py-2.5 flex justify-between gap-2">
                    <span className="text-[#6E6E73] dark:text-[#98989D]">Aidat Planı</span>
                    <span className="font-mono-num font-semibold text-[#1C1C1E] dark:text-white text-right">
                      {formatMoney(duesNum, currency)} · {duesPeriod}
                    </span>
                  </div>
                  <div className="px-3 py-2.5 flex justify-between gap-2">
                    <span className="text-[#6E6E73] dark:text-[#98989D]">YK Karar No</span>
                    <span className="font-mono-num text-[#1C1C1E] dark:text-white">
                      {boardDecisionNo || '—'}
                    </span>
                  </div>
                  <div className="px-3 py-2.5 flex justify-between gap-2">
                    <span className="text-[#6E6E73] dark:text-[#98989D]">Oy Hakkı</span>
                    <span
                      className={`font-semibold ${
                        collectNow
                          ? 'text-[#248A3D] dark:text-[#30D158]'
                          : 'text-[#B25000] dark:text-[#FF9F0A]'
                      }`}
                    >
                      {collectNow ? 'Aktif Olacak' : 'Aidat Beklenecek'}
                    </span>
                  </div>
                </div>
              </div>

              <div className="rounded-[18px] bg-white dark:bg-[#242426] border border-black/[0.08] dark:border-white/[0.08] p-4 sm:p-5 space-y-3">
                <div className="flex items-center gap-2 text-ui-base font-bold text-[#1C1C1E] dark:text-white">
                  <ShieldCheck className="w-5 h-5 text-[#007AFF] dark:text-[#0A84FF]" />
                  <span>DERBİS Kayıt Kontrol Listesi</span>
                </div>

                <div className="space-y-2 text-ui-base">
                  {[
                    {
                      label: 'Ad Soyad & Kimlik/Vergi No (10-11 hane)',
                      ok: fullName.trim().length >= 3 && idDigitsOk,
                    },
                    { label: 'E-Posta, İl & Tebligat Adresi', ok: contactOk },
                    { label: 'Yönetim Kurulu Karar Kaydı', ok: boardOk },
                    { label: 'KVKK & Dernek Tüzüğü Onayı', ok: legalOk },
                  ].map((item) => (
                    <div key={item.label} className="flex items-center gap-2">
                      {item.ok ? (
                        <CheckCircle2 className="w-4 h-4 text-[#248A3D] dark:text-[#30D158] shrink-0" />
                      ) : (
                        <Circle className="w-4 h-4 text-[#C7C7CC] dark:text-[#48484A] shrink-0" />
                      )}
                      <span
                        className={
                          item.ok
                            ? 'text-[#1C1C1E] dark:text-white font-medium'
                            : 'text-[#6E6E73] dark:text-[#98989D]'
                        }
                      >
                        {item.label}
                      </span>
                    </div>
                  ))}
                </div>
              </div>
            </div>
          </div>
        </div>

        {/* Sticky Sheet Footer */}
        <div className="px-5 sm:px-6 py-3.5 bg-white/90 dark:bg-[#1C1C1E]/95 border-t border-black/[0.06] dark:border-white/[0.08] flex flex-col sm:flex-row sm:items-center justify-between gap-3 shrink-0">
          <div className="min-w-0">
            {error ? (
              <p role="alert" className="text-ui-base font-medium text-[#D70015] dark:text-[#FF453A]">
                {error}
              </p>
            ) : (
              <span className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                Zorunlu alanlar (*) doldurulduğunda DERBİS sicil kaydı otomatik oluşturulur.
              </span>
            )}
          </div>
          <div className="flex items-center justify-end gap-2.5 shrink-0">
            <TactileButton type="button" variant="secondary" size="md" onClick={onCancel}>
              Vazgeç
            </TactileButton>
            <TactileButton type="submit" variant="primary" size="md">
              Üye Kaydını Tamamla
            </TactileButton>
          </div>
        </div>
      </form>
    </div>
  );
};
