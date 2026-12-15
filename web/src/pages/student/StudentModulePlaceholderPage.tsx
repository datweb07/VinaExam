import { ArrowRight, Compass } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Breadcrumb, Button, Card, EmptyState } from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';

export type StudentPlaceholderKey =
  | 'schedule'
  | 'assignments'
  | 'materials'
  | 'results'
  | 'practice'
  | 'certificates'
  | 'notifications';

export function StudentModulePlaceholderPage({ moduleKey }: { moduleKey: StudentPlaceholderKey }) {
  const { t } = useTranslation();
  const { to } = useLocale();

  const fallbackTarget =
    moduleKey === 'assignments' || moduleKey === 'materials'
      ? { path: '/classes/workspace', label: t('nav.student.classes') }
      : { path: '/student/exams', label: t('nav.student.exams') };

  return (
    <div className="space-y-6">
      <div>
        <Breadcrumb
          items={[
            { label: t('nav.dashboard'), to: to('/student') },
            { label: t(`studentPortal.modules.${moduleKey}.title`) },
          ]}
        />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">
          {t(`studentPortal.modules.${moduleKey}.title`)}
        </h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">
          {t(`studentPortal.modules.${moduleKey}.description`)}
        </p>
      </div>

      <Card>
        <EmptyState
          icon={<Compass className="h-5 w-5" />}
          title={t('studentPortal.placeholder.title')}
          description={t('studentPortal.placeholder.description')}
          action={
            <div className="flex flex-wrap justify-center gap-2">
              <Link to={to(fallbackTarget.path)}>
                <Button variant="secondary" size="sm" rightIcon={<ArrowRight className="h-3.5 w-3.5" />}>
                  {fallbackTarget.label}
                </Button>
              </Link>
              <Link to={to('/student')}>
                <Button variant="secondary" size="sm">
                  {t('nav.dashboard')}
                </Button>
              </Link>
            </div>
          }
        />
      </Card>
    </div>
  );
}
