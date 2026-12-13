import { useMutation, useQueryClient } from '@tanstack/react-query';
import { CalendarOff, Trash2 } from 'lucide-react';
import { FormEvent, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, CardHeader, CardSkeleton, Checkbox, EmptyState, Input, useToast } from '../../../components/ui';
import { api, extractErrorMessage } from '../../../lib/api';
import type { TenantHolidayDto } from '../../../lib/types';
import { todayIsoDate } from './useAdminClassesData';

interface HolidaysPanelProps {
  holidays: TenantHolidayDto[];
  isLoading: boolean;
}

export function HolidaysPanel({ holidays, isLoading }: HolidaysPanelProps) {
  const { t } = useTranslation();
  const { toast } = useToast();
  const queryClient = useQueryClient();

  const [holidayDate, setHolidayDate] = useState(todayIsoDate);
  const [holidayName, setHolidayName] = useState('');
  const [holidayRecurring, setHolidayRecurring] = useState(false);

  const addMutation = useMutation({
    mutationFn: async () => {
      await api.post('/holidays', {
        date: holidayDate,
        name: holidayName.trim(),
        isRecurringAnnual: holidayRecurring,
      });
    },
    onSuccess: () => {
      setHolidayName('');
      toast({ tone: 'success', title: t('lms.ops.holidayAdded') });
      void queryClient.invalidateQueries({ queryKey: ['tenant-holidays'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  const deleteMutation = useMutation({
    mutationFn: async (id: string) => {
      await api.delete(`/holidays/${id}`);
    },
    onSuccess: () => {
      toast({ tone: 'info', title: t('lms.ops.holidayDeleted') });
      void queryClient.invalidateQueries({ queryKey: ['tenant-holidays'] });
    },
    onError: (err) =>
      toast({ tone: 'danger', title: t('common.somethingWentWrong'), description: extractErrorMessage(err) }),
  });

  return (
    <div className="grid gap-6 lg:grid-cols-5">
      <Card className="lg:col-span-2">
        <CardHeader title={t('phase23.addHoliday')} description={t('lms.ops.holidayAutoSkipHint')} />
        <form
          onSubmit={(e: FormEvent) => {
            e.preventDefault();
            if (holidayName.trim()) addMutation.mutate();
          }}
          className="mt-4 space-y-3"
        >
          <Input
            label={t('phase23.holidayDate')}
            type="date"
            required
            value={holidayDate}
            onChange={(e) => setHolidayDate(e.target.value)}
          />
          <Input
            label={t('phase23.holidayName')}
            required
            value={holidayName}
            onChange={(e) => setHolidayName(e.target.value)}
          />
          <Checkbox
            checked={holidayRecurring}
            onCheckedChange={(checked) => setHolidayRecurring(Boolean(checked))}
            label={t('phase23.recurringAnnual')}
          />
          <div className="pt-1">
            <Button type="submit" loading={addMutation.isPending} disabled={!holidayName.trim()}>
              {t('phase23.addHoliday')}
            </Button>
          </div>
        </form>
      </Card>

      <Card className="lg:col-span-3">
        <CardHeader title={`${t('phase23.holidaysTitle')} (${holidays.length})`} />
        <div className="mt-4">
          {isLoading ? (
            <CardSkeleton rows={3} />
          ) : holidays.length === 0 ? (
            <EmptyState icon={<CalendarOff className="h-5 w-5" />} title={t('phase23.noHolidays')} />
          ) : (
            <div className="divide-y divide-border-subtle">
              {holidays.map((h) => (
                <div key={h.id} className="flex items-center justify-between gap-3 py-2.5 first:pt-0 last:pb-0">
                  <div className="min-w-0">
                    <div className="flex flex-wrap items-center gap-2">
                      <span className="font-mono text-ds-sm font-semibold text-fg">{h.date}</span>
                      <span className="text-ds-sm text-fg">{h.name}</span>
                      {h.isRecurringAnnual && <Badge tone="info">{t('phase23.recurringAnnual')}</Badge>}
                    </div>
                  </div>
                  <Button
                    size="sm"
                    variant="text"
                    className="text-danger hover:bg-danger-bg"
                    leftIcon={<Trash2 className="h-3.5 w-3.5" />}
                    onClick={() => deleteMutation.mutate(h.id)}
                    loading={deleteMutation.isPending}
                  >
                    {t('common.delete')}
                  </Button>
                </div>
              ))}
            </div>
          )}
        </div>
      </Card>
    </div>
  );
}
