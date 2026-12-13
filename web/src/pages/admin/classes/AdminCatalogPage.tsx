import { useTranslation } from 'react-i18next';
import { Breadcrumb, CardSkeleton, ErrorState } from '../../../components/ui';
import { useLocale } from '../../../i18n/useLocale';
import { extractErrorMessage } from '../../../lib/api';
import { CoursesRoomsTab } from './CoursesRoomsTab';
import { useAdminClassesData } from './useAdminClassesData';

export function AdminCatalogPage() {
  const { t } = useTranslation();
  const { to } = useLocale();
  const data = useAdminClassesData();

  return (
    <div className="space-y-6">
      <div>
        <Breadcrumb
          items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: t('nav.admin.catalog') }]}
        />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">{t('nav.admin.catalog')}</h1>
        <p className="mt-1 text-ds-sm text-fg-secondary">{t('lms.subtitle')}</p>
      </div>

      {data.coursesQuery.isError || data.classroomsQuery.isError ? (
        <ErrorState
          title={t('common.somethingWentWrong')}
          description={extractErrorMessage(data.coursesQuery.error ?? data.classroomsQuery.error)}
          onRetry={() => {
            void data.coursesQuery.refetch();
            void data.classroomsQuery.refetch();
          }}
          retryLabel={t('common.retry')}
        />
      ) : data.coursesQuery.isLoading || data.classroomsQuery.isLoading ? (
        <CardSkeleton rows={4} />
      ) : (
        <CoursesRoomsTab courses={data.courses} classrooms={data.classrooms} />
      )}
    </div>
  );
}
