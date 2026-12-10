import React, { useState } from 'react';
import { CheckSquare, Play, Square } from 'lucide-react';
import { AutomationRule, CurrencyCode, ErpDataset, ModuleId } from '../../types/erp';
import { convertCurrency, formatMoney } from '../../utils/erpLogic';
import { IosSwitch, SegmentedControl } from '../IosControls';
import { StatusLabel } from '../StatusLabel';
import { TactileButton } from '../TactileButton';

interface EnterpriseOpsModuleProps {
  activeModule: Extract<
    ModuleId,
    'muhasebe' | 'crm' | 'insan-kaynaklari' | 'entegrasyonlar' | 'verimlilik'
  >;
  data: ErpDataset;
  currency: CurrencyCode;
  automations: AutomationRule[];
  onSelectModule: (id: ModuleId) => void;
  onToggleIntegration: (integrationId: string) => void;
  onToggleTask: (taskId: string) => void;
  onAddTask: (title: string, workflow: string) => void;
  onToggleAutomation: (id: string) => void;
  onRunAutomation: (id: string) => void;
}

export const EnterpriseOpsModule: React.FC<EnterpriseOpsModuleProps> = ({
  activeModule,
  data,
  currency,
  automations,
  onSelectModule,
  onToggleIntegration,
  onToggleTask,
  onAddTask,
  onToggleAutomation,
  onRunAutomation,
}) => {
  const [newTaskTitle, setNewTaskTitle] = useState('');
  const [newTaskWorkflow, setNewTaskWorkflow] = useState('Yasal Uyum & Mevzuat');
  const rates = data.organization.exchangeRatesFromTRY;

  const hubNav = (
    <div className="pb-1">
      <SegmentedControl
        ariaLabel="Kurumsal Yönetim Alt Modülleri"
        value={activeModule}
        onChange={onSelectModule}
        options={[
          { id: 'muhasebe', label: 'Muhasebe' },
          { id: 'crm', label: 'CRM' },
          { id: 'insan-kaynaklari', label: 'İnsan Kaynakları' },
          { id: 'entegrasyonlar', label: 'Entegrasyonlar' },
          { id: 'verimlilik', label: 'Verimlilik & Akış' },
        ]}
      />
    </div>
  );

  if (activeModule === 'muhasebe') {
    const totalDebit = data.ledgerEntries.reduce((s, l) => s + l.debitTRY, 0);
    const totalCredit = data.ledgerEntries.reduce((s, l) => s + l.creditTRY, 0);

    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Muhasebe Yönetimi & DERBİS
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Yevmiye kayıtları, kısıtlı-serbest fon ayrımı ve 5253 sayılı Kanun beyanname hazırlığı
          </p>
        </div>

        {hubNav}

        <div className="grid grid-cols-1 sm:grid-cols-3 gap-3.5">
          <div className="p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08]">
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Toplam Borç</div>
            <div className="mt-1 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
              {formatMoney(convertCurrency(totalDebit, 'TRY', currency, rates), currency)}
            </div>
          </div>
          <div className="p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08]">
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">Toplam Alacak</div>
            <div className="mt-1 font-mono-num text-ui-xl font-bold text-[#1C1C1E] dark:text-white">
              {formatMoney(convertCurrency(totalCredit, 'TRY', currency, rates), currency)}
            </div>
          </div>
          <div className="p-5 rounded-[18px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08]">
            <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">DERBİS Sicil</div>
            <div className="mt-1 font-mono-num text-ui-xl font-bold text-[#007AFF] dark:text-[#0A84FF]">
              {data.organization.derbisCode}
            </div>
          </div>
        </div>

        <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[780px] text-left border-collapse">
              <thead>
                <tr className="border-b border-black/[0.06] dark:border-white/[0.08] text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                  <th className="py-3.5 px-5 font-medium">Fiş No & Tarih</th>
                  <th className="py-3.5 px-3 font-medium">Hesap Kodu & Adı</th>
                  <th className="py-3.5 px-3 font-medium">Fon Tipi</th>
                  <th className="py-3.5 px-3 font-medium text-right">Borç</th>
                  <th className="py-3.5 px-3 font-medium text-right">Alacak</th>
                  <th className="py-3.5 px-5 font-medium text-right">DERBİS Şablon</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                {data.ledgerEntries.map((entry) => (
                  <tr
                    key={entry.id}
                    className="hover:bg-black/[0.02] dark:hover:bg-white/[0.03] transition-colors"
                  >
                    <td className="py-3.5 px-5 font-mono-num">
                      <div className="font-semibold text-[#1C1C1E] dark:text-white">
                        {entry.voucherNo}
                      </div>
                      <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">{entry.date}</div>
                    </td>
                    <td className="py-3.5 px-3">
                      <div className="font-mono-num text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                        {entry.accountCode}
                      </div>
                      <div className="font-medium text-[#1C1C1E] dark:text-white">
                        {entry.accountName}
                      </div>
                    </td>
                    <td className="py-3.5 px-3 text-ui-base text-[#6E6E73] dark:text-[#AEAEB2]">
                      {entry.fundType}
                    </td>
                    <td className="py-3.5 px-3 text-right font-mono-num text-[#1C1C1E] dark:text-white">
                      {entry.debitTRY > 0
                        ? formatMoney(
                            convertCurrency(entry.debitTRY, 'TRY', currency, rates),
                            currency
                          )
                        : '—'}
                    </td>
                    <td className="py-3.5 px-3 text-right font-mono-num text-[#1C1C1E] dark:text-white">
                      {entry.creditTRY > 0
                        ? formatMoney(
                            convertCurrency(entry.creditTRY, 'TRY', currency, rates),
                            currency
                          )
                        : '—'}
                    </td>
                    <td className="py-3.5 px-5 text-right">
                      <StatusLabel status={entry.derbisSync} />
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

  if (activeModule === 'crm') {
    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Müşteri & Partner İlişkileri (CRM)
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Kurumsal sponsorluk görüşmeleri, uluslararası hibe partnerlikleri ve protokol takibi
          </p>
        </div>

        {hubNav}

        <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[780px] text-left border-collapse">
              <thead>
                <tr className="border-b border-black/[0.06] dark:border-white/[0.08] text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                  <th className="py-3.5 px-5 font-medium">Kurum & İlgili Kişi</th>
                  <th className="py-3.5 px-3 font-medium">Aşama</th>
                  <th className="py-3.5 px-3 font-medium">Temsilci</th>
                  <th className="py-3.5 px-3 font-medium text-right">Tahmini Fon Değeri</th>
                  <th className="py-3.5 px-5 font-medium text-right">Sonraki Takip</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                {data.crmContacts.map((crm) => (
                  <tr
                    key={crm.id}
                    className="hover:bg-black/[0.02] dark:hover:bg-white/[0.03] transition-colors"
                  >
                    <td className="py-3.5 px-5">
                      <div className="font-semibold text-[#1C1C1E] dark:text-white">
                        {crm.organization}
                      </div>
                      <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                        {crm.contactName}
                      </div>
                    </td>
                    <td className="py-3.5 px-3">
                      <StatusLabel status={crm.stage} />
                    </td>
                    <td className="py-3.5 px-3 text-ui-base text-[#6E6E73] dark:text-[#AEAEB2]">
                      {crm.owner}
                    </td>
                    <td className="py-3.5 px-3 text-right font-mono-num font-bold text-[#1C1C1E] dark:text-white">
                      {formatMoney(
                        convertCurrency(crm.estimatedValueTRY, 'TRY', currency, rates),
                        currency
                      )}
                    </td>
                    <td className="py-3.5 px-5 text-right font-mono-num text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                      {crm.nextFollowUp}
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

  if (activeModule === 'insan-kaynaklari') {
    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            İnsan Kaynakları
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Profesyonel kadro, saha sözleşmeleri, yıllık izin bakiyeleri ve şube görev dağılımı
          </p>
        </div>

        {hubNav}

        <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full min-w-[780px] text-left border-collapse">
              <thead>
                <tr className="border-b border-black/[0.06] dark:border-white/[0.08] text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                  <th className="py-3.5 px-5 font-medium">Personel & Görev</th>
                  <th className="py-3.5 px-3 font-medium">Departman & Şube</th>
                  <th className="py-3.5 px-3 font-medium">Sözleşme Tipi</th>
                  <th className="py-3.5 px-3 font-medium text-right">Kalan İzin</th>
                  <th className="py-3.5 px-5 font-medium text-right">Durum</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
                {data.hrStaff.map((staff) => (
                  <tr
                    key={staff.id}
                    className="hover:bg-black/[0.02] dark:hover:bg-white/[0.03] transition-colors"
                  >
                    <td className="py-3.5 px-5">
                      <div className="font-semibold text-[#1C1C1E] dark:text-white">
                        {staff.fullName}
                      </div>
                      <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">{staff.role}</div>
                    </td>
                    <td className="py-3.5 px-3 text-ui-base text-[#6E6E73] dark:text-[#AEAEB2]">
                      {staff.department} · {staff.branch}
                    </td>
                    <td className="py-3.5 px-3 text-ui-base text-[#6E6E73] dark:text-[#AEAEB2]">
                      {staff.contractType}
                    </td>
                    <td className="py-3.5 px-3 text-right font-mono-num font-semibold text-[#1C1C1E] dark:text-white">
                      {staff.leaveBalanceDays} gün
                    </td>
                    <td className="py-3.5 px-5 text-right">
                      <StatusLabel status={staff.status} />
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

  if (activeModule === 'entegrasyonlar') {
    return (
      <div className="space-y-5">
        <div>
          <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
            Entegrasyonlar
          </h1>
          <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
            Sanal POS, TCMB döviz beslemesi, DERBİS şablon aktarımı, WhatsApp Business ve banka bağlantıları
          </p>
        </div>

        {hubNav}

        <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] divide-y divide-black/[0.06] dark:divide-white/[0.08]">
          {data.integrations.map((item) => (
            <div
              key={item.id}
              className="px-5 py-4 flex flex-col sm:flex-row sm:items-center justify-between gap-4"
            >
              <div className="space-y-1">
                <div className="flex items-center gap-2.5 flex-wrap">
                  <span className="font-display text-ui-md font-bold text-[#1C1C1E] dark:text-white">
                    {item.name}
                  </span>
                  <StatusLabel status={item.connected ? 'Bağlı' : 'Kurulumda'} />
                </div>
                <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                  {item.description}
                </div>
                <div className="text-ui-base font-mono-num text-[#6E6E73] dark:text-[#AEAEB2]">
                  {item.category} · {item.endpointHint} · Son eşitleme: {item.lastSync}
                </div>
              </div>
              <IosSwitch
                checked={item.connected}
                onChange={() => onToggleIntegration(item.id)}
                label={`${item.name} entegrasyonunu aç/kapat`}
              />
            </div>
          ))}
        </div>
      </div>
    );
  }

  // verimlilik
  const handleCreateTask = (e: React.FormEvent) => {
    e.preventDefault();
    if (!newTaskTitle.trim()) return;
    onAddTask(newTaskTitle.trim(), newTaskWorkflow);
    setNewTaskTitle('');
  };

  return (
    <div className="space-y-5">
      <div>
        <h1 className="font-display text-ui-2xl font-bold text-[#1C1C1E] dark:text-white">
          Verimlilik Araçları & Otomasyon
        </h1>
        <p className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
          Otomasyon kuralları, çok aşamalı onay görevleri ve mevzuat son tarih takibi
        </p>
      </div>

      {hubNav}

      {/* Automation Rules Section */}
      <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] divide-y divide-black/[0.06] dark:divide-white/[0.08]">
        {automations.map((rule) => (
          <div
            key={rule.id}
            className="px-5 py-4 flex flex-col sm:flex-row sm:items-center justify-between gap-3"
          >
            <div className="space-y-0.5">
              <div className="text-ui-base font-semibold text-[#1C1C1E] dark:text-white">
                {rule.title}
              </div>
              <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                {rule.trigger} · {rule.actionSummary}
              </div>
            </div>
            <div className="flex items-center gap-3 shrink-0">
              <TactileButton
                variant="soft"
                size="sm"
                disabled={!rule.enabled}
                onClick={() => onRunAutomation(rule.id)}
              >
                <Play className="w-4 h-4" aria-hidden="true" />
                <span>Çalıştır</span>
              </TactileButton>
              <IosSwitch
                checked={rule.enabled}
                onChange={() => onToggleAutomation(rule.id)}
                label={`${rule.title} kuralını değiştir`}
              />
            </div>
          </div>
        ))}
      </div>

      <form
        onSubmit={handleCreateTask}
        className="p-5 rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] flex flex-col sm:flex-row items-stretch sm:items-end gap-3"
      >
        <div className="flex-1">
          <label
            htmlFor="task-title-input"
            className="block text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] mb-1"
          >
            Yeni Görev / İş Akışı Adımı
          </label>
          <input
            id="task-title-input"
            type="text"
            value={newTaskTitle}
            onChange={(e) => setNewTaskTitle(e.target.value)}
            placeholder="Örn. Yönetim Kurulu karar defteri noter onayını tamamla"
            className="w-full rounded-[12px] px-3.5 py-2.5 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white focus:outline-none focus:ring-2 focus:ring-[#007AFF]/45"
          />
        </div>
        <div>
          <label
            htmlFor="task-workflow-select"
            className="block text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] mb-1"
          >
            Süreç
          </label>
          <select
            id="task-workflow-select"
            value={newTaskWorkflow}
            onChange={(e) => setNewTaskWorkflow(e.target.value)}
            className="rounded-[12px] px-3 py-2.5 text-ui-base bg-[#F8F9FB] dark:bg-[#2C2C2E] border border-black/[0.08] dark:border-white/[0.08] text-[#1C1C1E] dark:text-white"
          >
            <option value="Yasal Uyum & Mevzuat">Yasal Uyum & Mevzuat</option>
            <option value="Satın Alma & Lojistik">Satın Alma & Lojistik</option>
            <option value="Yönetişim & Genel Kurul">Yönetişim & Genel Kurul</option>
            <option value="Hibe & Fon Raporlama">Hibe & Fon Raporlama</option>
          </select>
        </div>
        <TactileButton type="submit" variant="primary" size="md">
          Görev Ekle
        </TactileButton>
      </form>

      <div className="rounded-[20px] bg-white dark:bg-[#1C1C1E] shadow-[0_1px_3px_rgba(0,0,0,0.05)] border border-black/[0.08] dark:border-white/[0.08] divide-y divide-black/[0.06] dark:divide-white/[0.08]">
        {data.productivityTasks.map((task) => (
          <div key={task.id} className="px-5 py-4 flex items-center justify-between gap-4">
            <button
              type="button"
              onClick={() => onToggleTask(task.id)}
              className="flex items-start gap-3 text-left cursor-pointer flex-1 min-w-0"
            >
              {task.completed ? (
                <CheckSquare className="w-5 h-5 text-[#248A3D] dark:text-[#30D158] shrink-0 mt-1" />
              ) : (
                <Square className="w-5 h-5 text-[#8E8E93] shrink-0 mt-1" />
              )}
              <div className="min-w-0">
                <div
                  className={`text-ui-base font-semibold ${
                    task.completed
                      ? 'line-through text-[#8E8E93]'
                      : 'text-[#1C1C1E] dark:text-white'
                  }`}
                >
                  {task.title}
                </div>
                <div className="text-ui-base text-[#6E6E73] dark:text-[#98989D]">
                  {task.workflow} · {task.assignee} · Son tarih: {task.dueDate}
                </div>
              </div>
            </button>
            <span
              className={`text-ui-base font-semibold shrink-0 ${
                task.priority === 'Yüksek'
                  ? 'text-[#D70015] dark:text-[#FF453A]'
                  : 'text-[#6E6E73] dark:text-[#98989D]'
              }`}
            >
              {task.priority}
            </span>
          </div>
        ))}
      </div>
    </div>
  );
};
