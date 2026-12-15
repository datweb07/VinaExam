import { ArrowLeft, BookOpen, CalendarClock, ClipboardEdit } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Button, Card, EmptyState } from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';

interface TeacherModulePlaceholderPageProps {
  titleKey: string;
  descriptionKey: string;
  phaseLabel: string;
}

export function TeacherModulePlaceholderPage({
  titleKey,
  descriptionKey,
  phaseLabel,
}: TeacherModulePlaceholderPageProps) {
  const { t } = useTranslation();
  const { to } = useLocale();

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-ds-2xl font-semibold tracking-tight text-fg">{t(titleKey)}</h1>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t(descriptionKey)}</p>
        </div>
        <Link to={to('/teacher')}>
          <Button variant="secondary" size="sm" leftIcon={<ArrowLeft className="h-4 w-4" />}>
            {t('nav.teacher.overview')}
          </Button>
        </Link>
      </div>

      <Card>
        <EmptyState
          icon={<CalendarClock className="h-6 w-6" />}
          title={t('teacherPortal.comingSoonTitle', { phase: phaseLabel })}
          description={t('teacherPortal.comingSoonDesc')}
          action={
            <div className="flex flex-wrap items-center justify-center gap-2">
              <Link to={to('/classes/workspace')}>
                <Button variant="secondary" size="sm" leftIcon={<BookOpen className="h-4 w-4" />}>
                  {t('nav.teacher.classes')}
                </Button>
              </Link>
              <Link to={to('/teacher/grading')}>
                <Button variant="secondary" size="sm" leftIcon={<ClipboardEdit className="h-4 w-4" />}>
                  {t('nav.teacher.grading')}
                </Button>
              </Link>
            </div>
          }
        />
      </Card>
    </div>
  );
}
