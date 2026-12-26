import { Lock, Plus, Save, Unlock } from 'lucide-react';
import { useMemo, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Card, ConfirmDialog, EmptyState, Input } from '../../components/ui';
import { api } from '../../lib/api';
import { useAuth } from '../../lib/auth';
import { cn } from '../../lib/cn';
import type { ClassGradebookDto } from '../../lib/types';
import { useAction, useFormat } from '../center/shared';
import { columnKey, parseCell, toGrid, type GradeColumn, type GradeRecord } from './gradeCells';

interface Props {
  classId: string;
  students: Array<{ studentId: string; studentName: string }>;
  grades: GradeRecord[];
  options: ClassGradebookDto['options'];
  categories: NonNullable<ClassGradebookDto['categories']>;
}

/** Type grades straight into a table. Give it `key={classId}` so drafts never leak into another class. */
export function GradeGrid({ classId, students, grades, options, categories }: Props) {
  const { t } = useTranslation();
  const { user } = useAuth();
  const { dateTime } = useFormat();
  const [added, setAdded] = useState<GradeColumn[]>([]);
  const [drafts, setDrafts] = useState<Record<string, string>>({});
  const [isConfirming, setIsConfirming] = useState(false);
  const [drop, setDrop] = useState({ assignments: String(options.dropLowestAssignments), progress: String(options.dropLowestProgress) });
  const grid = useMemo(() => toGrid(grades), [grades]);
  const columns = [...grid.columns, ...added.filter((a) => !grid.columns.some((c) => c.key === a.key))];
  const isLocked = Boolean(options.lockedAt);
  const refresh = [['class-progress-grades', classId], ['class-gradebook', classId]];

  const saved = (cellKey: string) => {
    const g = grid.cells.get(cellKey);
    return g ? (g.isExempt ? 'M' : String(g.score)) : '';
  };
  const changes = Object.entries(drafts).filter(([key, text]) => text.trim() !== saved(key));
  const parsed = changes.map(([cellKey, text]) => {
    const split = cellKey.indexOf('|');
    const column = columns.find((c) => c.key === cellKey.slice(split + 1))!;
    return { cellKey, studentId: cellKey.slice(0, split), column, value: parseCell(text, column.maxScore) };
  });
  const invalid = new Set(parsed.filter((p) => p.value.kind === 'invalid').map((p) => p.cellKey));

  const save = useAction(
    () => api.put(`/classes/${classId}/grades/cells`, {
      cells: parsed.map(({ cellKey, studentId, column, value }) => ({
        gradeId: grid.cells.get(cellKey)?.id ?? null,
        studentId,
        title: column.title,
        maxScore: column.maxScore,
        weight: column.weight,
        score: value.kind === 'score' ? value.score : null,
        isExempt: value.kind === 'exempt',
      })),
    }),
    { refresh, success: t('grades.saved'), onDone: () => setDrafts({}) }
  );
  const setLock = useAction(() => api.put(`/classes/${classId}/gradebook/lock`, { isLocked: !isLocked }), {
    refresh, success: t(isLocked ? 'grades.unlocked' : 'grades.locked'), onDone: () => setIsConfirming(false),
  });
  const saveDrop = useAction(
    () => api.put(`/classes/${classId}/gradebook/options`, { dropLowestAssignments: Number(drop.assignments), dropLowestProgress: Number(drop.progress) }),
    { refresh, success: t('grades.optionsSaved') }
  );
  const setGroup = useAction(
    (x: { title: string; categoryId: string | null }) => api.put(`/classes/${classId}/gradebook/columns`, x),
    { refresh, success: t('grades.groupSaved') }
  );
  const isDropChanged = Number(drop.assignments) !== options.dropLowestAssignments || Number(drop.progress) !== options.dropLowestProgress;

  return (
    <div className="space-y-6">
      <Card className="space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <p className="max-w-2xl text-ds-sm text-fg-secondary">{isLocked ? t('grades.lockedAt', { time: dateTime(options.lockedAt!) }) : t('grades.lockHint')}</p>
          {(!isLocked || user?.role === 'Admin') && (
            <Button size="sm" variant="secondary" leftIcon={isLocked ? <Unlock className="h-4 w-4" /> : <Lock className="h-4 w-4" />} onClick={() => setIsConfirming(true)}>
              {t(isLocked ? 'grades.unlock' : 'grades.lock')}
            </Button>
          )}
        </div>
        <form className="grid items-end gap-3 sm:grid-cols-[1fr_1fr_auto]" onSubmit={(e: FormEvent) => { e.preventDefault(); saveDrop.mutate(); }}>
          <Input type="number" min={0} max={10} disabled={isLocked} label={t('grades.dropAssignments')} value={drop.assignments} onChange={(e) => setDrop({ ...drop, assignments: e.target.value })} />
          <Input type="number" min={0} max={10} disabled={isLocked} label={t('grades.dropProgress')} value={drop.progress} onChange={(e) => setDrop({ ...drop, progress: e.target.value })} />
          <Button type="submit" variant="secondary" disabled={isLocked || !isDropChanged} loading={saveDrop.isPending}>{t('common.save')}</Button>
        </form>
      </Card>

      {!isLocked && <AddColumn onAdd={(c) => setAdded((all) => (all.some((x) => x.key === c.key) ? all : [...all, c]))} />}

      {students.length === 0 || columns.length === 0 ? (
        <EmptyState title={t(students.length === 0 ? 'grades.noStudents' : 'grades.noColumns')} />
      ) : (
        <Card padding="none">
          <div className="flex flex-wrap items-center justify-between gap-3 border-b border-border px-4 py-3">
            <p className="text-ds-xs text-fg-secondary">
              {t('grades.howTo')}
              {grid.repeated > 0 && <span className="block text-warning">{t('grades.repeated', { count: grid.repeated })}</span>}
              {invalid.size > 0 && <span role="alert" className="block text-danger">{t('grades.invalid', { count: invalid.size })}</span>}
            </p>
            <div className="flex gap-2">
              {changes.length > 0 && <Button size="sm" variant="text" onClick={() => setDrafts({})}>{t('grades.discard')}</Button>}
              <Button size="sm" leftIcon={<Save className="h-4 w-4" />} disabled={isLocked || changes.length === 0 || invalid.size > 0} loading={save.isPending} onClick={() => save.mutate()}>
                {t('grades.save', { count: changes.length })}
              </Button>
            </div>
          </div>
          <div className="overflow-x-auto">
            <table className="w-full text-left text-ds-sm">
              <thead className="border-b border-border bg-surface text-ds-xs text-fg-secondary">
                <tr>
                  <th scope="col" className="sticky left-0 bg-surface px-4 py-2.5 font-medium">{t('grades.student')}</th>
                  {columns.map((c) => (
                    <th key={c.key} scope="col" className="min-w-[7rem] px-2 py-2.5 font-medium">
                      <span className="block break-words text-fg">{c.title}</span>
                      {t('grades.columnInfo', { max: c.maxScore, weight: c.weight })}
                      {categories.length > 0 && grid.columns.includes(c) && (
                        <select
                          aria-label={t('grades.columnGroup', { title: c.title })}
                          disabled={isLocked || setGroup.isPending}
                          value={c.categoryId ?? ''}
                          onChange={(e) => setGroup.mutate({ title: c.title, categoryId: e.target.value || null })}
                          className="mt-1 block h-8 w-full max-w-[9rem] rounded-control border border-border bg-bg px-1.5 text-ds-xs text-fg disabled:bg-surface disabled:text-fg-secondary"
                        >
                          <option value="">{t('grades.defaultGroup')}</option>
                          {categories.map((g) => <option key={g.id} value={g.id}>{g.name}</option>)}
                        </select>
                      )}
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody className="divide-y divide-border-subtle">
                {students.map((s) => (
                  <tr key={s.studentId}>
                    <th scope="row" className="sticky left-0 max-w-[10rem] break-words bg-bg px-4 py-2 font-medium text-fg">{s.studentName}</th>
                    {columns.map((c) => {
                      const cellKey = `${s.studentId}|${c.key}`;
                      const isChanged = drafts[cellKey] !== undefined && drafts[cellKey].trim() !== saved(cellKey);
                      return (
                        <td key={c.key} className="px-2 py-1.5">
                          <input
                            inputMode="decimal"
                            disabled={isLocked}
                            aria-label={t('grades.cell', { student: s.studentName, title: c.title })}
                            aria-invalid={invalid.has(cellKey)}
                            value={drafts[cellKey] ?? saved(cellKey)}
                            onChange={(e) => setDrafts((d) => ({ ...d, [cellKey]: e.target.value }))}
                            className={cn(
                              'h-9 w-20 rounded-control border bg-bg px-2 text-right tabular-nums text-fg disabled:bg-surface disabled:text-fg-secondary',
                              invalid.has(cellKey) ? 'border-danger' : isChanged ? 'border-accent' : 'border-border'
                            )}
                          />
                        </td>
                      );
                    })}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Card>
      )}

      <ConfirmDialog
        open={isConfirming}
        onOpenChange={setIsConfirming}
        title={t(isLocked ? 'grades.unlockTitle' : 'grades.lockTitle')}
        description={t(isLocked ? 'grades.unlockText' : 'grades.lockText')}
        confirmLabel={t(isLocked ? 'grades.unlock' : 'grades.lock')}
        cancelLabel={t('common.cancel')}
        loading={setLock.isPending}
        onConfirm={() => setLock.mutate()}
      />
    </div>
  );
}

function AddColumn({ onAdd }: { onAdd: (column: GradeColumn) => void }) {
  const { t } = useTranslation();
  const [title, setTitle] = useState('');
  const [maxScore, setMaxScore] = useState('10');
  const [weight, setWeight] = useState('1');
  const isValid = title.trim() !== '' && Number(maxScore) > 0 && Number(weight) > 0;
  return (
    <form
      className="grid items-end gap-3 sm:grid-cols-[2fr_1fr_1fr_auto]"
      onSubmit={(e: FormEvent) => {
        e.preventDefault();
        if (!isValid) return;
        const column = { title: title.trim(), maxScore: Number(maxScore), weight: Number(weight) };
        onAdd({ ...column, key: columnKey(column) });
        setTitle('');
      }}
    >
      <Input label={t('grades.columnTitle')} maxLength={200} value={title} onChange={(e) => setTitle(e.target.value)} />
      <Input label={t('grades.maxScore')} type="number" min={0.5} max={1000} step={0.5} value={maxScore} onChange={(e) => setMaxScore(e.target.value)} />
      <Input label={t('grades.weight')} type="number" min={0.1} max={100} step={0.1} value={weight} onChange={(e) => setWeight(e.target.value)} />
      <Button type="submit" variant="secondary" disabled={!isValid} leftIcon={<Plus className="h-4 w-4" />}>{t('grades.addColumn')}</Button>
    </form>
  );
}
