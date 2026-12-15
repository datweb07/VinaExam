import { Download, Table2 } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, CardSkeleton, EmptyState } from '../../../components/ui';
import type { ClassGradebookDto } from './types';

interface WorkspaceGradebookTabProps {
  gradebook: ClassGradebookDto | undefined;
  isLoading: boolean;
  onExportCsv: () => void;
}

export function WorkspaceGradebookTab({ gradebook, isLoading, onExportCsv }: WorkspaceGradebookTabProps) {
  const { t } = useTranslation();

  if (isLoading) {
    return <CardSkeleton rows={4} />;
  }

  if (!gradebook) {
    return <EmptyState title={t('common.noData')} />;
  }

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap gap-2 text-ds-xs text-fg-secondary">
          <Badge tone="neutral">
            {t('workspace.attendanceCol')}: {gradebook.weights.attendanceWeight}%
          </Badge>
          <Badge tone="neutral">
            {t('workspace.assignmentCol')}: {gradebook.weights.assignmentWeight}%
          </Badge>
          <Badge tone="neutral">
            {t('workspace.examCol')}: {gradebook.weights.examWeight}%
          </Badge>
          <Badge tone="neutral">
            {t('workspace.progressCol')}: {gradebook.weights.progressWeight}%
          </Badge>
        </div>
        <Button
          variant="secondary"
          size="sm"
          leftIcon={<Download className="h-3.5 w-3.5" />}
          onClick={onExportCsv}
        >
          {t('workspace.gradebookExport')}
        </Button>
      </div>

      {gradebook.rows.length === 0 ? (
        <EmptyState icon={<Table2 className="h-5 w-5" />} title={t('common.noData')} />
      ) : (
        <div className="overflow-x-auto rounded-card border border-border bg-bg">
          <table className="w-full text-left text-ds-sm">
            <thead className="bg-surface border-b border-border text-ds-xs font-medium text-fg-secondary">
              <tr>
                <th className="px-4 py-2.5">{t('lms.studentLabel')}</th>
                <th className="px-4 py-2.5 text-right">{t('workspace.attendanceCol')}</th>
                <th className="px-4 py-2.5 text-right">{t('workspace.assignmentCol')}</th>
                <th className="px-4 py-2.5 text-right">{t('workspace.examCol')}</th>
                <th className="px-4 py-2.5 text-right">{t('workspace.progressCol')}</th>
                <th className="px-4 py-2.5 text-right">{t('workspace.finalCol')}</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border-subtle tabular-nums">
              {gradebook.rows.map((r) => (
                <tr key={r.studentId} className="hover:bg-surface">
                  <td className="px-4 py-2.5">
                    <div className="font-medium text-fg">{r.studentName}</div>
                    <div className="text-ds-xs text-fg-secondary">{r.studentEmail}</div>
                  </td>
                  <td className="px-4 py-2.5 text-right">{r.attendanceScore10}</td>
                  <td className="px-4 py-2.5 text-right">{r.assignmentScore10}</td>
                  <td className="px-4 py-2.5 text-right">{r.examScore10}</td>
                  <td className="px-4 py-2.5 text-right">{r.progressScore10}</td>
                  <td className="px-4 py-2.5 text-right font-semibold text-fg">{r.finalScore10}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
