import { useTranslation } from 'react-i18next';
import { Button } from '../../components/ui';
import type { FileAssetDto } from '../../lib/files';
import { FileDropzone } from '../course/FileDropzone';

/** One supporting file for a leave request, such as a doctor's note. */
export function LeaveEvidence({ file, onChange, onBusyChange }: { file: FileAssetDto | null; onChange: (file: FileAssetDto | null) => void; onBusyChange: (busy: boolean) => void }) {
  const { t } = useTranslation();
  return (
    <div className="space-y-1.5">
      <p className="text-ds-sm font-medium text-fg">{t('leave.evidence')}</p>
      {file ? (
        <div className="flex items-center justify-between gap-2 rounded-control border border-border px-3 py-2 text-ds-sm">
          <span className="min-w-0 truncate text-fg">{file.fileName}</span>
          <Button type="button" size="sm" variant="text" onClick={() => onChange(null)}>{t('leave.removeEvidence')}</Button>
        </div>
      ) : (
        <FileDropzone files={[]} onChange={(update) => onChange(update([])[0] ?? null)} onBusyChange={onBusyChange} />
      )}
      <p className="text-ds-xs text-fg-secondary">{t('leave.evidenceHint')}</p>
    </div>
  );
}
