import React from 'react';
import {
  ArrowRight,
  Building2,
  CheckCircle2,
  Layers,
  Moon,
  ShieldCheck,
  Sun,
  UserCheck,
  Zap,
} from 'lucide-react';
import { AssociationTenant, UserRole } from '../types/erp';
import { NAV_MODULES } from '../data/modulesNav';
import { formatMoney } from '../utils/erpLogic';
import { TactileButton } from './TactileButton';

interface LandingPageProps {
  associations: AssociationTenant[];
  theme: 'light' | 'dark';
  onToggleTheme: () => void;
  onOpenLogin: (preselectedRole?: UserRole) => void;
}

export const LandingPage: React.FC<LandingPageProps> = ({
  associations,
  theme,
  onToggleTheme,
  onOpenLogin,
}) => {
  const totalMembers = associations.reduce((s, a) => s + a.memberCount, 0);
  const totalVolume = associations.reduce((s, a) => s + a.monthlyVolumeTRY, 0);

  return (
    <div className="min-h-screen bg-white dark:bg-[#000000] text-[#1C1C1E] dark:text-white flex flex-col">
      {/* 3-Zone Apple Frosted Header */}
      <header className="sticky top-0 z-30 h-16 px-5 lg:px-10 flex items-center justify-between gap-6 bg-white/95 dark:bg-[#000000]/80 backdrop-blur-xl border-b border-black/[0.08] dark:border-white/[0.1]">
        <span className="font-display text-ui-lg font-bold tracking-tight text-[#1C1C1E] dark:text-white">
          DernekOtomasyonu
        </span>

        <nav aria-label="Platform Bölümleri" className="hidden md:flex items-center gap-8 text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D]">
          <a href="#mimari" className="hover:text-[#1C1C1E] dark:hover:text-white transition-colors">
            Yetki Mimarisi
          </a>
          <a href="#moduller" className="hover:text-[#1C1C1E] dark:hover:text-white transition-colors">
            Modüller
          </a>
          <a href="#otomasyon" className="hover:text-[#1C1C1E] dark:hover:text-white transition-colors">
            Otomasyon
          </a>
        </nav>

        <div className="flex items-center gap-2.5 shrink-0">
          <button
            type="button"
            onClick={onToggleTheme}
            aria-label={theme === 'dark' ? 'Açık temaya geç' : 'Koyu temaya geç'}
            className="ios-press w-10 h-10 rounded-[10px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.1] flex items-center justify-center text-[#1C1C1E] dark:text-white cursor-pointer"
          >
            {theme === 'dark' ? (
              <Sun className="w-5 h-5 text-[#FF9F0A]" />
            ) : (
              <Moon className="w-5 h-5 text-[#007AFF]" />
            )}
          </button>
          <TactileButton variant="primary" size="sm" onClick={() => onOpenLogin('association')}>
            Giriş Yap
          </TactileButton>
        </div>
      </header>

      <main className="flex-1">
        {/* Hero Section */}
        <section className="max-w-[1140px] mx-auto px-5 lg:px-8 pt-14 pb-16 lg:pt-20 lg:pb-24">
          <div className="grid grid-cols-1 lg:grid-cols-12 gap-10 items-center">
            <div className="lg:col-span-7 space-y-6">
              <div className="text-ui-base font-semibold tracking-wide text-[#007AFF] dark:text-[#0A84FF]">
                5253 SAYILI KANUN · DERBİS UYUMLU STK OTOMASYONU
              </div>
              <h1
                className="font-display font-bold text-[#1C1C1E] dark:text-white leading-[1.08] tracking-tight"
                style={{ fontSize: 'clamp(2.25rem, 4vw, 3.5rem)' }}
              >
                Dernek ve Vakıf Operasyonlarını Tek Otomasyonda Yönetin.
              </h1>
              <p className="text-ui-md leading-relaxed text-[#6E6E73] dark:text-[#AEAEB2] max-w-xl">
                Platform süper yönetimi, derneklere özel kurban, sosyal yardım ve proje ERP çalışma
                alanı ile kayıtlı üyeler için şeffaflık portalını tek sistemde birleştirin.
              </p>

              <div className="flex flex-wrap items-center gap-3 pt-1">
                <TactileButton variant="primary" size="lg" onClick={() => onOpenLogin('association')}>
                  <span>Platforma Giriş Yap</span>
                  <ArrowRight className="w-4 h-4" />
                </TactileButton>
                <TactileButton variant="secondary" size="lg" onClick={() => onOpenLogin('admin')}>
                  Admin Panelini İncele
                </TactileButton>
              </div>
            </div>

            {/* Right Architectural Window Preview */}
            <div className="lg:col-span-5">
              <div className="rounded-[24px] bg-white dark:bg-[#1C1C1E] shadow-[0_12px_36px_rgba(0,0,0,0.06)] dark:shadow-none border border-black/[0.08] dark:border-white/[0.1] overflow-hidden">
                <div className="px-5 py-3.5 bg-[#FAFAFC] dark:bg-[#2C2C2E]/70 border-b border-black/[0.08] dark:border-white/[0.08] flex items-center justify-between">
                  <div className="flex items-center gap-1.5" aria-hidden="true">
                    <span className="w-2.5 h-2.5 rounded-full bg-[#FF5F57]" />
                    <span className="w-2.5 h-2.5 rounded-full bg-[#FEBC2E]" />
                    <span className="w-2.5 h-2.5 rounded-full bg-[#28C840]" />
                  </div>
                  <span className="text-ui-base font-mono-num text-[#6E6E73] dark:text-[#98989D]">
                    DernekOtomasyonu Çekirdek Özeti
                  </span>
                </div>

                <div className="p-5 space-y-4">
                  <div className="grid grid-cols-2 gap-3">
                    <div className="p-3.5 rounded-[14px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.06] dark:border-transparent">
                      <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                        Aktif Dernek / Vakıf
                      </div>
                      <div className="mt-1 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
                        {associations.length}
                      </div>
                    </div>
                    <div className="p-3.5 rounded-[14px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.06] dark:border-transparent">
                      <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                        Sistem Geneli Üye
                      </div>
                      <div className="mt-1 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
                        {totalMembers.toLocaleString('tr-TR')}
                      </div>
                    </div>
                  </div>

                  <div className="p-4 rounded-[14px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.06] dark:border-transparent space-y-1">
                    <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                      Aylık İşlenen Fon & Bağış Hacmi
                    </div>
                    <div className="font-mono-num text-ui-xl font-bold text-[#007AFF] dark:text-[#0A84FF]">
                      {formatMoney(totalVolume, 'TRY')}
                    </div>
                  </div>

                  <div className="divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                    {associations.slice(0, 3).map((assoc) => (
                      <div key={assoc.id} className="py-2.5 flex items-center justify-between gap-2">
                        <span className="font-medium text-[#1C1C1E] dark:text-white truncate">
                          {assoc.name}
                        </span>
                        <span className="font-mono-num text-[#248A3D] dark:text-[#30D158] shrink-0">
                          {assoc.status}
                        </span>
                      </div>
                    ))}
                  </div>
                </div>
              </div>
            </div>
          </div>
        </section>

        {/* 3-Role Architecture Section */}
        <section id="mimari" className="max-w-[1140px] mx-auto px-5 lg:px-8 py-14 border-t border-black/[0.06] dark:border-white/[0.08]">
          <div className="max-w-2xl space-y-2 mb-8">
            <div className="text-ui-base font-semibold text-[#007AFF] dark:text-[#0A84FF]">
              01 · ÜÇ KATMANLI YETKİ MİMARİSİ
            </div>
            <h2 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
              Her Rol İçin İzole ve Amaca Özel Çalışma Alanı
            </h2>
            <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              Süper yönetici tüm dernek hareketlerini denetlerken, her dernek yalnızca kendi üye ve
              finans verilerini görür; kayıtlı üyeler ise kendi portalından aidat, kurban videoları ve proje toplamlarına ulaşır.
            </p>
          </div>

          <div className="grid grid-cols-1 lg:grid-cols-12 gap-5">
            {/* Admin Card */}
            <div className="lg:col-span-5 p-6 rounded-[22px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] flex flex-col justify-between gap-6">
              <div className="space-y-3">
                <div className="w-10 h-10 rounded-[12px] bg-[#007AFF] text-white flex items-center justify-center">
                  <ShieldCheck className="w-5 h-5" />
                </div>
                <div className="text-ui-base font-mono-num text-[#6E6E73] dark:text-[#98989D]">
                  ROL 01 · EN ÜST YETKİ
                </div>
                <h3 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                  Platform Admin Paneli
                </h3>
                <p className="text-ui-base leading-relaxed text-[#6E6E73] dark:text-[#98989D]">
                  Sisteme bağlı tüm dernek ve vakıfları, şubeler arası bağış ve nakit hareketlerini,
                  DERBİS senkronizasyon durumlarını ve küresel otomasyon motorunu tek merkezden yönetin.
                </p>
              </div>
              <TactileButton variant="soft" size="md" onClick={() => onOpenLogin('admin')}>
                <span>Admin Olarak Giriş Yap</span>
                <ArrowRight className="w-4 h-4" />
              </TactileButton>
            </div>

            {/* Association + Member stacked / asymmetric */}
            <div className="lg:col-span-7 grid grid-cols-1 md:grid-cols-2 gap-5">
              <div className="p-6 rounded-[22px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] flex flex-col justify-between gap-6">
                <div className="space-y-3">
                  <div className="w-10 h-10 rounded-[12px] bg-[#34C759] text-white flex items-center justify-center">
                    <Building2 className="w-5 h-5" />
                  </div>
                  <div className="text-ui-base font-mono-num text-[#6E6E73] dark:text-[#98989D]">
                    ROL 02 · DERNEK YÖNETİMİ
                  </div>
                  <h3 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                    Dernek ERP Çalışma Alanı
                  </h3>
                  <p className="text-ui-base leading-relaxed text-[#6E6E73] dark:text-[#98989D]">
                    Derneğin kendi üyeleri, kurban dönemleri, sosyal yardımlar, sabit/esnek proje
                    bağışları, muhasebe, CRM ve İK süreçleri için izole yönetim ekranı.
                  </p>
                </div>
                <TactileButton variant="soft" size="md" onClick={() => onOpenLogin('association')}>
                  <span>Dernek Paneline Gir</span>
                  <ArrowRight className="w-4 h-4" />
                </TactileButton>
              </div>

              <div className="p-6 rounded-[22px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] flex flex-col justify-between gap-6">
                <div className="space-y-3">
                  <div className="w-10 h-10 rounded-[12px] bg-[#5856D6] text-white flex items-center justify-center">
                    <UserCheck className="w-5 h-5" />
                  </div>
                  <div className="text-ui-base font-mono-num text-[#6E6E73] dark:text-[#98989D]">
                    ROL 03 · KAYITLI ÜYE
                  </div>
                  <h3 className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white">
                    Üye & Bağışçı Portalı
                  </h3>
                  <p className="text-ui-base leading-relaxed text-[#6E6E73] dark:text-[#98989D]">
                    Kayıtlı üyenin QR kimlik kartı, kurban kesim video ve fotoğrafları, açık
                    projelerdeki canlı bağış toplamları ve tek tık aidat ödeme ekranı.
                  </p>
                </div>
                <TactileButton variant="soft" size="md" onClick={() => onOpenLogin('member')}>
                  <span>Üye Portalına Gir</span>
                  <ArrowRight className="w-4 h-4" />
                </TactileButton>
              </div>
            </div>
          </div>
        </section>

        {/* Module Ecosystem */}
        <section id="moduller" className="max-w-[1140px] mx-auto px-5 lg:px-8 py-14 border-t border-black/[0.08] dark:border-white/[0.08]">
          <div className="flex flex-col md:flex-row md:items-end justify-between gap-4 mb-8">
            <div className="space-y-2">
              <div className="text-ui-base font-semibold text-[#007AFF] dark:text-[#0A84FF]">
                02 · KAPSAMLI MODÜL EKOSİSTEMİ
              </div>
              <h2 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
                Uçtan Uca Entegre Dernek Modülleri
              </h2>
            </div>
            <div className="flex items-center gap-2 text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              <Layers className="w-4 h-4 text-[#007AFF] dark:text-[#0A84FF]" />
              <span>Tüm modüller tek veri yapısıyla senkronize</span>
            </div>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-3">
            {NAV_MODULES.filter((m) => m.id !== 'overview').map((mod, idx) => (
              <div
                key={mod.id}
                className="p-4 rounded-[16px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] flex items-start gap-3"
              >
                <span className="font-mono-num text-ui-base font-bold text-[#007AFF] dark:text-[#0A84FF] shrink-0">
                  {String(idx + 1).padStart(2, '0')}
                </span>
                <div className="min-w-0">
                  <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white truncate">
                    {mod.label}
                  </div>
                  <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D] truncate">
                    {mod.shortDesc}
                  </div>
                </div>
              </div>
            ))}
          </div>
        </section>

        {/* Automation Highlight */}
        <section id="otomasyon" className="max-w-[1140px] mx-auto px-5 lg:px-8 py-14 border-t border-black/[0.08] dark:border-white/[0.08]">
          <div className="rounded-[24px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.08] p-7 lg:p-10 flex flex-col lg:flex-row items-start lg:items-center justify-between gap-8">
            <div className="space-y-3 max-w-xl">
              <div className="inline-flex items-center gap-2 text-ui-base font-semibold text-[#007AFF] dark:text-[#0A84FF]">
                <Zap className="w-4 h-4" />
                <span>03 · OTOMASYON MOTORU</span>
              </div>
              <h2 className="font-display text-ui-xl lg:text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
                Zamanlanmış Aidat, Otomatik Makbuz ve DERBİS Yevmiye Akışları
              </h2>
              <div className="space-y-2 text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                <div className="flex items-center gap-2">
                  <CheckCircle2 className="w-4 h-4 text-[#248A3D] dark:text-[#30D158] shrink-0" />
                  <span>Kurban video ve görsellerini bağışçılara tek tıkla iletme</span>
                </div>
                <div className="flex items-center gap-2">
                  <CheckCircle2 className="w-4 h-4 text-[#248A3D] dark:text-[#30D158] shrink-0" />
                  <span>Online bağış sonrası PDF makbuz ve 600 hesap yevmiye fişi üretimi</span>
                </div>
                <div className="flex items-center gap-2">
                  <CheckCircle2 className="w-4 h-4 text-[#248A3D] dark:text-[#30D158] shrink-0" />
                  <span>Sabit ve esnek proje bağışlarını şeffaf biçimde raporlama</span>
                </div>
              </div>
            </div>

            <TactileButton variant="primary" size="lg" onClick={() => onOpenLogin('association')}>
              <span>Otomasyonu Başlat</span>
              <ArrowRight className="w-4 h-4" />
            </TactileButton>
          </div>
        </section>
      </main>

      {/* Quiet Footer */}
      <footer className="border-t border-black/[0.06] dark:border-white/[0.08] py-8 px-5 lg:px-10">
        <div className="max-w-[1140px] mx-auto flex flex-col sm:flex-row items-center justify-between gap-4 text-ui-base text-[#6E6E73] dark:text-[#98989D]">
          <div className="flex items-center gap-3">
            <span className="font-display font-bold text-ui-md text-[#1C1C1E] dark:text-white">
              DernekOtomasyonu
            </span>
            <span>·</span>
            <span>Dernek, Vakıf ve STK Otomasyon Altyapısı</span>
          </div>
          <div className="flex items-center gap-5">
            <button type="button" onClick={() => onOpenLogin('admin')} className="hover:text-[#1C1C1E] dark:hover:text-white cursor-pointer">
              Admin Girişi
            </button>
            <button type="button" onClick={() => onOpenLogin('association')} className="hover:text-[#1C1C1E] dark:hover:text-white cursor-pointer">
              Dernek Girişi
            </button>
            <button type="button" onClick={() => onOpenLogin('member')} className="hover:text-[#1C1C1E] dark:hover:text-white cursor-pointer">
              Üye Portalı
            </button>
          </div>
        </div>
      </footer>
    </div>
  );
};
