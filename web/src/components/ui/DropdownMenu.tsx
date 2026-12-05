import * as RadixDropdown from '@radix-ui/react-dropdown-menu';
import type { ReactNode } from 'react';
import { cn } from '../../lib/cn';

export interface DropdownItem {
  label: string;
  icon?: ReactNode;
  onSelect: () => void;
  destructive?: boolean;
  disabled?: boolean;
  separatorBefore?: boolean;
}

export function DropdownMenu({
  trigger,
  items,
  header,
  align = 'end',
}: {
  trigger: ReactNode;
  items: DropdownItem[];
  header?: ReactNode;
  align?: 'start' | 'center' | 'end';
}) {
  return (
    <RadixDropdown.Root>
      <RadixDropdown.Trigger asChild>{trigger}</RadixDropdown.Trigger>
      <RadixDropdown.Portal>
        <RadixDropdown.Content
          align={align}
          sideOffset={6}
          className="z-50 min-w-[200px] rounded-card border border-border bg-bg p-1.5 shadow-popover outline-none"
        >
          {header && (
            <>
              <div className="px-2.5 py-2">{header}</div>
              <RadixDropdown.Separator className="my-1 h-px bg-border-subtle" />
            </>
          )}
          {items.map((item, idx) => (
            <div key={`${item.label}-${idx}`}>
              {item.separatorBefore && <RadixDropdown.Separator className="my-1 h-px bg-border-subtle" />}
              <RadixDropdown.Item
                disabled={item.disabled}
                onSelect={item.onSelect}
                className={cn(
                  'flex cursor-pointer select-none items-center gap-2.5 rounded-md px-2.5 py-2 text-ds-sm outline-none transition-colors',
                  'data-[highlighted]:bg-surface-hover data-[disabled]:opacity-40 data-[disabled]:pointer-events-none',
                  item.destructive ? 'text-danger' : 'text-fg'
                )}
              >
                {item.icon && <span className="shrink-0 text-current opacity-80">{item.icon}</span>}
                <span className="truncate">{item.label}</span>
              </RadixDropdown.Item>
            </div>
          ))}
        </RadixDropdown.Content>
      </RadixDropdown.Portal>
    </RadixDropdown.Root>
  );
}
