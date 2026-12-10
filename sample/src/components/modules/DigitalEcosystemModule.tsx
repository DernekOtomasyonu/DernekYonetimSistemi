import React, { useState } from 'react';
import { Check, Globe, Plus, Smartphone } from 'lucide-react';
import { CurrencyCode, ErpDataset, ModuleId } from '../../types/erp';
import { formatMoney } from '../../utils/erpLogic';
import { IosSwitch, SegmentedControl } from '../IosControls';
import { StatusLabel } from '../StatusLabel';
import { TactileButton } from '../TactileButton';

interface DigitalEcosystemModuleProps {
  activeModule: Extract<
    ModuleId,
    | 'web-mobil'
    | 'online-bagis'
    | 'icerik-yonetimi'
    | 'ozel-mobil'
    | 'bagis-portali'
    | 'web-seo'
  >;
  data: ErpDataset;
  currency: CurrencyCode;
  onSelectModule: (id: ModuleId) => void;
  onToggleChannel: (channelId: string) => void;
  onAddArticle: (payload: {
    title: string;
    channel: 'Web Blog' | 'Faaliyet Raporu' | 'Duyuru' | 'E-Bülten';
    language: 'TR' | 'EN' | 'DE' | 'AR';
  }) => void;
  onSubmitOnlineCheckout: (payload: {
    donorName: string;
    campaign: string;
    amount: number;
    currency: CurrencyCode;
  }) => void;
}

export const DigitalEcosystemModule: React.FC<DigitalEcosystemModuleProps> = ({
  activeModule,
  data,
  currency,
  onSelectModule,
  onToggleChannel,
  onAddArticle,
  onSubmitOnlineCheckout,
}) => {
  const [articleTitle, setArticleTitle] = useState('');
  const [articleChannel, setArticleChannel] = useState<
    'Web Blog' | 'Faaliyet Raporu' | 'Duyuru' | 'E-Bülten'
  >('Web Blog');
  const [articleLang, setArticleLang] = useState<'TR' | 'EN' | 'DE' | 'AR'>('TR');

  const [checkoutAmount, setCheckoutAmount] = useState('1000');
  const [checkoutDonor, setCheckoutDonor] = useState('Zeynep Yılmaz');
  const [checkoutRecurring, setCheckoutRecurring] = useState(true);
  const [checkoutDone, setCheckoutDone] = useState<string | null>(null);

  const [seoTitle, setSeoTitle] = useState(
    'DernekOtomasyonu İnsani Yardım Derneği — Şeffaf Bağış & Dayanışma'
  );
  const [seoSaved, setSeoSaved] = useState(false);

  const hubNav = (
    <div className="pb-1">
      <SegmentedControl
        ariaLabel="Dijital Ekosistem Alt Modülleri"
        value={activeModule}
        onChange={onSelectModule}
        options={[
          { id: 'web-mobil', label: 'Genel Bakış' },
          { id: 'online-bagis', label: 'Online Bağış' },
          { id: 'icerik-yonetimi', label: 'İçerik CMS' },
          { id: 'ozel-mobil', label: 'Mobil App' },
          { id: 'bagis-portali', label: 'Üye Portalı' },
          { id: 'web-seo', label: 'Web & SEO' },
        ]}
      />
    </div>
  );

  if (activeModule === 'web-mobil') {
    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Web Sitesi & Mobil Uygulama
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Online bağış, içerik üretimi, özel iOS/Android uygulama, üye portalı ve SEO yönetimi
          </p>
        </div>

        {hubNav}

        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
          {data.digitalChannels.map((ch) => (
            <div
              key={ch.id}
              className="p-5 rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] space-y-4"
            >
              <div className="flex items-start justify-between gap-3">
                <div>
                  <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">{ch.platform}</div>
                  <h2 className="mt-0.5 font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                    {ch.channelName}
                  </h2>
                </div>
                <IosSwitch
                  checked={ch.enabled}
                  onChange={() => onToggleChannel(ch.id)}
                  label={`${ch.channelName} durumunu değiştir`}
                />
              </div>

              <p className="text-ui-base text-[#6E6E73] dark:text-[#AEAEB2]">{ch.primaryFeature}</p>

              <div className="grid grid-cols-3 gap-3 pt-3 border-t border-black/[0.06] dark:border-white/[0.08] text-ui-base font-mono-num">
                <div>
                  <div className="text-[#6E6E73] dark:text-[#98989D]">Aylık Kullanıcı</div>
                  <div className="mt-0.5 font-bold text-[#1C1C1E] dark:text-white">
                    {ch.activeUsers.toLocaleString('tr-TR')}
                  </div>
                </div>
                <div>
                  <div className="text-[#6E6E73] dark:text-[#98989D]">Dönüşüm</div>
                  <div className="mt-0.5 font-bold text-[#248A3D] dark:text-[#30D158]">
                    %{ch.conversionRatePct}
                  </div>
                </div>
                <div>
                  <div className="text-[#6E6E73] dark:text-[#98989D]">Erişilebilirlik</div>
                  <div className="mt-0.5 font-bold text-[#1C1C1E] dark:text-white">
                    %{ch.uptimePct}
                  </div>
                </div>
              </div>
            </div>
          ))}
        </div>
      </div>
    );
  }

  if (activeModule === 'online-bagis') {
    const handlePay = (e: React.FormEvent) => {
      e.preventDefault();
      const val = Number(checkoutAmount) || 0;
      if (!checkoutDonor.trim() || val <= 0) return;
      onSubmitOnlineCheckout({
        donorName: checkoutDonor.trim(),
        campaign: data.campaigns[0]?.title || 'Anadolu Kış Destek Fonu',
        amount: val,
        currency,
      });
      setCheckoutDone(`${formatMoney(val, currency)} tutarında online ödeme simülasyonu tamamlandı.`);
      setTimeout(() => setCheckoutDone(null), 4000);
    };

    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Online Bağış & Ödeme
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            3D Secure sanal POS, aylık düzenli talimat ve çoklu para birimi bağış vitrini
          </p>
        </div>

        {hubNav}

        <div className="grid grid-cols-1 lg:grid-cols-12 gap-5">
          <form
            onSubmit={handlePay}
            className="lg:col-span-6 p-5 rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] space-y-4"
          >
            <div className="flex items-center justify-between gap-2">
              <h2 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                Canlı Bağış Checkout Vitrini
              </h2>
              <span className="text-ui-base font-mono-num text-[#6E6E73] dark:text-[#98989D]">
                256-Bit SSL · iyzico
              </span>
            </div>

            <div className="grid grid-cols-2 sm:grid-cols-4 gap-2">
              {['250', '500', '1000', '2500'].map((preset) => (
                <button
                  key={preset}
                  type="button"
                  onClick={() => setCheckoutAmount(preset)}
                  className={`ios-press py-2.5 px-2 rounded-[12px] font-mono-num text-ui-base font-semibold cursor-pointer ${
                    checkoutAmount === preset
                      ? 'bg-[#007AFF] dark:bg-[#0A84FF] text-white'
                      : 'bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white'
                  }`}
                >
                  {formatMoney(Number(preset), currency)}
                </button>
              ))}
            </div>

            <div>
              <label
                htmlFor="online-checkout-amount"
                className="block text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] mb-1"
              >
                Özel Bağış Tutarı ({currency})
              </label>
              <input
                id="online-checkout-amount"
                type="number"
                min="1"
                value={checkoutAmount}
                onChange={(e) => setCheckoutAmount(e.target.value)}
                className="w-full font-mono-num rounded-[12px] px-3.5 py-2.5 text-ui-md font-bold bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white focus:outline-none focus:ring-2 focus:ring-[#007AFF]/45"
              />
            </div>

            <div>
              <label
                htmlFor="online-checkout-donor"
                className="block text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] mb-1"
              >
                Bağışçı Adı Soyadı
              </label>
              <input
                id="online-checkout-donor"
                type="text"
                value={checkoutDonor}
                onChange={(e) => setCheckoutDonor(e.target.value)}
                className="w-full rounded-[12px] px-3.5 py-2.5 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white focus:outline-none focus:ring-2 focus:ring-[#007AFF]/45"
              />
            </div>

            <div className="flex items-center justify-between py-1">
              <span className="text-ui-base text-[#1C1C1E] dark:text-white">
                Aylık düzenli bağış talimatı
              </span>
              <IosSwitch
                checked={checkoutRecurring}
                onChange={setCheckoutRecurring}
                label="Aylık düzenli bağış talimatı"
              />
            </div>

            {checkoutDone && (
              <div className="flex items-center gap-2 text-ui-base font-medium text-[#248A3D] dark:text-[#30D158]">
                <Check className="w-4 h-4 shrink-0" />
                <span>{checkoutDone}</span>
              </div>
            )}

            <TactileButton type="submit" variant="primary" size="lg" className="w-full">
              Ödemeyi Tamamla ve Makbuz Üret
            </TactileButton>
          </form>

          <div className="lg:col-span-6 p-5 rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] space-y-4">
            <h2 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
              Ödeme Geçidi Kuralları
            </h2>
            <div className="divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
              <div className="py-3 flex justify-between gap-3">
                <span className="text-[#6E6E73] dark:text-[#98989D]">Tekrarlanan Ödeme Koruması</span>
                <span className="font-semibold text-[#1C1C1E] dark:text-white">Idempotent Key</span>
              </div>
              <div className="py-3 flex justify-between gap-3">
                <span className="text-[#6E6E73] dark:text-[#98989D]">Otomatik Makbuz</span>
                <span className="font-semibold text-[#1C1C1E] dark:text-white">E-Posta & SMS PDF</span>
              </div>
              <div className="py-3 flex justify-between gap-3">
                <span className="text-[#6E6E73] dark:text-[#98989D]">Desteklenen Dövizler</span>
                <span className="font-mono-num font-semibold text-[#1C1C1E] dark:text-white">
                  TRY · USD · EUR · GBP
                </span>
              </div>
              <div className="py-3 flex justify-between gap-3">
                <span className="text-[#6E6E73] dark:text-[#98989D]">Komisyon Oranı</span>
                <span className="font-mono-num font-semibold text-[#248A3D] dark:text-[#30D158]">
                  %0.89 STK Tarifesi
                </span>
              </div>
            </div>
          </div>
        </div>
      </div>
    );
  }

  if (activeModule === 'icerik-yonetimi') {
    const handlePublish = (e: React.FormEvent) => {
      e.preventDefault();
      if (!articleTitle.trim()) return;
      onAddArticle({
        title: articleTitle.trim(),
        channel: articleChannel,
        language: articleLang,
      });
      setArticleTitle('');
    };

    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            İçerik Üretimi ve Yönetimi
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Çok dilli faaliyet raporları, duyurular, saha hikayeleri ve e-bülten yayın akışı
          </p>
        </div>

        {hubNav}

        <form
          onSubmit={handlePublish}
          className="p-5 rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] flex flex-col md:flex-row items-stretch md:items-end gap-3"
        >
          <div className="flex-1">
            <label
              htmlFor="cms-article-title"
              className="block text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] mb-1"
            >
              Yeni İçerik Başlığı
            </label>
            <input
              id="cms-article-title"
              type="text"
              value={articleTitle}
              onChange={(e) => setArticleTitle(e.target.value)}
              placeholder="Örn. 2026 Kış Yardım Dağıtım Bilançosu"
              className="w-full rounded-[12px] px-3.5 py-2.5 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white focus:outline-none focus:ring-2 focus:ring-[#007AFF]/45"
            />
          </div>
          <div>
            <label
              htmlFor="cms-channel"
              className="block text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] mb-1"
            >
              Kanal
            </label>
            <select
              id="cms-channel"
              value={articleChannel}
              onChange={(e) =>
                setArticleChannel(
                  e.target.value as 'Web Blog' | 'Faaliyet Raporu' | 'Duyuru' | 'E-Bülten'
                )
              }
              className="rounded-[12px] px-3 py-2.5 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white"
            >
              <option value="Web Blog">Web Blog</option>
              <option value="Faaliyet Raporu">Faaliyet Raporu</option>
              <option value="Duyuru">Duyuru</option>
              <option value="E-Bülten">E-Bülten</option>
            </select>
          </div>
          <div>
            <label
              htmlFor="cms-lang"
              className="block text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] mb-1"
            >
              Dil
            </label>
            <select
              id="cms-lang"
              value={articleLang}
              onChange={(e) => setArticleLang(e.target.value as 'TR' | 'EN' | 'DE' | 'AR')}
              className="rounded-[12px] px-3 py-2.5 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white"
            >
              <option value="TR">TR</option>
              <option value="EN">EN</option>
              <option value="DE">DE</option>
              <option value="AR">AR</option>
            </select>
          </div>
          <TactileButton type="submit" variant="primary" size="md">
            <Plus className="w-4 h-4" aria-hidden="true" />
            <span>Yayınla</span>
          </TactileButton>
        </form>

        <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[760px] text-left border-collapse">
              <thead>
                <tr className="border-b border-black/[0.06] dark:border-white/[0.08] text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                  <th className="py-3.5 px-5 font-medium">Başlık</th>
                  <th className="py-3.5 px-3 font-medium">Kanal & Dil</th>
                  <th className="py-3.5 px-3 font-medium text-right">Okunma</th>
                  <th className="py-3.5 px-3 font-medium text-right">SEO Puanı</th>
                  <th className="py-3.5 px-5 font-medium text-right">Durum</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                {data.articles.map((art) => (
                  <tr
                    key={art.id}
                    className="hover:bg-black/[0.02] dark:hover:bg-white/[0.03] transition-colors"
                  >
                    <td className="py-3.5 px-5">
                      <div className="font-semibold text-[#1C1C1E] dark:text-white">
                        {art.title}
                      </div>
                      <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                        {art.author} · {art.publishedDate}
                      </div>
                    </td>
                    <td className="py-3.5 px-3 text-ui-base text-[#6E6E73] dark:text-[#AEAEB2]">
                      {art.channel} · {art.language}
                    </td>
                    <td className="py-3.5 px-3 text-right font-mono-num text-[#1C1C1E] dark:text-white">
                      {art.views.toLocaleString('tr-TR')}
                    </td>
                    <td className="py-3.5 px-3 text-right font-mono-num font-semibold text-[#1C1C1E] dark:text-white">
                      {art.seoScore}/100
                    </td>
                    <td className="py-3.5 px-5 text-right">
                      <StatusLabel status={art.status} />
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

  if (activeModule === 'ozel-mobil') {
    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Özel Mobil Uygulama (iOS & Android)
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Üye, gönüllü ve saha ekipleri için çevrimdışı senkronizasyonlu mobil deneyim
          </p>
        </div>

        {hubNav}

        <div className="grid grid-cols-1 lg:grid-cols-12 gap-5">
          <div className="lg:col-span-7 p-5 rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] space-y-3">
            <h2 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
              Mobil Modül Yapılandırması
            </h2>
            <div className="divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
              {[
                {
                  name: 'QR Dijital Üye Kimlik Kartı',
                  desc: 'Etkinlik ve Genel Kurul girişlerinde anlık QR doğrulama',
                },
                {
                  name: 'Çevrimdışı Saha Yardım Dağıtımı',
                  desc: 'İnternet kesintisinde şifreli yerel kayıt ve otomatik eşitleme',
                },
                {
                  name: 'Anlık Bildirim (Push) Kampanyaları',
                  desc: 'Acil yardım çağrıları ve aidat hatırlatmaları',
                },
                {
                  name: 'Biyometrik Giriş & Mobil Onay',
                  desc: 'Face ID / Touch ID ile yönetim kurulu harcama onayları',
                },
              ].map((feat) => (
                <div key={feat.name} className="py-3.5 flex items-center justify-between gap-4">
                  <div>
                    <div className="font-semibold text-[#1C1C1E] dark:text-white">{feat.name}</div>
                    <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">{feat.desc}</div>
                  </div>
                  <StatusLabel status="Aktif" />
                </div>
              ))}
            </div>
          </div>

          <div className="lg:col-span-5 p-6 rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] flex flex-col items-center justify-center text-center space-y-4">
            <div className="w-16 h-16 rounded-[18px] bg-[#007AFF] text-white flex items-center justify-center shadow-md">
              <Smartphone className="w-8 h-8" />
            </div>
            <div className="space-y-1">
              <div className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                DernekOtomasyonu iOS & Android
              </div>
              <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D] font-mono-num">
                iOS 18+ · Android 14+ · 9.640 Aktif Cihaz
              </div>
            </div>
            <TactileButton variant="soft" size="sm" onClick={() => onSelectModule('web-mobil')}>
              Kanal Metriklerine Dön
            </TactileButton>
          </div>
        </div>
      </div>
    );
  }

  if (activeModule === 'bagis-portali') {
    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Bağış & Aidat Portalı
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Üye ve bağışçıların kendi aidatlarını, makbuzlarını ve KVKK izinlerini yönettiği portal
          </p>
        </div>

        {hubNav}

        <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
          <div className="p-5 rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] space-y-1.5">
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Portal Üye Girişi</div>
            <div className="font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
              18.420
            </div>
            <div className="text-ui-base text-[#248A3D] dark:text-[#30D158]">Aylık tekil oturum</div>
          </div>
          <div className="p-5 rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] space-y-1.5">
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Dijital Makbuz</div>
            <div className="font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
              4.910
            </div>
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Otomatik PDF üretimi</div>
          </div>
          <div className="p-5 rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] space-y-1.5">
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Self-Servis Tahsilat</div>
            <div className="font-mono-num text-ui-xl font-bold text-[#007AFF] dark:text-[#0A84FF]">
              %74
            </div>
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Doğrudan portal ödemesi</div>
          </div>
        </div>
      </div>
    );
  }

  // web-seo
  return (
    <div className="space-y-5">
      <div>
        <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
          Dernek Web Sitesi ve SEO
        </h1>
        <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
          Kurumsal web sitesi meta başlıkları, yapısal veri ve organik arama görünürlüğü
        </p>
      </div>

      {hubNav}

      <div className="p-6 rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] space-y-4 max-w-2xl">
        <div className="flex items-center gap-2 text-ui-base font-bold text-[#1C1C1E] dark:text-white">
          <Globe className="w-4 h-4 text-[#007AFF] dark:text-[#0A84FF]" />
          <span>Arama Motoru Önizleme & Meta Yapılandırması</span>
        </div>

        <div>
          <label
            htmlFor="seo-title-input"
            className="block text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] mb-1"
          >
            Ana Sayfa SEO Başlığı
          </label>
          <input
            id="seo-title-input"
            type="text"
            value={seoTitle}
            onChange={(e) => {
              setSeoTitle(e.target.value);
              setSeoSaved(false);
            }}
            className="w-full rounded-[12px] px-3.5 py-2.5 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white focus:outline-none focus:ring-2 focus:ring-[#007AFF]/45"
          />
        </div>

        <div className="p-4 rounded-[14px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] space-y-1">
          <div className="text-ui-base text-[#248A3D] dark:text-[#30D158]">https://dernekotomasyonu.org.tr</div>
          <div className="text-ui-md font-semibold text-[#007AFF] dark:text-[#409CFF]">
            {seoTitle}
          </div>
          <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            5253 sayılı Kanun uyumlu şeffaf bağış, burs ve insani yardım projeleri.
          </div>
        </div>

        <div className="flex items-center justify-between gap-3">
          {seoSaved ? (
            <span className="text-ui-base font-medium text-[#248A3D] dark:text-[#30D158]">
              SEO ayarları güncellendi.
            </span>
          ) : (
            <span className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              Çok dilli hreflang (TR/EN/DE/AR) aktif
            </span>
          )}
          <TactileButton variant="primary" size="sm" onClick={() => setSeoSaved(true)}>
            Kaydet
          </TactileButton>
        </div>
      </div>
    </div>
  );
};
