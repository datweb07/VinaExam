import { AlertCircle } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Card, Dialog, Input, Textarea } from '../../../components/ui';
import type { CreateSubjectPayload, CreateTopicPayload, ImportErrorItem } from './types';

interface ImportErrorsPanelProps {
  errors: ImportErrorItem[];
  onClear: () => void;
}

export function ImportErrorsPanel({ errors, onClear }: ImportErrorsPanelProps) {
  const { t } = useTranslation();

  if (errors.length === 0) return null;

  return (
    <Card className="border-danger/40 bg-danger-bg/40 space-y-2">
      <div className="flex items-center justify-between gap-2">
        <div className="flex items-center gap-2 text-ds-sm font-semibold text-danger">
          <AlertCircle className="h-4 w-4" aria-hidden="true" />
          {t('questions.importErrorsTitle', { count: errors.length })}
        </div>
        <Button variant="text" size="sm" onClick={onClear}>
          {t('common.close')}
        </Button>
      </div>
      <ul className="max-h-44 overflow-y-auto space-y-1 text-ds-xs text-fg">
        {errors.map((err, idx) => (
          <li key={`${err.rowNumber}-${idx}`}>
            <strong className="text-danger">{t('questions.rowNumber', { row: err.rowNumber })}:</strong>{' '}
            {err.message}
          </li>
        ))}
      </ul>
    </Card>
  );
}

interface CreateSubjectDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  isCreating: boolean;
  onCreate: (payload: CreateSubjectPayload) => Promise<void>;
}

export function CreateSubjectDialog({
  open,
  onOpenChange,
  isCreating,
  onCreate,
}: CreateSubjectDialogProps) {
  const { t } = useTranslation();
  const [subCode, setSubCode] = useState('');
  const [subName, setSubName] = useState('');

  return (
    <Dialog open={open} onOpenChange={onOpenChange} title={t('questions.addSubject')} size="sm">
      <form
        onSubmit={async (e) => {
          e.preventDefault();
          try {
            await onCreate({ code: subCode, name: subName });
            setSubCode('');
            setSubName('');
            onOpenChange(false);
          } catch {
            // Error toast handled by mutation
          }
        }}
        className="space-y-4"
      >
        <Input
          label={t('questions.subjectCode')}
          required
          placeholder="MATH10"
          value={subCode}
          onChange={(e) => setSubCode(e.target.value)}
        />
        <Input
          label={t('questions.subjectName')}
          required
          value={subName}
          onChange={(e) => setSubName(e.target.value)}
        />
        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={() => onOpenChange(false)}>
            {t('common.cancel')}
          </Button>
          <Button type="submit" loading={isCreating}>
            {t('common.create')}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}

interface CreateTopicDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  isCreating: boolean;
  onCreate: (payload: CreateTopicPayload) => Promise<void>;
}

export function CreateTopicDialog({
  open,
  onOpenChange,
  isCreating,
  onCreate,
}: CreateTopicDialogProps) {
  const { t } = useTranslation();
  const [topicName, setTopicName] = useState('');
  const [topicDesc, setTopicDesc] = useState('');

  return (
    <Dialog open={open} onOpenChange={onOpenChange} title={t('questions.addTopic')} size="sm">
      <form
        onSubmit={async (e) => {
          e.preventDefault();
          try {
            await onCreate({ name: topicName, description: topicDesc });
            setTopicName('');
            setTopicDesc('');
            onOpenChange(false);
          } catch {
            // Error toast handled by mutation
          }
        }}
        className="space-y-4"
      >
        <Input
          label={t('questions.topicName')}
          required
          value={topicName}
          onChange={(e) => setTopicName(e.target.value)}
        />
        <Textarea
          label={t('questions.topicDesc')}
          value={topicDesc}
          onChange={(e) => setTopicDesc(e.target.value)}
        />
        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={() => onOpenChange(false)}>
            {t('common.cancel')}
          </Button>
          <Button type="submit" loading={isCreating}>
            {t('common.create')}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}
