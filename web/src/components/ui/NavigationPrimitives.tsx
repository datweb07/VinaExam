import { Check, ChevronLeft, ChevronRight } from 'lucide-react';
import { Link } from 'react-router-dom';
import { cn } from '../../lib/cn';
import { Button } from './Button';

export interface BreadcrumbItem {
  label: string;
  to?: string;
}

export function Breadcrumb({ items, className }: { items: BreadcrumbItem[]; className?: string }) {
  return (
    <nav aria-label="Breadcrumb" className={cn('flex items-center flex-wrap gap-1.5 text-ds-xs text-fg-secondary', className)}>
      {items.map((item, idx) => {
        const isLast = idx === items.length - 1;
        return (
          <span key={`${item.label}-${idx}`} className="inline-flex items-center gap-1.5">
            {idx > 0 && <ChevronRight className="h-3.5 w-3.5 text-fg-disabled" aria-hidden="true" />}
            {item.to && !isLast ? (
              <Link to={item.to} className="hover:text-accent hover:underline">
                {item.label}
              </Link>
            ) : (
              <span className={cn(isLast && 'font-medium text-fg')}>{item.label}</span>
            )}
          </span>
        );
      })}
    </nav>
  );
}

export function Avatar({
  name,
  src,
  size = 'md',
  className,
}: {
  name: string;
  src?: string | null;
  size?: 'sm' | 'md' | 'lg';
  className?: string;
}) {
  const initials = name
    .trim()
    .split(/\s+/)
    .slice(0, 2)
    .map((p) => p[0]?.toUpperCase() ?? '')
    .join('');

  const sizeClass = {
    sm: 'h-7 w-7 text-[11px]',
    md: 'h-9 w-9 text-ds-xs',
    lg: 'h-12 w-12 text-ds-base',
  }[size];

  if (src) {
    return (
      <img
        src={src}
        alt={name}
        className={cn('rounded-full object-cover border border-border shrink-0', sizeClass, className)}
      />
    );
  }

  return (
    <span
      aria-label={name}
      className={cn(
        'inline-flex items-center justify-center rounded-full bg-surface border border-border font-semibold text-fg shrink-0 select-none',
        sizeClass,
        className
      )}
    >
      {initials || '?'}
    </span>
  );
}

export function Progress({
  value,
  max = 100,
  tone = 'accent',
  label,
  className,
}: {
  value: number;
  max?: number;
  tone?: 'default' | 'accent' | 'success' | 'warning' | 'danger' | 'info';
  label?: string;
  className?: string;
}) {
  const pct = max > 0 ? Math.min(100, Math.max(0, Math.round((value / max) * 100))) : 0;
  const barColor = {
    default: 'bg-primary',
    accent: 'bg-accent-solid',
    success: 'bg-success',
    warning: 'bg-warning',
    danger: 'bg-danger',
    info: 'bg-accent-solid',
  }[tone];

  return (
    <div className={cn('space-y-1', className)}>
      {label && (
        <div className="flex items-center justify-between text-ds-xs text-fg-secondary">
          <span>{label}</span>
          <span className="tabular-nums font-medium text-fg">{pct}%</span>
        </div>
      )}
      <div
        role="progressbar"
        aria-valuenow={pct}
        aria-valuemin={0}
        aria-valuemax={100}
        className="h-2 w-full overflow-hidden rounded-pill bg-surface-hover"
      >
        <div className={cn('h-full rounded-pill transition-all', barColor)} style={{ width: `${pct}%` }} />
      </div>
    </div>
  );
}

export interface StepItem {
  label: string;
  description?: string;
}

export function Stepper({
  steps,
  currentStep,
  className,
}: {
  steps: StepItem[];
  currentStep: number;
  className?: string;
}) {
  return (
    <ol className={cn('flex flex-wrap items-center gap-3', className)}>
      {steps.map((step, idx) => {
        const completed = idx < currentStep;
        const active = idx === currentStep;
        return (
          <li key={step.label} className="flex items-center gap-2.5">
            <span
              className={cn(
                'flex h-7 w-7 items-center justify-center rounded-full text-ds-xs font-semibold border transition-colors',
                completed && 'bg-accent-solid text-accent-solid-fg border-accent-solid',
                active && 'border-accent text-accent bg-accent-bg ring-2 ring-accent/20',
                !completed && !active && 'border-border text-fg-secondary bg-surface'
              )}
            >
              {completed ? <Check className="h-3.5 w-3.5" aria-hidden="true" /> : idx + 1}
            </span>
            <div>
              <div className={cn('text-ds-sm font-medium', active || completed ? 'text-fg' : 'text-fg-secondary')}>
                {step.label}
              </div>
              {step.description && <div className="text-ds-xs text-fg-secondary">{step.description}</div>}
            </div>
            {idx < steps.length - 1 && <span className="hidden sm:block h-px w-8 bg-border mx-1" aria-hidden="true" />}
          </li>
        );
      })}
    </ol>
  );
}

export function Pagination({
  page,
  totalPages,
  onPageChange,
  previousLabel = 'Previous',
  nextLabel = 'Next',
  pageLabel = 'Page',
  ofLabel = 'of',
  className,
}: {
  page: number;
  totalPages: number;
  onPageChange: (page: number) => void;
  previousLabel?: string;
  nextLabel?: string;
  pageLabel?: string;
  ofLabel?: string;
  className?: string;
}) {
  const safeTotal = Math.max(1, totalPages);
  return (
    <div className={cn('flex items-center justify-between gap-3 pt-3', className)}>
      <span className="text-ds-xs text-fg-secondary tabular-nums">
        {pageLabel} <strong className="text-fg">{page}</strong> {ofLabel} {safeTotal}
      </span>
      <div className="flex items-center gap-2">
        <Button
          variant="secondary"
          size="sm"
          disabled={page <= 1}
          leftIcon={<ChevronLeft className="h-3.5 w-3.5" />}
          onClick={() => onPageChange(page - 1)}
        >
          {previousLabel}
        </Button>
        <Button
          variant="secondary"
          size="sm"
          disabled={page >= safeTotal}
          rightIcon={<ChevronRight className="h-3.5 w-3.5" />}
          onClick={() => onPageChange(page + 1)}
        >
          {nextLabel}
        </Button>
      </div>
    </div>
  );
}
