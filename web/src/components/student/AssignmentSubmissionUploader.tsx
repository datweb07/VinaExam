import {
  Camera,
  Download,
  FileText,
  Image as ImageIcon,
  RefreshCw,
  Trash2,
  Upload,
  X,
} from 'lucide-react';
import { DragEvent, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api, extractErrorMessage } from '../../lib/api';
import type { AssignmentAttachmentDto } from '../../lib/types';
import { Button, useToast } from '../ui';

export const MAX_ASSIGNMENT_FILES = 5;
export const MAX_ASSIGNMENT_FILE_BYTES = 10 * 1024 * 1024;
const ALLOWED_EXTENSIONS = new Set(['.pdf', '.docx', '.jpg', '.jpeg', '.png', '.webp', '.txt', '.zip']);

interface PendingUploadItem {
  localId: string;
  file: File;
  progress: number;
  status: 'uploading' | 'error';
  errorMessage?: string;
  previewUrl?: string;
}

interface AssignmentSubmissionUploaderProps {
  assignmentId: string;
  attachments: AssignmentAttachmentDto[];
  onAttachmentsChange: (next: AssignmentAttachmentDto[]) => void;
  onUploadingStateChange?: (isUploading: boolean) => void;
  disabled?: boolean;
  maxFiles?: number;
  /** Types the teacher accepts, without the dot. Empty means every supported type. */
  allowedExtensions?: string[] | null;
}

export function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
}

export async function downloadSignedAttachment(att: AssignmentAttachmentDto): Promise<void> {
  const relativePath = att.downloadUrl.replace(/^\/api\/v1/, '');
  const response = await api.get<Blob>(relativePath, { responseType: 'blob' });
  const blobUrl = URL.createObjectURL(response.data);
  try {
    const a = document.createElement('a');
    a.href = blobUrl;
    a.download = att.fileName;
    document.body.appendChild(a);
    a.click();
    a.remove();
  } finally {
    setTimeout(() => URL.revokeObjectURL(blobUrl), 5000);
  }
}

function getFileExtension(name: string): string {
  const idx = name.lastIndexOf('.');
  return idx >= 0 ? name.slice(idx).toLowerCase() : '';
}

export function AssignmentSubmissionUploader({
  assignmentId,
  attachments,
  onAttachmentsChange,
  onUploadingStateChange,
  disabled = false,
  maxFiles = MAX_ASSIGNMENT_FILES,
  allowedExtensions,
}: AssignmentSubmissionUploaderProps) {
  const accepted = allowedExtensions?.length ? allowedExtensions.map((e) => `.${e.replace(/^\./, '').toLowerCase()}`) : [...ALLOWED_EXTENSIONS];
  const { t } = useTranslation();
  const { toast } = useToast();
  const fileInputRef = useRef<HTMLInputElement>(null);
  const cameraInputRef = useRef<HTMLInputElement>(null);

  const [isDragging, setIsDragging] = useState(false);
  const [queue, setQueue] = useState<PendingUploadItem[]>([]);
  const [deletingId, setDeletingId] = useState<string | null>(null);

  function updateQueue(updater: (prev: PendingUploadItem[]) => PendingUploadItem[]) {
    setQueue((prev) => {
      const next = updater(prev);
      onUploadingStateChange?.(next.some((item) => item.status === 'uploading'));
      return next;
    });
  }

  async function uploadSingleFile(localId: string, file: File) {
    updateQueue((prev) =>
      prev.map((item) =>
        item.localId === localId ? { ...item, status: 'uploading', progress: 0, errorMessage: undefined } : item
      )
    );

    const formData = new FormData();
    formData.append('file', file);

    try {
      const res = await api.post<AssignmentAttachmentDto>(
        `/students/me/assignments/${assignmentId}/attachments`,
        formData,
        {
          headers: { 'Content-Type': 'multipart/form-data' },
          onUploadProgress: (evt) => {
            if (!evt.total) return;
            const pct = Math.min(99, Math.round((evt.loaded / evt.total) * 100));
            updateQueue((prev) =>
              prev.map((item) => (item.localId === localId ? { ...item, progress: pct } : item))
            );
          },
        }
      );

      updateQueue((prev) => {
        const target = prev.find((i) => i.localId === localId);
        if (target?.previewUrl) URL.revokeObjectURL(target.previewUrl);
        return prev.filter((i) => i.localId !== localId);
      });

      const created = res.data;
      const exists = attachments.some((a) => a.id === created.id);
      if (!exists) {
        onAttachmentsChange([...attachments, created]);
      }
    } catch (err) {
      const msg = extractErrorMessage(err);
      updateQueue((prev) =>
        prev.map((item) =>
          item.localId === localId ? { ...item, status: 'error', errorMessage: msg } : item
        )
      );
      toast({ tone: 'danger', title: file.name, description: msg });
    }
  }

  function handleSelectedFiles(fileList: FileList | File[]) {
    if (disabled) return;
    const files = Array.from(fileList);
    if (files.length === 0) return;

    const currentTotal = attachments.length + queue.length;
    let remainingSlots = maxFiles - currentTotal;
    if (remainingSlots <= 0) {
      toast({ tone: 'warning', title: t('studentLms.attachmentLimitReached') });
      return;
    }

    const toUpload: PendingUploadItem[] = [];
    for (const file of files) {
      if (remainingSlots <= 0) {
        toast({ tone: 'warning', title: t('studentLms.attachmentLimitReached') });
        break;
      }

      const ext = getFileExtension(file.name);
      if (!accepted.includes(ext)) {
        toast({ tone: 'danger', title: file.name, description: t('studentLms.fileTypeNotAllowedClient') });
        continue;
      }

      if (file.size > MAX_ASSIGNMENT_FILE_BYTES) {
        toast({ tone: 'danger', title: file.name, description: t('studentLms.fileTooLargeClient') });
        continue;
      }

      const localId = `${Date.now()}_${Math.random().toString(36).slice(2, 8)}`;
      const previewUrl = file.type.startsWith('image/') ? URL.createObjectURL(file) : undefined;
      toUpload.push({
        localId,
        file,
        progress: 0,
        status: 'uploading',
        previewUrl,
      });
      remainingSlots--;
    }

    if (toUpload.length === 0) return;

    updateQueue((prev) => [...prev, ...toUpload]);
    for (const item of toUpload) {
      void uploadSingleFile(item.localId, item.file);
    }
  }

  function handleDrop(e: DragEvent<HTMLDivElement>) {
    e.preventDefault();
    setIsDragging(false);
    if (e.dataTransfer.files?.length) {
      handleSelectedFiles(e.dataTransfer.files);
    }
  }

  async function handleRemoveUploaded(att: AssignmentAttachmentDto) {
    if (disabled || deletingId) return;
    setDeletingId(att.id);
    try {
      await api.delete(`/students/me/assignments/${assignmentId}/attachments/${att.id}`);
      onAttachmentsChange(attachments.filter((a) => a.id !== att.id));
    } catch (err) {
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) });
    } finally {
      setDeletingId(null);
    }
  }

  function handleDismissFailed(localId: string) {
    updateQueue((prev) => {
      const target = prev.find((i) => i.localId === localId);
      if (target?.previewUrl) URL.revokeObjectURL(target.previewUrl);
      return prev.filter((i) => i.localId !== localId);
    });
  }

  const totalCount = attachments.length + queue.length;
  const canAddMore = !disabled && totalCount < maxFiles;

  return (
    <div className="space-y-3">
      <div className="flex items-center justify-between gap-2">
        <span className="text-ds-sm font-medium text-fg">
          {t('studentLms.attachmentsSectionTitle', { count: attachments.length, max: maxFiles })}
        </span>
      </div>

      {/* Dropzone + File Picker + Mobile Camera */}
      <div
        onDragOver={(e) => {
          e.preventDefault();
          if (canAddMore) setIsDragging(true);
        }}
        onDragLeave={() => setIsDragging(false)}
        onDrop={handleDrop}
        className={[
          'rounded-card border-2 border-dashed p-4 text-center transition-colors',
          isDragging
            ? 'border-accent bg-accent/10'
            : 'border-border-subtle bg-surface/40',
          !canAddMore ? 'opacity-60' : '',
        ].join(' ')}
      >
        <Upload className="mx-auto h-5 w-5 text-fg-secondary" aria-hidden="true" />
        <p className="mt-1.5 text-ds-sm font-medium text-fg">{t('studentLms.attachmentsDropHint')}</p>
        <p className="mt-0.5 text-ds-xs text-fg-secondary">{t('studentLms.attachmentsAllowedHint')}</p>

        <div className="mt-3 flex flex-wrap items-center justify-center gap-2">
          <Button
            type="button"
            variant="secondary"
            size="sm"
            disabled={!canAddMore}
            leftIcon={<Upload className="h-3.5 w-3.5" />}
            onClick={() => fileInputRef.current?.click()}
          >
            {t('studentLms.chooseFilesBtn')}
          </Button>
          <Button
            type="button"
            variant="secondary"
            size="sm"
            disabled={!canAddMore}
            leftIcon={<Camera className="h-3.5 w-3.5" />}
            onClick={() => cameraInputRef.current?.click()}
          >
            {t('studentLms.capturePhotoBtn')}
          </Button>
        </div>

        <input
          ref={fileInputRef}
          type="file"
          multiple
          accept={accepted.join(',')}
          className="hidden"
          onChange={(e) => {
            if (e.target.files) handleSelectedFiles(e.target.files);
            e.target.value = '';
          }}
        />
        <input
          ref={cameraInputRef}
          type="file"
          accept="image/*"
          capture="environment"
          className="hidden"
          onChange={(e) => {
            if (e.target.files) handleSelectedFiles(e.target.files);
            e.target.value = '';
          }}
        />
      </div>

      {/* Pending / Failed Upload Queue */}
      {queue.length > 0 && (
        <ul className="space-y-2" aria-live="polite">
          {queue.map((item) => (
            <li
              key={item.localId}
              className="rounded-control border border-border-subtle bg-bg p-2.5 space-y-1.5"
            >
              <div className="flex items-center justify-between gap-2">
                <div className="flex items-center gap-2 min-w-0">
                  {item.previewUrl ? (
                    <img
                      src={item.previewUrl}
                      alt={item.file.name}
                      className="h-8 w-8 rounded object-cover shrink-0 border border-border-subtle"
                    />
                  ) : (
                    <FileText className="h-4 w-4 text-fg-secondary shrink-0" aria-hidden="true" />
                  )}
                  <div className="min-w-0">
                    <div className="truncate text-ds-xs font-medium text-fg">{item.file.name}</div>
                    <div className="text-[11px] text-fg-secondary tabular-nums">
                      {formatBytes(item.file.size)}
                      {item.status === 'uploading' &&
                        ` · ${t('studentLms.uploadingPercent', { percent: item.progress })}`}
                    </div>
                  </div>
                </div>

                {item.status === 'error' && (
                  <div className="flex items-center gap-1 shrink-0">
                    <Button
                      type="button"
                      variant="secondary"
                      size="sm"
                      leftIcon={<RefreshCw className="h-3 w-3" />}
                      onClick={() => void uploadSingleFile(item.localId, item.file)}
                    >
                      {t('common.retry')}
                    </Button>
                    <button
                      type="button"
                      aria-label={t('studentLms.removeAttachment')}
                      onClick={() => handleDismissFailed(item.localId)}
                      className="rounded p-1 text-fg-secondary hover:bg-surface hover:text-fg"
                    >
                      <X className="h-4 w-4" />
                    </button>
                  </div>
                )}
              </div>

              {item.status === 'uploading' ? (
                <div className="h-1.5 w-full overflow-hidden rounded-full bg-surface">
                  <div
                    className="h-full bg-accent transition-all duration-150"
                    style={{ width: `${Math.max(5, item.progress)}%` }}
                  />
                </div>
              ) : (
                <p className="text-[11px] text-danger">
                  {item.errorMessage || t('studentLms.uploadFailedRetry')}
                </p>
              )}
            </li>
          ))}
        </ul>
      )}

      {/* Uploaded Attachments */}
      {attachments.length > 0 && (
        <ul className="space-y-1.5">
          {attachments.map((att) => {
            const isImg = att.contentType.startsWith('image/');
            return (
              <li
                key={att.id}
                className="flex items-center justify-between gap-2 rounded-control border border-border-subtle bg-surface/50 px-3 py-2"
              >
                <div className="flex items-center gap-2 min-w-0">
                  {isImg ? (
                    <ImageIcon className="h-4 w-4 text-accent shrink-0" aria-hidden="true" />
                  ) : (
                    <FileText className="h-4 w-4 text-fg-secondary shrink-0" aria-hidden="true" />
                  )}
                  <div className="min-w-0">
                    <div className="truncate text-ds-xs font-medium text-fg">{att.fileName}</div>
                    <div className="text-[11px] text-fg-secondary tabular-nums">
                      {formatBytes(att.sizeBytes)}
                    </div>
                  </div>
                </div>

                <div className="flex items-center gap-1 shrink-0">
                  <button
                    type="button"
                    aria-label={`${t('studentLms.downloadAttachment')} ${att.fileName}`}
                    onClick={() => void downloadSignedAttachment(att)}
                    className="rounded p-1.5 text-fg-secondary hover:bg-bg hover:text-accent"
                  >
                    <Download className="h-4 w-4" />
                  </button>
                  {!disabled && (
                    <button
                      type="button"
                      disabled={deletingId === att.id}
                      aria-label={`${t('studentLms.removeAttachment')} ${att.fileName}`}
                      onClick={() => void handleRemoveUploaded(att)}
                      className="rounded p-1.5 text-fg-secondary hover:bg-bg hover:text-danger disabled:opacity-50"
                    >
                      <Trash2 className="h-4 w-4" />
                    </button>
                  )}
                </div>
              </li>
            );
          })}
        </ul>
      )}
    </div>
  );
}
