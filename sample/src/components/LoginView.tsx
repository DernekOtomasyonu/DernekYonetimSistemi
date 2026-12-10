import React, { useState } from 'react';
import { ArrowLeft, Lock, Moon, Sun } from 'lucide-react';
import { AssociationTenant, MemberRecord, UserRole } from '../types/erp';
import { SegmentedControl } from './IosControls';
import { TactileButton } from './TactileButton';

interface LoginViewProps {
  initialRole?: UserRole;
  associations: AssociationTenant[];
  members: MemberRecord[];
  theme: 'light' | 'dark';
  onToggleTheme: () => void;
  onBackToLanding: () => void;
  onLoginSuccess: (payload: {
    role: UserRole;
    associationId: string;
    memberId: string;
    email: string;
  }) => void;
}

const DEMO_EMAILS: Record<UserRole, string> = {
  admin: 'superadmin@dernekotomasyonu.org.tr',
  association: 'kerem.basar@dernekotomasyonu.org.tr',
  member: 'ahmet.karahan@dernekotomasyonu.org.tr',
};

export const LoginView: React.FC<LoginViewProps> = ({
  initialRole = 'association',
  associations,
  members,
  theme,
  onToggleTheme,
  onBackToLanding,
  onLoginSuccess,
}) => {
  const [role, setRole] = useState<UserRole>(initialRole);
  const [selectedAssociationId, setSelectedAssociationId] = useState(
    associations[0]?.id || 'ASSOC-01'
  );
  const [selectedMemberId, setSelectedMemberId] = useState(members[0]?.id || 'UYE-1001');
  const [email, setEmail] = useState(DEMO_EMAILS[initialRole]);
  const [password, setPassword] = useState('DernekOtomasyonu2026!');
  const [error, setError] = useState<string | null>(null);

  const handleRoleChange = (nextRole: UserRole) => {
    setRole(nextRole);
    setError(null);
    if (nextRole === 'member') {
      const m = members.find((item) => item.id === selectedMemberId) || members[0];
      setEmail(m?.email || DEMO_EMAILS.member);
    } else {
      setEmail(DEMO_EMAILS[nextRole]);
    }
  };

  const handleMemberChange = (memberId: string) => {
    setSelectedMemberId(memberId);
    const found = members.find((m) => m.id === memberId);
    if (found) setEmail(found.email);
  };

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    if (!email.includes('@') || !email.includes('.')) {
      setError('Lütfen geçerli bir e-posta adresi giriniz.');
      return;
    }
    if (password.trim().length < 4) {
      setError('Şifre en az 4 karakter olmalıdır.');
      return;
    }
    onLoginSuccess({
      role,
      associationId: selectedAssociationId,
      memberId: selectedMemberId,
      email: email.trim(),
    });
  };

  const roleDescription =
    role === 'admin'
      ? 'Sistemdeki tüm dernekleri, şubeleri ve dernekler arası tüm hareketleri denetleyebilirsiniz.'
      : role === 'association'
      ? 'Seçili derneğin yalnızca kendi üyelerini, nakit hareketlerini ve 22 ERP modülünü yönetirsiniz.'
      : 'Derneğe kayıtlı üye olarak dijital kimliğinizi, aidatlarınızı ve bağış makbuzlarınızı görürsünüz.';

  return (
    <div className="min-h-screen bg-white dark:bg-[#000000] text-[#1C1C1E] dark:text-white flex flex-col">
      <header className="h-16 px-5 lg:px-10 flex items-center justify-between">
        <button
          type="button"
          onClick={onBackToLanding}
          className="inline-flex items-center gap-1.5 text-ui-base font-medium text-[#007AFF] dark:text-[#0A84FF] hover:opacity-80 cursor-pointer"
        >
          <ArrowLeft className="w-4 h-4" />
          <span>Ana Sayfa</span>
        </button>
        <button
          type="button"
          onClick={onToggleTheme}
          aria-label={theme === 'dark' ? 'Açık temaya geç' : 'Koyu temaya geç'}
          className="ios-press w-10 h-10 rounded-[10px] bg-white dark:bg-[#1C1C1E] border border-black/[0.08] dark:border-white/[0.1] flex items-center justify-center cursor-pointer"
        >
          {theme === 'dark' ? (
            <Sun className="w-5 h-5 text-[#FF9F0A]" />
          ) : (
            <Moon className="w-5 h-5 text-[#007AFF]" />
          )}
        </button>
      </header>

      <main className="flex-1 flex items-center justify-center p-5">
        <div className="w-full max-w-[480px] rounded-[24px] bg-white dark:bg-[#1C1C1E] shadow-[0_12px_36px_rgba(0,0,0,0.06)] dark:shadow-none border border-black/[0.08] dark:border-white/[0.1] p-6 sm:p-8 space-y-6">
          <div className="text-center space-y-2">
            <div className="w-12 h-12 mx-auto rounded-[14px] bg-[#007AFF] text-white flex items-center justify-center shadow-sm">
              <Lock className="w-5 h-5" />
            </div>
            <h1 className="font-display text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
              DernekOtomasyonu Otomasyon Girişi
            </h1>
            <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
              Yetki seviyenizi seçerek ilgili çalışma alanına güvenli giriş yapın
            </p>
          </div>

          <div className="flex justify-center">
            <SegmentedControl
              ariaLabel="Kullanıcı rolü seçimi"
              value={role}
              onChange={handleRoleChange}
              options={[
                { id: 'admin', label: 'Admin' },
                { id: 'association', label: 'Dernek' },
                { id: 'member', label: 'Üye Sayfası' },
              ]}
            />
          </div>

          <p className="text-ui-base text-center text-[#6E6E73] dark:text-[#AEAEB2] bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.06] dark:border-transparent rounded-[12px] px-4 py-3">
            {roleDescription}
          </p>

          <form onSubmit={handleSubmit} className="space-y-4">
            {role === 'association' && (
              <div>
                <label
                  htmlFor="login-association"
                  className="block text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] mb-1.5"
                >
                  Dernek / Vakıf Çalışma Alanı
                </label>
                <select
                  id="login-association"
                  value={selectedAssociationId}
                  onChange={(e) => setSelectedAssociationId(e.target.value)}
                  className="w-full rounded-[12px] px-3.5 py-2.5 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white focus:outline-none focus:ring-2 focus:ring-[#007AFF]/45"
                >
                  {associations.map((assoc) => (
                    <option key={assoc.id} value={assoc.id}>
                      {assoc.name} ({assoc.city})
                    </option>
                  ))}
                </select>
              </div>
            )}

            {role === 'member' && (
              <div>
                <label
                  htmlFor="login-member-select"
                  className="block text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] mb-1.5"
                >
                  Kayıtlı Üye Hesabı (Demo Seçim)
                </label>
                <select
                  id="login-member-select"
                  value={selectedMemberId}
                  onChange={(e) => handleMemberChange(e.target.value)}
                  className="w-full rounded-[12px] px-3.5 py-2.5 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white focus:outline-none focus:ring-2 focus:ring-[#007AFF]/45"
                >
                  {members.map((m) => (
                    <option key={m.id} value={m.id}>
                      {m.fullName} — {m.branch} ({m.duesStatus})
                    </option>
                  ))}
                </select>
              </div>
            )}

            <div>
              <label
                htmlFor="login-email"
                className="block text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] mb-1.5"
              >
                E-Posta Adresi
              </label>
              <input
                id="login-email"
                type="email"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                className="w-full rounded-[12px] px-3.5 py-2.5 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white focus:outline-none focus:ring-2 focus:ring-[#007AFF]/45"
              />
            </div>

            <div>
              <label
                htmlFor="login-password"
                className="block text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] mb-1.5"
              >
                Şifre
              </label>
              <input
                id="login-password"
                type="password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                className="w-full rounded-[12px] px-3.5 py-2.5 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white focus:outline-none focus:ring-2 focus:ring-[#007AFF]/45"
              />
            </div>

            {error && (
              <p role="alert" className="text-ui-base font-medium text-[#D70015] dark:text-[#FF453A]">
                {error}
              </p>
            )}

            <TactileButton type="submit" variant="primary" size="lg" className="w-full">
              {role === 'admin'
                ? 'Admin Paneline Giriş Yap'
                : role === 'association'
                ? 'Dernek Paneline Giriş Yap'
                : 'Üye Sayfasına Giriş Yap'}
            </TactileButton>
          </form>
        </div>
      </main>
    </div>
  );
};
