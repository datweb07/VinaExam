import { CheckCircle2, RotateCcw, Upload, X } from 'lucide-react';
import { useId, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, IconButton, Progress } from '../../components/ui';
import { extractErrorMessage } from '../../lib/api';
import { cn } from '../../lib/cn';
import { checkUpload, formatBytes, MAX_UPLOAD_BYTES, UPLOAD_EXTENSIONS, uploadFile, type FileAssetDto } from '../../lib/files';
import { MyFilesDialog } from './MyFilesDialog';

interface UploadEntry {
  key: string;
  file: File;
  percent: number;
  error?: string;
  result?: FileAssetDto;
}

/** Uploads each file on its own, so one bad file never cancels the others. */
export function FileDropzone({
  files,
  onChange,
  onBusyChange,
}: {
  files: FileAssetDto[];
  onChange: (update: (files: FileAssetDto[]) => FileAssetDto[]) => void;
  onBusyChange?: (isBusy: boolean) => void;
}) {
  const { t } = useTranslation();
  const inputId = useId();
  const inputRef = useRef<HTMLInputElement>(null);
  const [entries, setEntries] = useState<UploadEntry[]>([]);
  const [isOver, setIsOver] = useState(false);
  const [isBrowsing, setIsBrowsing] = useState(false);
  const active = useRef(0);

  const patch = (key: string, value: Partial<UploadEntry>) =>
    setEntries((list) => list.map((e) => (e.key === key ? { ...e, ...value } : e)));

  async function start(entry: UploadEntry) {
    const problem = checkUpload(entry.file);
    if (problem) {
      patch(entry.key, { error: t(`course.upload.${problem}`, { size: formatBytes(MAX_UPLOAD_BYTES), types: UPLOAD_EXTENSIONS.join(', ') }) });
      return;
    }

    patch(entry.key, { error: undefined, percent: 0 });
    active.current += 1;
    onBusyChange?.(true);
    try {
      const result = await uploadFile(entry.file, (percent) => patch(entry.key, { percent }));
      setEntries((list) => list.filter((e) => e.key !== entry.key));
      onChange((current) => (current.some((f) => f.id === result.id) ? current : [...current, result]));
    } catch (error) {
      patch(entry.key, { error: extractErrorMessage(error) });
    } finally {
      active.current -= 1;
      if (active.current === 0) onBusyChange?.(false);
    }
  }

  function add(list: FileList | null) {
    const next = Array.from(list ?? []).map((file) => ({ key: `${Date.now()}-${Math.random()}`, file, percent: 0 }));
    setEntries((current) => [...current, ...next]);
    next.forEach((entry) => void start(entry));
  }

  return (
    <div className="space-y-3">
      <div
        onDragOver={(e) => {
          e.preventDefault();
          setIsOver(true);
        }}
        onDragLeave={() => setIsOver(false)}
        onDrop={(e) => {
          e.preventDefault();
          setIsOver(false);
          add(e.dataTransfer.files);
        }}
        className={cn(
          'flex flex-col items-center gap-2 rounded-card border border-dashed border-border-strong px-4 py-6 text-center',
          isOver && 'border-accent bg-accent-bg'
        )}
      >
        <Upload className="h-5 w-5 text-fg-secondary" aria-hidden="true" />
        <label htmlFor={inputId} className="text-ds-sm font-medium text-fg">{t('course.upload.drop')}</label>
        <div className="flex flex-wrap justify-center gap-2">
          <Button type="button" variant="secondary" size="sm" onClick={() => inputRef.current?.click()}>
            {t('course.upload.choose')}
          </Button>
          <Button type="button" variant="text" size="sm" onClick={() => setIsBrowsing(true)}>
            {t('myFiles.open')}
          </Button>
        </div>
        <p className="text-ds-xs text-fg-secondary">
          {t('course.upload.limits', { size: formatBytes(MAX_UPLOAD_BYTES), types: UPLOAD_EXTENSIONS.join(', ') })}
        </p>
        <input
          ref={inputRef}
          id={inputId}
          type="file"
          multiple
          className="sr-only"
          accept={UPLOAD_EXTENSIONS.map((e) => `.${e}`).join(',')}
          onChange={(e) => {
            add(e.target.files);
            e.target.value = '';
          }}
        />
      </div>

      {isBrowsing && (
        <MyFilesDialog
          chosenIds={files.map((f) => f.id)}
          onClose={() => setIsBrowsing(false)}
          onPick={(file) => {
            onChange((current) => (current.some((f) => f.id === file.id) ? current : [...current, file]));
            setIsBrowsing(false);
          }}
        />
      )}

      {(files.length > 0 || entries.length > 0) && (
        <ul className="space-y-2" aria-live="polite">
          {files.map((file) => (
            <li key={file.id} className="flex items-center gap-2 rounded-control border border-border px-3 py-2 text-ds-sm">
              <CheckCircle2 className="h-4 w-4 shrink-0 text-success" aria-hidden="true" />
              <span className="min-w-0 flex-1 truncate text-fg">{file.fileName}</span>
              <span className="text-ds-xs tabular-nums text-fg-secondary">{formatBytes(file.sizeBytes)}</span>
              <IconButton type="button" size="sm" aria-label={t('course.upload.remove', { name: file.fileName })} onClick={() => onChange((c) => c.filter((f) => f.id !== file.id))}>
                <X className="h-4 w-4" aria-hidden="true" />
              </IconButton>
            </li>
          ))}
          {entries.map((entry) => (
            <li key={entry.key} className="space-y-1.5 rounded-control border border-border px-3 py-2 text-ds-sm">
              <div className="flex items-center gap-2">
                <span className="min-w-0 flex-1 truncate text-fg">{entry.file.name}</span>
                {entry.error ? (
                  <>
                    {!checkUpload(entry.file) && (
                      <Button type="button" variant="text" size="sm" leftIcon={<RotateCcw className="h-3.5 w-3.5" />} onClick={() => void start(entry)}>
                        {t('common.retry')}
                      </Button>
                    )}
                    <IconButton type="button" size="sm" aria-label={t('course.upload.remove', { name: entry.file.name })} onClick={() => setEntries((l) => l.filter((e) => e.key !== entry.key))}>
                      <X className="h-4 w-4" aria-hidden="true" />
                    </IconButton>
                  </>
                ) : (
                  <span className="text-ds-xs tabular-nums text-fg-secondary">{entry.percent}%</span>
                )}
              </div>
              {entry.error ? <p className="text-ds-xs text-danger">{entry.error}</p> : <Progress value={entry.percent} />}
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
