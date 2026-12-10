import React from 'react';
import { AlertCircle, CheckCircle2, Clock } from 'lucide-react';

interface StatusLabelProps {
  status: string;
}

export const StatusLabel: React.FC<StatusLabelProps> = ({ status }) => {
  const positiveStates = [
    'Ödendi',
    'Aktif',
    'Onaylandı',
    'Yayında',
    'Yeterli',
    'Hazır',
    'Tamamlandı',
    'Hedef Tamamlandı',
    'Aktif Partner',
    'Bağlı',
    'Gönderildi',
    'Kesim Tamamlandı',
    'Teslim Edildi',
  ];
  const warningStates = [
    'Bekliyor',
    'Beklemede',
    'Onay Bekliyor',
    'İncelemede',
    'Mutabakat Bekliyor',
    'Kurulumda',
    'Planlandı',
    'Taslak',
    'Kontrol Gerekli',
    'Kaynak Aranıyor',
    'İzinde',
    'Teklif / Protokol',
    'Yenileme',
    'Bekleniyor',
    'Vekalet Onaylı',
    'Dağıtımda',
  ];

  const isPositive = positiveStates.includes(status);
  const isWarning = warningStates.includes(status);

  if (isPositive) {
    return (
      <span className="inline-flex items-center gap-1.5 text-ui-base font-medium text-[#248A3D] dark:text-[#30D158] whitespace-nowrap">
        <CheckCircle2 className="w-4 h-4 shrink-0" aria-hidden="true" />
        <span>{status}</span>
      </span>
    );
  }

  if (isWarning) {
    return (
      <span className="inline-flex items-center gap-1.5 text-ui-base font-medium text-[#C96B00] dark:text-[#FF9F0A] whitespace-nowrap">
        <Clock className="w-4 h-4 shrink-0" aria-hidden="true" />
        <span>{status}</span>
      </span>
    );
  }

  return (
    <span className="inline-flex items-center gap-1.5 text-ui-base font-medium text-[#D70015] dark:text-[#FF453A] whitespace-nowrap">
      <AlertCircle className="w-4 h-4 shrink-0" aria-hidden="true" />
      <span>{status}</span>
    </span>
  );
};
