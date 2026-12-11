import { forwardRef, useId, type InputHTMLAttributes, type ReactNode, type TextareaHTMLAttributes } from 'react';
import { cn } from '../../lib/cn';

export interface InputProps extends InputHTMLAttributes<HTMLInputElement> {
  label?: string;
  hint?: string;
  error?: string;
  leftIcon?: ReactNode;
  rightSlot?: ReactNode;
}

export const Input = forwardRef<HTMLInputElement, InputProps>(
  ({ label, hint, error, leftIcon, rightSlot, className, id, required, ...props }, ref) => {
    const autoId = useId();
    const inputId = id ?? autoId;
    const errorId = error ? `${inputId}-error` : undefined;
    const hintId = hint && !error ? `${inputId}-hint` : undefined;

    return (
      <div className="space-y-1.5">
        {label && (
          <label htmlFor={inputId} className="block text-ds-sm font-medium text-fg">
            {label}
            {required && <span className="text-danger ml-0.5" aria-hidden="true">*</span>}
          </label>
        )}
        <div className="relative flex items-center">
          {leftIcon && (
            <span className="pointer-events-none absolute left-3 text-fg-secondary flex items-center" aria-hidden="true">
              {leftIcon}
            </span>
          )}
          <input
            ref={ref}
            id={inputId}
            required={required}
            aria-invalid={Boolean(error) || undefined}
            aria-describedby={errorId ?? hintId}
            className={cn(
              'w-full h-10 rounded-control border bg-bg px-3 text-ds-sm text-fg placeholder:text-fg-disabled transition-colors',
              'focus:outline-none focus:border-accent focus:ring-2 focus:ring-accent/25',
              'disabled:bg-surface disabled:text-fg-disabled disabled:cursor-not-allowed',
              error ? 'border-danger focus:border-danger focus:ring-danger/20' : 'border-border-strong',
              leftIcon && 'pl-9',
              rightSlot && 'pr-10',
              className
            )}
            {...props}
          />
          {rightSlot && <div className="absolute right-2 flex items-center">{rightSlot}</div>}
        </div>
        {error && (
          <p id={errorId} role="alert" className="text-ds-xs text-danger">
            {error}
          </p>
        )}
        {!error && hint && (
          <p id={hintId} className="text-ds-xs text-fg-secondary">
            {hint}
          </p>
        )}
      </div>
    );
  }
);
Input.displayName = 'Input';

export interface TextareaProps extends TextareaHTMLAttributes<HTMLTextAreaElement> {
  label?: string;
  hint?: string;
  error?: string;
}

export const Textarea = forwardRef<HTMLTextAreaElement, TextareaProps>(
  ({ label, hint, error, className, id, required, rows = 3, ...props }, ref) => {
    const autoId = useId();
    const inputId = id ?? autoId;
    const errorId = error ? `${inputId}-error` : undefined;

    return (
      <div className="space-y-1.5">
        {label && (
          <label htmlFor={inputId} className="block text-ds-sm font-medium text-fg">
            {label}
            {required && <span className="text-danger ml-0.5" aria-hidden="true">*</span>}
          </label>
        )}
        <textarea
          ref={ref}
          id={inputId}
          rows={rows}
          required={required}
          aria-invalid={Boolean(error) || undefined}
          aria-describedby={errorId}
          className={cn(
            'w-full rounded-control border bg-bg px-3 py-2 text-ds-sm text-fg placeholder:text-fg-disabled transition-colors',
            'focus:outline-none focus:border-accent focus:ring-2 focus:ring-accent/25',
            'disabled:bg-surface disabled:text-fg-disabled disabled:cursor-not-allowed',
            error ? 'border-danger focus:border-danger focus:ring-danger/20' : 'border-border-strong',
            className
          )}
          {...props}
        />
        {error && (
          <p id={errorId} role="alert" className="text-ds-xs text-danger">
            {error}
          </p>
        )}
        {!error && hint && <p className="text-ds-xs text-fg-secondary">{hint}</p>}
      </div>
    );
  }
);
Textarea.displayName = 'Textarea';
