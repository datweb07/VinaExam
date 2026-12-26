import { useMutation, useQueryClient, type QueryKey, type UseQueryResult } from '@tanstack/react-query';
import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Breadcrumb, Card, CardSkeleton, EmptyState, ErrorState, useToast } from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { extractErrorMessage } from '../../lib/api';

export function PageHeader({ title, subtitle, home, actions }: { title: string; subtitle?: string; home: string; actions?: ReactNode }) {
  const { t } = useTranslation();
  const { to } = useLocale();
  return (
    <div className="flex flex-wrap items-end justify-between gap-4">
      <div className="min-w-0">
        <Breadcrumb items={[{ label: t('nav.dashboard'), to: to(home) }, { label: title }]} />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">{title}</h1>
        {subtitle && <p className="mt-1 max-w-3xl text-ds-sm text-fg-secondary">{subtitle}</p>}
      </div>
      {actions && <div className="flex flex-wrap gap-2">{actions}</div>}
    </div>
  );
}

/** One place for the loading, error and empty states every list needs. */
export function QueryView<T>({
  query,
  isEmpty,
  emptyTitle,
  emptyDescription,
  emptyAction,
  rows = 4,
  children,
}: {
  query: UseQueryResult<T>;
  isEmpty?: (data: T) => boolean;
  emptyTitle?: string;
  emptyDescription?: string;
  emptyAction?: ReactNode;
  rows?: number;
  children: (data: T) => ReactNode;
}) {
  const { t } = useTranslation();
  if (query.isLoading || (query.isPending && query.fetchStatus !== 'idle')) return <CardSkeleton rows={rows} />;
  if (query.isError) {
    return (
      <ErrorState
        title={t('common.somethingWentWrong')}
        description={extractErrorMessage(query.error)}
        onRetry={() => void query.refetch()}
        retryLabel={t('common.retry')}
      />
    );
  }
  if (query.data === undefined) return null;
  if (isEmpty?.(query.data)) {
    return (
      <Card>
        <EmptyState title={emptyTitle ?? t('common.noData')} description={emptyDescription} action={emptyAction} />
      </Card>
    );
  }
  return <>{children(query.data)}</>;
}

/** A write that reports its result in a toast and refreshes the lists it touches. */
export function useAction<TInput = void, TOutput = unknown>(
  run: (input: TInput) => Promise<TOutput>,
  options: { refresh?: QueryKey[]; success?: string; onDone?: (output: TOutput, input: TInput) => void } = {}
) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: run,
    onSuccess: (output, input) => {
      if (options.success) toast({ tone: 'success', title: options.success });
      options.refresh?.forEach((queryKey) => void queryClient.invalidateQueries({ queryKey }));
      options.onDone?.(output, input);
    },
    onError: (error) => toast({ tone: 'danger', title: t('center.actionFailed'), description: extractErrorMessage(error) }),
  });
}

export function useFormat() {
  const { locale } = useLocale();
  const intl = locale === 'vi' ? 'vi-VN' : 'en-US';
  return {
    intl,
    money: (value: number) => `${value.toLocaleString(intl)} ₫`,
    date: (value: string | null | undefined) => (value ? new Date(value).toLocaleDateString(intl) : '–'),
    dateTime: (value: string | null | undefined) =>
      value ? new Date(value).toLocaleString(intl, { dateStyle: 'short', timeStyle: 'short' }) : '–',
  };
}

/** YYYY-MM-DD of a local date, for date inputs. */
export function isoDate(date: Date): string {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
}

export function monthStart(): string {
  const now = new Date();
  return isoDate(new Date(now.getFullYear(), now.getMonth(), 1));
}
