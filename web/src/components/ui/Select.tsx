import * as RadixSelect from '@radix-ui/react-select';
import { Check, ChevronDown } from 'lucide-react';
import { useId } from 'react';
import { cn } from '../../lib/cn';

export interface SelectOption {
  value: string;
  label: string;
  disabled?: boolean;
}

export interface SelectProps {
  label?: string;
  placeholder?: string;
  value?: string;
  onValueChange: (value: string) => void;
  options: SelectOption[];
  error?: string;
  hint?: string;
  disabled?: boolean;
  required?: boolean;
  className?: string;
  /** The name for screen readers when there is no visible label. */
  'aria-label'?: string;
}

export function Select({
  label,
  placeholder = 'Select...',
  value,
  onValueChange,
  options,
  error,
  hint,
  disabled,
  required,
  className,
  'aria-label': ariaLabel,
}: SelectProps) {
  const id = useId();
  return (
    <div className={cn('space-y-1.5', className)}>
      {label && (
        <label htmlFor={id} className="block text-ds-sm font-medium text-fg">
          {label}
          {required && <span className="text-danger ml-0.5" aria-hidden="true">*</span>}
        </label>
      )}
      <RadixSelect.Root value={value} onValueChange={onValueChange} disabled={disabled}>
        <RadixSelect.Trigger
          id={id}
          aria-label={label ? undefined : ariaLabel}
          aria-invalid={Boolean(error) || undefined}
          className={cn(
            'flex h-10 w-full items-center justify-between gap-2 rounded-control border bg-bg px-3 text-left text-ds-sm text-fg transition-colors [&>span:first-child]:truncate',
            'focus:outline-none focus:border-accent focus:ring-2 focus:ring-accent/25',
            'disabled:bg-surface disabled:text-fg-disabled disabled:cursor-not-allowed',
            error ? 'border-danger' : 'border-border-strong'
          )}
        >
          <RadixSelect.Value placeholder={<span className="text-fg-disabled">{placeholder}</span>} />
          <RadixSelect.Icon>
            <ChevronDown className="h-4 w-4 text-fg-secondary" aria-hidden="true" />
          </RadixSelect.Icon>
        </RadixSelect.Trigger>
        <RadixSelect.Portal>
          <RadixSelect.Content
            position="popper"
            sideOffset={4}
            className="z-50 min-w-[var(--radix-select-trigger-width)] max-h-64 overflow-y-auto rounded-card border border-border bg-bg p-1 shadow-popover"
          >
            <RadixSelect.Viewport>
              {options.map((opt) => (
                <RadixSelect.Item
                  key={opt.value}
                  value={opt.value}
                  disabled={opt.disabled}
                  className={cn(
                    'relative flex cursor-pointer select-none items-center rounded-md py-2 pl-8 pr-3 text-ds-sm text-fg outline-none',
                    'data-[highlighted]:bg-surface-hover data-[disabled]:opacity-40 data-[disabled]:pointer-events-none'
                  )}
                >
                  <RadixSelect.ItemIndicator className="absolute left-2.5 flex items-center text-fg">
                    <Check className="h-4 w-4" aria-hidden="true" />
                  </RadixSelect.ItemIndicator>
                  <RadixSelect.ItemText>{opt.label}</RadixSelect.ItemText>
                </RadixSelect.Item>
              ))}
            </RadixSelect.Viewport>
          </RadixSelect.Content>
        </RadixSelect.Portal>
      </RadixSelect.Root>
      {error && (
        <p role="alert" className="text-ds-xs text-danger">
          {error}
        </p>
      )}
      {!error && hint && <p className="text-ds-xs text-fg-secondary">{hint}</p>}
    </div>
  );
}
