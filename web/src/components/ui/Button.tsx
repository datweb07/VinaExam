import { Loader2 } from 'lucide-react';
import { forwardRef, type ButtonHTMLAttributes, type ReactNode } from 'react';
import { cn } from '../../lib/cn';

export type ButtonVariant = 'primary' | 'accent' | 'secondary' | 'text' | 'danger';
export type ButtonSize = 'sm' | 'md' | 'lg';

export interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: ButtonVariant;
  size?: ButtonSize;
  loading?: boolean;
  leftIcon?: ReactNode;
  rightIcon?: ReactNode;
}

const variantClasses: Record<ButtonVariant, string> = {
  primary:
    'bg-primary text-primary-fg hover:bg-primary-hover border border-transparent',
  accent:
    'bg-accent-solid text-accent-solid-fg hover:bg-accent-solid-hover border border-transparent',
  secondary:
    'bg-bg text-fg border border-border hover:bg-surface-hover',
  text:
    'bg-transparent text-fg border border-transparent hover:bg-surface-hover',
  danger:
    'bg-danger text-danger-fg border border-transparent hover:opacity-90',
};

const sizeClasses: Record<ButtonSize, string> = {
  sm: 'min-h-8 px-3.5 py-1 text-ds-xs gap-1.5',
  md: 'min-h-10 px-5 py-1.5 text-ds-sm gap-2',
  lg: 'min-h-11 px-6 py-1.5 text-ds-base gap-2',
};

export const Button = forwardRef<HTMLButtonElement, ButtonProps>(
  (
    {
      variant = 'primary',
      size = 'md',
      loading = false,
      disabled,
      leftIcon,
      rightIcon,
      className,
      children,
      type = 'button',
      ...props
    },
    ref
  ) => (
    <button
      ref={ref}
      type={type}
      disabled={disabled || loading}
      aria-busy={loading || undefined}
      className={cn(
        'inline-flex items-center justify-center rounded-pill font-medium transition-colors select-none',
        'disabled:opacity-45 disabled:pointer-events-none',
        variantClasses[variant],
        sizeClasses[size],
        className
      )}
      {...props}
    >
      {loading ? <Loader2 className="h-4 w-4 animate-spin shrink-0" aria-hidden="true" /> : leftIcon}
      {children}
      {!loading && rightIcon}
    </button>
  )
);
Button.displayName = 'Button';

export interface IconButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  'aria-label': string;
  variant?: 'default' | 'bordered' | 'danger';
  size?: 'sm' | 'md';
}

export const IconButton = forwardRef<HTMLButtonElement, IconButtonProps>(
  ({ variant = 'default', size = 'md', className, type = 'button', ...props }, ref) => (
    <button
      ref={ref}
      type={type}
      className={cn(
        'inline-flex items-center justify-center rounded-pill transition-colors',
        'disabled:opacity-45 disabled:pointer-events-none',
        size === 'sm' ? 'h-8 w-8' : 'h-9 w-9',
        variant === 'default' && 'text-fg-secondary hover:text-fg hover:bg-surface-hover',
        variant === 'bordered' && 'text-fg border border-border bg-bg hover:bg-surface-hover',
        variant === 'danger' && 'text-danger hover:bg-danger-bg',
        className
      )}
      {...props}
    />
  )
);
IconButton.displayName = 'IconButton';
