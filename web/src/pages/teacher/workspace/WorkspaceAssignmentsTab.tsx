import { FileText, Plus, Send } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  Card,
  CardSkeleton,
  Checkbox,
  Dialog,
  EmptyState,
  Input,
  Textarea,
} from '../../../components/ui';
import type { AssignmentDto, CreateAssignmentInput, SubmitAssignmentInput } from './types';

interface WorkspaceAssignmentsTabProps {
  assignments: AssignmentDto[] | undefined;
  isLoading: boolean;
  isStaff: boolean;
  intlLocale: string;
  isCreating: boolean;
  isSubmittingWork: boolean;
  onCreateAssignment: (input: CreateAssignmentInput, onSuccess: () => void) => void;
  onSubmitAssignment: (input: SubmitAssignmentInput, onSuccess: () => void) => void;
}

export function WorkspaceAssignmentsTab({
  assignments,
  isLoading,
  isStaff,
  intlLocale,
  isCreating,
  isSubmittingWork,
  onCreateAssignment,
  onSubmitAssignment,
}: WorkspaceAssignmentsTabProps) {
  const { t } = useTranslation();

  const [asgOpen, setAsgOpen] = useState(false);
  const [asgTitle, setAsgTitle] = useState('');
  const [asgDesc, setAsgDesc] = useState('');
  const [asgDueAt, setAsgDueAt] = useState(() => {
    const d = new Date();
    d.setDate(d.getDate() + 7);
    return d.toISOString().slice(0, 16);
  });
  const [asgMaxScore, setAsgMaxScore] = useState(10);
  const [asgAllowLate, setAsgAllowLate] = useState(true);

  const [submitTarget, setSubmitTarget] = useState<AssignmentDto | null>(null);
  const [subText, setSubText] = useState('');

  return (
    <div className="space-y-4">
      {isStaff && (
        <div className="flex justify-end">
          <Button size="sm" leftIcon={<Plus className="h-4 w-4" />} onClick={() => setAsgOpen(true)}>
            {t('workspace.newAssignment')}
          </Button>
        </div>
      )}

      {isLoading ? (
        <CardSkeleton rows={3} />
      ) : (assignments?.length ?? 0) === 0 ? (
        <EmptyState icon={<FileText className="h-5 w-5" />} title={t('common.noData')} />
      ) : (
        <div className="space-y-3">
          {assignments!.map((asg) => (
            <Card key={asg.id} padding="md" className="flex flex-wrap items-start justify-between gap-3">
              <div>
                <h3 className="text-ds-base font-semibold text-fg">{asg.title}</h3>
                {asg.description && <p className="mt-1 text-ds-sm text-fg-secondary">{asg.description}</p>}
                <div className="mt-2 flex flex-wrap gap-3 text-ds-xs text-fg-secondary">
                  <span>
                    {t('workspace.dueAt')}: {new Date(asg.dueAt).toLocaleString(intlLocale)}
                  </span>
                  <span>Max: {asg.maxScore}</span>
                  <span>
                    {t('workspace.submissions')}: {asg.submissionCount}
                  </span>
                </div>
              </div>
              <div className="flex items-center gap-2">
                {!isStaff && asg.myStatus && (
                  <Badge
                    tone={
                      asg.myStatus === 'Graded'
                        ? 'success'
                        : asg.myStatus === 'Late'
                          ? 'warning'
                          : 'neutral'
                    }
                  >
                    {asg.myStatus}
                    {asg.myScore !== null && asg.myScore !== undefined ? ` (${asg.myScore}/${asg.maxScore})` : ''}
                  </Badge>
                )}
                {!isStaff && asg.myStatus === 'NotSubmitted' && (
                  <Button size="sm" leftIcon={<Send className="h-3.5 w-3.5" />} onClick={() => setSubmitTarget(asg)}>
                    {t('workspace.submitWork')}
                  </Button>
                )}
              </div>
            </Card>
          ))}
        </div>
      )}

      {/* New Assignment Dialog */}
      <Dialog open={asgOpen} onOpenChange={setAsgOpen} title={t('workspace.newAssignment')} size="md">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            onCreateAssignment(
              {
                title: asgTitle,
                description: asgDesc,
                dueAt: asgDueAt,
                maxScore: asgMaxScore,
                allowLateSubmission: asgAllowLate,
              },
              () => {
                setAsgOpen(false);
                setAsgTitle('');
                setAsgDesc('');
              },
            );
          }}
          className="space-y-4"
        >
          <Input label={t('lms.name')} required value={asgTitle} onChange={(e) => setAsgTitle(e.target.value)} />
          <Textarea
            label={t('exams.teacher.description')}
            value={asgDesc}
            onChange={(e) => setAsgDesc(e.target.value)}
          />
          <div className="grid grid-cols-2 gap-3">
            <Input
              label={t('workspace.dueAt')}
              type="datetime-local"
              required
              value={asgDueAt}
              onChange={(e) => setAsgDueAt(e.target.value)}
            />
            <Input
              label={t('lms.gradeMaxScore')}
              type="number"
              min={1}
              value={asgMaxScore}
              onChange={(e) => setAsgMaxScore(Number(e.target.value))}
            />
          </div>
          <Checkbox checked={asgAllowLate} onCheckedChange={setAsgAllowLate} label={t('workspace.allowLate')} />
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setAsgOpen(false)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={isCreating}>
              {t('common.save')}
            </Button>
          </div>
        </form>
      </Dialog>

      {/* Submit Assignment Dialog (Student) */}
      <Dialog
        open={Boolean(submitTarget)}
        onOpenChange={(open) => !open && setSubmitTarget(null)}
        title={submitTarget?.title ?? t('workspace.submitWork')}
        size="md"
      >
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (!submitTarget) return;
            onSubmitAssignment(
              { assignmentId: submitTarget.id, textContent: subText },
              () => {
                setSubmitTarget(null);
                setSubText('');
              },
            );
          }}
          className="space-y-4"
        >
          <Textarea
            label={t('workspace.submissionText')}
            required
            rows={5}
            value={subText}
            onChange={(e) => setSubText(e.target.value)}
          />
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setSubmitTarget(null)}>
              {t('common.cancel')}
            </Button>
            <Button type="submit" loading={isSubmittingWork}>
              {t('workspace.submitWork')}
            </Button>
          </div>
        </form>
      </Dialog>
    </div>
  );
}
