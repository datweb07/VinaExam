import { Megaphone, Pin, Plus } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Card, CardSkeleton, Checkbox, Dialog, EmptyState, Input, Textarea } from '../../../components/ui';
import type { ClassAnnouncementDto, CreateAnnouncementInput } from './types';

interface WorkspaceAnnouncementsTabProps {
  announcements: ClassAnnouncementDto[] | undefined;
  isLoading: boolean;
  isStaff: boolean;
  intlLocale: string;
  isSubmitting: boolean;
  onCreateAnnouncement: (input: CreateAnnouncementInput, onSuccess: () => void) => void;
}

export function WorkspaceAnnouncementsTab({
  announcements,
  isLoading,
  isStaff,
  intlLocale,
  isSubmitting,
  onCreateAnnouncement,
}: WorkspaceAnnouncementsTabProps) {
  const { t } = useTranslation();

  const [annOpen, setAnnOpen] = useState(false);
  const [annTitle, setAnnTitle] = useState('');
  const [annContent, setAnnContent] = useState('');
  const [annPinned, setAnnPinned] = useState(false);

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
          {announcements!.map((a) => (
            <Card key={a.id} padding="md" className="space-y-2">
              <div className="flex items-start justify-between gap-2">
                <div className="flex items-center gap-2">
                  {a.isPinned && <Pin className="h-3.5 w-3.5 text-warning" aria-hidden="true" />}
                  <h3 className="text-ds-base font-semibold text-fg">{a.title}</h3>
                </div>
                <span className="text-ds-xs text-fg-secondary">
                  {a.authorName} · {new Date(a.createdAt).toLocaleDateString(intlLocale)}
                </span>
              </div>
              <p className="text-ds-sm text-fg whitespace-pre-wrap">{a.content}</p>
            </Card>
          ))}
        </div>
      )}

      <Dialog open={annOpen} onOpenChange={setAnnOpen} title={t('workspace.newAnnouncement')} size="md">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            onCreateAnnouncement(
              { title: annTitle, content: annContent, isPinned: annPinned },
              () => {
                setAnnOpen(false);
                setAnnTitle('');
                setAnnContent('');
                setAnnPinned(false);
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
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setAnnOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={isSubmitting}>
              {t('common.save')}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
