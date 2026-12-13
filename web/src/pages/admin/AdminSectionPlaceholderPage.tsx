import { Construction } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Breadcrumb, Button, Card, EmptyState } from '../../components/ui';
import { useLocale } from '../../i18n/useLocale';

interface AdminSectionPlaceholderPageProps {
  titleKey: string;
  descriptionKey?: string;
  fallbackTo?: string;
  fallbackLabelKey?: string;
}

export function AdminSectionPlaceholderPage({
  titleKey,
  descriptionKey,
  fallbackTo = '/admin',
  fallbackLabelKey = 'nav.dashboard',
}: AdminSectionPlaceholderPageProps) {
  const { t } = useTranslation();
  const { to } = useLocale();
  const title = t(titleKey);

  return (
    <div className="space-y-6">
      <div>
        <Breadcrumb items={[{ label: t('nav.dashboard'), to: to('/admin') }, { label: title }]} />
        <h1 className="mt-2 text-ds-xl font-semibold text-fg">{title}</h1>
      </div>

      <Card padding="lg">
        <EmptyState
          icon={<Construction className="h-8 w-8 text-fg-secondary" />}
          title={title}
          description={descriptionKey ? t(descriptionKey) : t('admin.sectionInProgress')}
          action={
            <Link to={to(fallbackTo)}>
              <Button variant="secondary">{t(fallbackLabelKey)}</Button>
            </Link>
          }
        />
      </Card>
    </div>
  );
}
