import { useQuery } from '@tanstack/react-query';
import { ArrowLeft, ArrowRight, Download, ExternalLink } from 'lucide-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Button, CardSkeleton, Chip, ErrorState } from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';
import { extractErrorMessage } from '../../lib/api';
import { downloadLibraryFile, extensionOf, fetchLibraryFile, formatBytes, isWebUrl, libraryPath, toEmbedUrl } from '../../lib/files';
import { formatDateTime, itemTypeLabel } from './itemMeta';
import { DoneControl } from './ItemRow';
import type { ContentItem } from './types';
import { useCourseItem, type CourseViewer } from './useCourseContent';

export function ItemViewer({
  viewer,
  item,
  previous,
  next,
  onNavigate,
  onBack,
  onToggleDone,
  onViewed,
  isPending,
  actionPath,
}: {
  viewer: CourseViewer;
  item: ContentItem;
  previous?: ContentItem;
  next?: ContentItem;
  onNavigate: (item: ContentItem) => void;
  onBack: () => void;
  onToggleDone?: (item: ContentItem) => void;
  onViewed?: (item: ContentItem) => void;
  isPending: boolean;
  /** Page where the reader acts on an assignment, exam, topic or session. */
  actionPath?: string;
}) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const detail = useCourseItem(viewer, item.id, item.type === 'Page');
  const headingRef = useRef<HTMLHeadingElement>(null);
  const viewedId = useRef<string | null>(null);
  useEffect(() => headingRef.current?.focus(), [item.id]);

  const isReady = item.type !== 'Page' || detail.isSuccess;
  useEffect(() => {
    if (!isReady || item.completionRule !== 'View' || item.isCompleted || viewedId.current === item.id) return;
    viewedId.current = item.id;
    onViewed?.(item);
  }, [isReady, item, onViewed]);

  return (
    <article className="space-y-5">
      <Button variant="text" size="sm" leftIcon={<ArrowLeft className="h-4 w-4" />} onClick={onBack}>
        {t('course.backToCourse')}
      </Button>
      <header className="flex flex-wrap items-start justify-between gap-3">
        <div className="min-w-0">
          <p className="text-ds-xs text-fg-secondary">{itemTypeLabel(item, t)}</p>
          <h2 ref={headingRef} tabIndex={-1} className="break-words text-ds-lg font-semibold text-fg outline-none">
            {item.title}
          </h2>
        </div>
        {onToggleDone && item.completionRule !== 'None' && <DoneControl item={item} isPending={isPending} onToggle={onToggleDone} />}
      </header>

      {item.material?.description && <p className="whitespace-pre-line text-ds-sm text-fg-secondary">{item.material.description}</p>}

      {item.type === 'Material' && <MaterialBody item={item} />}
      {item.type === 'Page' &&
        (detail.isLoading ? (
          <CardSkeleton rows={4} />
        ) : detail.isError ? (
          <ErrorState title={t('common.somethingWentWrong')} description={extractErrorMessage(detail.error)} onRetry={() => void detail.refetch()} retryLabel={t('common.retry')} />
        ) : (
          <div className="course-body max-w-[72ch] text-ds-base text-fg" dangerouslySetInnerHTML={{ __html: detail.data?.body ?? '' }} />
        ))}

      {item.type !== 'Material' && item.type !== 'Page' && (
        <div className="space-y-3 rounded-card border border-border p-4 text-ds-sm text-fg">
          {item.assignment && <p>{t('course.due', { date: formatDateTime(item.assignment.dueAt, locale) })}</p>}
          {item.exam && <p>{t('course.minutes', { count: item.exam.durationMinutes })}</p>}
          {item.exam?.startsAt && <p>{formatDateTime(item.exam.startsAt, locale)}</p>}
          {item.session && <p>{`${formatDateTime(item.session.startsAt, locale)} – ${formatDateTime(item.session.endsAt, locale)}`}</p>}
          {typeof item.score === 'number' && (
            <p className="font-semibold">{t('course.score', { score: item.score, max: item.assignment?.maxScore ?? item.exam?.totalPoints ?? '' })}</p>
          )}
          {actionPath && (
            <Link to={actionPath} className="inline-flex h-10 items-center gap-2 rounded-pill bg-accent-solid px-5 text-ds-sm font-medium text-accent-solid-fg hover:bg-accent-solid-hover">
              {t(`course.goTo.${item.type}`)}
              <ArrowRight className="h-4 w-4" aria-hidden="true" />
            </Link>
          )}
        </div>
      )}
      {item.type !== 'Material' && item.files.length > 0 && <FileList files={item.files} />}

      <nav aria-label={t('course.itemNavigation')} className="flex items-center justify-between gap-3 border-t border-border-subtle pt-4">
        {previous ? (
          <Button variant="secondary" size="sm" className="min-w-0" leftIcon={<ArrowLeft className="h-4 w-4 shrink-0" />} onClick={() => onNavigate(previous)}>
            <span className="truncate">{previous.title}</span>
          </Button>
        ) : (
          <span />
        )}
        {next && (
          <Button variant="secondary" size="sm" className="min-w-0" rightIcon={<ArrowRight className="h-4 w-4 shrink-0" />} onClick={() => onNavigate(next)}>
            <span className="truncate">{next.title}</span>
          </Button>
        )}
      </nav>
    </article>
  );
}

function FileList({ files }: { files: ContentItem['files'] }) {
  const { t } = useTranslation();
  return (
    <ul className="space-y-2">
      {files.map((file) => (
        <li key={file.id} className="flex items-center gap-3 rounded-control border border-border px-3 py-2 text-ds-sm">
          <span className="min-w-0 flex-1 truncate text-fg">{file.fileName}</span>
          <span className="text-ds-xs tabular-nums text-fg-secondary">{formatBytes(file.sizeBytes)}</span>
          <Button size="sm" variant="secondary" leftIcon={<Download className="h-3.5 w-3.5" />} onClick={() => void downloadLibraryFile(file.url, file.fileName)}>
            {t('course.download')}
          </Button>
        </li>
      ))}
    </ul>
  );
}

function MaterialBody({ item }: { item: ContentItem }) {
  const { t } = useTranslation();
  const url = item.material!.url;
  const embed = toEmbedUrl(url);
  const [fileId, setFileId] = useState<string | null>(null);
  const file = item.files.find((f) => f.id === fileId) ?? item.files[0];

  if (file || libraryPath(url)) {
    return (
      <div className="space-y-3">
        {item.files.length > 1 && (
          <div className="flex flex-wrap gap-1.5">
            {item.files.map((f) => (
              <Chip key={f.id} label={f.fileName} selected={f.id === file?.id} onClick={() => setFileId(f.id)} />
            ))}
          </div>
        )}
        <LibraryFile key={file?.id ?? url} url={file?.url ?? url} fileName={file?.fileName ?? item.title ?? 'file'} contentType={file?.contentType} />
      </div>
    );
  }

  if (embed) {
    return (
      <div className="aspect-video w-full overflow-hidden rounded-card border border-border bg-surface">
        <iframe
          src={embed}
          title={item.title ?? ''}
          className="h-full w-full"
          allow="fullscreen; picture-in-picture; encrypted-media"
          sandbox="allow-scripts allow-same-origin allow-presentation allow-popups"
          referrerPolicy="strict-origin-when-cross-origin"
        />
      </div>
    );
  }

  return isWebUrl(url) ? (
    <a href={url} target="_blank" rel="noopener noreferrer" className="inline-flex max-w-full items-center gap-2 rounded-control border border-border px-4 py-3 text-ds-sm font-medium text-accent hover:bg-surface-hover">
      <ExternalLink className="h-4 w-4 shrink-0" aria-hidden="true" />
      <span className="truncate">{url}</span>
    </a>
  ) : (
    <p className="text-ds-sm text-fg-secondary">{t('course.brokenLink')}</p>
  );
}

function LibraryFile({ url, fileName, contentType }: { url: string; fileName: string; contentType?: string }) {
  const { t } = useTranslation();
  const file = useQuery({
    queryKey: ['library-file', url],
    queryFn: () => fetchLibraryFile(url),
    staleTime: 5 * 60_000,
    gcTime: 60_000,
  });
  const objectUrl = useMemo(() => (file.data ? URL.createObjectURL(file.data) : null), [file.data]);
  useEffect(() => () => void (objectUrl && URL.revokeObjectURL(objectUrl)), [objectUrl]);

  if (file.isLoading) return <CardSkeleton rows={5} />;
  if (file.isError || !objectUrl) {
    return (
      <ErrorState title={t('course.fileError')} description={file.error ? extractErrorMessage(file.error) : undefined} onRetry={() => void file.refetch()} retryLabel={t('common.retry')} />
    );
  }

  const type = contentType ?? file.data?.type ?? '';
  const canPreview = type === 'application/pdf' || type.startsWith('image/') || type.startsWith('audio/');
  return (
    <div className="space-y-3">
      {type === 'application/pdf' && <iframe src={objectUrl} title={fileName} className="h-[75vh] w-full rounded-card border border-border bg-surface" />}
      {type.startsWith('image/') && <img src={objectUrl} alt={fileName} className="max-h-[75vh] max-w-full rounded-card border border-border" />}
      {type.startsWith('audio/') && <audio controls src={objectUrl} className="w-full" aria-label={fileName} />}
      {!canPreview && <p className="text-ds-sm text-fg-secondary">{t('course.noPreview', { type: extensionOf(fileName).toUpperCase() })}</p>}
      <Button variant="secondary" size="sm" leftIcon={<Download className="h-4 w-4" />} onClick={() => void downloadLibraryFile(url, fileName)}>
        {t('course.downloadNamed', { name: fileName })}
      </Button>
    </div>
  );
}
