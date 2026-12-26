import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Printer, RefreshCw, RotateCcw, Trash2 } from 'lucide-react';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Badge,
  Button,
  CardSkeleton,
  Checkbox,
  Dialog,
  ErrorState,
  IconButton,
  Input,
  Select,
  useToast,
} from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { api, extractErrorMessage } from '../../../lib/api';
import type {
  ClassGroupDto,
  ExamAccommodationDto,
  ExamAssignmentDto,
  GeneratedExamPaperDto,
} from '../../../lib/types';
import { MathText } from '../../../components/math/MathText';
import { useAction } from '../../../features/center/shared';
import { saveBlob } from '../../../lib/files';

interface ExamOperationsDialogsProps {
  accomExamId: string | null;
  onCloseAccom: () => void;
  previewExamId: string | null;
  onClosePreview: () => void;
  assignExamId: string | null;
  onCloseAssign: () => void;
  classes: ClassGroupDto[];
}

export function ExamOperationsDialogs({
  accomExamId,
  onCloseAccom,
  previewExamId,
  onClosePreview,
  assignExamId,
  onCloseAssign,
  classes,
}: ExamOperationsDialogsProps) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const isVi = locale === 'vi';
  const { toast } = useToast();
  const queryClient = useQueryClient();

  // Accommodations state
  const [accomStudentId, setAccomStudentId] = useState('');
  const [accomMinutes, setAccomMinutes] = useState(15);
  const [accomAttempts, setAccomAttempts] = useState(0);
  const [accomReason, setAccomReason] = useState('');

  // Preview state
  const [previewSeed, setPreviewSeed] = useState<number | undefined>(undefined);
  const [versions, setVersions] = useState('2');
  const printPaper = useAction(async () => {
    const response = await api.get<Blob>(`/exams/${previewExamId}/print.pdf`, { params: { versions, seed: previewSeed || 1 }, responseType: 'blob' });
    saveBlob(response.data, `exam-${versions}-versions.pdf`);
  });

  // Assignments state
  const [selectedClassIds, setSelectedClassIds] = useState<string[]>([]);

  useEffect(() => {
    if (previewExamId) {
      setPreviewSeed(undefined);
    }
  }, [previewExamId]);

  const accommodationsQuery = useQuery({
    queryKey: ['exam-accommodations', accomExamId],
    queryFn: async () => (await api.get<ExamAccommodationDto[]>(`/exams/${accomExamId}/accommodations`)).data,
    enabled: Boolean(accomExamId),
  });

  const upsertAccomMutation = useMutation({
    mutationFn: async () => {
      if (!accomExamId || !accomStudentId.trim()) return;
      await api.put(`/exams/${accomExamId}/accommodations`, {
        studentId: accomStudentId.trim(),
        extraMinutes: accomMinutes,
        extraAttempts: accomAttempts,
        reason: accomReason.trim() || null,
      });
    },
    onSuccess: () => {
      setAccomStudentId('');
      setAccomReason('');
      void queryClient.invalidateQueries({ queryKey: ['exam-accommodations', accomExamId] });
      toast({ tone: 'success', title: t('common.save') });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteAccomMutation = useMutation({
    mutationFn: async (studentId: string) => {
      if (!accomExamId) return;
      await api.delete(`/exams/${accomExamId}/accommodations/${studentId}`);
    },
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['exam-accommodations', accomExamId] }),
  });

  const previewQuery = useQuery({
    queryKey: ['exam-preview', previewExamId, previewSeed],
    queryFn: async () => {
      const qs = previewSeed !== undefined ? `?seed=${previewSeed}` : '';
      return (await api.get<GeneratedExamPaperDto>(`/exams/${previewExamId}/preview${qs}`)).data;
    },
    enabled: Boolean(previewExamId),
  });

  const assignmentsQuery = useQuery({
    queryKey: ['exam-assignments', assignExamId],
    queryFn: async () => {
      const data = (await api.get<ExamAssignmentDto[]>(`/exams/${assignExamId}/assignments`)).data;
      setSelectedClassIds(data.filter((a) => a.classGroupId).map((a) => a.classGroupId!));
      return data;
    },
    enabled: Boolean(assignExamId),
  });

  const saveAssignmentsMutation = useMutation({
    mutationFn: async () => {
      if (!assignExamId) return;
      await api.put(`/exams/${assignExamId}/assignments`, {
        classGroupIds: selectedClassIds,
        studentIds: [],
        notifyNewStudents: true,
      });
    },
    onSuccess: () => {
      toast({ tone: 'success', title: t('phase21.assignmentsSaved') });
      onCloseAssign();
      void queryClient.invalidateQueries({ queryKey: ['teacher-exams'] });
    },
    onError: (err) => toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  return (
    <>
      {/* Accommodations Dialog */}
      <Dialog
        open={Boolean(accomExamId)}
        onOpenChange={(open) => !open && onCloseAccom()}
        title={t('exams.teacher.accommodations')}
        size="md"
      >
        <div className="space-y-4">
          <form
            onSubmit={(e) => {
              e.preventDefault();
              upsertAccomMutation.mutate();
            }}
            className="space-y-3 rounded-control border border-border bg-surface/50 p-3.5"
          >
            <div className="flex flex-wrap items-center justify-between gap-2 pb-1 border-b border-border-subtle">
              <span className="text-ds-xs font-medium text-fg-secondary">
                {isVi ? 'Thiết lập nhanh' : 'Quick preset'}
              </span>
              <Button
                type="button"
                variant="secondary"
                size="sm"
                leftIcon={<RotateCcw className="h-3.5 w-3.5" />}
                onClick={() => {
                  setAccomMinutes(0);
                  setAccomAttempts(1);
                  setAccomReason('Makeup exam for absent student');
                }}
              >
                {isVi ? 'Thi bù (+1 lượt)' : 'Makeup Attempt (+1 attempt)'}
              </Button>
            </div>
            <Input
              label={`${t('lms.studentLabel')} (UUID)`}
              required
              value={accomStudentId}
              onChange={(e) => setAccomStudentId(e.target.value)}
            />
            <div className="grid grid-cols-2 gap-3">
              <Input
                label={t('exams.teacher.extraMinutes')}
                type="number"
                min={0}
                value={accomMinutes}
                onChange={(e) => setAccomMinutes(Number(e.target.value))}
              />
              <Input
                label={t('exams.teacher.extraAttempts')}
                type="number"
                min={0}
                value={accomAttempts}
                onChange={(e) => setAccomAttempts(Number(e.target.value))}
              />
            </div>
            <Input
              label={t('billing.reason')}
              value={accomReason}
              onChange={(e) => setAccomReason(e.target.value)}
            />
            <Button type="submit" size="sm" loading={upsertAccomMutation.isPending}>
              {t('common.save')}
            </Button>
          </form>

          {(accommodationsQuery.data?.length ?? 0) === 0 ? (
            <p className="text-ds-sm text-fg-secondary">{t('common.noData')}</p>
          ) : (
            <div className="divide-y divide-border-subtle rounded-control border border-border">
              {accommodationsQuery.data?.map((a) => (
                <div key={a.id} className="flex items-center justify-between gap-3 px-3.5 py-2.5 text-ds-sm">
                  <div>
                    <div className="font-medium text-fg">{a.studentName}</div>
                    <div className="text-ds-xs text-fg-secondary">
                      +{a.extraMinutes} min · +{a.extraAttempts} attempts{a.reason ? ` · ${a.reason}` : ''}
                    </div>
                  </div>
                  <IconButton
                    aria-label={t('common.delete')}
                    size="sm"
                    variant="danger"
                    onClick={() => deleteAccomMutation.mutate(a.studentId)}
                  >
                    <Trash2 className="h-4 w-4" />
                  </IconButton>
                </div>
              ))}
            </div>
          )}
        </div>
      </Dialog>

      {/* Preview Paper Dialog */}
      <Dialog
        open={Boolean(previewExamId)}
        onOpenChange={(open) => !open && onClosePreview()}
        title={t('exams.teacher.previewTitle')}
        description={
          previewQuery.data
            ? t('exams.teacher.previewSeed', { seed: previewQuery.data.seed })
            : undefined
        }
        size="lg"
        footer={
          <>
            <Select
              aria-label={t('exams.print.versions')}
              value={versions}
              onValueChange={setVersions}
              options={['1', '2', '3', '4', '6', '8'].map((value) => ({ value, label: `${t('exams.print.versions')}: ${value}` }))}
            />
            <Button variant="secondary" loading={printPaper.isPending} leftIcon={<Printer className="h-4 w-4" />} onClick={() => printPaper.mutate()}>
              {t('exams.print.action')}
            </Button>
            <Button
              variant="secondary"
              leftIcon={<RefreshCw className="h-4 w-4" />}
              onClick={() => setPreviewSeed(Math.floor(Math.random() * 1_000_000))}
            >
              {t('exams.teacher.regenerate')}
            </Button>
            <Button onClick={onClosePreview}>{t('common.close')}</Button>
          </>
        }
      >
        {previewQuery.isLoading ? (
          <CardSkeleton rows={4} />
        ) : previewQuery.isError ? (
          <ErrorState
            title={t('common.somethingWentWrong')}
            description={extractErrorMessage(previewQuery.error)}
          />
        ) : previewQuery.data ? (
          <div className="space-y-3">
            <p className="text-ds-xs text-fg-secondary">{t('exams.print.hint')}</p>
            {previewQuery.data.questions.map((q) => (
              <div key={q.questionId} className="rounded-control border border-border p-3.5 space-y-2">
                <div className="flex justify-between gap-2 text-ds-sm font-medium text-fg">
                  <span>
                    {t('exams.take.questionNumber', { number: q.order })}. <MathText>{q.content}</MathText>
                  </span>
                  <Badge tone="neutral">{t('exams.take.points', { points: q.points })}</Badge>
                </div>
                <ul className="space-y-1 pl-4 text-ds-xs text-fg-secondary list-disc">
                  {q.options.map((o) => (
                    <li key={o.optionId}><MathText>{o.content}</MathText></li>
                  ))}
                </ul>
              </div>
            ))}
          </div>
        ) : null}
      </Dialog>

      {/* Multi-class Assignments Dialog */}
      <Dialog
        open={Boolean(assignExamId)}
        onOpenChange={(open) => {
          if (!open) onCloseAssign();
        }}
        title={t('phase21.assignmentsTitle')}
        size="md"
        footer={
          <>
            <Button variant="secondary" onClick={onCloseAssign}>
              {t('common.cancel')}
            </Button>
            <Button
              loading={saveAssignmentsMutation.isPending}
              onClick={() => saveAssignmentsMutation.mutate()}
            >
              {t('common.save')}
            </Button>
          </>
        }
      >
        {assignmentsQuery.isLoading ? (
          <CardSkeleton rows={3} />
        ) : (
          <div className="space-y-2 max-h-72 overflow-y-auto">
            {classes.map((cls) => {
              const checked = selectedClassIds.includes(cls.id);
              return (
                <div key={cls.id} className="rounded-control border border-border p-2.5">
                  <Checkbox
                    checked={checked}
                    onCheckedChange={(next) =>
                      setSelectedClassIds((prev) =>
                        next ? [...prev, cls.id] : prev.filter((id) => id !== cls.id)
                      )
                    }
                    label={`${cls.name} (${cls.code})`}
                  />
                </div>
              );
            })}
          </div>
        )}
      </Dialog>
    </>
  );
}
