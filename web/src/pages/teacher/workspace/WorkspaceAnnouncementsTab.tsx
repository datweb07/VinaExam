import { Archive, ArchiveRestore, Megaphone, Pencil, Paperclip, Pin, Plus, Trash2 } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  Card,
  CardSkeleton,
  Checkbox,
  ConfirmDialog,
  Dialog,
  EmptyState,
  IconButton,
  Input,
  Textarea,
} from '../../../components/ui';
import { FileDropzone } from '../../../features/course/FileDropzone';
import { ResourceLink } from '../../../features/center/ResourceLink';
import type { FileAssetDto } from '../../../lib/files';
import type {
  ArchiveToggleInput,
  ClassAnnouncementDto,
  CreateAnnouncementInput,
  UpdateAnnouncementInput,
} from './types';

interface WorkspaceAnnouncementsTabProps {
  announcements: ClassAnnouncementDto[] | undefined;
  isLoading: boolean;
  isStaff: boolean;
  intlLocale: string;
  isSubmitting: boolean;
  isUpdating: boolean;
  isDeleting: boolean;
  archivingId?: string;
  onCreateAnnouncement: (input: CreateAnnouncementInput, onSuccess: () => void) => void;
  onUpdateAnnouncement: (input: UpdateAnnouncementInput, onSuccess: () => void) => void;
  onArchiveAnnouncement: (input: ArchiveToggleInput, onSuccess: () => void) => void;
  onDeleteAnnouncement: (id: string, onSuccess: () => void) => void;
}

export function WorkspaceAnnouncementsTab({
  announcements,
  isLoading,
  isStaff,
  intlLocale,
  isSubmitting,
  isUpdating,
  isDeleting,
  archivingId,
  onCreateAnnouncement,
  onUpdateAnnouncement,
  onArchiveAnnouncement,
  onDeleteAnnouncement,
}: WorkspaceAnnouncementsTabProps) {
  const { t } = useTranslation();
  const isVi = intlLocale.startsWith('vi');

  const [annOpen, setAnnOpen] = useState(false);
  const [annTitle, setAnnTitle] = useState('');
  const [annContent, setAnnContent] = useState('');
  const [annPinned, setAnnPinned] = useState(false);
  const [annFiles, setAnnFiles] = useState<FileAssetDto[]>([]);
  const [isUploading, setIsUploading] = useState(false);

  const [editTarget, setEditTarget] = useState<ClassAnnouncementDto | null>(null);
  const [editTitle, setEditTitle] = useState('');
  const [editContent, setEditContent] = useState('');
  const [editPinned, setEditPinned] = useState(false);

  const [deleteTarget, setDeleteTarget] = useState<ClassAnnouncementDto | null>(null);
  const [archivedOverrides, setArchivedOverrides] = useState<Record<string, boolean>>({});

  function openEdit(a: ClassAnnouncementDto) {
    setEditTarget(a);
    setEditTitle(a.title);
    setEditContent(a.content);
    setEditPinned(a.isPinned);
  }

  return (
    <div className="space-y-4">
      {isStaff && (
        <div className="flex justify-end">
          <Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setAnnOpen(true)}>
            {t('workspace.newAnnouncement')}
          </Button>
        </div>
      )}

      {isLoading ? (
        <CardSkeleton rows={3} />
      ) : (announcements?.length ?? 0) === 0 ? (
        <EmptyState icon={<Megaphone className="h-5 w-5" />} title={t('common.noData')} />
      ) : (
        <div className="space-y-3">
          {announcements!.map((a) => {
            const isArchived = archivedOverrides[a.id] ?? Boolean(a.isArchived);
            return (
              <Card
                key={a.id}
                padding="md"
                className={isArchived ? 'space-y-2 opacity-70' : 'space-y-2'}
              >
                <div className="flex flex-wrap items-start justify-between gap-2">
                  <div className="flex flex-wrap items-center gap-2">
                    {a.isPinned && <Pin className="h-3.5 w-3.5 text-warning" aria-hidden="true" />}
                    <h3 className="text-ds-base font-semibold text-fg">{a.title}</h3>
                    {isArchived && (
                      <Badge tone="neutral">{isVi ? 'Đã lưu trữ' : 'Archived'}</Badge>
                    )}
                  </div>
                  <div className="flex items-center gap-2">
                    <span className="text-ds-xs text-fg-secondary">
                      {a.authorName} · {new Date(a.createdAt).toLocaleDateString(intlLocale)}
                    </span>
                    {isStaff && (
                      <div className="flex items-center gap-1">
                        <IconButton
                          size="sm"
                          variant="default"
                          aria-label={isVi ? 'Chỉnh sửa thông báo' : 'Edit announcement'}
                          title={isVi ? 'Chỉnh sửa' : 'Edit'}
                          onClick={() => openEdit(a)}
                        >
                          <Pencil className="h-3.5 w-3.5" />
                        </IconButton>
                        <IconButton
                          size="sm"
                          variant="default"
                          disabled={archivingId === a.id}
                          aria-label={
                            isArchived
                              ? isVi
                                ? 'Bỏ lưu trữ thông báo'
                                : 'Unarchive announcement'
                              : isVi
                                ? 'Lưu trữ thông báo'
                                : 'Archive announcement'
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
                            onArchiveAnnouncement({ id: a.id, archived: nextArchived }, () => {
                              setArchivedOverrides((prev) => ({ ...prev, [a.id]: nextArchived }));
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
                          aria-label={isVi ? 'Xóa thông báo' : 'Delete announcement'}
                          title={isVi ? 'Xóa' : 'Delete'}
                          onClick={() => setDeleteTarget(a)}
                        >
                          <Trash2 className="h-3.5 w-3.5" />
                        </IconButton>
                      </div>
                    )}
                  </div>
                </div>
                <p className="text-ds-sm text-fg whitespace-pre-wrap">{a.content}</p>
                {a.files && a.files.length > 0 && (
                  <ul className="flex flex-wrap gap-2">
                    {a.files.map((f) => (
                      <li key={f.id}>
                        <ResourceLink url={f.url} name={f.fileName} className="inline-flex max-w-full items-center gap-1.5 rounded-pill border border-border px-3 py-1 text-ds-xs text-fg hover:bg-surface-hover">
                          <Paperclip className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                          <span className="truncate">{f.fileName}</span>
                        </ResourceLink>
                      </li>
                    ))}
                  </ul>
                )}
              </Card>
            );
          })}
        </div>
      )}

      {/* Create Announcement Dialog */}
      <Dialog open={annOpen} onOpenChange={setAnnOpen} title={t('workspace.newAnnouncement')} size="md">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            onCreateAnnouncement(
              { title: annTitle, content: annContent, isPinned: annPinned, fileIds: annFiles.map((f) => f.id) },
              () => {
                setAnnOpen(false);
                setAnnTitle('');
                setAnnContent('');
                setAnnPinned(false);
                setAnnFiles([]);
              },
            );
          }}
          className="space-y-4"
        >
          <Input label={t('lms.name')} required value={annTitle} onChange={(e) => setAnnTitle(e.target.value)} />
          <Textarea
            label={t('questions.content')}
            required
            rows={4}
            value={annContent}
            onChange={(e) => setAnnContent(e.target.value)}
          />
          <Checkbox checked={annPinned} onCheckedChange={setAnnPinned} label={t('workspace.pinAnnouncement')} />
          <FileDropzone files={annFiles} onChange={setAnnFiles} onBusyChange={setIsUploading} />
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setAnnOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={isSubmitting} disabled={isUploading}>
              {t('common.save')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Edit Announcement Dialog */}
      <Dialog
        open={Boolean(editTarget)}
        onOpenChange={(open) => !open && setEditTarget(null)}
        title={isVi ? 'Chỉnh sửa thông báo' : 'Edit announcement'}
        size="md"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (!editTarget) return;
            onUpdateAnnouncement(
              { id: editTarget.id, title: editTitle, content: editContent, isPinned: editPinned },
              () => setEditTarget(null),
            );
          }}
          className="space-y-4"
        >
          <Input label={t('lms.name')} required value={editTitle} onChange={(e) => setEditTitle(e.target.value)} />
          <Textarea
            label={t('questions.content')}
            required
            rows={4}
            value={editContent}
            onChange={(e) => setEditContent(e.target.value)}
          />
          <Checkbox checked={editPinned} onCheckedChange={setEditPinned} label={t('workspace.pinAnnouncement')} />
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
        title={isVi ? 'Xóa thông báo?' : 'Delete announcement?'}
        description={
          isVi
            ? `Bạn có chắc muốn xóa thông báo "${deleteTarget?.title ?? ''}"? Hành động này không thể hoàn tác.`
            : `Are you sure you want to delete "${deleteTarget?.title ?? ''}"? This action cannot be undone.`
        }
        confirmLabel={isVi ? 'Xóa' : 'Delete'}
        cancelLabel={t('common.cancel')}
        destructive
        loading={isDeleting}
        onConfirm={() => {
          if (!deleteTarget) return;
          onDeleteAnnouncement(deleteTarget.id, () => setDeleteTarget(null));
        }}
      />
    </div>
  );
}
