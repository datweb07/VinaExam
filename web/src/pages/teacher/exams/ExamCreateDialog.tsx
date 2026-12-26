import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Plus, Trash2 } from 'lucide-react';
import { FormEvent, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  Button,
  Checkbox,
  Dialog,
  IconButton,
  Input,
  Select,
  Textarea,
  useToast,
} from '../../../components/ui';
import { api, extractErrorMessage } from '../../../lib/api';
import { cn } from '../../../lib/cn';
import type {
  AttemptScoringMethod,
  ClassGroupDto,
  Difficulty,
  ResultVisibilityPolicy,
  SubjectDto,
} from '../../../lib/types';
import { FixedQuestionsEditor, SectionSelect, SectionsEditor } from './ExamStructureEditor';
import type { ExamSectionDraft, FixedQuestionDraft, MatrixRuleDraft } from './types';

interface ExamCreateDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  subjects: SubjectDto[];
  classes: ClassGroupDto[];
}

export function ExamCreateDialog({ open, onOpenChange, subjects, classes }: ExamCreateDialogProps) {
  const { t, i18n } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();
  const isVi = i18n.language.startsWith('vi');

  const [subjectId, setSubjectId] = useState('');
  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [durationMinutes, setDurationMinutes] = useState(30);
  const [passScore, setPassScore] = useState(5);
  const [startsAt, setStartsAt] = useState('');
  const [endsAt, setEndsAt] = useState('');
  const [maxAttempts, setMaxAttempts] = useState(1);
  const [wrongPenalty, setWrongPenalty] = useState(0);
  const [resultPolicy, setResultPolicy] = useState<ResultVisibilityPolicy>('Immediate');
  const [showCorrectAnswers, setShowCorrectAnswers] = useState(true);
  const [accessCode, setAccessCode] = useState('');
  const [assignedClassId, setAssignedClassId] = useState('');
  const [shuffleQuestions, setShuffleQuestions] = useState(true);
  const [shuffleOptions, setShuffleOptions] = useState(true);
  const [lateEntryMinutes, setLateEntryMinutes] = useState('');
  const [cooldownMinutes, setCooldownMinutes] = useState(0);
  const [scoringMethod, setScoringMethod] = useState<AttemptScoringMethod>('Highest');
  const [isTemplate, setIsTemplate] = useState(false);
  const [requireScreenProctoring, setRequireScreenProctoring] = useState(false);
  const [rules, setRules] = useState<MatrixRuleDraft[]>([]);
  const [sections, setSections] = useState<ExamSectionDraft[]>([]);
  const [fixedQuestions, setFixedQuestions] = useState<FixedQuestionDraft[]>([]);
  const [formError, setFormError] = useState<string | null>(null);

  useEffect(() => {
    if (!open) return;
    const sub = subjects[0];
    setSubjectId(sub?.id ?? '');
    setTitle('');
    setDescription('');
    setDurationMinutes(30);
    setPassScore(5);
    setShuffleQuestions(true);
    setShuffleOptions(true);
    setRequireScreenProctoring(false);
    setRules(
      sub?.topics[0]
        ? [{ topicId: sub.topics[0].id, difficulty: 'Easy', questionCount: 5, pointsPerQuestion: 2 }]
        : []
    );
    setSections([]);
    setFixedQuestions([]);
    setFormError(null);
  }, [open, subjects]);

  const activeFormSubject = subjects.find((s) => s.id === subjectId) ?? subjects[0];

  const createExamMutation = useMutation({
    mutationFn: async () => {
      if (!activeFormSubject) throw new Error('Subject is required.');
      await api.post('/exams', {
        subjectId: activeFormSubject.id,
        title: title.trim(),
        description: description.trim() || null,
        durationMinutes,
        startsAt: startsAt ? new Date(startsAt).toISOString() : null,
        endsAt: endsAt ? new Date(endsAt).toISOString() : null,
        passScore,
        shuffleQuestions,
        shuffleOptions,
        matrixRules: rules,
        sections: sections.map((s) => ({ title: s.title.trim(), instructions: s.instructions.trim() || null })),
        fixedQuestions: fixedQuestions.map(({ questionId, points, sectionOrder }) => ({ questionId, points, sectionOrder })),
        maxAttempts,
        wrongAnswerPenaltyRatio: wrongPenalty,
        resultPolicy,
        showCorrectAnswers,
        accessCode: accessCode.trim() || null,
        assignedClassGroupId: assignedClassId || null,
        lateEntryMinutes: lateEntryMinutes ? Number(lateEntryMinutes) : null,
        cooldownMinutes,
        scoringMethod,
        isTemplate,
        requireScreenProctoring,
      });
    },
    onSuccess: () => {
      onOpenChange(false);
      toast({ tone: 'success', title: t('exams.teacher.createdSuccess') });
      void queryClient.invalidateQueries({ queryKey: ['teacher-exams'] });
    },
    onError: (err) => setFormError(extractErrorMessage(err)),
  });

  function handleCreateSubmit(e: FormEvent) {
    e.preventDefault();
    setFormError(null);
    createExamMutation.mutate();
  }

  // With parts, everything belongs to one of them; without parts, nothing does.
  function changeSections(next: ExamSectionDraft[]) {
    const place = <T extends { sectionOrder?: number | null }>(x: T): T => ({ ...x, sectionOrder: x.sectionOrder ?? 0 });
    setSections(next);
    setRules((all) => all.map(place));
    setFixedQuestions((all) => all.map(place));
  }

  function removeSection(index: number) {
    const left = sections.length - 1;
    const place = <T extends { sectionOrder?: number | null }>(x: T): T => {
      const order = x.sectionOrder ?? 0;
      return { ...x, sectionOrder: left === 0 ? null : order > index ? order - 1 : Math.min(order, left - 1) };
    };
    setSections(sections.filter((_, i) => i !== index));
    setRules((all) => all.map(place));
    setFixedQuestions((all) => all.map(place));
  }

  const totalDraftQuestions = fixedQuestions.length + rules.reduce((s, r) => s + r.questionCount, 0);
  const totalDraftPoints = fixedQuestions.reduce((s, q) => s + q.points, 0) + rules.reduce((s, r) => s + r.questionCount * r.pointsPerQuestion, 0);

  return (
    <Dialog
      open={open}
      onOpenChange={onOpenChange}
      title={t('exams.teacher.createExam')}
      size="lg"
    >
      <form onSubmit={handleCreateSubmit} className="space-y-4">
        <div className="grid gap-3 sm:grid-cols-2">
          <Select
            label={t('exams.teacher.subject')}
            value={activeFormSubject?.id ?? ''}
            onValueChange={(v) => {
              setSubjectId(v);
              const nextSub = subjects.find((s) => s.id === v);
              setSections([]);
              setFixedQuestions([]);
              setRules(
                nextSub?.topics[0]
                  ? [{ topicId: nextSub.topics[0].id, difficulty: 'Easy', questionCount: 5, pointsPerQuestion: 2 }]
                  : []
              );
            }}
            options={subjects.map((s) => ({ value: s.id, label: `${s.code} - ${s.name}` }))}
          />
          <Input
            label={t('exams.teacher.examTitle')}
            required
            placeholder={t('exams.teacher.examTitlePlaceholder')}
            value={title}
            onChange={(e) => setTitle(e.target.value)}
          />
        </div>

        <Textarea
          label={t('exams.teacher.description')}
          rows={2}
          value={description}
          onChange={(e) => setDescription(e.target.value)}
        />

        <div className="grid gap-3 sm:grid-cols-2">
          <Input
            label={t('exams.teacher.duration')}
            type="number"
            min={1}
            required
            value={durationMinutes}
            onChange={(e) => setDurationMinutes(Number(e.target.value))}
          />
          <Input
            label={t('exams.teacher.passScore')}
            type="number"
            min={0}
            step="0.5"
            required
            value={passScore}
            onChange={(e) => setPassScore(Number(e.target.value))}
          />
          <Input
            label={t('lms.startsAt')}
            type="datetime-local"
            value={startsAt}
            onChange={(e) => setStartsAt(e.target.value)}
          />
          <Input
            label={t('lms.endsAt')}
            type="datetime-local"
            value={endsAt}
            onChange={(e) => setEndsAt(e.target.value)}
          />
          <Input
            label={t('exams.teacher.maxAttempts')}
            type="number"
            min={0}
            value={maxAttempts}
            onChange={(e) => setMaxAttempts(Number(e.target.value))}
          />
          <Input
            label={t('exams.teacher.wrongPenalty')}
            type="number"
            min={0}
            max={1}
            step="0.05"
            value={wrongPenalty}
            onChange={(e) => setWrongPenalty(Number(e.target.value))}
          />
          <Select
            label={t('exams.teacher.resultPolicyLabel')}
            value={resultPolicy}
            onValueChange={(v) => setResultPolicy(v as ResultVisibilityPolicy)}
            options={[
              { value: 'Immediate', label: t('resultPolicy.Immediate') },
              { value: 'AfterExamCloses', label: t('resultPolicy.AfterExamCloses') },
              { value: 'Hidden', label: t('resultPolicy.Hidden') },
            ]}
          />
          <Input
            label={t('exams.teacher.accessCode')}
            value={accessCode}
            onChange={(e) => setAccessCode(e.target.value)}
          />
          <Select
            label={t('exams.teacher.assignedClass')}
            value={assignedClassId}
            onValueChange={setAssignedClassId}
            placeholder="-"
            options={classes.map((c) => ({ value: c.id, label: `${c.code} - ${c.name}` }))}
          />
        </div>

        <div className="flex flex-wrap gap-6">
          <Checkbox
            checked={shuffleQuestions}
            onCheckedChange={setShuffleQuestions}
            label={t('exams.teacher.shuffleQuestions')}
          />
          <Checkbox
            checked={shuffleOptions}
            onCheckedChange={setShuffleOptions}
            label={t('exams.teacher.shuffleOptions')}
          />
          <Checkbox
            checked={showCorrectAnswers}
            onCheckedChange={setShowCorrectAnswers}
            label={t('exams.teacher.showCorrectAnswers')}
          />
          <Checkbox
            checked={isTemplate}
            onCheckedChange={setIsTemplate}
            label={t('phase21.isTemplate')}
          />
          <Checkbox
            checked={requireScreenProctoring}
            onCheckedChange={setRequireScreenProctoring}
            label={
              isVi
                ? 'Yêu cầu học viên chia sẻ màn hình 1 lần trước khi thi (chụp toàn màn hình khi bất thường)'
                : 'Require 1-time pre-exam screen proctoring (captures full screen on anomalies)'
            }
          />
        </div>

        <div className="grid gap-3 sm:grid-cols-3">
          <Input
            label={t('phase21.lateEntryMinutes')}
            type="number"
            min={1}
            value={lateEntryMinutes}
            onChange={(e) => setLateEntryMinutes(e.target.value)}
          />
          <Input
            label={t('phase21.cooldownMinutes')}
            type="number"
            min={0}
            value={cooldownMinutes}
            onChange={(e) => setCooldownMinutes(Number(e.target.value))}
          />
          <Select
            label={t('phase21.scoringMethod')}
            value={scoringMethod}
            onValueChange={(v) => setScoringMethod(v as AttemptScoringMethod)}
            options={[
              { value: 'Highest', label: t('phase21.scoringHighest') },
              { value: 'Latest', label: t('phase21.scoringLatest') },
              { value: 'Average', label: t('phase21.scoringAverage') },
            ]}
          />
        </div>

        <SectionsEditor sections={sections} onChange={changeSections} onRemove={removeSection} />
        <FixedQuestionsEditor subjectId={activeFormSubject?.id ?? ''} sections={sections} questions={fixedQuestions} onChange={setFixedQuestions} />

        {/* Matrix Rules */}
        <div className="space-y-2.5 pt-2 border-t border-border-subtle">
          <div className="flex items-center justify-between">
            <span className="text-ds-sm font-semibold text-fg">{t('exams.teacher.matrixRules')}</span>
            <Button
              variant="secondary"
              size="sm"
              leftIcon={<Plus className="h-3.5 w-3.5" />}
              disabled={!activeFormSubject?.topics.length}
              onClick={() => {
                const firstTopic = activeFormSubject?.topics[0]?.id;
                if (!firstTopic) return;
                setRules((prev) => [
                  ...prev,
                  { topicId: firstTopic, difficulty: 'Medium', questionCount: 2, pointsPerQuestion: 2, sectionOrder: sections.length > 0 ? 0 : null },
                ]);
              }}
            >
              {t('exams.teacher.addRule')}
            </Button>
          </div>

          <div className="space-y-2">
            {rules.map((rule, idx) => (
              <div key={idx} className={cn('grid items-end gap-2 rounded-control border border-border bg-surface/50 p-2.5', sections.length > 0 ? 'sm:grid-cols-[1fr_1.3fr_1fr_70px_80px_auto]' : 'sm:grid-cols-[1.5fr_1fr_80px_90px_auto]')}>
                <SectionSelect
                  sections={sections}
                  label={idx === 0 ? t('examParts.part') : undefined}
                  value={rule.sectionOrder}
                  onChange={(sectionOrder) => setRules((prev) => prev.map((r, i) => (i === idx ? { ...r, sectionOrder } : r)))}
                />
                <Select
                  label={idx === 0 ? t('exams.teacher.topic') : undefined}
                  value={rule.topicId}
                  onValueChange={(v) =>
                    setRules((prev) => prev.map((r, i) => (i === idx ? { ...r, topicId: v } : r)))
                  }
                  options={(activeFormSubject?.topics ?? []).map((tp) => ({ value: tp.id, label: tp.name }))}
                />
                <Select
                  label={idx === 0 ? t('exams.teacher.difficulty') : undefined}
                  value={rule.difficulty}
                  onValueChange={(v) =>
                    setRules((prev) => prev.map((r, i) => (i === idx ? { ...r, difficulty: v as Difficulty } : r)))
                  }
                  options={[
                    { value: 'Easy', label: t('difficulty.Easy') },
                    { value: 'Medium', label: t('difficulty.Medium') },
                    { value: 'Hard', label: t('difficulty.Hard') },
                  ]}
                />
                <Input
                  label={idx === 0 ? t('exams.teacher.count') : undefined}
                  type="number"
                  min={1}
                  value={rule.questionCount}
                  onChange={(e) =>
                    setRules((prev) =>
                      prev.map((r, i) => (i === idx ? { ...r, questionCount: Number(e.target.value) } : r))
                    )
                  }
                />
                <Input
                  label={idx === 0 ? t('exams.teacher.pointsPerQ') : undefined}
                  type="number"
                  min={0.5}
                  step="0.5"
                  value={rule.pointsPerQuestion}
                  onChange={(e) =>
                    setRules((prev) =>
                      prev.map((r, i) => (i === idx ? { ...r, pointsPerQuestion: Number(e.target.value) } : r))
                    )
                  }
                />
                <IconButton
                  aria-label={t('common.delete')}
                  variant="danger"
                  disabled={rules.length + fixedQuestions.length <= 1}
                  onClick={() => setRules((prev) => prev.filter((_, i) => i !== idx))}
                >
                  <Trash2 className="h-4 w-4" />
                </IconButton>
              </div>
            ))}
          </div>

          <div className="text-ds-xs font-medium text-fg-secondary">
            {t('exams.teacher.totalSummary', {
              questions: totalDraftQuestions,
              points: totalDraftPoints,
            })}
          </div>
        </div>

        {formError && (
          <div role="alert" className="rounded-control bg-danger-bg px-3.5 py-2.5 text-ds-sm text-danger">
            {formError}
          </div>
        )}

        <div className="flex justify-end gap-2 pt-2">
          <Button variant="secondary" onClick={() => onOpenChange(false)}>
            {t('common.cancel')}
          </Button>
          <Button type="submit" loading={createExamMutation.isPending}>
            {t('common.create')}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}
