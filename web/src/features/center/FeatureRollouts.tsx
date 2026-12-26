import { useQuery } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, Dialog, Input, Switch } from '../../components/ui';
import { api } from '../../lib/api';
import { QueryView, useAction } from './shared';

interface Rollout { featureKey: string; percent: number; isOff: boolean }
interface Feature { key: string; nameVi: string; nameEn: string }

/** Opens a feature to a share of centers, or switches it off for everyone. */
export function FeatureRollouts({ features }: { features: Feature[] }) {
  const { t, i18n } = useTranslation();
  const [editing, setEditing] = useState<Feature | null>(null);
  const query = useQuery({ queryKey: ['feature-rollouts'], queryFn: async () => (await api.get<Rollout[]>('/platform/plans/feature-rollouts')).data });
  const nameOf = (f: Feature) => (i18n.language === 'en' ? f.nameEn : f.nameVi);
  return (
    <Card className="space-y-4">
      <div>
        <h2 className="text-ds-lg font-semibold text-fg">{t('rollout.title')}</h2>
        <p className="mt-1 text-ds-sm text-fg-secondary">{t('rollout.hint')}</p>
      </div>
      <QueryView query={query}>
        {(rollouts) => (
          <>
            <ul className="divide-y divide-border-subtle">
              {features.filter((f) => !f.key.endsWith('.core')).map((f) => {
                const r = rollouts.find((x) => x.featureKey === f.key);
                return (
                  <li key={f.key} className="flex flex-wrap items-center justify-between gap-2 py-2.5">
                    <span className="min-w-0">
                      <span className="block text-ds-sm font-medium text-fg">{nameOf(f)}</span>
                      <span className="break-all font-mono text-ds-xs text-fg-secondary">{f.key}</span>
                    </span>
                    <span className="flex items-center gap-2">
                      {r?.isOff ? <Badge tone="danger">{t('rollout.off')}</Badge> : r ? <Badge tone="info">{t('rollout.percent', { count: r.percent })}</Badge> : <span className="text-ds-xs text-fg-secondary">{t('rollout.byPlan')}</span>}
                      <Button size="sm" variant="secondary" onClick={() => setEditing(f)}>{t('rollout.change')}</Button>
                    </span>
                  </li>
                );
              })}
            </ul>
            {editing && <RolloutDialog name={nameOf(editing)} featureKey={editing.key} current={rollouts.find((x) => x.featureKey === editing.key)} onClose={() => setEditing(null)} />}
          </>
        )}
      </QueryView>
    </Card>
  );
}

function RolloutDialog({ name, featureKey, current, onClose }: { name: string; featureKey: string; current?: Rollout; onClose: () => void }) {
  const { t } = useTranslation();
  const [percent, setPercent] = useState(String(current?.percent ?? 0));
  const [isOff, setIsOff] = useState(current?.isOff ?? false);
  const [reason, setReason] = useState('');
  const save = useAction(() => api.put(`/platform/plans/feature-rollouts/${featureKey}`, { percent: Number(percent), isOff, reason: reason.trim() }), {
    refresh: [['feature-rollouts']], success: t('rollout.saved'), onDone: onClose,
  });
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={name} size="sm">
      <form className="space-y-4" onSubmit={(e: FormEvent) => { e.preventDefault(); save.mutate(); }}>
        <Input type="number" min={0} max={100} required label={t('rollout.percentLabel')} value={percent} onChange={(e) => setPercent(e.target.value)} />
        <p className="text-ds-xs text-fg-secondary">{t('rollout.percentHint')}</p>
        <Switch checked={isOff} onCheckedChange={setIsOff} label={t('rollout.offLabel')} />
        <Input label={t('rollout.reason')} required maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} />
        <div className="flex justify-end gap-2">
          <Button type="button" variant="secondary" onClick={onClose}>{t('common.cancel')}</Button>
          <Button type="submit" variant={isOff ? 'danger' : 'primary'} loading={save.isPending} disabled={!reason.trim()}>{t('common.save')}</Button>
        </div>
      </form>
    </Dialog>
  );
}
