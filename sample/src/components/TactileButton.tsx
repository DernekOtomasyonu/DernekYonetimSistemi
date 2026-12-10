import React from 'react';

export interface TactileButtonProps extends React.ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: 'primary' | 'secondary' | 'soft' | 'ghost' | 'danger';
  size?: 'sm' | 'md' | 'lg';
  children: React.ReactNode;
}

export const TactileButton: React.FC<TactileButtonProps> = ({
  variant = 'secondary',
  size = 'md',
  className = '',
  children,
  type = 'button',
  ...props
}) => {
  const sizeClasses: Record<NonNullable<TactileButtonProps['size']>, string> = {
    sm: 'px-3.5 py-2 text-ui-base rounded-[10px] gap-1.5 min-h-[38px]',
    md: 'px-4 py-2.5 text-ui-base rounded-[12px] gap-2 min-h-[44px]',
    lg: 'px-5 py-3 text-ui-md rounded-[14px] gap-2 min-h-[50px]',
  };

  const variantClasses: Record<NonNullable<TactileButtonProps['variant']>, string> = {
    primary:
      'ios-press bg-[#007AFF] dark:bg-[#0A84FF] hover:bg-[#006EE6] dark:hover:bg-[#1E8EFF] text-white font-semibold shadow-[0_1px_2px_rgba(0,122,255,0.28),inset_0_1px_0_rgba(255,255,255,0.22)] active:brightness-95',
    secondary:
      'ios-press bg-white dark:bg-[#2C2C2E] hover:bg-[#F9F9FB] dark:hover:bg-[#3A3A3C] text-[#1C1C1E] dark:text-white font-medium border border-black/[0.08] dark:border-white/[0.1] shadow-[0_1px_2px_rgba(0,0,0,0.04)]',
    soft:
      'ios-press bg-[#007AFF]/10 dark:bg-[#0A84FF]/18 hover:bg-[#007AFF]/16 dark:hover:bg-[#0A84FF]/26 text-[#0066D6] dark:text-[#409CFF] font-semibold',
    ghost:
      'ios-press bg-transparent hover:bg-black/[0.05] dark:hover:bg-white/[0.08] text-[#6E6E73] dark:text-[#98989D] font-medium',
    danger:
      'ios-press bg-[#FF3B30] dark:bg-[#FF453A] hover:bg-[#E0352B] text-white font-semibold shadow-[0_1px_2px_rgba(255,59,48,0.25),inset_0_1px_0_rgba(255,255,255,0.2)]',
  };

  return (
    <button
      type={type}
      className={`inline-flex items-center justify-center whitespace-nowrap shrink-0 cursor-pointer select-none focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[#007AFF] disabled:opacity-45 disabled:cursor-not-allowed ${sizeClasses[size]} ${variantClasses[variant]} ${className}`}
      {...props}
    >
      {children}
    </button>
  );
};
