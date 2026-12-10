import React from 'react';
import { LogOut, Menu, Plus, ShieldCheck } from 'lucide-react';
import {
  AdminModuleId,
  MemberPortalModuleId,
  ModuleId,
  UserRole,
} from '../types/erp';
import { TactileButton } from './TactileButton';

interface TopBarProps {
  role: UserRole;
  workspaceTitle: string;
  activeModule?: ModuleId;
  onSelectModule?: (id: ModuleId) => void;
  adminModule?: AdminModuleId;
  onSelectAdminModule?: (id: AdminModuleId) => void;
  memberModule?: MemberPortalModuleId;
  onSelectMemberModule?: (id: MemberPortalModuleId) => void;
  canReturnToAdmin?: boolean;
  onReturnToAdmin?: () => void;
  onOpenQuickAction?: () => void;
  onLogout: () => void;
  onOpenMobileSidebar: () => void;
}

const ASSOC_TOP_NAV: { id: ModuleId; label: string; matches: ModuleId[] }[] = [
  { id: 'overview', label: 'Genel Bakış', matches: ['overview'] },
  {
    id: 'uye-aidat',
    label: 'Üye & Şube',
    matches: ['uye-aidat', 'uye-bagisci', 'sube-temsilcilik', 'aidat-nakit'],
  },
  {
    id: 'kurban-organizasyonu',
    label: 'Kurban & Bağış',
    matches: ['kurban-organizasyonu', 'bagis-yonetimi', 'kampanya-fonlama'],
  },
  {
    id: 'bagis-yardim',
    label: 'Sosyal Yardımlar',
    matches: ['bagis-yardim', 'nakdi-yardim', 'ayni-yardim', 'surdurulebilir-yardim'],
  },
  { id: 'proje-etkinlik', label: 'Projeler', matches: ['proje-etkinlik'] },
  {
    id: 'muhasebe',
    label: 'Kurumsal',
    matches: [
      'web-mobil',
      'online-bagis',
      'icerik-yonetimi',
      'ozel-mobil',
      'bagis-portali',
      'web-seo',
      'muhasebe',
      'crm',
      'insan-kaynaklari',
      'entegrasyonlar',
      'verimlilik',
    ],
  },
  { id: 'ayarlar', label: 'Ayarlar', matches: ['ayarlar'] },
];

const ADMIN_TOP_NAV: { id: AdminModuleId; label: string }[] = [
  { id: 'admin-overview', label: 'Sistem Özeti' },
  { id: 'admin-associations', label: 'Dernekler' },
  { id: 'admin-movements', label: 'Hareketler' },
  { id: 'admin-automation', label: 'Otomasyon' },
];

const MEMBER_TOP_NAV: { id: MemberPortalModuleId; label: string }[] = [
  { id: 'member-home', label: 'Üye Sayfam' },
  { id: 'member-transparency', label: 'Kurban & Projeler' },
  { id: 'member-payments', label: 'Ödemelerim' },
  { id: 'member-profile', label: 'Profil' },
];

export const TopBar: React.FC<TopBarProps> = ({
  role,
  workspaceTitle,
  activeModule = 'overview',
  onSelectModule,
  adminModule = 'admin-overview',
  onSelectAdminModule,
  memberModule = 'member-home',
  onSelectMemberModule,
  canReturnToAdmin = false,
  onReturnToAdmin,
  onOpenQuickAction,
  onLogout,
  onOpenMobileSidebar,
}) => {
  return (
    <header className="sticky top-0 z-30 h-16 px-4 lg:px-6 flex items-center justify-between gap-4 bg-white/95 dark:bg-[#1C1C1E]/90 backdrop-blur-xl border-b border-black/[0.08] dark:border-white/[0.1]">
      {/* Left: Mobile Sidebar Toggle + Brand + Workspace Name */}
      <div className="flex items-center gap-3 min-w-0 shrink-0">
        <button
          type="button"
          onClick={onOpenMobileSidebar}
          aria-label="Çalışma alanı menüsünü aç"
          className="lg:hidden ios-press inline-flex items-center justify-center w-10 h-10 rounded-[10px] bg-[#F8F9FB] dark:bg-[#2C2C2E] text-[#1C1C1E] dark:text-white border border-black/[0.08] dark:border-white/[0.1] cursor-pointer shrink-0"
        >
          <Menu className="w-5 h-5" />
        </button>

        <div className="flex items-center gap-2.5 min-w-0">
          <span className="font-display text-ui-lg font-bold tracking-tight text-[#1C1C1E] dark:text-white whitespace-nowrap">
            DernekOtomasyonu
          </span>
          <span className="hidden 2xl:inline text-ui-base text-[#6E6E73] dark:text-[#98989D] truncate max-w-[200px]">
            · {workspaceTitle}
          </span>
        </div>
      </div>

      {/* Center: Standard Single-Line Navigation */}
      <nav
        aria-label="Ana Üst Menü"
        className="hidden lg:flex items-center gap-1 overflow-x-auto no-scrollbar min-w-0"
      >
        {role === 'association' &&
          ASSOC_TOP_NAV.map((item) => {
            const active = item.matches.includes(activeModule);
            return (
              <button
                key={item.id}
                type="button"
                onClick={() => onSelectModule?.(item.id)}
                className={`ios-press px-3 py-2 rounded-[10px] text-ui-base whitespace-nowrap shrink-0 cursor-pointer ${
                  active
                    ? 'bg-[#007AFF]/12 dark:bg-[#0A84FF]/22 text-[#0066D6] dark:text-[#409CFF] font-semibold'
                    : 'text-[#6E6E73] dark:text-[#AEAEB2] hover:text-[#1C1C1E] dark:hover:text-white hover:bg-black/[0.04] dark:hover:bg-white/[0.06] font-medium'
                }`}
              >
                {item.label}
              </button>
            );
          })}

        {role === 'admin' &&
          ADMIN_TOP_NAV.map((item) => {
            const active = adminModule === item.id;
            return (
              <button
                key={item.id}
                type="button"
                onClick={() => onSelectAdminModule?.(item.id)}
                className={`ios-press px-3.5 py-2 rounded-[10px] text-ui-base whitespace-nowrap shrink-0 cursor-pointer ${
                  active
                    ? 'bg-[#007AFF]/12 dark:bg-[#0A84FF]/22 text-[#0066D6] dark:text-[#409CFF] font-semibold'
                    : 'text-[#6E6E73] dark:text-[#AEAEB2] hover:text-[#1C1C1E] dark:hover:text-white hover:bg-black/[0.04] dark:hover:bg-white/[0.06] font-medium'
                }`}
              >
                {item.label}
              </button>
            );
          })}

        {role === 'member' &&
          MEMBER_TOP_NAV.map((item) => {
            const active = memberModule === item.id;
            return (
              <button
                key={item.id}
                type="button"
                onClick={() => onSelectMemberModule?.(item.id)}
                className={`ios-press px-3.5 py-2 rounded-[10px] text-ui-base whitespace-nowrap shrink-0 cursor-pointer ${
                  active
                    ? 'bg-[#007AFF]/12 dark:bg-[#0A84FF]/22 text-[#0066D6] dark:text-[#409CFF] font-semibold'
                    : 'text-[#6E6E73] dark:text-[#AEAEB2] hover:text-[#1C1C1E] dark:hover:text-white hover:bg-black/[0.04] dark:hover:bg-white/[0.06] font-medium'
                }`}
              >
                {item.label}
              </button>
            );
          })}
      </nav>

      {/* Right: Toolbar Actions */}
      <div className="flex items-center gap-2.5 shrink-0">
        {canReturnToAdmin && onReturnToAdmin && (
          <TactileButton variant="soft" size="sm" onClick={onReturnToAdmin}>
            <ShieldCheck className="w-4 h-4" aria-hidden="true" />
            <span className="hidden sm:inline">Admin Paneline Dön</span>
            <span className="sm:hidden">Admin</span>
          </TactileButton>
        )}

        {role === 'association' && onOpenQuickAction && (
          <TactileButton variant="primary" size="sm" onClick={onOpenQuickAction}>
            <Plus className="w-4 h-4" aria-hidden="true" />
            <span>Yeni İşlem</span>
          </TactileButton>
        )}

        <TactileButton
          variant="secondary"
          size="sm"
          onClick={onLogout}
          aria-label="Oturumu kapat ve giriş ekranına dön"
        >
          <LogOut className="w-4 h-4" aria-hidden="true" />
          <span className="hidden sm:inline">Çıkış</span>
        </TactileButton>
      </div>
    </header>
  );
};
