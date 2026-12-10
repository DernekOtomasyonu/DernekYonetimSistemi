import React from 'react';
import { X } from 'lucide-react';

interface DetailDrawerProps {
  open: boolean;
  title: string;
  subtitle?: string;
  onClose: () => void;
  children: React.ReactNode;
}

export const DetailDrawer: React.FC<DetailDrawerProps> = ({
  open,
  title,
  subtitle,
  onClose,
  children,
}) => {
  if (!open) return null;

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-labelledby="inspector-drawer-title"
      className="fixed inset-0 z-50 flex justify-end bg-black/35 dark:bg-black/60 backdrop-blur-xs"
      onClick={onClose}
    >
      <div
        className="w-full max-w-lg h-full bg-white dark:bg-[#1C1C1E] border-l border-black/[0.08] dark:border-white/[0.1] flex flex-col shadow-2xl"
        onClick={(e) => e.stopPropagation()}
      >
        <div className="px-6 py-4 bg-white/95 dark:bg-[#1C1C1E]/90 backdrop-blur-xl border-b border-black/[0.08] dark:border-white/[0.08] flex items-start justify-between gap-3">
          <div className="min-w-0">
            {subtitle && (
              <div className="text-ui-base font-medium text-[#6E6E73] dark:text-[#98989D] truncate">
                {subtitle}
              </div>
            )}
            <h2
              id="inspector-drawer-title"
              className="font-display text-ui-lg font-bold text-[#1C1C1E] dark:text-white truncate"
            >
              {title}
            </h2>
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label="Detay panelini kapat"
            className="ios-press w-9 h-9 rounded-full bg-[#F4F4F6] dark:bg-[#2C2C2E] border border-black/[0.06] dark:border-transparent flex items-center justify-center text-[#6E6E73] dark:text-[#AEAEB2] cursor-pointer shrink-0"
          >
            <X className="w-5 h-5" />
          </button>
        </div>

        <div className="flex-1 overflow-y-auto p-6 space-y-5">{children}</div>
      </div>
    </div>
  );
};
