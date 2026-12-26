import { AlertCircle, CheckCircle2, Info, TriangleAlert, X } from 'lucide-react';
import { createContext, useCallback, useContext, useState, type ReactNode } from 'react';
import { cn } from '../../lib/cn';

export type ToastTone = 'info' | 'success' | 'warning' | 'danger';

export interface ToastItem {
  id: string;
  title: string;
  description?: string;
  tone?: ToastTone;
  /** One follow-up such as undo; the message then stays long enough to reach it. */
  action?: { label: string; onClick: () => void };
}

interface ToastContextValue {
  toast: (item: Omit<ToastItem, 'id'>) => void;
}

const ToastContext = createContext<ToastContextValue | null>(null);

const toneIcon: Record<ToastTone, ReactNode> = {
  info: <Info className="h-4 w-4 text-info shrink-0" aria-hidden="true" />,
  success: <CheckCircle2 className="h-4 w-4 text-success shrink-0" aria-hidden="true" />,
  warning: <TriangleAlert className="h-4 w-4 text-warning shrink-0" aria-hidden="true" />,
  danger: <AlertCircle className="h-4 w-4 text-danger shrink-0" aria-hidden="true" />,
};

export function ToastProvider({ children }: { children: ReactNode }) {
  const [items, setItems] = useState<ToastItem[]>([]);

  const dismiss = useCallback((id: string) => {
    setItems((prev) => prev.filter((x) => x.id !== id));
  }, []);

  const toast = useCallback(
    (item: Omit<ToastItem, 'id'>) => {
      const id = `${Date.now()}-${Math.random().toString(36).slice(2, 7)}`;
      setItems((prev) => [...prev.slice(-3), { ...item, id }]);
      window.setTimeout(() => dismiss(id), item.action ? 10_000 : 4500);
    },
    [dismiss]
  );

  return (
    <ToastContext.Provider value={{ toast }}>
      {children}
      <div
        aria-live="polite"
        className="fixed bottom-4 right-4 z-[60] flex w-full max-w-sm flex-col gap-2 pointer-events-none px-4 sm:px-0"
      >
        {items.map((item) => (
          <div
            key={item.id}
            role="status"
            className={cn(
              'pointer-events-auto flex items-start gap-3 rounded-card border border-border bg-bg p-3.5 shadow-popover'
            )}
          >
            <div className="mt-0.5">{toneIcon[item.tone ?? 'info']}</div>
            <div className="flex-1 min-w-0">
              <div className="text-ds-sm font-medium text-fg">{item.title}</div>
              {item.description && <div className="text-ds-xs text-fg-secondary mt-0.5">{item.description}</div>}
              {item.action && (
                <button
                  type="button"
                  onClick={() => {
                    dismiss(item.id);
                    item.action?.onClick();
                  }}
                  className="mt-1.5 text-ds-sm font-semibold text-accent underline-offset-2 hover:underline"
                >
                  {item.action.label}
                </button>
              )}
            </div>
            <button
              type="button"
              onClick={() => dismiss(item.id)}
              aria-label="Dismiss notification"
              className="rounded-pill p-1 text-fg-secondary hover:bg-surface-hover hover:text-fg"
            >
              <X className="h-3.5 w-3.5" aria-hidden="true" />
            </button>
          </div>
        ))}
      </div>
    </ToastContext.Provider>
  );
}

export function useToast(): ToastContextValue {
  const ctx = useContext(ToastContext);
  if (!ctx) throw new Error('useToast must be used inside ToastProvider');
  return ctx;
}
