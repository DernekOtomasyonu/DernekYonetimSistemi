import React from 'react';

export interface SegmentedOption<T extends string> {
  id: T;
  label: string;
}

interface SegmentedControlProps<T extends string> {
  options: SegmentedOption<T>[];
  value: T;
  onChange: (value: T) => void;
  ariaLabel: string;
}

export function SegmentedControl<T extends string>({
  options,
  value,
  onChange,
  ariaLabel,
}: SegmentedControlProps<T>) {
  return (
    <div
      role="tablist"
      aria-label={ariaLabel}
      className="inline-flex items-center gap-1 p-1 rounded-[12px] bg-[#F4F4F6] dark:bg-[#2C2C2E] border border-black/[0.06] dark:border-white/[0.06] overflow-x-auto max-w-full"
    >
      {options.map((opt) => {
        const active = opt.id === value;
        return (
          <button
            key={opt.id}
            role="tab"
            aria-selected={active}
            type="button"
            onClick={() => onChange(opt.id)}
            className={`ios-press px-3.5 py-2 text-ui-base font-medium rounded-[9px] whitespace-nowrap shrink-0 cursor-pointer ${
              active
                ? 'bg-white dark:bg-[#636366] text-[#1C1C1E] dark:text-white shadow-[0_1px_3px_rgba(0,0,0,0.12)] font-semibold'
                : 'text-[#6E6E73] dark:text-[#AEAEB2] hover:text-[#1C1C1E] dark:hover:text-white'
            }`}
          >
            {opt.label}
          </button>
        );
      })}
    </div>
  );
}

interface IosSwitchProps {
  checked: boolean;
  onChange: (checked: boolean) => void;
  label: string;
}

export const IosSwitch: React.FC<IosSwitchProps> = ({ checked, onChange, label }) => {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={checked}
      aria-label={label}
      onClick={() => onChange(!checked)}
      className={`ios-press relative inline-flex h-[30px] w-[52px] shrink-0 cursor-pointer rounded-full border-2 border-transparent transition-colors duration-200 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#007AFF] ${
        checked ? 'bg-[#34C759] dark:bg-[#30D158]' : 'bg-[#E2E4E9] dark:bg-[#39393D]'
      }`}
    >
      <span
        className={`pointer-events-none inline-block h-[26px] w-[26px] transform rounded-full bg-white shadow-[0_2px_4px_rgba(0,0,0,0.2)] transition-transform duration-200 ${
          checked ? 'translate-x-[22px]' : 'translate-x-0'
        }`}
      />
    </button>
  );
};
