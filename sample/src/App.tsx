import { useEffect, useState } from 'react';
import rawDummyData from './data/erpDummyData.json';
import {
  AdminModuleId,
  AppViewMode,
  AssociationTenant,
  AuditLogEntry,
  AutomationRule,
  CurrencyCode,
  ErpDataset,
  FontScale,
  GlobalMovementRecord,
  MemberPortalModuleId,
  ModuleId,
  NewMemberPayload,
  QurbaniPeriod,
  QurbaniRecord,
  QurbaniType,
  UserRole,
} from './types/erp';
import { convertCurrency } from './utils/erpLogic';
import { TopBar } from './components/TopBar';
import { Sidebar } from './components/Sidebar';
import { ExecutiveDashboard } from './components/ExecutiveDashboard';
import { MembershipModule } from './components/modules/MembershipModule';
import { ProjectsEventsModule } from './components/modules/ProjectsEventsModule';
import { DonationsAidModule } from './components/modules/DonationsAidModule';
import { DigitalEcosystemModule } from './components/modules/DigitalEcosystemModule';
import { EnterpriseOpsModule } from './components/modules/EnterpriseOpsModule';
import { SettingsModule } from './components/modules/SettingsModule';
import { ActionModal, QuickActionKind } from './components/ActionModal';
import { LandingPage } from './components/LandingPage';
import { LoginView } from './components/LoginView';
import { AdminPortalView } from './components/portals/AdminPortalView';
import { MemberPortalView } from './components/portals/MemberPortalView';

const INITIAL_DATA = rawDummyData as ErpDataset;
const INITIAL_ASSOCIATIONS: AssociationTenant[] = INITIAL_DATA.associations || [
  {
    id: 'ASSOC-01',
    name: INITIAL_DATA.organization.name,
    derbisCode: INITIAL_DATA.organization.derbisCode,
    city: 'İstanbul',
    president: 'Kerem Başar',
    memberCount: 2883,
    branchCount: INITIAL_DATA.branches.length,
    monthlyVolumeTRY: 1180940,
    duesCompliancePct: 67,
    plan: 'Kurumsal Plus',
    status: 'Aktif',
    lastSync: '2 dk önce',
  },
];
const INITIAL_GLOBAL_MOVEMENTS: GlobalMovementRecord[] = INITIAL_DATA.globalMovements || [];

function buildInitialTenantDatasets(
  base: ErpDataset,
  associations: AssociationTenant[],
  globalMovements: GlobalMovementRecord[]
): Record<string, ErpDataset> {
  const map: Record<string, ErpDataset> = {};
  associations.forEach((assoc, idx) => {
    if (assoc.id === 'ASSOC-01') {
      map[assoc.id] = base;
      return;
    }

    const assocMoves = globalMovements.filter((m) => m.associationId === assoc.id);
    map[assoc.id] = {
      ...base,
      organization: {
        ...base.organization,
        name: assoc.name,
        legalTitle: assoc.name,
        derbisCode: assoc.derbisCode,
      },
      branches: [
        {
          id: `${assoc.id}-SUB-01`,
          name: `${assoc.city} Genel Merkez`,
          city: assoc.city,
          country: 'Türkiye',
          type: 'Genel Merkez',
          manager: assoc.president,
          memberCount: assoc.memberCount,
          monthlyBudgetTRY: Math.round(assoc.monthlyVolumeTRY * 0.45),
          status: 'Aktif',
        },
      ],
      members: [
        {
          id: `${assoc.id}-UYE-101`,
          fullName: assoc.president,
          email: `baskan@${assoc.id.toLowerCase()}.org.tr`,
          phone: `+90 532 700 10 0${idx}`,
          memberType: 'Bireysel',
          branch: `${assoc.city} Genel Merkez`,
          duesStatus: 'Ödendi',
          annualDuesAmount: 2400,
          currency: 'TRY',
          joinedDate: '2022-04-12',
          lastPaymentDate: '2026-01-18',
          votingEligible: true,
          tcOrTaxId: `3104829104${idx}`,
          city: assoc.city,
          district: 'Merkez',
          address: `${assoc.city} Merkez Mah. Dernek Cad. No: 12`,
          commission: 'Yönetim Kurulu',
          duesPeriod: 'Yıllık',
          boardDecisionNo: `YK-2022/0${idx}`,
          boardDecisionDate: '2022-04-10',
          kvkkConsent: true,
          bylawConsent: true,
          digitalNoticeConsent: true,
        },
        {
          id: `${assoc.id}-UYE-102`,
          fullName: `${assoc.city} Temsilci Üye`,
          email: `uye@${assoc.id.toLowerCase()}.org.tr`,
          phone: `+90 533 812 20 1${idx}`,
          memberType: 'Bireysel',
          branch: `${assoc.city} Genel Merkez`,
          duesStatus: idx % 2 === 0 ? 'Gecikmiş' : 'Bekliyor',
          annualDuesAmount: 2400,
          currency: 'TRY',
          joinedDate: '2024-09-05',
          lastPaymentDate: '2025-02-01',
          votingEligible: false,
          tcOrTaxId: `4281904412${idx}`,
          city: assoc.city,
          district: 'Merkez',
          address: `${assoc.city} Atatürk Bulvarı No: 45/3`,
          commission: 'Kaynak Geliştirme',
          duesPeriod: 'Yıllık',
          boardDecisionNo: `YK-2024/1${idx}`,
          boardDecisionDate: '2024-09-01',
          kvkkConsent: true,
          bylawConsent: true,
          digitalNoticeConsent: true,
        },
      ],
      cashflow:
        assocMoves.length > 0
          ? assocMoves.map((m) => ({
              id: m.id,
              date: m.date,
              description: m.description,
              category:
                m.type === 'Aidat'
                  ? 'Aidat Geliri'
                  : m.type === 'Hibe'
                  ? 'Hibe'
                  : m.type === 'Nakdi Yardım'
                  ? 'Nakdi Yardım'
                  : 'Bağış Geliri',
              direction: m.direction === 'out' ? 'out' : 'in',
              amount: m.amountTRY,
              currency: 'TRY',
              branch: `${assoc.city} Genel Merkez`,
              status: m.status,
            }))
          : base.cashflow.slice(0, 2),
      donations: [
        {
          id: `${assoc.id}-DON-01`,
          donorName: `${assoc.city} Kurumsal Destek Fonu`,
          campaign: base.campaigns[idx % base.campaigns.length].title,
          channel: 'Havale / EFT',
          restriction: 'Şartlı (Proje Bazlı)',
          amount: Math.round(assoc.monthlyVolumeTRY * 0.35),
          currency: 'TRY',
          date: '2026-12-08',
          receiptNo: `MKB-2026-${8100 + idx}`,
          status: 'Onaylandı',
        },
      ],
      cashAids: [
        {
          id: `${assoc.id}-NKY-01`,
          beneficiaryName: `${assoc.city} Bölge Destek Programı (${idx + 2} Hane)`,
          householdSize: idx + 2,
          aidProgram: idx === 1 ? 'Eğitim Bursu' : 'Acil Nakdi Yardım',
          city: assoc.city,
          amountTRY: 9500 + idx * 1500,
          frequency: 'Tek Seferlik',
          caseworker: assoc.president,
          status: 'Onay Bekliyor',
        },
      ],
      inKindInventory: base.inKindInventory.slice(0, 1).map((item) => ({
        ...item,
        id: `${assoc.id}-AYN-01`,
        warehouse: `${assoc.city} Lojistik Deposu`,
        stockQty: 420 + idx * 90,
        status: 'Yeterli',
      })),
      projectsEvents: [
        {
          id: `${assoc.id}-PRJ-01`,
          title: `${assoc.city} ${assoc.name.split(' ')[1] || 'Bölgesel'} Saha Programı`,
          kind: 'Proje',
          branch: `${assoc.city} Genel Merkez`,
          country: 'Türkiye',
          region: `${assoc.city} Bölgesi`,
          lead: assoc.president,
          budgetTRY: Math.round(assoc.monthlyVolumeTRY * 0.8),
          spentTRY: Math.round(assoc.monthlyVolumeTRY * 0.52),
          fundingModel: 'Karma',
          fixedPackageLabel: 'Destek Paketi (₺2.500)',
          fixedPackageTRY: 2500,
          fixedRaisedTRY: Math.round(assoc.monthlyVolumeTRY * 0.32),
          flexibleRaisedTRY: Math.round(assoc.monthlyVolumeTRY * 0.2),
          supporters: 48,
          progressPct: 65,
          dateRange: '01 Ara 2026 – 31 Mar 2027',
          participants: 34,
          capacity: 50,
          status: 'Devam Ediyor',
        },
      ],
    };
  });
  return map;
}

const INITIAL_AUTOMATIONS: AutomationRule[] = [
  {
    id: 'auto-dues',
    title: 'Geciken Aidat WhatsApp & SMS Hatırlatması',
    trigger: 'Her Pazartesi 09:00',
    actionSummary: 'Geciken üyelere tek tık ödeme bağlantılı hatırlatma gönderir',
    enabled: true,
    lastRun: 'Bugün 09:00',
    executionsCount: 142,
  },
  {
    id: 'auto-receipt',
    title: 'Bağış Sonrası Otomatik Makbuz & Yevmiye Fişi',
    trigger: 'Online POS Tahsilatı',
    actionSummary: 'PDF bağış makbuzu keser ve DERBİS uyumlu 600 hesaba işler',
    enabled: true,
    lastRun: '18 dk önce',
    executionsCount: 894,
  },
  {
    id: 'auto-stock',
    title: 'Kritik Depo Stok Satın Alma Tetikleyicisi',
    trigger: 'Stok < 150 Birim',
    actionSummary: 'Satın alma & lojistik ekibine öncelikli tedarik görevi açar',
    enabled: true,
    lastRun: 'Dün 16:40',
    executionsCount: 27,
  },
  {
    id: 'auto-tcmb',
    title: 'TCMB Günlük Döviz Kuru Senkronizasyonu',
    trigger: 'Her Gün 15:30',
    actionSummary: 'TRY, USD, EUR ve GBP çapraz kurlarını defter değerlemesiyle eşitler',
    enabled: true,
    lastRun: 'Bugün 15:30',
    executionsCount: 310,
  },
];

const INITIAL_AUDIT_LOG: AuditLogEntry[] = [
  {
    id: 'AUD-104',
    timestamp: '10:08',
    actor: 'Otomasyon Motoru',
    action: 'Bağış Sonrası Otomatik Makbuz & Yevmiye Fişi çalıştırıldı',
    moduleLabel: 'Muhasebe & Bağış',
  },
  {
    id: 'AUD-103',
    timestamp: '09:42',
    actor: 'Kerem Başar',
    action: 'Anadolu Kış Destek Fonu mutabakatı onaylandı',
    moduleLabel: 'Aidat & Nakit Akışı',
  },
  {
    id: 'AUD-102',
    timestamp: '09:00',
    actor: 'Otomasyon Motoru',
    action: 'Geciken 2 üye için aidat hatırlatma akışı tetiklendi',
    moduleLabel: 'Üye & Aidat',
  },
  {
    id: 'AUD-101',
    timestamp: 'Dün',
    actor: 'Deniz Kılıç',
    action: 'Hane sosyal inceleme dosyası (NKY-402) ödeme onayına sunuldu',
    moduleLabel: 'Nakdi Yardımlar',
  },
];

function formatCurrentTime(): string {
  const now = new Date();
  const hh = String(now.getHours()).padStart(2, '0');
  const mm = String(now.getMinutes()).padStart(2, '0');
  return `${hh}:${mm}`;
}

export function App() {
  const [viewMode, setViewMode] = useState<AppViewMode>('landing');
  const [userRole, setUserRole] = useState<UserRole>('association');
  const [loginPreselectRole, setLoginPreselectRole] = useState<UserRole>('association');
  const [activeAssociationId, setActiveAssociationId] = useState<string>('ASSOC-01');
  const [impersonatingFromAdmin, setImpersonatingFromAdmin] = useState(false);
  const [activeMemberId, setActiveMemberId] = useState<string>('UYE-1001');

  const [adminModule, setAdminModule] = useState<AdminModuleId>('admin-overview');
  const [memberModule, setMemberModule] = useState<MemberPortalModuleId>('member-home');
  const [activeModule, setActiveModule] = useState<ModuleId>('overview');

  const [associations, setAssociations] = useState<AssociationTenant[]>(INITIAL_ASSOCIATIONS);
  const [globalMovements, setGlobalMovements] =
    useState<GlobalMovementRecord[]>(INITIAL_GLOBAL_MOVEMENTS);
  const [datasetsByAssoc, setDatasetsByAssoc] = useState<Record<string, ErpDataset>>(() =>
    buildInitialTenantDatasets(INITIAL_DATA, INITIAL_ASSOCIATIONS, INITIAL_GLOBAL_MOVEMENTS)
  );

  const [automations, setAutomations] = useState<AutomationRule[]>(INITIAL_AUTOMATIONS);
  const [auditLog, setAuditLog] = useState<AuditLogEntry[]>(INITIAL_AUDIT_LOG);
  const [showNewMemberForm, setShowNewMemberForm] = useState(false);
  const [currency, setCurrency] = useState<CurrencyCode>('TRY');
  const [fontScale, setFontScale] = useState<FontScale>(() => {
    if (typeof window !== 'undefined') {
      const saved = window.localStorage.getItem('dernekotomasyonu-font-scale');
      if (saved === 'standard' || saved === 'large' || saved === 'xlarge') return saved;
    }
    return 'standard';
  });
  const [theme, setTheme] = useState<'light' | 'dark'>(() => {
    if (typeof window !== 'undefined') {
      const saved = window.localStorage.getItem('dernekotomasyonu-theme');
      if (saved === 'dark' || saved === 'light') return saved;
    }
    return 'light';
  });
  const [mobileSidebarOpen, setMobileSidebarOpen] = useState(false);
  const [modalOpen, setModalOpen] = useState(false);
  const [modalKind, setModalKind] = useState<QuickActionKind>('donation');

  useEffect(() => {
    const root = document.documentElement;
    if (theme === 'dark') {
      root.classList.add('dark');
    } else {
      root.classList.remove('dark');
    }
    try {
      window.localStorage.setItem('dernekotomasyonu-theme', theme);
    } catch {
      // Ignore storage failures in restricted contexts
    }
  }, [theme]);

  useEffect(() => {
    document.documentElement.setAttribute('data-font-scale', fontScale);
    try {
      window.localStorage.setItem('dernekotomasyonu-font-scale', fontScale);
    } catch {
      // Ignore storage failures in restricted contexts
    }
  }, [fontScale]);

  const todayISO = '2026-12-09';
  const activeAssociation =
    associations.find((a) => a.id === activeAssociationId) || associations[0];
  const data = datasetsByAssoc[activeAssociation.id] || datasetsByAssoc['ASSOC-01'];
  const rates = data.organization.exchangeRatesFromTRY;

  const setData = (updater: (prev: ErpDataset) => ErpDataset) => {
    const targetId = activeAssociation.id;
    setDatasetsByAssoc((prevMap) => {
      const current = prevMap[targetId] || prevMap['ASSOC-01'];
      return {
        ...prevMap,
        [targetId]: updater(current),
      };
    });
  };

  const primaryAssocData = datasetsByAssoc['ASSOC-01'] || data;
  const activeMember =
    primaryAssocData.members.find((m) => m.id === activeMemberId) ||
    primaryAssocData.members[0];

  const appendAudit = (action: string, moduleLabel: string, actor = 'Kerem Başar') => {
    setAuditLog((prev) => [
      {
        id: `AUD-${105 + prev.length}`,
        timestamp: formatCurrentTime(),
        actor,
        action,
        moduleLabel,
      },
      ...prev,
    ]);
  };

  const pushGlobalMovement = (
    payload: Omit<GlobalMovementRecord, 'id' | 'associationId' | 'associationName' | 'date'>,
    overrideAssoc?: AssociationTenant
  ) => {
    const assoc = overrideAssoc || activeAssociation;
    setGlobalMovements((prev) => [
      {
        id: `GLB-${906 + prev.length}`,
        associationId: assoc.id,
        associationName: assoc.name,
        date: todayISO,
        ...payload,
      },
      ...prev,
    ]);
  };

  const toggleTheme = () => setTheme((prev) => (prev === 'dark' ? 'light' : 'dark'));

  const handleOpenLogin = (preselectedRole: UserRole = 'association') => {
    setLoginPreselectRole(preselectedRole);
    setViewMode('login');
  };

  const handleLoginSuccess = (payload: {
    role: UserRole;
    associationId: string;
    memberId: string;
    email: string;
  }) => {
    setUserRole(payload.role);
    setImpersonatingFromAdmin(false);
    setShowNewMemberForm(false);

    if (payload.role === 'admin') {
      setAdminModule('admin-overview');
      appendAudit(`Süper Admin oturumu açıldı (${payload.email})`, 'Yetki Yönetimi', 'Süper Admin');
    } else if (payload.role === 'association') {
      setActiveAssociationId(payload.associationId);
      setActiveModule('overview');
      appendAudit(`Dernek paneli oturumu açıldı (${payload.email})`, 'Yetki Yönetimi', payload.email);
    } else {
      setActiveAssociationId('ASSOC-01');
      setActiveMemberId(payload.memberId);
      setMemberModule('member-home');
      appendAudit(`Üye portalı oturumu açıldı (${payload.email})`, 'Üye Portalı', payload.email);
    }

    setViewMode('portal');
  };

  const handleEnterAssociationFromAdmin = (associationId: string) => {
    setActiveAssociationId(associationId);
    setImpersonatingFromAdmin(true);
    setUserRole('association');
    setActiveModule('overview');
    setShowNewMemberForm(false);
    const target = associations.find((a) => a.id === associationId);
    if (target) {
      appendAudit(`Süper Admin "${target.name}" çalışma alanına geçti`, 'Platform Admin', 'Süper Admin');
    }
  };

  const handleReturnToAdmin = () => {
    setImpersonatingFromAdmin(false);
    setShowNewMemberForm(false);
    setUserRole('admin');
  };

  const handleToggleAssociationStatus = (associationId: string) => {
    setAssociations((prev) =>
      prev.map((a) =>
        a.id === associationId
          ? { ...a, status: a.status === 'Aktif' ? 'İncelemede' : 'Aktif' }
          : a
      )
    );
    appendAudit(`${associationId} dernek durumu güncellendi`, 'Platform Admin', 'Süper Admin');
  };

  const handleApproveGlobalMovement = (movementId: string) => {
    setGlobalMovements((prev) =>
      prev.map((m) => (m.id === movementId ? { ...m, status: 'Onaylandı' } : m))
    );
    appendAudit(`${movementId} küresel hareketine mutabakat onayı verildi`, 'Tüm Dernek Hareketleri', 'Süper Admin');
  };

  const handleSelectModule = (nextModule: ModuleId) => {
    setShowNewMemberForm(false);
    setActiveModule(nextModule);
  };

  const handleOpenDetailedMember = () => {
    setModalOpen(false);
    setActiveModule('uye-aidat');
    setShowNewMemberForm(true);
  };

  const handleToggleAutomation = (ruleId: string) => {
    const target = automations.find((r) => r.id === ruleId);
    setAutomations((prev) =>
      prev.map((rule) => (rule.id === ruleId ? { ...rule, enabled: !rule.enabled } : rule))
    );
    if (target) {
      appendAudit(
        `${target.title} ${target.enabled ? 'duraklatıldı' : 'etkinleştirildi'}`,
        'Otomasyon Motoru'
      );
    }
  };

  const handleRunAutomation = (ruleId: string) => {
    const target = automations.find((r) => r.id === ruleId);
    if (!target || !target.enabled) return;

    setAutomations((prev) =>
      prev.map((rule) =>
        rule.id === ruleId
          ? {
              ...rule,
              lastRun: 'Az önce',
              executionsCount: rule.executionsCount + 1,
            }
          : rule
      )
    );

    if (ruleId === 'auto-stock') {
      const criticalItems = data.inKindInventory.filter((i) => i.status === 'Kritik Stok');
      const taskTitle =
        criticalItems.length > 0
          ? `Kritik stok tedarik emri: ${criticalItems[0].itemName}`
          : 'Depo stok güvenlik eşiği kontrolü tamamlandı';
      setData((prev) => ({
        ...prev,
        productivityTasks: [
          {
            id: `VR-${10 + prev.productivityTasks.length}`,
            title: taskTitle,
            workflow: 'Satın Alma & Lojistik',
            assignee: 'Otomasyon Motoru',
            dueDate: todayISO,
            priority: 'Yüksek',
            completed: false,
          },
          ...prev.productivityTasks,
        ],
      }));
    } else if (ruleId === 'auto-tcmb') {
      setData((prev) => ({
        ...prev,
        integrations: prev.integrations.map((intItem) =>
          intItem.id === 'INT-02' ? { ...intItem, lastSync: 'Az önce (TCMB)' } : intItem
        ),
      }));
    }

    appendAudit(`${target.title} manuel çalıştırıldı`, 'Otomasyon Motoru', 'Otomasyon Motoru');
  };

  const handleAddDonation = (payload: {
    donorName: string;
    campaign: string;
    amount: number;
    currency: CurrencyCode;
    restriction?: 'Şartsız' | 'Şartlı (Proje Bazlı)';
    fundingMode?: 'Sabit' | 'Esnek';
  }) => {
    const amountTRY = convertCurrency(payload.amount, payload.currency, 'TRY', rates);
    const idNum = 8805 + data.donations.length;
    const receiptNo = `MKB-2026-${9920 + data.donations.length}`;
    const mode = payload.fundingMode || 'Esnek';

    setData((prev) => ({
      ...prev,
      donations: [
        {
          id: `DON-${idNum}`,
          donorName: payload.donorName,
          campaign: payload.campaign,
          channel: 'Online POS',
          restriction: payload.restriction || 'Şartlı (Proje Bazlı)',
          fundingMode: mode,
          country: 'Türkiye',
          amount: payload.amount,
          currency: payload.currency,
          date: todayISO,
          receiptNo,
          status: 'Onaylandı',
        },
        ...prev.donations,
      ],
      cashflow: [
        {
          id: `NKT-${510 + prev.cashflow.length}`,
          date: todayISO,
          description: `${payload.donorName} — ${payload.campaign}`,
          category: 'Bağış Geliri',
          direction: 'in',
          amount: payload.amount,
          currency: payload.currency,
          branch: prev.branches[0]?.name || 'Genel Merkez',
          status: 'Onaylandı',
        },
        ...prev.cashflow,
      ],
      campaigns: prev.campaigns.map((camp) => {
        if (camp.title !== payload.campaign) return camp;
        const newRaised = camp.raisedTRY + amountTRY;
        return {
          ...camp,
          raisedTRY: newRaised,
          fixedRaisedTRY:
            (camp.fixedRaisedTRY ?? camp.raisedTRY) + (mode === 'Sabit' ? amountTRY : 0),
          flexibleRaisedTRY:
            (camp.flexibleRaisedTRY ?? 0) + (mode === 'Esnek' ? amountTRY : 0),
          supporters: camp.supporters + 1,
          status: newRaised >= camp.targetTRY ? 'Hedef Tamamlandı' : camp.status,
        };
      }),
    }));

    pushGlobalMovement({
      type: 'Bağış',
      description: `${payload.donorName} — ${payload.campaign} (${mode})`,
      amountTRY: Math.round(amountTRY),
      direction: 'in',
      status: 'Onaylandı',
    });

    appendAudit(`${payload.donorName} için ${receiptNo} makbuzu oluşturuldu`, 'Bağış Yönetimi');
  };

  const handleAddMember = (payload: NewMemberPayload) => {
    const paidNow = payload.collectNow;
    const duesTRY = convertCurrency(payload.annualDuesAmount, payload.currency, 'TRY', rates);

    setData((prev) => {
      const nextMembers = [
        {
          id: `UYE-${1007 + prev.members.length}`,
          fullName: payload.fullName,
          email: payload.email,
          phone: payload.phone,
          memberType: payload.memberType,
          branch: payload.branch,
          duesStatus: (paidNow ? 'Ödendi' : 'Bekliyor') as 'Ödendi' | 'Bekliyor',
          annualDuesAmount: payload.annualDuesAmount,
          currency: payload.currency,
          joinedDate: todayISO,
          lastPaymentDate: todayISO,
          votingEligible: paidNow,
          tcOrTaxId: payload.tcOrTaxId,
          birthDate: payload.birthDate,
          nationality: payload.nationality,
          profession: payload.profession,
          city: payload.city,
          district: payload.district,
          address: payload.address,
          commission: payload.commission,
          duesPeriod: payload.duesPeriod,
          boardDecisionNo: payload.boardDecisionNo,
          boardDecisionDate: payload.boardDecisionDate,
          referenceMember: payload.referenceMember,
          kvkkConsent: payload.kvkkConsent,
          bylawConsent: payload.bylawConsent,
          digitalNoticeConsent: payload.digitalNoticeConsent,
        },
        ...prev.members,
      ];

      const nextCashflow =
        paidNow && payload.annualDuesAmount > 0
          ? [
              {
                id: `NKT-${510 + prev.cashflow.length}`,
                date: todayISO,
                description: `${payload.fullName} İlk Üyelik Aidat Tahsilatı`,
                category: 'Aidat Geliri' as const,
                direction: 'in' as const,
                amount: payload.annualDuesAmount,
                currency: payload.currency,
                branch: payload.branch,
                status: 'Onaylandı' as const,
              },
              ...prev.cashflow,
            ]
          : prev.cashflow;

      return {
        ...prev,
        members: nextMembers,
        cashflow: nextCashflow,
        branches: prev.branches.map((b) =>
          b.name === payload.branch ? { ...b, memberCount: b.memberCount + 1 } : b
        ),
      };
    });

    setAssociations((prev) =>
      prev.map((a) =>
        a.id === activeAssociation.id ? { ...a, memberCount: a.memberCount + 1 } : a
      )
    );

    pushGlobalMovement({
      type: paidNow && duesTRY > 0 ? 'Aidat' : 'Üye Kaydı',
      description: `${payload.fullName} (${payload.memberType}) üye sicil kaydı`,
      amountTRY: paidNow ? Math.round(duesTRY) : 0,
      direction: paidNow && duesTRY > 0 ? 'in' : 'neutral',
      status: 'Onaylandı',
    });

    setShowNewMemberForm(false);
    appendAudit(`Yeni üye kaydedildi: ${payload.fullName}`, 'Üye & Aidat');
  };

  const handleCollectDues = (memberId: string) => {
    const target = data.members.find((m) => m.id === memberId);
    if (!target) return;
    const amountTRY = convertCurrency(target.annualDuesAmount, target.currency, 'TRY', rates);

    setData((prev) => ({
      ...prev,
      members: prev.members.map((m) =>
        m.id === memberId
          ? { ...m, duesStatus: 'Ödendi', votingEligible: true, lastPaymentDate: todayISO }
          : m
      ),
      cashflow: [
        {
          id: `NKT-${510 + prev.cashflow.length}`,
          date: todayISO,
          description: `${target.fullName} Aidat Tahsilatı`,
          category: 'Aidat Geliri',
          direction: 'in',
          amount: target.annualDuesAmount,
          currency: target.currency,
          branch: target.branch,
          status: 'Onaylandı',
        },
        ...prev.cashflow,
      ],
    }));

    pushGlobalMovement({
      type: 'Aidat',
      description: `${target.fullName} yıllık aidat ödemesi`,
      amountTRY: Math.round(amountTRY),
      direction: 'in',
      status: 'Onaylandı',
    });

    appendAudit(`${target.fullName} yıllık aidatı tahsil edildi`, 'Üye & Aidat');
  };

  const handleUpdateMemberProfile = (
    memberId: string,
    updates: Partial<{
      phone: string;
      email: string;
      city: string;
      district: string;
      address: string;
      profession: string;
      kvkkConsent: boolean;
      digitalNoticeConsent: boolean;
    }>
  ) => {
    setData((prev) => ({
      ...prev,
      members: prev.members.map((m) => (m.id === memberId ? { ...m, ...updates } : m)),
    }));
    appendAudit(`Üye profil & KVKK tercihleri güncellendi (${memberId})`, 'Üye Portalı', activeMember.fullName);
  };

  const handleApproveCashflow = (cashflowId: string) => {
    setData((prev) => ({
      ...prev,
      cashflow: prev.cashflow.map((c) =>
        c.id === cashflowId ? { ...c, status: 'Onaylandı' } : c
      ),
    }));
    appendAudit(`${cashflowId} nakit hareketine muhasebe onayı verildi`, 'Aidat & Nakit Akışı');
  };

  const handleAddCashAid = (payload: {
    beneficiaryName: string;
    householdSize: number;
    aidProgram: 'Eğitim Bursu' | 'Kira & Barınma' | 'Sağlık Desteği' | 'Acil Nakdi Yardım';
    city: string;
    amountTRY: number;
  }) => {
    setData((prev) => ({
      ...prev,
      cashAids: [
        {
          id: `NKY-${405 + prev.cashAids.length}`,
          beneficiaryName: payload.beneficiaryName,
          householdSize: payload.householdSize,
          aidProgram: payload.aidProgram,
          city: payload.city,
          amountTRY: payload.amountTRY,
          frequency: 'Tek Seferlik',
          caseworker: 'Deniz Kılıç',
          status: 'Onay Bekliyor',
        },
        ...prev.cashAids,
      ],
    }));

    pushGlobalMovement({
      type: 'Nakdi Yardım',
      description: `${payload.beneficiaryName} — ${payload.aidProgram}`,
      amountTRY: payload.amountTRY,
      direction: 'out',
      status: 'Beklemede',
    });

    appendAudit(`${payload.beneficiaryName} için nakdi yardım dosyası açıldı`, 'Nakdi Yardımlar');
  };

  const handleApproveCashAid = (aidId: string) => {
    const target = data.cashAids.find((a) => a.id === aidId);
    if (!target) return;

    setData((prev) => ({
      ...prev,
      cashAids: prev.cashAids.map((a) => (a.id === aidId ? { ...a, status: 'Ödendi' } : a)),
      cashflow: [
        {
          id: `NKT-${510 + prev.cashflow.length}`,
          date: todayISO,
          description: `${target.beneficiaryName} — ${target.aidProgram}`,
          category: 'Nakdi Yardım',
          direction: 'out',
          amount: target.amountTRY,
          currency: 'TRY',
          branch: prev.branches[0]?.name || 'Genel Merkez',
          status: 'Onaylandı',
        },
        ...prev.cashflow,
      ],
    }));

    pushGlobalMovement({
      type: 'Nakdi Yardım',
      description: `${target.beneficiaryName} — ${target.aidProgram} ödemesi`,
      amountTRY: target.amountTRY,
      direction: 'out',
      status: 'Onaylandı',
    });

    appendAudit(`${target.beneficiaryName} nakdi yardımı onaylandı ve ödendi`, 'Nakdi Yardımlar');
  };

  const handleDispatchStock = (itemId: string, qty: number) => {
    const target = data.inKindInventory.find((i) => i.id === itemId);
    setData((prev) => ({
      ...prev,
      inKindInventory: prev.inKindInventory.map((item) => {
        if (item.id !== itemId) return item;
        const nextQty = Math.max(0, item.stockQty - qty);
        return {
          ...item,
          stockQty: nextQty,
          status: nextQty < 150 ? 'Kritik Stok' : 'Yeterli',
        };
      }),
    }));
    if (target) {
      appendAudit(`${target.itemName} (${qty} ${target.unit}) saha sevkiyatı çıkarıldı`, 'Ayni Yardımlar');
    }
  };

  const handleBoostCampaign = (
    campaignId: string,
    amountTRY: number,
    mode: 'Sabit' | 'Esnek' = 'Esnek'
  ) => {
    const camp = data.campaigns.find((c) => c.id === campaignId);
    if (!camp) return;
    handleAddDonation({
      donorName: `${mode} Fon Destekçisi`,
      campaign: camp.title,
      amount: amountTRY,
      currency: 'TRY',
      fundingMode: mode,
    });
  };

  const handleAddQurbani = (payload: {
    donorName: string;
    donorPhone: string;
    period: QurbaniPeriod;
    qurbaniType: QurbaniType;
    country: string;
    region: string;
    shares: number;
    amountTRY: number;
  }) => {
    const idNum = 107 + (data.qurbaniRecords?.length || 0);
    const certNo = `KRB-2026-${idNum}`;
    const newRecord: QurbaniRecord = {
      id: `KRB-${idNum}`,
      donorName: payload.donorName,
      donorPhone: payload.donorPhone,
      period: payload.period,
      qurbaniType: payload.qurbaniType,
      country: payload.country,
      region: payload.region,
      shares: payload.shares,
      amountTRY: payload.amountTRY,
      currency: 'TRY',
      slaughterDate: todayISO,
      slaughterStatus: 'Kesim Tamamlandı',
      mediaStatus: 'Hazır',
      mediaTitle: `${payload.country} ${payload.qurbaniType} Kurban Kesim & Dağıtım Kaydı`,
      mediaVideoDuration: '01:28',
      mediaPhotoCount: 4,
      fieldTeam: `${payload.country} Saha Ekibi`,
      certificateNo: certNo,
    };

    setData((prev) => ({
      ...prev,
      qurbaniRecords: [newRecord, ...(prev.qurbaniRecords || [])],
      donations: [
        {
          id: `DON-${8805 + prev.donations.length}`,
          donorName: payload.donorName,
          campaign: `${payload.period} (${payload.qurbaniType})`,
          channel: 'Online POS',
          restriction: 'Şartlı (Proje Bazlı)',
          fundingMode: 'Sabit',
          country: payload.country,
          region: payload.region,
          amount: payload.amountTRY,
          currency: 'TRY',
          date: todayISO,
          receiptNo: `MKB-2026-${9920 + prev.donations.length}`,
          status: 'Onaylandı',
        },
        ...prev.donations,
      ],
      cashflow: [
        {
          id: `NKT-${510 + prev.cashflow.length}`,
          date: todayISO,
          description: `${payload.donorName} — ${payload.country} ${payload.qurbaniType} Kurban (${payload.shares} Hisse)`,
          category: 'Bağış Geliri',
          direction: 'in',
          amount: payload.amountTRY,
          currency: 'TRY',
          branch: prev.branches[0]?.name || 'Genel Merkez',
          status: 'Onaylandı',
        },
        ...prev.cashflow,
      ],
    }));

    pushGlobalMovement({
      type: 'Bağış',
      description: `${payload.donorName} — ${payload.period} ${payload.qurbaniType} (${payload.country})`,
      amountTRY: Math.round(payload.amountTRY),
      direction: 'in',
      status: 'Onaylandı',
    });

    appendAudit(
      `${payload.donorName} için ${payload.period} · ${payload.qurbaniType} kurban kaydı oluşturuldu (${certNo})`,
      'Kurban Organizasyonu'
    );
  };

  const handleSendQurbaniMedia = (qurbaniId: string) => {
    const target = (data.qurbaniRecords || []).find((q) => q.id === qurbaniId);
    if (!target) return;
    const sentAt = `09 Ara 2026 ${formatCurrentTime()}`;
    setData((prev) => ({
      ...prev,
      qurbaniRecords: (prev.qurbaniRecords || []).map((q) =>
        q.id === qurbaniId
          ? {
              ...q,
              mediaStatus: 'Gönderildi',
              slaughterStatus: 'Kesim Tamamlandı',
              mediaSentAt: sentAt,
            }
          : q
      ),
    }));
    appendAudit(
      `${target.donorName} (${target.certificateNo}) adına kesim video & görselleri bağışçıya gönderildi`,
      'Kurban Organizasyonu'
    );
  };

  const handleConfirmSocialAid = (trackingId: string) => {
    const target = (data.socialAidTrackings || []).find((t) => t.id === trackingId);
    if (!target) return;
    setData((prev) => ({
      ...prev,
      socialAidTrackings: (prev.socialAidTrackings || []).map((t) =>
        t.id === trackingId ? { ...t, proofStatus: 'Teslim Edildi' } : t
      ),
    }));
    appendAudit(
      `${target.beneficiaryOrGroup} (${target.receiptNo}) saha teslimat kanıtı onaylandı`,
      'Sosyal Yardımlar'
    );
  };

  const handleContributeProject = (
    projectId: string,
    amountTRY: number,
    mode: 'Sabit' | 'Esnek',
    donorName = 'Proje Destekçisi'
  ) => {
    const target = data.projectsEvents.find((p) => p.id === projectId);
    if (!target || amountTRY <= 0) return;

    setData((prev) => ({
      ...prev,
      projectsEvents: prev.projectsEvents.map((p) => {
        if (p.id !== projectId) return p;
        const nextSpent = p.spentTRY + amountTRY;
        const nextFixed =
          (p.fixedRaisedTRY ?? p.spentTRY) + (mode === 'Sabit' ? amountTRY : 0);
        const nextFlex =
          (p.flexibleRaisedTRY ?? 0) + (mode === 'Esnek' ? amountTRY : 0);
        const nextPct =
          p.budgetTRY > 0
            ? Math.min(100, Math.round((nextSpent / p.budgetTRY) * 100))
            : p.progressPct;
        return {
          ...p,
          spentTRY: nextSpent,
          fixedRaisedTRY: nextFixed,
          flexibleRaisedTRY: nextFlex,
          progressPct: nextPct,
          supporters: (p.supporters || 0) + 1,
        };
      }),
      donations: [
        {
          id: `DON-${8805 + prev.donations.length}`,
          donorName,
          campaign: target.title,
          channel: 'Online POS',
          restriction: 'Şartlı (Proje Bazlı)',
          fundingMode: mode,
          country: target.country || 'Türkiye',
          region: target.region || target.branch,
          amount: amountTRY,
          currency: 'TRY',
          date: todayISO,
          receiptNo: `MKB-2026-${9920 + prev.donations.length}`,
          status: 'Onaylandı',
        },
        ...prev.donations,
      ],
      cashflow: [
        {
          id: `NKT-${510 + prev.cashflow.length}`,
          date: todayISO,
          description: `${donorName} — ${target.title} (${mode})`,
          category: 'Bağış Geliri',
          direction: 'in',
          amount: amountTRY,
          currency: 'TRY',
          branch: target.branch,
          status: 'Onaylandı',
        },
        ...prev.cashflow,
      ],
    }));

    pushGlobalMovement({
      type: 'Bağış',
      description: `${donorName} — ${target.title} (${mode} Bağış)`,
      amountTRY: Math.round(amountTRY),
      direction: 'in',
      status: 'Onaylandı',
    });

    appendAudit(
      `${target.title} projesine ${mode} bağış eklendi (${amountTRY} TRY)`,
      'Proje & Etkinlik'
    );
  };

  const handleIncrementParticipant = (projectId: string) => {
    setData((prev) => ({
      ...prev,
      projectsEvents: prev.projectsEvents.map((p) =>
        p.id === projectId && p.participants < p.capacity
          ? { ...p, participants: p.participants + 1 }
          : p
      ),
    }));
  };

  const handleToggleChannel = (channelId: string) => {
    setData((prev) => ({
      ...prev,
      digitalChannels: prev.digitalChannels.map((c) =>
        c.id === channelId ? { ...c, enabled: !c.enabled } : c
      ),
    }));
  };

  const handleAddArticle = (payload: {
    title: string;
    channel: 'Web Blog' | 'Faaliyet Raporu' | 'Duyuru' | 'E-Bülten';
    language: 'TR' | 'EN' | 'DE' | 'AR';
  }) => {
    setData((prev) => ({
      ...prev,
      articles: [
        {
          id: `ICR-${905 + prev.articles.length}`,
          title: payload.title,
          channel: payload.channel,
          author: 'Kerem Başar',
          language: payload.language,
          publishedDate: todayISO,
          views: 1,
          seoScore: 90,
          status: 'Yayında',
        },
        ...prev.articles,
      ],
    }));
    appendAudit(`Yeni içerik yayınlandı: ${payload.title}`, 'İçerik Yönetimi');
  };

  const handleToggleIntegration = (integrationId: string) => {
    const target = data.integrations.find((i) => i.id === integrationId);
    setData((prev) => ({
      ...prev,
      integrations: prev.integrations.map((intItem) =>
        intItem.id === integrationId
          ? {
              ...intItem,
              connected: !intItem.connected,
              lastSync: !intItem.connected ? 'Az önce' : 'Bağlantı kesildi',
            }
          : intItem
      ),
    }));
    if (target) {
      appendAudit(
        `${target.name} ${target.connected ? 'devre dışı bırakıldı' : 'bağlandı'}`,
        'Entegrasyonlar'
      );
    }
  };

  const handleToggleTask = (taskId: string) => {
    setData((prev) => ({
      ...prev,
      productivityTasks: prev.productivityTasks.map((t) =>
        t.id === taskId ? { ...t, completed: !t.completed } : t
      ),
    }));
  };

  const handleAddTask = (title: string, workflow: string) => {
    setData((prev) => ({
      ...prev,
      productivityTasks: [
        {
          id: `VR-${10 + prev.productivityTasks.length}`,
          title,
          workflow,
          assignee: 'Kerem Başar',
          dueDate: '2026-12-22',
          priority: 'Normal',
          completed: false,
        },
        ...prev.productivityTasks,
      ],
    }));
    appendAudit(`Yeni iş akışı görevi eklendi: ${title}`, 'Verimlilik Araçları');
  };

  const openQuickModal = (kind: QuickActionKind) => {
    setModalKind(kind);
    setModalOpen(true);
  };

  if (viewMode === 'landing') {
    return (
      <LandingPage
        associations={associations}
        theme={theme}
        onToggleTheme={toggleTheme}
        onOpenLogin={handleOpenLogin}
      />
    );
  }

  if (viewMode === 'login') {
    return (
      <LoginView
        initialRole={loginPreselectRole}
        associations={associations}
        members={primaryAssocData.members}
        theme={theme}
        onToggleTheme={toggleTheme}
        onBackToLanding={() => setViewMode('landing')}
        onLoginSuccess={handleLoginSuccess}
      />
    );
  }

  const workspaceTitle =
    userRole === 'admin'
      ? 'Platform Süper Yönetici'
      : userRole === 'member'
      ? `${activeAssociation.name} · Üye Portalı`
      : activeAssociation.name;

  const renderAssociationContent = () => {
    if (activeModule === 'overview') {
      return (
        <ExecutiveDashboard
          data={data}
          currency={currency}
          automations={automations}
          onToggleAutomation={handleToggleAutomation}
          onRunAutomation={handleRunAutomation}
          onSelectModule={handleSelectModule}
          onOpenNewMember={handleOpenDetailedMember}
          onOpenNewDonation={() => openQuickModal('donation')}
          onApproveCashflow={handleApproveCashflow}
          onApproveCashAid={handleApproveCashAid}
          onCollectDues={handleCollectDues}
        />
      );
    }

    if (activeModule === 'ayarlar') {
      return (
        <SettingsModule
          fontScale={fontScale}
          onChangeFontScale={setFontScale}
          theme={theme}
          onToggleTheme={toggleTheme}
          currency={currency}
          onChangeCurrency={setCurrency}
        />
      );
    }

    if (
      activeModule === 'uye-aidat' ||
      activeModule === 'uye-bagisci' ||
      activeModule === 'sube-temsilcilik' ||
      activeModule === 'aidat-nakit'
    ) {
      return (
        <MembershipModule
          activeModule={activeModule}
          data={data}
          currency={currency}
          showNewMemberForm={showNewMemberForm}
          onSelectModule={handleSelectModule}
          onCollectDues={handleCollectDues}
          onOpenNewMember={() => setShowNewMemberForm(true)}
          onCancelNewMember={() => setShowNewMemberForm(false)}
          onSubmitNewMember={handleAddMember}
          onApproveCashflow={handleApproveCashflow}
        />
      );
    }

    if (activeModule === 'proje-etkinlik') {
      return (
        <ProjectsEventsModule
          data={data}
          currency={currency}
          onIncrementParticipant={handleIncrementParticipant}
          onContributeProject={handleContributeProject}
        />
      );
    }

    if (
      activeModule === 'kurban-organizasyonu' ||
      activeModule === 'bagis-yardim' ||
      activeModule === 'bagis-yonetimi' ||
      activeModule === 'nakdi-yardim' ||
      activeModule === 'ayni-yardim' ||
      activeModule === 'surdurulebilir-yardim' ||
      activeModule === 'kampanya-fonlama'
    ) {
      return (
        <DonationsAidModule
          activeModule={activeModule}
          data={data}
          currency={currency}
          onSelectModule={handleSelectModule}
          onOpenNewDonation={() => openQuickModal('donation')}
          onOpenNewQurbani={() => openQuickModal('kurban')}
          onOpenNewCashAid={() => openQuickModal('cash-aid')}
          onApproveCashAid={handleApproveCashAid}
          onDispatchStock={handleDispatchStock}
          onBoostCampaign={handleBoostCampaign}
          onSendQurbaniMedia={handleSendQurbaniMedia}
          onConfirmSocialAid={handleConfirmSocialAid}
        />
      );
    }

    if (
      activeModule === 'web-mobil' ||
      activeModule === 'online-bagis' ||
      activeModule === 'icerik-yonetimi' ||
      activeModule === 'ozel-mobil' ||
      activeModule === 'bagis-portali' ||
      activeModule === 'web-seo'
    ) {
      return (
        <DigitalEcosystemModule
          activeModule={activeModule}
          data={data}
          currency={currency}
          onSelectModule={handleSelectModule}
          onToggleChannel={handleToggleChannel}
          onAddArticle={handleAddArticle}
          onSubmitOnlineCheckout={(p) =>
            handleAddDonation({
              donorName: p.donorName,
              campaign: p.campaign,
              amount: p.amount,
              currency: p.currency,
            })
          }
        />
      );
    }

    return (
      <EnterpriseOpsModule
        activeModule={activeModule}
        data={data}
        currency={currency}
        automations={automations}
        onSelectModule={handleSelectModule}
        onToggleIntegration={handleToggleIntegration}
        onToggleTask={handleToggleTask}
        onAddTask={handleAddTask}
        onToggleAutomation={handleToggleAutomation}
        onRunAutomation={handleRunAutomation}
      />
    );
  };

  return (
    <div className="min-h-screen bg-white dark:bg-[#000000] text-[#1C1C1E] dark:text-white flex flex-col">
      <TopBar
        role={userRole}
        workspaceTitle={workspaceTitle}
        activeModule={activeModule}
        onSelectModule={handleSelectModule}
        adminModule={adminModule}
        onSelectAdminModule={setAdminModule}
        memberModule={memberModule}
        onSelectMemberModule={setMemberModule}
        canReturnToAdmin={userRole === 'association' && impersonatingFromAdmin}
        onReturnToAdmin={handleReturnToAdmin}
        onOpenQuickAction={userRole === 'association' ? () => openQuickModal('donation') : undefined}
        onLogout={() => {
          setImpersonatingFromAdmin(false);
          setShowNewMemberForm(false);
          setViewMode('login');
        }}
        onOpenMobileSidebar={() => setMobileSidebarOpen(true)}
      />

      <div className="flex flex-1 min-w-0">
        <Sidebar
          role={userRole}
          activeModule={activeModule}
          onSelectModule={handleSelectModule}
          adminModule={adminModule}
          onSelectAdminModule={setAdminModule}
          memberModule={memberModule}
          onSelectMemberModule={setMemberModule}
          activeAssociationName={activeAssociation.name}
          activeMemberName={activeMember.fullName}
          theme={theme}
          onToggleTheme={toggleTheme}
          currency={currency}
          onChangeCurrency={setCurrency}
          fontScale={fontScale}
          onChangeFontScale={setFontScale}
          mobileOpen={mobileSidebarOpen}
          onCloseMobile={() => setMobileSidebarOpen(false)}
        />

        <main className="flex-1 min-w-0 p-4 sm:p-6 lg:p-8">
          <div className="max-w-[1180px] mx-auto">
            {userRole === 'admin' && (
              <AdminPortalView
                activeModule={adminModule}
                associations={associations}
                movements={globalMovements}
                automations={automations}
                auditLog={auditLog}
                currency={currency}
                rates={rates}
                onSelectModule={setAdminModule}
                onEnterAssociation={handleEnterAssociationFromAdmin}
                onToggleAssociationStatus={handleToggleAssociationStatus}
                onApproveGlobalMovement={handleApproveGlobalMovement}
                onToggleAutomation={handleToggleAutomation}
                onRunAutomation={handleRunAutomation}
              />
            )}

            {userRole === 'member' && (
              <MemberPortalView
                activeModule={memberModule}
                associationName={activeAssociation.name}
                member={activeMember}
                donations={primaryAssocData.donations}
                qurbaniRecords={primaryAssocData.qurbaniRecords || []}
                campaigns={primaryAssocData.campaigns}
                events={primaryAssocData.projectsEvents}
                currency={currency}
                rates={rates}
                onPayMyDues={handleCollectDues}
                onDonateAsMember={(p) =>
                  handleAddDonation({
                    donorName: p.donorName,
                    campaign: p.campaign,
                    amount: p.amount,
                    currency: p.currency,
                    fundingMode: p.fundingMode,
                  })
                }
                onContributeProjectAsMember={handleContributeProject}
                onRsvpEvent={handleIncrementParticipant}
                onUpdateProfile={handleUpdateMemberProfile}
              />
            )}

            {userRole === 'association' && renderAssociationContent()}
          </div>
        </main>
      </div>

      {modalOpen && userRole === 'association' && (
        <ActionModal
          open={modalOpen}
          initialKind={modalKind}
          campaigns={data.campaigns}
          onClose={() => setModalOpen(false)}
          onOpenDetailedMember={handleOpenDetailedMember}
          onAddDonation={handleAddDonation}
          onAddQurbani={handleAddQurbani}
          onAddCashAid={handleAddCashAid}
        />
      )}
    </div>
  );
}

export default App;
