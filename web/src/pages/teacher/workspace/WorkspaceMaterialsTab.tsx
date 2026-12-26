import { Archive, ArchiveRestore, BookOpen, ExternalLink, Pencil, Plus, Trash2 } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  Card,
  CardSkeleton,
  ConfirmDialog,
  Dialog,
  EmptyState,
  IconButton,
  Input,
  Select,
  Textarea,
} from '../../../components/ui';
import { FileDropzone } from '../../../features/course/FileDropzone';
import { ResourceLink } from '../../../features/center/ResourceLink';
import { libraryPath, type FileAssetDto } from '../../../lib/files';
import type {
  ArchiveToggleInput,
  CreateMaterialInput,
  LearningMaterialDto,
  MaterialType,
  UpdateMaterialInput,
} from './types';

interface WorkspaceMaterialsTabProps {
  materials: LearningMaterialDto[] | undefined;
  isLoading: boolean;
  isStaff: boolean;
  intlLocale: string;
  isSubmitting: boolean;
  isUpdating: boolean;
  isDeleting: boolean;
  archivingId?: string;
  onCreateMaterial: (input: CreateMaterialInput, onSuccess: () => void) => void;
  onUpdateMaterial: (input: UpdateMaterialInput, onSuccess: () => void) => void;
  onArchiveMaterial: (input: ArchiveToggleInput, onSuccess: () => void) => void;
  onDeleteMaterial: (id: string, onSuccess: () => void) => void;
}

export function WorkspaceMaterialsTab({
  materials,
  isLoading,
  isStaff,
  intlLocale,
  isSubmitting,
  isUpdating,
  isDeleting,
  archivingId,
  onCreateMaterial,
  onUpdateMaterial,
  onArchiveMaterial,
  onDeleteMaterial,
}: WorkspaceMaterialsTabProps) {
  const { t } = useTranslation();
  const isVi = intlLocale.startsWith('vi');

  const [matOpen, setMatOpen] = useState(false);
  const [matChapter, setMatChapter] = useState('Chapter 1');
  const [matTitle, setMatTitle] = useState('');
  const [matType, setMatType] = useState<MaterialType>('Link');
  const [matUrl, setMatUrl] = useState('');
  const [matFiles, setMatFiles] = useState<FileAssetDto[]>([]);
  const [isUploading, setIsUploading] = useState(false);
  const isUpload = matType === 'File';

  const [editTarget, setEditTarget] = useState<LearningMaterialDto | null>(null);
  const [editChapter, setEditChapter] = useState('');
  const [editTitle, setEditTitle] = useState('');
  const [editType, setEditType] = useState<MaterialType>('Link');
  const [editUrl, setEditUrl] = useState('');
  const [editDesc, setEditDesc] = useState('');

  const [deleteTarget, setDeleteTarget] = useState<LearningMaterialDto | null>(null);
  const [archivedOverrides, setArchivedOverrides] = useState<Record<string, boolean>>({});

  function openEdit(m: LearningMaterialDto) {
    setEditTarget(m);
    setEditChapter(m.chapterName);
    setEditTitle(m.title);
    setEditType(m.type);
    setEditUrl(m.url);
    setEditDesc(m.description ?? '');
  }

  return (
    <div className="space-y-4">
      {isStaff && (
        <div className="flex justify-end">
          <Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setMatOpen(true)}>
            {t('workspace.newMaterial')}
          </Button>
        </div>
      )}

      {isLoading ? (
        <CardSkeleton rows={3} />
      ) : (materials?.length ?? 0) === 0 ? (
        <EmptyState icon={<BookOpen className="h-5 w-5" />} title={t('common.noData')} />
      ) : (
        <div className="space-y-2.5">
          {materials!.map((m) => {
            const isArchived = archivedOverrides[m.id] ?? Boolean(m.isArchived);
            return (
              <Card
                key={m.id}
                padding="sm"
                className={
                  isArchived
                    ? 'flex flex-wrap items-center justify-between gap-3 opacity-70'
                    : 'flex flex-wrap items-center justify-between gap-3'
                }
              >
                <div>
                  <div className="flex flex-wrap items-center gap-2">
                    <Badge tone="neutral">{m.chapterName}</Badge>
                    <Badge tone="info">{m.type}</Badge>
                    {isArchived && <Badge tone="neutral">{isVi ? 'Đã lưu trữ' : 'Archived'}</Badge>}
                  </div>
                  <div className="mt-1 text-ds-sm font-medium text-fg">{m.title}</div>
                  {m.description && <p className="mt-0.5 text-ds-xs text-fg-secondary">{m.description}</p>}
                </div>
                <div className="flex items-center gap-2">
                  <ResourceLink url={m.url} name={m.title} className="inline-flex items-center gap-1 text-ds-xs font-medium text-info hover:underline">
                    <span>{t('center.open')}</span>
                    <ExternalLink className="h-3.5 w-3.5" aria-hidden="true" />
                  </ResourceLink>
                  {isStaff && (
                    <div className="flex items-center gap-1">
                      <IconButton
                        size="sm"
                        variant="default"
                        aria-label={isVi ? 'Chỉnh sửa tài liệu' : 'Edit material'}
                        title={isVi ? 'Chỉnh sửa' : 'Edit'}
                        onClick={() => openEdit(m)}
                      >
                        <Pencil className="h-3.5 w-3.5" />
                      </IconButton>
                      <IconButton
                        size="sm"
                        variant="default"
                        disabled={archivingId === m.id}
                        aria-label={
                          isArchived
                            ? isVi
                              ? 'Bỏ lưu trữ tài liệu'
                              : 'Unarchive material'
                            : isVi
                              ? 'Lưu trữ tài liệu'
                              : 'Archive material'
                        }
                        title={
                          isArchived
                            ? isVi
                              ? 'Bỏ lưu trữ'
                              : 'Unarchive'
                            : isVi
                              ? 'Lưu trữ'
                              : 'Archive'
                        }
                        onClick={() => {
                          const nextArchived = !isArchived;
                          onArchiveMaterial({ id: m.id, archived: nextArchived }, () => {
                            setArchivedOverrides((prev) => ({ ...prev, [m.id]: nextArchived }));
                          });
                        }}
                      >
                        {isArchived ? (
                          <ArchiveRestore className="h-3.5 w-3.5" />
                        ) : (
                          <Archive className="h-3.5 w-3.5" />
                        )}
                      </IconButton>
                      <IconButton
                        size="sm"
                        variant="danger"
                        aria-label={isVi ? 'Xóa tài liệu' : 'Delete material'}
                        title={isVi ? 'Xóa' : 'Delete'}
                        onClick={() => setDeleteTarget(m)}
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                      </IconButton>
                    </div>
                  )}
                </div>
              </Card>
            );
          })}
        </div>
      )}

      {/* Create Material Dialog */}
      <Dialog open={matOpen} onOpenChange={setMatOpen} title={t('workspace.newMaterial')} size="md">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (isUpload && matFiles.length !== 1) return;
            onCreateMaterial(
              {
                chapterName: matChapter,
                title: matTitle.trim() || matFiles[0]?.fileName || '',
                type: matType,
                url: isUpload ? matFiles[0].url : matUrl,
                fileIds: isUpload ? matFiles.map((f) => f.id) : [],
              },
              () => {
                setMatOpen(false);
                setMatTitle('');
                setMatUrl('');
                setMatFiles([]);
              },
            );
          }}
          className="space-y-4"
        >
          <Input
            label={t('workspace.chapter')}
            required
            value={matChapter}
            onChange={(e) => setMatChapter(e.target.value)}
          />
          <Input label={t('lms.name')} required={!isUpload} value={matTitle} onChange={(e) => setMatTitle(e.target.value)} />
          <Select
            label={t('questions.type')}
            value={matType}
            onValueChange={(v) => setMatType(v as MaterialType)}
            options={[
              { value: 'Link', label: 'Link' },
              { value: 'Video', label: 'Video' },
              { value: 'File', label: 'File' },
            ]}
          />
          {isUpload ? (
            <div className="space-y-1.5">
              <FileDropzone files={matFiles} onChange={setMatFiles} onBusyChange={setIsUploading} />
              {matFiles.length > 1 && <p role="alert" className="text-ds-xs text-danger">{t('center.oneFile')}</p>}
            </div>
          ) : (
            <Input label={t('workspace.url')} type="url" required value={matUrl} onChange={(e) => setMatUrl(e.target.value)} />
          )}
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setMatOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={isSubmitting} disabled={isUpload && (isUploading || matFiles.length !== 1)}>
              {t('common.save')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Edit Material Dialog */}
      <Dialog
        open={Boolean(editTarget)}
        onOpenChange={(open) => !open && setEditTarget(null)}
        title={isVi ? 'Chỉnh sửa tài liệu' : 'Edit material'}
        size="md"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (!editTarget) return;
            onUpdateMaterial(
              {
                id: editTarget.id,
                chapterName: editChapter,
                title: editTitle,
                type: editType,
                url: editUrl,
                description: editDesc,
              },
              () => setEditTarget(null),
            );
          }}
          className="space-y-4"
        >
          <Input
            label={t('workspace.chapter')}
            required
            value={editChapter}
            onChange={(e) => setEditChapter(e.target.value)}
          />
          <Input label={t('lms.name')} required value={editTitle} onChange={(e) => setEditTitle(e.target.value)} />
          <Select
            label={t('questions.type')}
            value={editType}
            onValueChange={(v) => setEditType(v as MaterialType)}
            options={[
              { value: 'Link', label: 'Link' },
              { value: 'Video', label: 'Video' },
              { value: 'File', label: 'File' },
            ]}
          />
          <Input
            label={t('workspace.url')}
            type={libraryPath(editUrl) ? 'text' : 'url'}
            readOnly={Boolean(libraryPath(editUrl))}
            required
            value={editUrl}
            onChange={(e) => setEditUrl(e.target.value)}
          />
          <Textarea
            label={t('exams.teacher.description')}
            rows={3}
            value={editDesc}
            onChange={(e) => setEditDesc(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setEditTarget(null)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={isUpdating}>
              {t('common.save')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Delete Confirmation */}
      <ConfirmDialog
        open={Boolean(deleteTarget)}
        onOpenChange={(open) => !open && setDeleteTarget(null)}
        title={isVi ? 'Xóa tài liệu?' : 'Delete material?'}
        description={
          isVi
            ? `Bạn có chắc muốn xóa tài liệu "${deleteTarget?.title ?? ''}"? Hành động này không thể hoàn tác.`
            : `Are you sure you want to delete "${deleteTarget?.title ?? ''}"? This action cannot be undone.`
        }
        confirmLabel={isVi ? 'Xóa' : 'Delete'}
        cancelLabel={t('common.cancel')}
        destructive
        loading={isDeleting}
        onConfirm={() => {
          if (!deleteTarget) return;
          onDeleteMaterial(deleteTarget.id, () => setDeleteTarget(null));
        }}
      />
    </div>
  );
}
