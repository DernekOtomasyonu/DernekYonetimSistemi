import React, { useState } from 'react';
import {
  ArrowLeftRight,
  Briefcase,
  Building2,
  CalendarRange,
  ChevronRight,
  Globe,
  HandHeart,
  HeartHandshake,
  LayoutGrid,
  Moon,
  QrCode,
  Receipt,
  Search,
  Settings,
  ShieldCheck,
  Sparkles,
  Sun,
  UserCheck,
  Users,
  X,
} from 'lucide-react';
import {
  AdminModuleId,
  CurrencyCode,
  FontScale,
  MemberPortalModuleId,
  ModuleId,
  UserRole,
} from '../types/erp';
import { NAV_MODULES } from '../data/modulesNav';

interface SidebarProps {
  role: UserRole;
  activeModule: ModuleId;
  onSelectModule: (id: ModuleId) => void;
  adminModule?: AdminModuleId;
  onSelectAdminModule?: (id: AdminModuleId) => void;
  memberModule?: MemberPortalModuleId;
  onSelectMemberModule?: (id: MemberPortalModuleId) => void;
  activeAssociationName?: string;
  activeMemberName?: string;
  theme: 'light' | 'dark';
  onToggleTheme: () => void;
  currency: CurrencyCode;
  onChangeCurrency: (currency: CurrencyCode) => void;
  fontScale: FontScale;
  onChangeFontScale: (scale: FontScale) => void;
  mobileOpen: boolean;
  onCloseMobile: () => void;
}

interface SidebarSection {
  title: string;
  items: {
    id: ModuleId;
    label: string;
    icon: React.ComponentType<{ className?: string }>;
    matches?: ModuleId[];
  }[];
}

const ASSOCIATION_SECTIONS: SidebarSection[] = [
  {
    title: 'Genel',
    items: [
      { id: 'overview', label: 'Genel Bakış', icon: LayoutGrid },
      { id: 'ayarlar', label: 'Yazı Boyutu & Ayarlar', icon: Settings },
    ],
  },
  {
    title: 'Üye & Şube',
    items: [
      { id: 'uye-aidat', label: 'Üye & Aidat', icon: Users },
      { id: 'uye-bagisci', label: 'Bağışçılar', icon: UserCheck },
      { id: 'sube-temsilcilik', label: 'Şubeler', icon: Building2 },
      { id: 'aidat-nakit', label: 'Nakit Akışı', icon: ArrowLeftRight },
    ],
  },
  {
    title: 'Kurban, Bağış & Yardım',
    items: [
      { id: 'kurban-organizasyonu', label: 'Kurban Organizasyonu', icon: Sparkles },
      { id: 'bagis-yardim', label: 'Sosyal Yardım Takibi', icon: HandHeart },
      { id: 'bagis-yonetimi', label: 'Bağış Makbuzları', icon: Receipt },
      { id: 'kampanya-fonlama', label: 'Kitlesel Fonlama', icon: HeartHandshake },
      { id: 'nakdi-yardim', label: 'Nakdi Yardımlar', icon: ArrowLeftRight },
      { id: 'ayni-yardim', label: 'Ayni Yardım & Depo', icon: Building2 },
      { id: 'surdurulebilir-yardim', label: 'Sürdürülebilir Yardım', icon: Globe },
    ],
  },
  {
    title: 'Projeler & Kurumsal',
    items: [
      { id: 'proje-etkinlik', label: 'Projeler & Etkinlik', icon: CalendarRange },
      {
        id: 'web-mobil',
        label: 'Web, Mobil & POS',
        icon: Globe,
        matches: ['web-mobil', 'online-bagis', 'icerik-yonetimi', 'ozel-mobil', 'bagis-portali', 'web-seo'],
      },
      {
        id: 'muhasebe',
        label: 'Muhasebe, CRM & İK',
        icon: Briefcase,
        matches: ['muhasebe', 'crm', 'insan-kaynaklari', 'entegrasyonlar', 'verimlilik'],
      },
    ],
  },
];

const ADMIN_NAV_ITEMS: {
  id: AdminModuleId;
  label: string;
  icon: React.ComponentType<{ className?: string }>;
}[] = [
  { id: 'admin-overview', label: 'Sistem Özeti', icon: LayoutGrid },
  { id: 'admin-associations', label: 'Tüm Dernekler', icon: Building2 },
  { id: 'admin-movements', label: 'Dernek Hareketleri', icon: ArrowLeftRight },
  { id: 'admin-automation', label: 'Otomasyon & Denetim', icon: ShieldCheck },
];

const MEMBER_NAV_ITEMS: {
  id: MemberPortalModuleId;
  label: string;
  icon: React.ComponentType<{ className?: string }>;
}[] = [
  { id: 'member-home', label: 'Üye Sayfam', icon: QrCode },
  { id: 'member-transparency', label: 'Kurban & Projeler', icon: Sparkles },
  { id: 'member-payments', label: 'Aidat & Bağışlarım', icon: Receipt },
  { id: 'member-profile', label: 'Profil & KVKK', icon: UserCheck },
];

export const Sidebar: React.FC<SidebarProps> = ({
  role,
  activeModule,
  onSelectModule,
  adminModule = 'admin-overview',
  onSelectAdminModule,
  memberModule = 'member-home',
  onSelectMemberModule,
  activeAssociationName = 'DernekOtomasyonu Derneği',
  activeMemberName = 'Kayıtlı Üye',
  theme,
  onToggleTheme,
  currency,
  onChangeCurrency,
  fontScale,
  onChangeFontScale,
  mobileOpen,
  onCloseMobile,
}) => {
  const [searchQuery, setSearchQuery] = useState('');

  const normalized = searchQuery.trim().toLocaleLowerCase('tr-TR');
  const filteredModules = normalized
    ? NAV_MODULES.filter(
        (m) =>
          m.label.toLocaleLowerCase('tr-TR').includes(normalized) ||
          m.shortDesc.toLocaleLowerCase('tr-TR').includes(normalized)
      )
    : [];

  const roleHeaderText =
    role === 'admin'
      ? 'Platform Süper Admin'
      : role === 'member'
      ? activeMemberName
      : activeAssociationName;

  const sidebarBody = (
    <div className="flex flex-col h-full bg-white dark:bg-[#1C1C1E]/95 backdrop-blur-xl border-r border-black/[0.08] dark:border-white/[0.08]">
      {/* Mobile Header */}
      <div className="flex items-center justify-between px-4 py-3.5 lg:hidden border-b border-black/[0.08] dark:border-white/[0.08]">
        <span className="font-display font-bold text-ui-lg text-[#1C1C1E] dark:text-white">
          Menü
        </span>
        <button
          type="button"
          onClick={onCloseMobile}
          aria-label="Menüyü kapat"
          className="w-9 h-9 rounded-full bg-[#F4F4F6] dark:bg-[#2C2C2E] border border-black/[0.06] dark:border-transparent flex items-center justify-center text-[#6E6E73] dark:text-[#AEAEB2] cursor-pointer"
        >
          <X className="w-5 h-5" />
        </button>
      </div>

      {/* Workspace Name */}
      <div className="px-3.5 pt-4 pb-2">
        <div className="px-3.5 py-2.5 rounded-[12px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08]">
          <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white truncate">
            {roleHeaderText}
          </div>
        </div>
      </div>

      {/* Spotlight Search Bar */}
      {role === 'association' && (
        <div className="px-3.5 pb-2">
          <div className="relative">
            <Search
              className="w-4 h-4 absolute left-3.5 top-1/2 -translate-y-1/2 text-[#8E8E93]"
              aria-hidden="true"
            />
            <input
              type="search"
              value={searchQuery}
              onChange={(e) => setSearchQuery(e.target.value)}
              aria-label="Modül ara"
              placeholder="Modül ara..."
              className="w-full pl-10 pr-3 py-2 rounded-[10px] text-ui-base bg-[#F8F9FB] dark:bg-white/[0.08] border border-black/[0.08] dark:border-transparent text-[#1C1C1E] dark:text-white placeholder:text-[#8E8E93] focus:outline-none focus:ring-2 focus:ring-[#007AFF]/50"
            />
          </div>
        </div>
      )}

      {/* Navigation List */}
      <nav aria-label="Yan Menü" className="flex-1 overflow-y-auto px-3.5 py-2 space-y-5">
        {role === 'admin' && (
          <div className="space-y-1">
            {ADMIN_NAV_ITEMS.map((item) => {
              const Icon = item.icon;
              const isActive = adminModule === item.id;
              return (
                <button
                  key={item.id}
                  type="button"
                  onClick={() => {
                    onSelectAdminModule?.(item.id);
                    onCloseMobile();
                  }}
                  className={`ios-press w-full flex items-center gap-3 px-3 py-2.5 rounded-[12px] text-left text-ui-base cursor-pointer ${
                    isActive
                      ? 'bg-[#007AFF] dark:bg-[#0A84FF] text-white font-semibold'
                      : 'text-[#1C1C1E] dark:text-[#EBEBF5] hover:bg-black/[0.05] dark:hover:bg-white/[0.06] font-medium'
                  }`}
                >
                  <Icon className="w-5 h-5 shrink-0" />
                  <span className="truncate">{item.label}</span>
                </button>
              );
            })}
          </div>
        )}

        {role === 'member' && (
          <div className="space-y-1">
            {MEMBER_NAV_ITEMS.map((item) => {
              const Icon = item.icon;
              const isActive = memberModule === item.id;
              return (
                <button
                  key={item.id}
                  type="button"
                  onClick={() => {
                    onSelectMemberModule?.(item.id);
                    onCloseMobile();
                  }}
                  className={`ios-press w-full flex items-center gap-3 px-3 py-2.5 rounded-[12px] text-left text-ui-base cursor-pointer ${
                    isActive
                      ? 'bg-[#007AFF] dark:bg-[#0A84FF] text-white font-semibold'
                      : 'text-[#1C1C1E] dark:text-[#EBEBF5] hover:bg-black/[0.05] dark:hover:bg-white/[0.06] font-medium'
                  }`}
                >
                  <Icon className="w-5 h-5 shrink-0" />
                  <span className="truncate">{item.label}</span>
                </button>
              );
            })}
          </div>
        )}

        {role === 'association' &&
          (normalized ? (
            <div className="space-y-1">
              <div className="px-2 text-ui-base font-semibold text-[#6E6E73] dark:text-[#98989D]">
                Sonuçlar ({filteredModules.length})
              </div>
              {filteredModules.length === 0 ? (
                <div className="px-2 py-4 text-ui-base text-[#8E8E93]">Sonuç bulunamadı.</div>
              ) : (
                filteredModules.map((mod) => {
                  const isActive = activeModule === mod.id;
                  return (
                    <button
                      key={mod.id}
                      type="button"
                      onClick={() => {
                        onSelectModule(mod.id);
                        setSearchQuery('');
                        onCloseMobile();
                      }}
                      className={`ios-press w-full flex items-center justify-between px-3 py-2.5 rounded-[10px] text-left text-ui-base cursor-pointer ${
                        isActive
                          ? 'bg-[#007AFF] dark:bg-[#0A84FF] text-white font-semibold'
                          : 'text-[#1C1C1E] dark:text-white hover:bg-black/[0.05] dark:hover:bg-white/[0.06]'
                      }`}
                    >
                      <span className="truncate">{mod.label}</span>
                      <ChevronRight className="w-4 h-4 shrink-0 opacity-60" />
                    </button>
                  );
                })
              )}
            </div>
          ) : (
            ASSOCIATION_SECTIONS.map((section) => (
              <div key={section.title} className="space-y-1.5">
                <div className="px-3 text-ui-base font-semibold text-[#6E6E73] dark:text-[#98989D]">
                  {section.title}
                </div>
                <div className="space-y-1">
                  {section.items.map((item) => {
                    const Icon = item.icon;
                    const isActive = item.matches
                      ? item.matches.includes(activeModule)
                      : activeModule === item.id;
                    return (
                      <button
                        key={item.id}
                        type="button"
                        onClick={() => {
                          onSelectModule(item.id);
                          onCloseMobile();
                        }}
                        className={`ios-press w-full flex items-center gap-3 px-3 py-2.5 rounded-[12px] text-left text-ui-base cursor-pointer ${
                          isActive
                            ? 'bg-[#007AFF] dark:bg-[#0A84FF] text-white font-semibold shadow-xs'
                            : 'text-[#1C1C1E] dark:text-[#EBEBF5] hover:bg-black/[0.05] dark:hover:bg-white/[0.06] font-medium'
                        }`}
                      >
                        <Icon className="w-5 h-5 shrink-0" />
                        <span className="truncate">{item.label}</span>
                      </button>
                    );
                  })}
                </div>
              </div>
            ))
          ))}
      </nav>

      {/* Sidebar Footer: Font Size, Currency & Theme */}
      <div className="p-3.5 border-t border-black/[0.08] dark:border-white/[0.08] space-y-2.5">
        <div className="flex items-center justify-between gap-2 px-3 py-2 rounded-[10px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08]">
          <label
            htmlFor="sidebar-font-scale"
            className="text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D]"
          >
            Yazı
          </label>
          <select
            id="sidebar-font-scale"
            value={fontScale}
            onChange={(e) => onChangeFontScale(e.target.value as FontScale)}
            className="text-ui-base font-semibold bg-transparent text-[#1C1C1E] dark:text-white cursor-pointer focus:outline-none"
          >
            <option value="standard">16px Standart</option>
            <option value="large">18px Büyük</option>
            <option value="xlarge">20px Çok Büyük</option>
          </select>
        </div>

        <div className="flex items-center justify-between gap-2 px-3 py-2 rounded-[10px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08]">
          <label
            htmlFor="global-currency-select"
            className="text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D]"
          >
            Döviz
          </label>
          <select
            id="global-currency-select"
            value={currency}
            onChange={(e) => onChangeCurrency(e.target.value as CurrencyCode)}
            className="text-ui-base font-mono-num font-semibold bg-transparent text-[#1C1C1E] dark:text-white cursor-pointer focus:outline-none"
          >
            <option value="TRY">TRY (₺)</option>
            <option value="USD">USD ($)</option>
            <option value="EUR">EUR (€)</option>
            <option value="GBP">GBP (£)</option>
          </select>
        </div>

        <button
          type="button"
          onClick={onToggleTheme}
          aria-label={theme === 'dark' ? 'Açık temaya geç' : 'Koyu temaya geç'}
          className="ios-press w-full flex items-center justify-between px-3 py-2.5 rounded-[10px] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-ui-base font-semibold text-[#1C1C1E] dark:text-white cursor-pointer"
        >
          <span className="flex items-center gap-2">
            {theme === 'dark' ? (
              <Sun className="w-4 h-4 text-[#FF9F0A]" aria-hidden="true" />
            ) : (
              <Moon className="w-4 h-4 text-[#007AFF]" aria-hidden="true" />
            )}
            <span>{theme === 'dark' ? 'Açık Tema' : 'Koyu Tema'}</span>
          </span>
          <span className="text-ui-base font-normal text-[#6E6E73] dark:text-[#98989D]">
            {theme === 'dark' ? 'Gece' : 'Gündüz'}
          </span>
        </button>
      </div>
    </div>
  );

  return (
    <>
      <aside className="hidden lg:block w-[284px] shrink-0 h-[calc(100vh-4rem)] sticky top-16">
        {sidebarBody}
      </aside>

      {mobileOpen && (
        <div className="fixed inset-0 z-50 lg:hidden flex">
          <div
            className="fixed inset-0 bg-black/40 backdrop-blur-xs"
            onClick={onCloseMobile}
            aria-hidden="true"
          />
          <aside className="relative z-10 w-[300px] max-w-[88vw] h-full">{sidebarBody}</aside>
        </div>
      )}
    </>
  );
};
