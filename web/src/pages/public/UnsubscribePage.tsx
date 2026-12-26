import { useMutation } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router-dom';
import { Button, Card } from '../../components/ui';
import { api, extractErrorMessage } from '../../lib/api';

/** Asks for one click before stopping the email, so link scanners in mail apps never unsubscribe anyone. */
export function UnsubscribePage() {
  const { t } = useTranslation();
  const token = useSearchParams()[0].get('token');
  const stop = useMutation({ mutationFn: () => api.post('/public/weekly-email/unsubscribe', { token }) });
  return (
    <main className="flex min-h-screen items-center justify-center bg-bg p-4">
      <Card className="w-full max-w-md space-y-3">
        <h1 className="text-ds-lg font-semibold text-fg">{t('center.unsubscribe.title')}</h1>
        {stop.isSuccess ? <p role="status" className="text-ds-sm text-fg">{t('center.unsubscribe.done')}</p> : !token ? <p role="alert" className="text-ds-sm text-danger">{t('center.unsubscribe.invalid')}</p> : (
          <>
            <p className="text-ds-sm text-fg-secondary">{t('center.unsubscribe.body')}</p>
            {stop.isError && <p role="alert" className="text-ds-sm text-danger">{extractErrorMessage(stop.error)}</p>}
            <Button loading={stop.isPending} onClick={() => stop.mutate()}>{t('center.unsubscribe.action')}</Button>
          </>
        )}
      </Card>
    </main>
  );
}
