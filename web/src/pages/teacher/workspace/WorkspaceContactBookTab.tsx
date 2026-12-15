import { CheckCircle2, MessageSquareText } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, CardSkeleton, EmptyState } from '../../../components/ui';
import type { ContactBookEntryDto } from './types';

interface WorkspaceContactBookTabProps {
  entries: ContactBookEntryDto[] | undefined;
  isLoading: boolean;
  intlLocale: string;
  acknowledgingEntryId: string | undefined;
  onAcknowledge: (entryId: string) => void;
}

export function WorkspaceContactBookTab({
  entries,
  isLoading,
  intlLocale,
  acknowledgingEntryId,
  onAcknowledge,
}: WorkspaceContactBookTabProps) {
  const { t } = useTranslation();

  if (isLoading) {
    return <CardSkeleton rows={3} />;
  }

  if ((entries?.length ?? 0) === 0) {
    return (
      <EmptyState
        icon={<MessageSquareText className="h-5 w-5" />}
        title={t('studentWorkspace.noContactBookTitle')}
        description={t('studentWorkspace.noContactBookDesc')}
      />
    );
  }

  return (
    <div className="space-y-3">
      {entries!.map((entry) => (
        <Card key={entry.id} padding="md" className="space-y-2.5">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="flex flex-wrap items-center gap-2">
              <Badge
                tone={
                  entry.category === 'Praise'
                    ? 'success'
                    : entry.category === 'Warning'
                      ? 'warning'
                      : 'info'
                }
              >
                {t(`studentWorkspace.contactCategory.${entry.category}`, {
                  defaultValue: entry.category,
                })}
              </Badge>
              <span className="text-ds-xs text-fg-secondary">
                {entry.authorName} · {new Date(entry.createdAt).toLocaleString(intlLocale)}
              </span>
            </div>

            {entry.parentAcknowledgedAt ? (
              <Badge tone="success" icon={<CheckCircle2 className="h-3 w-3" />}>
                {t('studentWorkspace.acknowledgedAt', {
                  date: new Date(entry.parentAcknowledgedAt).toLocaleDateString(intlLocale),
                })}
              </Badge>
            ) : (
              <Button
                variant="secondary"
                size="sm"
                loading={acknowledgingEntryId === entry.id}
                leftIcon={<CheckCircle2 className="h-3.5 w-3.5" />}
                onClick={() => onAcknowledge(entry.id)}
              >
                {t('studentWorkspace.acknowledgeButton')}
              </Button>
            )}
          </div>
          <p className="text-ds-sm text-fg whitespace-pre-wrap break-words">{entry.content}</p>
        </Card>
      ))}
    </div>
  );
}
