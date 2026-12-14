import { ArrowLeft, Layers } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { useLocale } from '../../i18n/useLocale';
import { Badge, Button, Card } from '../../components/ui';

interface PlatformModulePlaceholderProps {
  titleKey: string;
  descriptionKey: string;
  phaseLabel: string;
}

export function PlatformModulePlaceholder({
  titleKey,
  descriptionKey,
  phaseLabel,
}: PlatformModulePlaceholderProps) {
  const { t } = useTranslation();
  const { to } = useLocale();

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <div className="flex items-center gap-2 flex-wrap">
            <h1 className="text-ds-xl font-semibold text-fg">{t(titleKey)}</h1>
            <Badge tone="neutral">{phaseLabel}</Badge>
          </div>
          <p className="mt-1 text-ds-sm text-fg-secondary">{t(descriptionKey)}</p>
        </div>
        <Link to={to('/platform/tenants')}>
          <Button variant="secondary" size="sm" leftIcon={<ArrowLeft className="h-4 w-4" />}>
            {t('platform.nav.backToTenants')}
          </Button>
        </Link>
      </div>

      <Card className="flex flex-col items-center justify-center py-12 text-center space-y-3">
        <div className="flex h-12 w-12 items-center justify-center rounded-full bg-surface text-fg-secondary">
          <Layers className="h-6 w-6" aria-hidden="true" />
        </div>
        <div className="max-w-md space-y-1">
          <h2 className="text-ds-base font-semibold text-fg">{t('platform.nav.moduleScheduledTitle')}</h2>
          <p className="text-ds-sm text-fg-secondary">{t('platform.nav.moduleScheduledDesc')}</p>
        </div>
      </Card>
    </div>
  );
}
