import { useMutation, useQuery } from '@tanstack/react-query';
import { MapPin, Phone } from 'lucide-react';
import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useParams } from 'react-router-dom';
import { Button, Card, CardSkeleton, Checkbox, EmptyState, Input, Select, Textarea } from '../../components/ui';
import { useFormat } from '../../features/center/shared';
import { useLocale } from '../../i18n/useLocale';
import { api, extractErrorMessage } from '../../lib/api';

const DAYS = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
interface PublicPage {
  centerName: string; logoUrl?: string | null; introduction?: string | null; address?: string | null; phone?: string | null;
  courses: Array<{
    id: string; name: string; description?: string | null; totalSessions: number; tuitionFee?: number | null;
    classes: Array<{ name: string; startDate: string; endDate?: string | null; teacherName?: string | null; seatsLeft: number; slots: Array<{ day: string; startTime: string; endTime: string; location?: string | null }> }>;
  }>;
}

export function AdmissionPage() {
  const { slug = '' } = useParams();
  const { t } = useTranslation();
  const { locale, to, switchLocale } = useLocale();
  const { money, date, intl } = useFormat();
  const query = useQuery({
    queryKey: ['public-admission', slug],
    queryFn: async () => (await api.get<PublicPage>(`/public/admission/${encodeURIComponent(slug)}`)).data,
    retry: false,
  });
  const dayName = (day: string) => new Date(Date.UTC(2024, 0, 7 + DAYS.indexOf(day))).toLocaleDateString(intl, { weekday: 'long', timeZone: 'UTC' });

  if (query.isLoading) return <main className="mx-auto max-w-5xl p-6"><CardSkeleton rows={6} /></main>;
  if (query.isError || !query.data) {
    return (
      <main className="mx-auto max-w-xl p-6 pt-24">
        <EmptyState title={t('center.admission.closed')} description={t('center.admission.closedHint')} action={<Link className="text-accent underline" to={to('/')}>{t('common.back')}</Link>} />
      </main>
    );
  }
  const page = query.data;
  return (
    <div className="min-h-screen bg-bg text-fg">
      <header className="border-b border-border-subtle">
        <div className="mx-auto flex max-w-5xl items-center justify-between gap-4 px-4 py-4 sm:px-6">
          <div className="flex min-w-0 items-center gap-3">
            {page.logoUrl && <img src={page.logoUrl} alt="" className="h-10 w-10 rounded-control object-contain" />}
            <span className="truncate text-ds-base font-semibold">{page.centerName}</span>
          </div>
          <Button size="sm" variant="secondary" onClick={() => switchLocale(locale === 'vi' ? 'en' : 'vi')}>{locale === 'vi' ? 'English' : 'Tiếng Việt'}</Button>
        </div>
      </header>
      <main className="mx-auto grid max-w-5xl gap-8 px-4 py-8 sm:px-6 lg:grid-cols-[1fr_340px]">
        <div className="min-w-0 space-y-8">
          <section className="space-y-3">
            <h1 className="text-ds-2xl font-bold">{t('center.admission.heading', { name: page.centerName })}</h1>
            {page.introduction && <p className="whitespace-pre-wrap text-ds-base text-fg-secondary">{page.introduction}</p>}
            <div className="flex flex-wrap gap-x-6 gap-y-2 text-ds-sm">
              {page.address && <span className="inline-flex items-center gap-2"><MapPin className="h-4 w-4 text-fg-secondary" aria-hidden="true" />{page.address}</span>}
              {page.phone && <a href={`tel:${page.phone.replace(/[^0-9+]/g, '')}`} className="inline-flex items-center gap-2 underline"><Phone className="h-4 w-4 text-fg-secondary" aria-hidden="true" />{page.phone}</a>}
            </div>
          </section>
          {page.courses.length === 0 ? <EmptyState title={t('center.admission.noCourses')} /> : page.courses.map((course) => (
            <section key={course.id} className="space-y-3">
              <div className="flex flex-wrap items-baseline justify-between gap-2">
                <h2 className="text-ds-lg font-semibold">{course.name}</h2>
                <p className="text-ds-sm tabular-nums text-fg-secondary">
                  {t('center.admission.sessions', { count: course.totalSessions })}{course.tuitionFee != null && ` · ${money(course.tuitionFee)}`}
                </p>
              </div>
              {course.description && <p className="text-ds-sm text-fg-secondary">{course.description}</p>}
              {course.classes.length === 0 ? <p className="text-ds-sm text-fg-secondary">{t('center.admission.noClasses')}</p> : (
                <ul className="grid gap-3 sm:grid-cols-2">
                  {course.classes.map((c) => (
                    <li key={`${c.name}-${c.startDate}`}>
                      <Card className="h-full space-y-1.5 text-ds-sm">
                        <h3 className="font-semibold">{c.name}</h3>
                        <p className="text-fg-secondary">{date(c.startDate)}{c.endDate && ` – ${date(c.endDate)}`}</p>
                        {c.teacherName && <p>{t('center.admission.teacher')}: {c.teacherName}</p>}
                        {c.slots.map((s) => <p key={`${s.day}-${s.startTime}`} className="tabular-nums">{dayName(s.day)}, {s.startTime}–{s.endTime}{s.location && ` · ${s.location}`}</p>)}
                        <p className={c.seatsLeft > 0 ? 'text-success' : 'text-danger'}>{c.seatsLeft > 0 ? t('center.admission.seats', { count: c.seatsLeft }) : t('center.admission.full')}</p>
                      </Card>
                    </li>
                  ))}
                </ul>
              )}
            </section>
          ))}
        </div>
        <aside className="lg:sticky lg:top-6 lg:self-start"><LeadForm slug={slug} courses={page.courses} /></aside>
      </main>
    </div>
  );
}

function LeadForm({ slug, courses }: { slug: string; courses: PublicPage['courses'] }) {
  const { t } = useTranslation();
  const { to } = useLocale();
  const [form, setForm] = useState({ fullName: '', phone: '', email: '', courseId: 'none', message: '', agreeToContact: false, website: '' });
  const send = useMutation({
    mutationFn: () => api.post(`/public/admission/${encodeURIComponent(slug)}/leads`, {
      ...form,
      email: form.email.trim() || null,
      message: form.message.trim() || null,
      courseId: form.courseId === 'none' ? null : form.courseId,
    }),
  });
  if (send.isSuccess) return <Card><h2 className="text-ds-base font-semibold text-fg">{t('center.admission.thanks')}</h2><p className="mt-1 text-ds-sm text-fg-secondary" role="status">{t('center.admission.thanksHint')}</p></Card>;
  return (
    <Card>
      <form className="space-y-4" onSubmit={(e: FormEvent) => { e.preventDefault(); send.mutate(); }}>
        <h2 className="text-ds-base font-semibold text-fg">{t('center.admission.formTitle')}</h2>
        <Input label={t('center.admission.fullName')} required autoComplete="name" maxLength={200} value={form.fullName} onChange={(e) => setForm({ ...form, fullName: e.target.value })} />
        <Input label={t('center.admission.phone')} required type="tel" autoComplete="tel" pattern="[0-9+()\-. ]{8,20}" title={t('center.admission.phoneHint')} value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} />
        <Input label="Email" type="email" autoComplete="email" maxLength={256} value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} />
        <Select label={t('center.admission.course')} value={form.courseId} onValueChange={(courseId) => setForm({ ...form, courseId })} options={[{ value: 'none', label: t('center.admission.anyCourse') }, ...courses.map((c) => ({ value: c.id, label: c.name }))]} />
        <Textarea label={t('center.admission.message')} maxLength={1000} value={form.message} onChange={(e) => setForm({ ...form, message: e.target.value })} />
        {/* Hidden from people; a filled value marks the sender as a bot. */}
        <input type="text" name="website" tabIndex={-1} autoComplete="off" aria-hidden="true" className="absolute h-0 w-0 opacity-0" value={form.website} onChange={(e) => setForm({ ...form, website: e.target.value })} />
        <Checkbox checked={form.agreeToContact} onCheckedChange={(agreeToContact) => setForm({ ...form, agreeToContact })} label={t('center.admission.agree')} />
        <Link to={to('/privacy')} className="block text-ds-xs text-fg-secondary underline">{t('center.admission.privacy')}</Link>
        {send.isError && <p role="alert" className="text-ds-sm text-danger">{extractErrorMessage(send.error)}</p>}
        <Button type="submit" className="w-full" loading={send.isPending} disabled={!form.agreeToContact}>{t('center.admission.submit')}</Button>
      </form>
    </Card>
  );
}
