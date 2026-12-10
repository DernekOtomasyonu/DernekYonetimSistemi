import React, { useState } from 'react';
import { ArrowRight, UserPlus, X } from 'lucide-react';
import {
  CampaignRecord,
  CurrencyCode,
  QurbaniPeriod,
  QurbaniType,
} from '../types/erp';
import { validateNewDonation } from '../utils/erpLogic';
import { SegmentedControl } from './IosControls';
import { TactileButton } from './TactileButton';

export type QuickActionKind = 'donation' | 'kurban' | 'member' | 'cash-aid';

interface ActionModalProps {
  open: boolean;
  initialKind?: QuickActionKind;
  campaigns: CampaignRecord[];
  onClose: () => void;
  onOpenDetailedMember: () => void;
  onAddDonation: (payload: {
    donorName: string;
    campaign: string;
    amount: number;
    currency: CurrencyCode;
    restriction: 'Şartsız' | 'Şartlı (Proje Bazlı)';
    fundingMode: 'Sabit' | 'Esnek';
  }) => void;
  onAddQurbani: (payload: {
    donorName: string;
    donorPhone: string;
    period: QurbaniPeriod;
    qurbaniType: QurbaniType;
    country: string;
    region: string;
    shares: number;
    amountTRY: number;
  }) => void;
  onAddCashAid: (payload: {
    beneficiaryName: string;
    householdSize: number;
    aidProgram: 'Eğitim Bursu' | 'Kira & Barınma' | 'Sağlık Desteği' | 'Acil Nakdi Yardım';
    city: string;
    amountTRY: number;
  }) => void;
}

export const ActionModal: React.FC<ActionModalProps> = ({
  open,
  initialKind = 'donation',
  campaigns,
  onClose,
  onOpenDetailedMember,
  onAddDonation,
  onAddQurbani,
  onAddCashAid,
}) => {
  const [kind, setKind] = useState<QuickActionKind>(initialKind);
  const [error, setError] = useState<string | null>(null);

  const [donorName, setDonorName] = useState('');
  const [campaign, setCampaign] = useState(campaigns[0]?.title || 'Anadolu Kış Destek Fonu');
  const [donationAmount, setDonationAmount] = useState('2500');
  const [donationCurrency, setDonationCurrency] = useState<CurrencyCode>('TRY');
  const [restriction, setRestriction] = useState<'Şartsız' | 'Şartlı (Proje Bazlı)'>(
    'Şartlı (Proje Bazlı)'
  );
  const [fundingMode, setFundingMode] = useState<'Sabit' | 'Esnek'>('Esnek');

  const [qurbaniDonor, setQurbaniDonor] = useState('');
  const [qurbaniPhone, setQurbaniPhone] = useState('+90 532 ');
  const [qurbaniPeriod, setQurbaniPeriod] = useState<QurbaniPeriod>('Yıl İçi Kurban');
  const [qurbaniType, setQurbaniType] = useState<QurbaniType>('Adak');
  const [qurbaniCountry, setQurbaniCountry] = useState('Tanzanya');
  const [qurbaniShares, setQurbaniShares] = useState('1');
  const [qurbaniAmount, setQurbaniAmount] = useState('5500');

  const [beneficiaryName, setBeneficiaryName] = useState('');
  const [householdSize, setHouseholdSize] = useState('3');
  const [aidProgram, setAidProgram] = useState<
    'Eğitim Bursu' | 'Kira & Barınma' | 'Sağlık Desteği' | 'Acil Nakdi Yardım'
  >('Acil Nakdi Yardım');
  const [city, setCity] = useState('İstanbul');
  const [aidAmount, setAidAmount] = useState('5000');

  if (!open) return null;

  const regionByCountry: Record<string, string> = {
    Türkiye: 'Güneydoğu Anadolu · Gaziantep',
    Tanzanya: 'Doğu Afrika · Arusha',
    Somali: 'Doğu Afrika · Mogadişu',
    Bangladeş: "Güney Asya · Cox's Bazar",
    'Filistin (Gazze)': 'Ortadoğu · Güney Gazze',
  };

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);

    if (kind === 'donation') {
      const amountNum = Number(donationAmount);
      const v = validateNewDonation(amountNum, donorName, campaign);
      if (!v.valid) {
        setError(v.error || 'Geçersiz bağış bilgisi.');
        return;
      }
      onAddDonation({
        donorName: donorName.trim(),
        campaign,
        amount: amountNum,
        currency: donationCurrency,
        restriction,
        fundingMode,
      });
      setDonorName('');
      onClose();
      return;
    }

    if (kind === 'kurban') {
      const sharesNum = Math.max(1, Number(qurbaniShares) || 1);
      const amountNum = Number(qurbaniAmount);
      if (!qurbaniDonor.trim() || amountNum <= 0) {
        setError('Kurban bağışçısı adı ve geçerli tutar zorunludur.');
        return;
      }
      onAddQurbani({
        donorName: qurbaniDonor.trim(),
        donorPhone: qurbaniPhone.trim() || '+90 532 000 00 00',
        period: qurbaniPeriod,
        qurbaniType,
        country: qurbaniCountry,
        region: regionByCountry[qurbaniCountry] || 'Saha Bölgesi',
        shares: sharesNum,
        amountTRY: amountNum,
      });
      setQurbaniDonor('');
      onClose();
      return;
    }

    if (kind === 'cash-aid') {
      const amountNum = Number(aidAmount);
      if (!beneficiaryName.trim() || amountNum <= 0) {
        setError('İhtiyaç sahibi adı ve geçerli tutar zorunludur.');
        return;
      }
      onAddCashAid({
        beneficiaryName: beneficiaryName.trim(),
        householdSize: Math.max(1, Number(householdSize) || 1),
        aidProgram,
        city: city.trim() || 'İstanbul',
        amountTRY: amountNum,
      });
      setBeneficiaryName('');
      onClose();
    }
  };

  const inputClass =
    'w-full rounded-[12px] px-3.5 py-2.5 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white focus:outline-none focus:ring-2 focus:ring-[#007AFF]/50';
  const labelClass = 'block text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] mb-1';

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-labelledby="quick-action-modal-title"
      className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/40 dark:bg-black/65 backdrop-blur-xs"
    >
      <div className="w-full max-w-xl rounded-[22px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.1] p-6 space-y-5 shadow-2xl max-h-[92vh] overflow-y-auto">
        <div className="flex items-center justify-between">
          <h2
            id="quick-action-modal-title"
            className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white"
          >
            Yeni İşlem Oluştur
          </h2>
          <button
            type="button"
            onClick={onClose}
            aria-label="Pencereyi kapat"
            className="ios-press w-9 h-9 rounded-full bg-[#F4F4F6] dark:bg-[#2C2C2E] border border-black/[0.06] dark:border-transparent flex items-center justify-center text-[#6E6E73] dark:text-[#AEAEB2] cursor-pointer"
          >
            <X className="w-5 h-5" />
          </button>
        </div>

        <div className="flex justify-center">
          <SegmentedControl
            ariaLabel="İşlem türü seçimi"
            value={kind}
            onChange={(val) => {
              setKind(val);
              setError(null);
            }}
            options={[
              { id: 'donation', label: 'Bağış' },
              { id: 'kurban', label: 'Kurban' },
              { id: 'member', label: 'Üye' },
              { id: 'cash-aid', label: 'Nakdi Yardım' },
            ]}
          />
        </div>

        <form onSubmit={handleSubmit} className="space-y-4">
          {kind === 'donation' && (
            <>
              <div>
                <label htmlFor="modal-donor-name" className={labelClass}>
                  Bağışçı Adı / Kurum
                </label>
                <input
                  id="modal-donor-name"
                  type="text"
                  value={donorName}
                  onChange={(e) => setDonorName(e.target.value)}
                  placeholder="Örn. Ayşe Yılmaz veya ABC Holding"
                  className={inputClass}
                />
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label htmlFor="modal-donation-amount" className={labelClass}>
                    Tutar
                  </label>
                  <input
                    id="modal-donation-amount"
                    type="number"
                    min="1"
                    value={donationAmount}
                    onChange={(e) => setDonationAmount(e.target.value)}
                    className={`${inputClass} font-mono-num`}
                  />
                </div>
                <div>
                  <label htmlFor="modal-donation-currency" className={labelClass}>
                    Para Birimi
                  </label>
                  <select
                    id="modal-donation-currency"
                    value={donationCurrency}
                    onChange={(e) => setDonationCurrency(e.target.value as CurrencyCode)}
                    className={inputClass}
                  >
                    <option value="TRY">TRY (₺)</option>
                    <option value="USD">USD ($)</option>
                    <option value="EUR">EUR (€)</option>
                    <option value="GBP">GBP (£)</option>
                  </select>
                </div>
              </div>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div>
                  <label htmlFor="modal-donation-campaign" className={labelClass}>
                    Kampanya / Fon
                  </label>
                  <select
                    id="modal-donation-campaign"
                    value={campaign}
                    onChange={(e) => setCampaign(e.target.value)}
                    className={inputClass}
                  >
                    {campaigns.map((c) => (
                      <option key={c.id} value={c.title}>
                        {c.title}
                      </option>
                    ))}
                  </select>
                </div>
                <div>
                  <label htmlFor="modal-donation-mode" className={labelClass}>
                    Sabit / Esnek Tipi
                  </label>
                  <select
                    id="modal-donation-mode"
                    value={fundingMode}
                    onChange={(e) => setFundingMode(e.target.value as 'Sabit' | 'Esnek')}
                    className={inputClass}
                  >
                    <option value="Sabit">Sabit Paket Bağışı</option>
                    <option value="Esnek">Esnek Tutar Bağışı</option>
                  </select>
                </div>
              </div>
              <div>
                <label htmlFor="modal-donation-restriction" className={labelClass}>
                  Fon Kısıt Durumu
                </label>
                <select
                  id="modal-donation-restriction"
                  value={restriction}
                  onChange={(e) =>
                    setRestriction(e.target.value as 'Şartsız' | 'Şartlı (Proje Bazlı)')
                  }
                  className={inputClass}
                >
                  <option value="Şartlı (Proje Bazlı)">Şartlı (Proje Bazlı)</option>
                  <option value="Şartsız">Şartsız</option>
                </select>
              </div>
            </>
          )}

          {kind === 'kurban' && (
            <>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div>
                  <label htmlFor="modal-qurbani-donor" className={labelClass}>
                    Vekalet Veren Bağışçı *
                  </label>
                  <input
                    id="modal-qurbani-donor"
                    type="text"
                    value={qurbaniDonor}
                    onChange={(e) => setQurbaniDonor(e.target.value)}
                    placeholder="Örn. Ahmet Selim Karahan"
                    className={inputClass}
                  />
                </div>
                <div>
                  <label htmlFor="modal-qurbani-phone" className={labelClass}>
                    Video İletim Telefonu
                  </label>
                  <input
                    id="modal-qurbani-phone"
                    type="text"
                    value={qurbaniPhone}
                    onChange={(e) => setQurbaniPhone(e.target.value)}
                    className={`${inputClass} font-mono-num`}
                  />
                </div>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div>
                  <label htmlFor="modal-qurbani-period" className={labelClass}>
                    Kurban Dönemi
                  </label>
                  <select
                    id="modal-qurbani-period"
                    value={qurbaniPeriod}
                    onChange={(e) => setQurbaniPeriod(e.target.value as QurbaniPeriod)}
                    className={inputClass}
                  >
                    <option value="Kurban Bayramı">Kurban Bayramı</option>
                    <option value="Yıl İçi Kurban">Yıl İçi Kurban</option>
                  </select>
                </div>
                <div>
                  <label htmlFor="modal-qurbani-type" className={labelClass}>
                    Kurban Türü
                  </label>
                  <select
                    id="modal-qurbani-type"
                    value={qurbaniType}
                    onChange={(e) => setQurbaniType(e.target.value as QurbaniType)}
                    className={inputClass}
                  >
                    <option value="Vacip">Vacip</option>
                    <option value="Adak">Adak</option>
                    <option value="Akika">Akika</option>
                    <option value="Şükür">Şükür</option>
                    <option value="Nafile">Nafile</option>
                  </select>
                </div>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
                <div>
                  <label htmlFor="modal-qurbani-country" className={labelClass}>
                    Ülke / Bölge
                  </label>
                  <select
                    id="modal-qurbani-country"
                    value={qurbaniCountry}
                    onChange={(e) => setQurbaniCountry(e.target.value)}
                    className={inputClass}
                  >
                    <option value="Tanzanya">Tanzanya (Afrika)</option>
                    <option value="Somali">Somali (Afrika)</option>
                    <option value="Bangladeş">Bangladeş (Asya)</option>
                    <option value="Filistin (Gazze)">Filistin (Gazze)</option>
                    <option value="Türkiye">Türkiye (Yurt İçi)</option>
                  </select>
                </div>
                <div>
                  <label htmlFor="modal-qurbani-shares" className={labelClass}>
                    Hisse Adedi
                  </label>
                  <input
                    id="modal-qurbani-shares"
                    type="number"
                    min="1"
                    value={qurbaniShares}
                    onChange={(e) => setQurbaniShares(e.target.value)}
                    className={`${inputClass} font-mono-num`}
                  />
                </div>
                <div>
                  <label htmlFor="modal-qurbani-amount" className={labelClass}>
                    Toplam (₺)
                  </label>
                  <input
                    id="modal-qurbani-amount"
                    type="number"
                    min="1"
                    value={qurbaniAmount}
                    onChange={(e) => setQurbaniAmount(e.target.value)}
                    className={`${inputClass} font-mono-num`}
                  />
                </div>
              </div>
            </>
          )}

          {kind === 'member' && (
            <div className="rounded-[16px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] p-5 space-y-4">
              <div className="flex items-start gap-3.5">
                <div className="w-11 h-11 rounded-[12px] bg-[#007AFF]/12 text-[#007AFF] dark:text-[#0A84FF] flex items-center justify-center shrink-0">
                  <UserPlus className="w-6 h-6" />
                </div>
                <div className="space-y-1">
                  <h3 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                    5253 & DERBİS Uyumlu Üye Kaydı
                  </h3>
                  <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D] leading-relaxed">
                    T.C. Kimlik / Vergi No, ikametgah adresi, çalışma komisyonu, Yönetim Kurulu kabul
                    kararı ve KVKK onaylarını içeren kapsamlı sicil formu açılır.
                  </p>
                </div>
              </div>
              <TactileButton
                type="button"
                variant="primary"
                size="lg"
                className="w-full"
                onClick={onOpenDetailedMember}
              >
                <span>Detaylı Üye Kayıt Ekranını Aç</span>
                <ArrowRight className="w-5 h-5" />
              </TactileButton>
            </div>
          )}

          {kind === 'cash-aid' && (
            <>
              <div>
                <label htmlFor="modal-aid-name" className={labelClass}>
                  İhtiyaç Sahibi / Hane Temsilcisi
                </label>
                <input
                  id="modal-aid-name"
                  type="text"
                  value={beneficiaryName}
                  onChange={(e) => setBeneficiaryName(e.target.value)}
                  placeholder="Örn. Hatice Aydın (4 Kişilik Hane)"
                  className={inputClass}
                />
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label htmlFor="modal-aid-program" className={labelClass}>
                    Yardım Programı
                  </label>
                  <select
                    id="modal-aid-program"
                    value={aidProgram}
                    onChange={(e) =>
                      setAidProgram(
                        e.target.value as
                          | 'Eğitim Bursu'
                          | 'Kira & Barınma'
                          | 'Sağlık Desteği'
                          | 'Acil Nakdi Yardım'
                      )
                    }
                    className={inputClass}
                  >
                    <option value="Acil Nakdi Yardım">Acil Nakdi Yardım</option>
                    <option value="Eğitim Bursu">Eğitim Bursu</option>
                    <option value="Kira & Barınma">Kira & Barınma</option>
                    <option value="Sağlık Desteği">Sağlık Desteği</option>
                  </select>
                </div>
                <div>
                  <label htmlFor="modal-aid-amount" className={labelClass}>
                    Tutar (₺)
                  </label>
                  <input
                    id="modal-aid-amount"
                    type="number"
                    min="1"
                    value={aidAmount}
                    onChange={(e) => setAidAmount(e.target.value)}
                    className={`${inputClass} font-mono-num`}
                  />
                </div>
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label htmlFor="modal-aid-city" className={labelClass}>
                    Şehir
                  </label>
                  <input
                    id="modal-aid-city"
                    type="text"
                    value={city}
                    onChange={(e) => setCity(e.target.value)}
                    className={inputClass}
                  />
                </div>
                <div>
                  <label htmlFor="modal-aid-household" className={labelClass}>
                    Hane Büyüklüğü
                  </label>
                  <input
                    id="modal-aid-household"
                    type="number"
                    min="1"
                    value={householdSize}
                    onChange={(e) => setHouseholdSize(e.target.value)}
                    className={`${inputClass} font-mono-num`}
                  />
                </div>
              </div>
            </>
          )}

          {error && (
            <p role="alert" className="text-ui-base font-medium text-[#D70015] dark:text-[#FF453A]">
              {error}
            </p>
          )}

          {kind !== 'member' && (
            <div className="flex items-center justify-end gap-2.5 pt-2">
              <TactileButton variant="secondary" onClick={onClose}>
                İptal
              </TactileButton>
              <TactileButton type="submit" variant="primary">
                Kaydı Onayla
              </TactileButton>
            </div>
          )}
        </form>
      </div>
    </div>
  );
};
