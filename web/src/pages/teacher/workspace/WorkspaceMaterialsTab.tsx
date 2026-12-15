import { BookOpen, ExternalLink, Plus } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, CardSkeleton, Dialog, EmptyState, Input, Select } from '../../../components/ui';
import type { CreateMaterialInput, LearningMaterialDto, MaterialType } from './types';

interface WorkspaceMaterialsTabProps {
  materials: LearningMaterialDto[] | undefined;
  isLoading: boolean;
  isStaff: boolean;
  isSubmitting: boolean;
  onCreateMaterial: (input: CreateMaterialInput, onSuccess: () => void) => void;
}

export function WorkspaceMaterialsTab({
  materials,
  isLoading,
  isStaff,
  isSubmitting,
  onCreateMaterial,
}: WorkspaceMaterialsTabProps) {
  const { t } = useTranslation();

  const [matOpen, setMatOpen] = useState(false);
  const [matChapter, setMatChapter] = useState('Chapter 1');
  const [matTitle, setMatTitle] = useState('');
  const [matType, setMatType] = useState<MaterialType>('Link');
  const [matUrl, setMatUrl] = useState('');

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
          {materials!.map((m) => (
            <Card key={m.id} padding="sm" className="flex flex-wrap items-center justify-between gap-3">
              <div>
                <div className="flex items-center gap-2">
                  <Badge tone="neutral">{m.chapterName}</Badge>
                  <Badge tone="info">{m.type}</Badge>
                </div>
                <div className="mt-1 text-ds-sm font-medium text-fg">{m.title}</div>
              </div>
              <a
                href={m.url}
                target="_blank"
                rel="noreferrer"
                className="inline-flex items-center gap-1 text-ds-xs font-medium text-info hover:underline"
              >
                <span>Open</span>
                <ExternalLink className="h-3.5 w-3.5" aria-hidden="true" />
              </a>
            </Card>
          ))}
        </div>
      )}

      <Dialog open={matOpen} onOpenChange={setMatOpen} title={t('workspace.newMaterial')} size="md">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            onCreateMaterial(
              { chapterName: matChapter, title: matTitle, type: matType, url: matUrl },
              () => {
                setMatOpen(false);
                setMatTitle('');
                setMatUrl('');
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
          <Input label={t('lms.name')} required value={matTitle} onChange={(e) => setMatTitle(e.target.value)} />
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
          <Input
            label={t('workspace.url')}
            type="url"
            required
            value={matUrl}
            onChange={(e) => setMatUrl(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setMatOpen(false)}>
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
