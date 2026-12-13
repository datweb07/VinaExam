import { AlertTriangle, Download, FileArchive, ShieldAlert } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Breadcrumb, Button, Card, CardHeader, useToast } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';

const EXPORT_FILES = [
  'manifest.json',
  'users.json',
  'subjects.json',
  'questions.json',
  'exams.json',
  'classes.json',
  'invoices.json',
] as const;

export function AdminDataExportPage() {
  const { t } = useTranslation();
  const { to } = useLocale();
  const { toast } = useToast();
  const [downloading, setDownloading] = useState(false);

  async function handleExportZip() {
    if (downloading) return;
    setDownloading(true);
    try {
      const res = await api.get<Blob>('/tenants/export-data', { responseType: 'blob' });
      const disposition = res.headers['content-disposition'] as string | undefined;
      const match = disposition?.match(/filename="?([^";]+)"?/i);
      const fileName = match?.[1] || `vinaexam-tenant-export-${new Date().toISOString().slice(0, 10)}.zip`;
      const url = URL.createObjectURL(res.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = fileName;
      a.click();
      URL.revokeObjectURL(url);
      toast({ tone: 'success', title: t('dataExport.downloadStarted') });
    } catch (err) {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    } finally {
      setDownloading(false);
    }
  }

  return (
    <div className="space-y-6">
      <div>
        <Breadcrumb
          items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: t('nav.admin.dataExport') }]}
        />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('nav.admin.dataExport')}</h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">{t('dataExport.subtitle')}</p>
      </div>

      <Card className="max-w-3xl space-y-5">
        <CardHeader
          title={t('dataExport.cardTitle')}
          description={t('dataExport.cardDesc')}
        />

        <div className="rounded-control border border-warning/40 bg-warning-bg/70 p-3.5 flex items-start gap-2.5 text-ds-sm text-warning">
          <ShieldAlert className="h-5 w-5 shrink-0 mt-0.5" aria-hidden="true" />
          <div className="space-y-1">
            <div className="font-semibold">{t('dataExport.sensitiveWarningTitle')}</div>
            <p className="text-ds-xs">{t('dataExport.sensitiveWarningDesc')}</p>
          </div>
        </div>

        <div className="space-y-2">
          <div className="text-ds-xs font-semibold uppercase tracking-wider text-fg-secondary">
            {t('dataExport.archiveContents')}
          </div>
          <div className="grid gap-2 sm:grid-cols-2">
            {EXPORT_FILES.map((file) => (
              <div
                key={file}
                className="flex items-center gap-2 rounded-control border border-border-subtle bg-surface/50 px-3 py-2 text-ds-xs font-mono text-fg"
              >
                <FileArchive className="h-3.5 w-3.5 text-fg-secondary shrink-0" aria-hidden="true" />
                <span>{file}</span>
              </div>
            ))}
          </div>
        </div>

        <div className="flex items-start gap-2 text-ds-xs text-fg-secondary">
          <AlertTriangle className="h-4 w-4 shrink-0 mt-0.5" aria-hidden="true" />
          <span>{t('dataExport.lockedAccessNote')}</span>
        </div>

        <div className="pt-2 border-t border-border-subtle">
          <Button
            variant="accent"
            leftIcon={<Download className="h-4 w-4" />}
            loading={downloading}
            onClick={() => void handleExportZip()}
          >
            {t('dataExport.downloadButton')}
          </Button>
        </div>
      </Card>
    </div>
  );
}
