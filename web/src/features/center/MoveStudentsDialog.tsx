import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Checkbox, Dialog, Input, Select } from '../../components/ui';
import { api } from '../../lib/api';
import type { ClassGroupDto } from '../../lib/types';
import { useAction } from './shared';

interface Props {
  classId: string;
  classes: ClassGroupDto[];
  students: Array<{ id: string; studentName: string }>;
  onClose: () => void;
}

/** Moves some or all students to another class. All of them is a merge, some of them is a split. */
export function MoveStudentsDialog({ classId, classes, students, onClose }: Props) {
  const { t } = useTranslation();
  const [target, setTarget] = useState('');
  const [reason, setReason] = useState('');
  const [chosen, setChosen] = useState<string[]>([]);
  const options = classes.filter((c) => c.id !== classId && c.isActive);
  const free = (c: ClassGroupDto) => Math.max(0, c.maxStudents - c.activeStudentCount);
  const picked = options.find((c) => c.id === target);
  const isOverFull = Boolean(picked && chosen.length > free(picked));
  const move = useAction(
    () => api.post(`/classes/${classId}/move-students`, { targetClassGroupId: target, enrollmentIds: chosen, reason: reason.trim() }),
    { refresh: [['class-enrollments'], ['classes']], success: t('moveStudents.done', { count: chosen.length }), onDone: onClose }
  );
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={t('moveStudents.title')} size="md">
      <form className="space-y-4" onSubmit={(e: FormEvent) => { e.preventDefault(); move.mutate(); }}>
        <p className="text-ds-sm text-fg-secondary">{t('moveStudents.hint')}</p>
        <Select label={t('moveStudents.target')} value={target} onValueChange={setTarget} placeholder={t('moveStudents.choose')}
          options={options.map((c) => ({ value: c.id, label: `${c.code} - ${c.name} (${t('moveStudents.free', { count: free(c) })})` }))} />
        <fieldset className="space-y-2">
          <legend className="text-ds-sm font-medium text-fg">{t('moveStudents.students')}</legend>
          <Checkbox label={t('moveStudents.all', { count: students.length })} checked={chosen.length === students.length} onCheckedChange={(on) => setChosen(on === true ? students.map((s) => s.id) : [])} />
          <div className="max-h-56 space-y-2 overflow-y-auto rounded-control border border-border p-3">
            {students.map((s) => (
              <Checkbox key={s.id} label={s.studentName} checked={chosen.includes(s.id)} onCheckedChange={(on) => setChosen((all) => (on === true ? [...all, s.id] : all.filter((id) => id !== s.id)))} />
            ))}
          </div>
        </fieldset>
        {isOverFull && <p role="alert" className="text-ds-sm text-danger">{t('moveStudents.full', { count: free(picked!) })}</p>}
        <Input label={t('moveStudents.reason')} maxLength={300} required value={reason} onChange={(e) => setReason(e.target.value)} />
        <div className="flex justify-end gap-2">
          <Button type="button" variant="secondary" onClick={onClose}>{t('common.cancel')}</Button>
          <Button type="submit" loading={move.isPending} disabled={!target || chosen.length === 0 || isOverFull || !reason.trim()}>{t('moveStudents.action', { count: chosen.length })}</Button>
        </div>
      </form>
    </Dialog>
  );
}
