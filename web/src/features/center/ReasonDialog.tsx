import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Dialog, Textarea } from '../../components/ui';

/** Asks why before a sensitive action. The parent runs the action and closes the dialog when it succeeds. */
export function ReasonDialog({ title, description, confirmLabel, isDanger, isPending, onConfirm, onClose }: {
  title: string; description: string; confirmLabel: string; isDanger?: boolean; isPending: boolean; onConfirm: (reason: string) => void; onClose: () => void;
}) {
  const { t } = useTranslation();
  const [reason, setReason] = useState('');
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()} title={title} description={description}>
      <form className="space-y-4" onSubmit={(e: FormEvent) => { e.preventDefault(); onConfirm(reason.trim()); }}>
        <Textarea label={t('center.reason')} required rows={3} maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} />
        <div className="flex justify-end gap-2">
          <Button type="button" variant="secondary" onClick={onClose}>{t('common.cancel')}</Button>
          <Button type="submit" variant={isDanger ? 'danger' : 'primary'} loading={isPending} disabled={reason.trim().length < 5}>{confirmLabel}</Button>
        </div>
      </form>
    </Dialog>
  );
}
