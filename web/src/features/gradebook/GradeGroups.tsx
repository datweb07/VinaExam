import { Plus, Trash2 } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Button, Input } from '../../components/ui';

export interface GradeGroupDraft {
  id?: string;
  name: string;
  weight: number;
  dropLowest: number;
}

const maxGroups = 8;

/** Grade groups the center adds next to the four built-in ones, for example "Speaking" at 20%. */
export function GradeGroups({ groups, onChange, disabled }: { groups: GradeGroupDraft[]; onChange: (groups: GradeGroupDraft[]) => void; disabled: boolean }) {
  const { t } = useTranslation();
  const set = (index: number, patch: Partial<GradeGroupDraft>) => onChange(groups.map((g, i) => (i === index ? { ...g, ...patch } : g)));
  return (
    <fieldset className="space-y-3 border-t border-border-subtle pt-4" disabled={disabled}>
      <legend className="sr-only">{t('grades.groups')}</legend>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div>
          <p className="text-ds-sm font-medium text-fg">{t('grades.groups')}</p>
          <p className="text-ds-xs text-fg-secondary">{t('grades.groupsHint')}</p>
        </div>
        <Button size="sm" variant="secondary" leftIcon={<Plus className="h-4 w-4" />} disabled={disabled || groups.length >= maxGroups} onClick={() => onChange([...groups, { name: '', weight: 0, dropLowest: 0 }])}>
          {t('grades.addGroup')}
        </Button>
      </div>
      {groups.map((g, i) => (
        <div key={g.id ?? `new-${i}`} className="grid items-end gap-3 sm:grid-cols-[2fr_1fr_1fr_auto]">
          <Input label={t('grades.groupName')} required maxLength={100} value={g.name} onChange={(e) => set(i, { name: e.target.value })} />
          <Input label={t('grades.groupWeight')} type="number" min={0} max={100} value={g.weight} onChange={(e) => set(i, { weight: Number(e.target.value) })} />
          <Input label={t('grades.groupDrop')} type="number" min={0} max={10} value={g.dropLowest} onChange={(e) => set(i, { dropLowest: Number(e.target.value) })} />
          <Button variant="text" className="text-danger hover:bg-danger-bg" aria-label={t('grades.removeGroup', { name: g.name })} disabled={disabled} onClick={() => onChange(groups.filter((_, x) => x !== i))}>
            <Trash2 className="h-4 w-4" />
          </Button>
        </div>
      ))}
    </fieldset>
  );
}
