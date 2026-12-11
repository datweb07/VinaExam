import * as RadixDialog from '@radix-ui/react-dialog';
import { X } from 'lucide-react';
import type { ReactNode } from 'react';
import { cn } from '../../lib/cn';
import { IconButton } from './Button';

export interface DrawerProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  title?: string;
  side?: 'left' | 'right';
  children: ReactNode;
  className?: string;
}

export function Drawer({
  open,
  onOpenChange,
  title,
  side = 'right',
  children,
  className,
}: DrawerProps) {
  return (
    <RadixDialog.Root open={open} onOpenChange={onOpenChange}>
      <RadixDialog.Portal>
        <RadixDialog.Overlay className="fixed inset-0 z-50 bg-[var(--overlay-scrim)]" />
        <RadixDialog.Content
          aria-describedby={undefined}
          className={cn(
            'fixed inset-y-0 z-50 flex w-80 max-w-[85vw] flex-col border-border bg-bg shadow-dialog outline-none',
            side === 'left' ? 'left-0 border-r' : 'right-0 border-l',
            className
          )}
        >
          <div className="flex h-14 items-center justify-between border-b border-border px-4 shrink-0">
            <RadixDialog.Title className="text-ds-base font-semibold text-fg truncate">
              {title ?? ''}
            </RadixDialog.Title>
            <RadixDialog.Close asChild>
              <IconButton aria-label="Close drawer" size="sm">
                <X className="h-4 w-4" aria-hidden="true" />
              </IconButton>
            </RadixDialog.Close>
          </div>
          <div className="flex-1 overflow-y-auto p-4">{children}</div>
        </RadixDialog.Content>
      </RadixDialog.Portal>
    </RadixDialog.Root>
  );
}
