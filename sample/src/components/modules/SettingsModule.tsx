import React from 'react';
import { Eye, Moon, Sun, Type } from 'lucide-react';
import { CurrencyCode, FontScale } from '../../types/erp';
import { SegmentedControl } from '../IosControls';
import { TactileButton } from '../TactileButton';

interface SettingsModuleProps {
  fontScale: FontScale;
  onChangeFontScale: (scale: FontScale) => void;
  theme: 'light' | 'dark';
  onToggleTheme: () => void;
  currency: CurrencyCode;
  onChangeCurrency: (currency: CurrencyCode) => void;
}

const FONT_OPTIONS: {
  id: FontScale;
  label: string;
  px: string;
  desc: string;
}[] = [
  {
    id: 'standard',
    label: '16px Standart',
    px: '16px',
    desc: 'En küçük yazı 16px olarak sabitlenir. Yüksek okunabilirlik sunar.',
  },
  {
    id: 'large',
    label: '18px Büyük',
    px: '18px',
    desc: 'Uzun süreli ofis ve saha ekranı kullanımı için rahat görünüm.',
  },
  {
    id: 'xlarge',
    label: '20px Çok Büyük',
    px: '20px',
    desc: 'Maksimum okunabilirlik için tüm tablo, buton ve başlıkları büyütür.',
  },
];

export const SettingsModule: React.FC<SettingsModuleProps> = ({
  fontScale,
  onChangeFontScale,
  theme,
  onToggleTheme,
  currency,
  onChangeCurrency,
}) => {
  return (
    <div className="space-y-6 max-w-4xl">
      <div>
        <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
          Görünüm & Yazı Boyutu Ayarları
        </h1>
        <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
          Tüm ekranlarda minimum 16px okunabilirlik standardını, tema ve raporlama dövizini özelleştirin
        </p>
      </div>

      {/* Font Scale Setting */}
      <section className="rounded-[20px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] p-6 space-y-5">
        <div className="flex items-start gap-3.5">
          <div className="w-11 h-11 rounded-[12px] bg-[#007AFF]/12 text-[#007AFF] dark:text-[#0A84FF] flex items-center justify-center shrink-0">
            <Type className="w-6 h-6" />
          </div>
          <div>
            <h2 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
              Sistem Yazı Boyutu (Minimum 16px)
            </h2>
            <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              Hiçbir menü, tablo hücresi veya açıklama 16px altına düşmez. İhtiyacınıza göre
              büyütebilirsiniz.
            </p>
          </div>
        </div>

        <div className="grid grid-cols-1 md:grid-cols-3 gap-3.5">
          {FONT_OPTIONS.map((opt) => {
            const active = fontScale === opt.id;
            return (
              <button
                key={opt.id}
                type="button"
                onClick={() => onChangeFontScale(opt.id)}
                className={`ios-press text-left p-5 rounded-[16px] border cursor-pointer space-y-2 ${
                  active
                    ? 'bg-[#007AFF]/10 dark:bg-[#0A84FF]/20 border-[#007AFF] dark:border-[#0A84FF]'
                    : 'bg-[#F8F9FB] dark:bg-[#2C2C2E] border-black/[0.07] dark:border-transparent hover:border-black/[0.15] dark:hover:border-white/[0.15]'
                }`}
              >
                <div className="flex items-center justify-between">
                  <span className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                    {opt.label}
                  </span>
                  <span className="font-mono-num text-ui-base font-semibold text-[#007AFF] dark:text-[#409CFF]">
                    {opt.px}
                  </span>
                </div>
                <p className="text-ui-base text-[#6E6E73] dark:text-[#AEAEB2]">{opt.desc}</p>
              </button>
            );
          })}
        </div>

        <div className="p-4 rounded-[14px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.07] dark:border-transparent flex items-center gap-3 text-ui-base text-[#1C1C1E] dark:text-white">
          <Eye className="w-5 h-5 text-[#007AFF] shrink-0" />
          <span>
            Önizleme: Şu an aktif en küçük taban yazı boyutu{' '}
            <strong>
              {fontScale === 'standard' ? '16px' : fontScale === 'large' ? '18px' : '20px'}
            </strong>{' '}
            olarak uygulanmaktadır.
          </span>
        </div>
      </section>

      {/* Theme & Currency */}
      <div className="grid grid-cols-1 md:grid-cols-2 gap-5">
        <section className="rounded-[20px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] p-6 space-y-4">
          <h2 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
            Tema Görünümü
          </h2>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Açık (Gündüz) ve Koyu (Gece) tema arasında anında geçiş yapın.
          </p>
          <TactileButton variant="secondary" size="md" onClick={onToggleTheme}>
            {theme === 'dark' ? (
              <Sun className="w-5 h-5 text-[#FF9F0A]" />
            ) : (
              <Moon className="w-5 h-5 text-[#007AFF]" />
            )}
            <span>{theme === 'dark' ? 'Açık Temaya Geç' : 'Koyu Temaya Geç'}</span>
          </TactileButton>
        </section>

        <section className="rounded-[20px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] p-6 space-y-4">
          <h2 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
            Varsayılan Raporlama Döviz Birimi
          </h2>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Tüm bağış, proje ve muhasebe tutarlarını seçili para biriminde görüntüleyin.
          </p>
          <SegmentedControl
            ariaLabel="Para birimi seçimi"
            value={currency}
            onChange={onChangeCurrency}
            options={[
              { id: 'TRY', label: 'TRY (₺)' },
              { id: 'USD', label: 'USD ($)' },
              { id: 'EUR', label: 'EUR (€)' },
              { id: 'GBP', label: 'GBP (£)' },
            ]}
          />
        </section>
      </div>
    </div>
  );
};
