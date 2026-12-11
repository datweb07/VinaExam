import * as RadixCheckbox from '@radix-ui/react-checkbox';
import * as RadixRadioGroup from '@radix-ui/react-radio-group';
import * as RadixSwitch from '@radix-ui/react-switch';
import { Check } from 'lucide-react';
import { useId } from 'react';
import { cn } from '../../lib/cn';

export interface CheckboxProps {
  checked: boolean;
  onCheckedChange: (checked: boolean) => void;
  label?: string;
  description?: string;
  disabled?: boolean;
  className?: string;
}

export function Checkbox({ checked, onCheckedChange, label, description, disabled, className }: CheckboxProps) {
  const id = useId();
  return (
    <div className={cn('flex items-start gap-2.5', className)}>
      <RadixCheckbox.Root
        id={id}
        checked={checked}
        onCheckedChange={(v) => onCheckedChange(v === true)}
        disabled={disabled}
        className={cn(
          'mt-0.5 flex h-4 w-4 shrink-0 items-center justify-center rounded-[4px] border border-border-strong bg-bg transition-colors',
          'data-[state=checked]:border-accent-solid data-[state=checked]:bg-accent-solid data-[state=checked]:text-accent-solid-fg',
          'disabled:opacity-45 disabled:cursor-not-allowed'
        )}
      >
        <RadixCheckbox.Indicator>
          <Check className="h-3 w-3 stroke-[3]" aria-hidden="true" />
        </RadixCheckbox.Indicator>
      </RadixCheckbox.Root>
      {(label || description) && (
        <div className="leading-tight">
          {label && (
            <label htmlFor={id} className="text-ds-sm font-medium text-fg cursor-pointer select-none">
              {label}
            </label>
          )}
          {description && <p className="text-ds-xs text-fg-secondary mt-0.5">{description}</p>}
        </div>
      )}
    </div>
  );
}

export interface RadioOption {
  value: string;
  label: string;
  description?: string;
  disabled?: boolean;
}

export interface RadioGroupProps {
  value: string;
  onValueChange: (value: string) => void;
  options: RadioOption[];
  orientation?: 'vertical' | 'horizontal';
  className?: string;
}

export function RadioGroup({
  value,
  onValueChange,
  options,
  orientation = 'vertical',
  className,
}: RadioGroupProps) {
  const groupId = useId();
  return (
    <RadixRadioGroup.Root
      value={value}
      onValueChange={onValueChange}
      className={cn(
        orientation === 'horizontal' ? 'flex flex-wrap gap-4' : 'space-y-2.5',
        className
      )}
    >
      {options.map((opt) => {
        const itemId = `${groupId}-${opt.value}`;
        return (
          <div key={opt.value} className="flex items-start gap-2.5">
            <RadixRadioGroup.Item
              id={itemId}
              value={opt.value}
              disabled={opt.disabled}
              className={cn(
                'mt-0.5 h-4 w-4 shrink-0 rounded-full border border-border-strong bg-bg transition-colors',
                'data-[state=checked]:border-accent',
                'disabled:opacity-45 disabled:cursor-not-allowed'
              )}
            >
              <RadixRadioGroup.Indicator className="flex items-center justify-center w-full h-full after:block after:h-2 after:w-2 after:rounded-full after:bg-accent" />
            </RadixRadioGroup.Item>
            <div className="leading-tight">
              <label htmlFor={itemId} className="text-ds-sm font-medium text-fg cursor-pointer select-none">
                {opt.label}
              </label>
              {opt.description && <p className="text-ds-xs text-fg-secondary mt-0.5">{opt.description}</p>}
            </div>
          </div>
        );
      })}
    </RadixRadioGroup.Root>
  );
}

export interface SwitchProps {
  checked: boolean;
  onCheckedChange: (checked: boolean) => void;
  label?: string;
  description?: string;
  disabled?: boolean;
  className?: string;
}

export function Switch({ checked, onCheckedChange, label, description, disabled, className }: SwitchProps) {
  const id = useId();
  return (
    <div className={cn('flex items-center justify-between gap-3', className)}>
      {(label || description) && (
        <div>
          {label && (
            <label htmlFor={id} className="text-ds-sm font-medium text-fg cursor-pointer select-none">
              {label}
            </label>
          )}
          {description && <p className="text-ds-xs text-fg-secondary">{description}</p>}
        </div>
      )}
      <RadixSwitch.Root
        id={id}
        checked={checked}
        onCheckedChange={onCheckedChange}
        disabled={disabled}
        className={cn(
          'relative inline-flex h-6 w-11 shrink-0 cursor-pointer items-center rounded-pill border border-border-strong bg-surface transition-colors',
          'data-[state=checked]:bg-accent-solid data-[state=checked]:border-accent-solid',
          'disabled:opacity-45 disabled:cursor-not-allowed'
        )}
      >
        <RadixSwitch.Thumb
          className={cn(
            'block h-4 w-4 rounded-full bg-fg-secondary transition-transform translate-x-1',
            'data-[state=checked]:translate-x-6 data-[state=checked]:bg-accent-solid-fg'
          )}
        />
      </RadixSwitch.Root>
    </div>
  );
}
