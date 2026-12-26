import { useQuery } from '@tanstack/react-query';
import { useEffect, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, Input } from '../../../components/ui';
import { isoDate, QueryView, useAction } from '../../../features/center/shared';
import { api } from '../../../lib/api';

export const RECORD_FIELDS = ['studentCode', 'dateOfBirth', 'phone', 'school', 'grade', 'guardianName', 'guardianPhone', 'emergencyContactName', 'emergencyContactPhone'] as const;
export type RecordField = (typeof RECORD_FIELDS)[number];
type StudentRecord = Record<RecordField, string | null>;

const MAX_LENGTH: Record<RecordField, number> = {
  studentCode: 40, dateOfBirth: 10, phone: 20, school: 200, grade: 40, guardianName: 200, guardianPhone: 20, emergencyContactName: 200, emergencyContactPhone: 20,
};

export function StudentRecordForm({ studentId, readOnly }: { studentId: string; readOnly?: boolean }) {
  const { t } = useTranslation();
  const [form, setForm] = useState<StudentRecord | null>(null);
  const query = useQuery({
    queryKey: ['student-record', studentId],
    queryFn: async () => (await api.get<StudentRecord>(`/users/${studentId}/student-record`)).data,
  });
  useEffect(() => {
    if (query.data) setForm(query.data);
  }, [query.data]);
  const save = useAction(
    () => api.put(`/users/${studentId}/student-record`, Object.fromEntries(RECORD_FIELDS.map((f) => [f, form?.[f]?.trim() || null]))),
    { refresh: [['student-record', studentId]], success: t('center.saved') }
  );
  return (
    <QueryView query={query}>
      {() => form && (
        <form className="space-y-4" onSubmit={(e: FormEvent) => { e.preventDefault(); save.mutate(); }}>
          <p className="text-ds-xs text-fg-secondary">{t('center.record.hint')}</p>
          <div className="grid gap-3 sm:grid-cols-2">
            {RECORD_FIELDS.map((field) => (
              <Input
                key={field}
                type={field === 'dateOfBirth' ? 'date' : field.endsWith('hone') ? 'tel' : 'text'}
                max={field === 'dateOfBirth' ? isoDate(new Date()) : undefined}
                label={t(`center.record.${field}`)}
                maxLength={field === 'dateOfBirth' ? undefined : MAX_LENGTH[field]}
                disabled={readOnly}
                value={form[field] ?? ''}
                onChange={(e) => setForm({ ...form, [field]: e.target.value })}
              />
            ))}
          </div>
          {!readOnly && <div className="flex justify-end"><Button type="submit" size="sm" loading={save.isPending}>{t('common.save')}</Button></div>}
        </form>
      )}
    </QueryView>
  );
}
