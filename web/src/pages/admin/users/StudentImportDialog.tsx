import { Upload } from 'lucide-react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Dialog, Select } from '../../../components/ui';
import { useAction } from '../../../features/center/shared';
import { api } from '../../../lib/api';
import { parseCsv, parseDate } from '../../../lib/csv';
import { RECORD_FIELDS } from './StudentRecordForm';

const FIELDS = ['email', 'fullName', ...RECORD_FIELDS] as const;
type Field = (typeof FIELDS)[number];
type Mapping = Partial<Record<Field, number>>;
interface ImportResult { created: number; updated: number; invalid: number; applied: boolean; rows: Array<{ row: number; email: string; action: 'create' | 'update'; error?: string | null }> }

const SKIP = '-1';
const MAX_ROWS = 1000;
/** Column names centers commonly use, compared without accents or spaces. */
const HINTS: Record<Field, string[]> = {
  email: ['email', 'thudientu'],
  fullName: ['hovaten', 'hoten', 'tenhocsinh', 'fullname', 'name', 'ten'],
  studentCode: ['mahocsinh', 'mahocvien', 'mahs', 'studentcode', 'code'],
  dateOfBirth: ['ngaysinh', 'dateofbirth', 'dob', 'birthday'],
  phone: ['sodienthoai', 'dienthoai', 'sdt', 'phone'],
  school: ['truong', 'truonghoc', 'school'],
  grade: ['khoi', 'khoilop', 'lop', 'grade'],
  guardianName: ['phuhuynh', 'tenphuhuynh', 'nguoigiamho', 'guardianname', 'parentname'],
  guardianPhone: ['sdtphuhuynh', 'dienthoaiphuhuynh', 'guardianphone', 'parentphone'],
  emergencyContactName: ['lienhekhancap', 'nguoilienhekhancap', 'emergencycontactname', 'emergencycontact'],
  emergencyContactPhone: ['sdtkhancap', 'dienthoaikhancap', 'emergencycontactphone', 'emergencyphone'],
};
const normalize = (s: string) => s.normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/gi, 'd').toLowerCase().replace(/[^a-z0-9]/g, '');

export function StudentImportDialog({ onClose }: { onClose: () => void }) {
  const { t } = useTranslation();
  const [table, setTable] = useState<string[][] | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const [mapping, setMapping] = useState<Mapping>({});
  const [result, setResult] = useState<ImportResult | null>(null);

  const headers = table?.[0] ?? [];
  const rows = table?.slice(1) ?? [];

  async function read(file: File | undefined) {
    if (!file) return;
    const parsed = parseCsv(await file.text());
    setResult(null);
    if (parsed.length < 2) return setProblem(t('center.import.emptyFile'));
    if (parsed.length - 1 > MAX_ROWS) return setProblem(t('center.import.tooMany', { count: MAX_ROWS }));
    setProblem(null);
    setTable(parsed);
    const names = parsed[0].map(normalize);
    setMapping(Object.fromEntries(FIELDS.map((f) => [f, HINTS[f].map((h) => names.indexOf(h)).find((i) => i >= 0)])));
  }

  const send = useAction(
    async (dryRun: boolean) => {
      const cell = (row: string[], f: Field) => (mapping[f] === undefined ? null : row[mapping[f]] || null);
      return (await api.post<ImportResult>('/student-records/import', {
        dryRun,
        rows: rows.map((row) => ({
          email: cell(row, 'email') ?? '',
          fullName: cell(row, 'fullName') ?? '',
          fields: Object.fromEntries(RECORD_FIELDS.map((f) => [f, f === 'dateOfBirth' ? parseDate(cell(row, f) ?? '') : cell(row, f)])),
        })),
      })).data;
    },
    { refresh: [['admin-users']], onDone: setResult }
  );

  // A date that cannot be read is reported here, because it would otherwise be sent as an empty field.
  const badDates = mapping.dateOfBirth === undefined ? [] : rows.flatMap((r, i) => (r[mapping.dateOfBirth!] && !parseDate(r[mapping.dateOfBirth!]) ? [i + 1] : []));
  const isMapped = mapping.email !== undefined && mapping.fullName !== undefined;
  const wrong = result?.rows.filter((r) => r.error) ?? [];
  const isReady = result !== null && !result.applied && result.invalid === 0 && badDates.length === 0;

  return (
    <Dialog
      open
      size="lg"
      onOpenChange={(open) => !open && onClose()}
      title={t('center.import.title')}
      description={t('center.import.hint')}
      footer={
        <>
          <Button variant="secondary" onClick={onClose}>{t('common.close')}</Button>
          {table && !result?.applied && (
            <>
              <Button variant="secondary" loading={send.isPending} disabled={!isMapped} onClick={() => send.mutate(true)}>{t('center.import.check')}</Button>
              <Button loading={send.isPending} disabled={!isReady} onClick={() => send.mutate(false)}>{t('center.import.apply')}</Button>
            </>
          )}
        </>
      }
    >
      <div className="max-h-[60vh] space-y-4 overflow-y-auto pr-1">
        <label className="flex cursor-pointer items-center justify-center gap-2 rounded-card border border-dashed border-border-strong px-4 py-5 text-ds-sm text-fg focus-within:ring-2 focus-within:ring-accent">
          <Upload className="h-4 w-4" aria-hidden="true" />
          {table ? t('center.import.fileReady', { count: rows.length }) : t('center.import.choose')}
          <input type="file" accept=".csv,text/csv" className="sr-only" onChange={(e) => { void read(e.target.files?.[0]); e.target.value = ''; }} />
        </label>
        {problem && <p role="alert" className="text-ds-sm text-danger">{problem}</p>}

        {table && !result?.applied && (
          <div className="grid gap-3 sm:grid-cols-2">
            {FIELDS.map((f) => (
              <Select
                key={f}
                label={t(f === 'email' || f === 'fullName' ? `center.import.${f}` : `center.record.${f}`)}
                required={f === 'email' || f === 'fullName'}
                value={String(mapping[f] ?? SKIP)}
                onValueChange={(v) => { setMapping({ ...mapping, [f]: v === SKIP ? undefined : Number(v) }); setResult(null); }}
                options={[{ value: SKIP, label: t('center.import.skip') }, ...headers.map((h, i) => ({ value: String(i), label: h || t('center.import.column', { number: i + 1 }) }))]}
              />
            ))}
          </div>
        )}

        {badDates.length > 0 && <p role="alert" className="text-ds-sm text-danger">{t('center.import.badDates', { rows: badDates.slice(0, 20).join(', ') })}</p>}

        {result && (
          <div className="space-y-2" aria-live="polite">
            <p className="text-ds-sm font-medium text-fg">
              {t(result.applied ? 'center.import.done' : 'center.import.preview', { created: result.created, updated: result.updated, invalid: result.invalid })}
            </p>
            {wrong.length > 0 && (
              <ul className="divide-y divide-border-subtle rounded-control border border-border">
                {wrong.slice(0, 100).map((r) => (
                  <li key={r.row} className="flex flex-wrap items-center gap-2 px-3 py-2 text-ds-sm">
                    <Badge tone="danger">{t('center.import.row', { number: r.row })}</Badge>
                    <span className="min-w-0 truncate text-fg">{r.email || '–'}</span>
                    <span className="text-fg-secondary">{t(`center.import.error.${r.error}`)}</span>
                  </li>
                ))}
              </ul>
            )}
          </div>
        )}
      </div>
    </Dialog>
  );
}
