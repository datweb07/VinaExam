import { useQuery } from '@tanstack/react-query';
import { ArrowDown, ArrowUp, Plus, Search, Trash2 } from 'lucide-react';
import { useDeferredValue, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Dialog, IconButton, Input, Select } from '../../../components/ui';
import { MathText } from '../../../components/math/MathText';
import { QueryView } from '../../../features/center/shared';
import { api } from '../../../lib/api';
import type { PagedResult, QuestionDto } from '../../../lib/types';
import type { ExamSectionDraft, FixedQuestionDraft } from './types';

/** Which part of the exam a question or a matrix rule belongs to. Shown only when the exam has parts. */
export function SectionSelect({ sections, value, onChange, label }: { sections: ExamSectionDraft[]; value?: number | null; onChange: (order: number) => void; label?: string }) {
  const { t } = useTranslation();
  if (sections.length === 0) return null;
  return (
    <Select
      label={label}
      aria-label={t('examParts.part')}
      value={String(value ?? 0)}
      onValueChange={(v) => onChange(Number(v))}
      options={sections.map((s, i) => ({ value: String(i), label: s.title.trim() || t('examParts.partNumber', { number: i + 1 }) }))}
    />
  );
}

export function SectionsEditor({ sections, onChange, onRemove }: { sections: ExamSectionDraft[]; onChange: (sections: ExamSectionDraft[]) => void; onRemove: (index: number) => void }) {
  const { t } = useTranslation();
  const set = (index: number, patch: Partial<ExamSectionDraft>) => onChange(sections.map((s, i) => (i === index ? { ...s, ...patch } : s)));
  return (
    <div className="space-y-2.5 border-t border-border-subtle pt-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div>
          <p className="text-ds-sm font-semibold text-fg">{t('examParts.parts')}</p>
          <p className="text-ds-xs text-fg-secondary">{t('examParts.partsHint')}</p>
        </div>
        <Button variant="secondary" size="sm" leftIcon={<Plus className="h-3.5 w-3.5" />} disabled={sections.length >= 20} onClick={() => onChange([...sections, { title: t('examParts.partNumber', { number: sections.length + 1 }), instructions: '' }])}>
          {t('examParts.addPart')}
        </Button>
      </div>
      {sections.map((s, i) => (
        <div key={i} className="grid items-end gap-2 rounded-control border border-border bg-surface/50 p-2.5 sm:grid-cols-[1fr_2fr_auto]">
          <Input label={t('examParts.title')} required maxLength={200} value={s.title} onChange={(e) => set(i, { title: e.target.value })} />
          <Input label={t('examParts.instructions')} maxLength={2000} value={s.instructions} onChange={(e) => set(i, { instructions: e.target.value })} />
          <IconButton variant="danger" aria-label={t('examParts.removePart', { title: s.title })} onClick={() => onRemove(i)}><Trash2 className="h-4 w-4" /></IconButton>
        </div>
      ))}
    </div>
  );
}

export function FixedQuestionsEditor({ subjectId, sections, questions, onChange }: { subjectId: string; sections: ExamSectionDraft[]; questions: FixedQuestionDraft[]; onChange: (questions: FixedQuestionDraft[]) => void }) {
  const { t } = useTranslation();
  const [isPicking, setIsPicking] = useState(false);
  const set = (index: number, patch: Partial<FixedQuestionDraft>) => onChange(questions.map((q, i) => (i === index ? { ...q, ...patch } : q)));
  const move = (index: number, by: number) => {
    const next = [...questions];
    [next[index], next[index + by]] = [next[index + by], next[index]];
    onChange(next);
  };
  return (
    <div className="space-y-2.5 border-t border-border-subtle pt-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div>
          <p className="text-ds-sm font-semibold text-fg">{t('examParts.fixed', { count: questions.length })}</p>
          <p className="text-ds-xs text-fg-secondary">{t('examParts.fixedHint')}</p>
        </div>
        <Button variant="secondary" size="sm" leftIcon={<Plus className="h-3.5 w-3.5" />} disabled={!subjectId} onClick={() => setIsPicking(true)}>{t('examParts.pick')}</Button>
      </div>
      <ol className="space-y-2">
        {questions.map((q, i) => (
          <li key={q.questionId} className="grid items-center gap-2 rounded-control border border-border bg-surface/50 p-2.5 sm:grid-cols-[1fr_auto]">
            <div className="line-clamp-2 min-w-0 break-words text-ds-sm text-fg"><MathText>{q.content}</MathText></div>
            <div className="flex flex-wrap items-center gap-1.5">
              <div className="w-32"><SectionSelect sections={sections} value={q.sectionOrder} onChange={(sectionOrder) => set(i, { sectionOrder })} /></div>
              <div className="w-20"><Input type="number" min={0.25} step={0.25} required aria-label={t('exams.teacher.pointsPerQ')} value={q.points} onChange={(e) => set(i, { points: Number(e.target.value) })} /></div>
              <IconButton size="sm" aria-label={t('examPhase3.moveUp')} disabled={i === 0} onClick={() => move(i, -1)}><ArrowUp className="h-4 w-4" /></IconButton>
              <IconButton size="sm" aria-label={t('examPhase3.moveDown')} disabled={i === questions.length - 1} onClick={() => move(i, 1)}><ArrowDown className="h-4 w-4" /></IconButton>
              <IconButton size="sm" variant="danger" aria-label={t('common.delete')} onClick={() => onChange(questions.filter((_, x) => x !== i))}><Trash2 className="h-4 w-4" /></IconButton>
            </div>
          </li>
        ))}
      </ol>
      {isPicking && (
        <QuestionPicker
          subjectId={subjectId}
          picked={new Set(questions.map((q) => q.questionId))}
          onPick={(q) => onChange([...questions, { questionId: q.id, content: q.content, points: 1, sectionOrder: sections.length > 0 ? 0 : null }])}
          onClose={() => setIsPicking(false)}
        />
      )}
    </div>
  );
}

function QuestionPicker({ subjectId, picked, onPick, onClose }: { subjectId: string; picked: Set<string>; onPick: (q: QuestionDto) => void; onClose: () => void }) {
  const { t } = useTranslation();
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const term = useDeferredValue(search.trim());
  const query = useQuery({
    queryKey: ['question-picker', subjectId, term, page],
    queryFn: async () => (await api.get<PagedResult<QuestionDto>>('/questions', { params: { subjectId, approvalStatus: 'Approved', search: term || undefined, page, pageSize: 10 } })).data,
  });
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={t('examParts.pick')} size="lg">
      <div className="space-y-3">
        <Input aria-label={t('common.search')} placeholder={t('common.search')} leftIcon={<Search className="h-4 w-4" />} value={search} onChange={(e) => { setSearch(e.target.value); setPage(1); }} />
        <QueryView query={query} isEmpty={(d) => d.items.length === 0} emptyTitle={t('examParts.noQuestions')} emptyDescription={t('examParts.noQuestionsHint')}>
          {(data) => (
            <>
              <ul className="divide-y divide-border-subtle rounded-control border border-border">
                {data.items.map((q) => (
                  <li key={q.id} className="flex items-center justify-between gap-3 p-3">
                    <div className="min-w-0 space-y-1">
                      <div className="line-clamp-2 break-words text-ds-sm text-fg"><MathText>{q.content}</MathText></div>
                      <div className="flex flex-wrap gap-1.5">
                        <Badge tone="neutral">{q.topicName}</Badge>
                        <Badge tone="neutral">{t(`difficulty.${q.difficulty}`)}</Badge>
                        <Badge tone="neutral">{t(`questionType.${q.type}`, { defaultValue: q.type })}</Badge>
                      </div>
                    </div>
                    <Button size="sm" variant="secondary" className="shrink-0 whitespace-nowrap" disabled={picked.has(q.id)} onClick={() => onPick(q)}>{t(picked.has(q.id) ? 'examParts.picked' : 'examParts.add')}</Button>
                  </li>
                ))}
              </ul>
              <div className="flex items-center justify-between gap-2 text-ds-xs text-fg-secondary">
                <Button size="sm" variant="text" disabled={page <= 1} onClick={() => setPage(page - 1)}>{t('examParts.previous')}</Button>
                <span className="tabular-nums">{data.page} / {Math.max(1, data.totalPages)}</span>
                <Button size="sm" variant="text" disabled={page >= data.totalPages} onClick={() => setPage(page + 1)}>{t('examParts.next')}</Button>
              </div>
            </>
          )}
        </QueryView>
        <div className="flex justify-end"><Button onClick={onClose}>{t('examParts.done')}</Button></div>
      </div>
    </Dialog>
  );
}
