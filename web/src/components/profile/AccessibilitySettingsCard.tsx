import { Accessibility, RotateCcw, Save } from 'lucide-react';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  useAccessibility,
  type AccessibilityPreferences,
  type FontScale,
  type LineHeightMode,
} from '../../lib/accessibility';
import { extractErrorMessage } from '../../lib/api';
import { Button, Card, CardHeader, Switch, useToast } from '../ui';

const FONT_SCALES: FontScale[] = ['sm', 'md', 'lg'];
const LINE_HEIGHTS: LineHeightMode[] = ['normal', 'relaxed', 'loose'];

export function AccessibilitySettingsCard() {
  const { t } = useTranslation();
  const { toast } = useToast();
  const { prefs, isSaving, updatePrefs, resetPrefs } = useAccessibility();

  const [draft, setDraft] = useState<AccessibilityPreferences>(prefs);

  useEffect(() => {
    setDraft(prefs);
  }, [prefs]);

  async function handleSave() {
    try {
      await updatePrefs(draft);
      toast({ tone: 'success', title: t('accessibility.savedSuccess') });
    } catch (err) {
      toast({
        tone: 'danger',
        title: t('common.somethingWentWrong'),
        description: extractErrorMessage(err),
      });
    }
  }

  async function handleReset() {
    try {
      const next = await resetPrefs();
      setDraft(next);
      toast({ tone: 'success', title: t('accessibility.resetSuccess') });
    } catch (err) {
      toast({
        tone: 'danger',
        title: t('common.somethingWentWrong'),
        description: extractErrorMessage(err),
      });
    }
  }

  return (
    <Card padding="lg">
      <CardHeader
        title={t('accessibility.title')}
        description={t('accessibility.description')}
        action={<Accessibility className="h-5 w-5 text-accent" aria-hidden="true" />}
      />

      <div className="mt-5 space-y-5">
        {/* Font Scale */}
        <div className="space-y-2">
          <div className="text-ds-sm font-medium text-fg">{t('accessibility.fontScaleLabel')}</div>
          <div className="flex flex-wrap gap-2" role="radiogroup" aria-label={t('accessibility.fontScaleLabel')}>
            {FONT_SCALES.map((scale) => {
              const selected = draft.fontScale === scale;
              return (
                <button
                  key={scale}
                  type="button"
                  role="radio"
                  aria-checked={selected}
                  onClick={() => setDraft((prev) => ({ ...prev, fontScale: scale }))}
                  className={[
                    'rounded-control border px-3.5 py-2 text-ds-xs font-medium transition-colors',
                    selected
                      ? 'border-accent bg-accent/10 text-accent'
                      : 'border-border-subtle bg-surface/40 text-fg hover:border-border',
                  ].join(' ')}
                >
                  {t(`accessibility.fontScale.${scale}`)}
                </button>
              );
            })}
          </div>
        </div>

        {/* Line Height */}
        <div className="space-y-2">
          <div className="text-ds-sm font-medium text-fg">{t('accessibility.lineHeightLabel')}</div>
          <div className="flex flex-wrap gap-2" role="radiogroup" aria-label={t('accessibility.lineHeightLabel')}>
            {LINE_HEIGHTS.map((lh) => {
              const selected = draft.lineHeight === lh;
              return (
                <button
                  key={lh}
                  type="button"
                  role="radio"
                  aria-checked={selected}
                  onClick={() => setDraft((prev) => ({ ...prev, lineHeight: lh }))}
                  className={[
                    'rounded-control border px-3.5 py-2 text-ds-xs font-medium transition-colors',
                    selected
                      ? 'border-accent bg-accent/10 text-accent'
                      : 'border-border-subtle bg-surface/40 text-fg hover:border-border',
                  ].join(' ')}
                >
                  {t(`accessibility.lineHeight.${lh}`)}
                </button>
              );
            })}
          </div>
        </div>

        {/* Toggles */}
        <div className="divide-y divide-border-subtle rounded-control border border-border-subtle bg-surface/30 px-3.5">
          <div className="flex items-center justify-between gap-4 py-3">
            <div>
              <div className="text-ds-sm font-medium text-fg">{t('accessibility.highContrastLabel')}</div>
              <p className="text-ds-xs text-fg-secondary">{t('accessibility.highContrastDesc')}</p>
            </div>
            <Switch
              checked={draft.highContrast}
              onCheckedChange={(checked) => setDraft((prev) => ({ ...prev, highContrast: checked }))}
              aria-label={t('accessibility.highContrastLabel')}
            />
          </div>

          <div className="flex items-center justify-between gap-4 py-3">
            <div>
              <div className="text-ds-sm font-medium text-fg">{t('accessibility.reducedMotionLabel')}</div>
              <p className="text-ds-xs text-fg-secondary">{t('accessibility.reducedMotionDesc')}</p>
            </div>
            <Switch
              checked={draft.reducedMotion}
              onCheckedChange={(checked) => setDraft((prev) => ({ ...prev, reducedMotion: checked }))}
              aria-label={t('accessibility.reducedMotionLabel')}
            />
          </div>

          <div className="flex items-center justify-between gap-4 py-3">
            <div>
              <div className="text-ds-sm font-medium text-fg">{t('accessibility.keyboardShortcutsLabel')}</div>
              <p className="text-ds-xs text-fg-secondary">{t('accessibility.keyboardShortcutsDesc')}</p>
            </div>
            <Switch
              checked={draft.keyboardShortcutsEnabled}
              onCheckedChange={(checked) =>
                setDraft((prev) => ({ ...prev, keyboardShortcutsEnabled: checked }))
              }
              aria-label={t('accessibility.keyboardShortcutsLabel')}
            />
          </div>
        </div>

        <div className="flex flex-wrap items-center justify-between gap-2 pt-1">
          <Button
            type="button"
            variant="secondary"
            size="sm"
            disabled={isSaving}
            leftIcon={<RotateCcw className="h-3.5 w-3.5" />}
            onClick={() => void handleReset()}
          >
            {t('accessibility.resetDefaultsBtn')}
          </Button>

          <Button
            type="button"
            variant="secondary"
            size="sm"
            loading={isSaving}
            leftIcon={<Save className="h-3.5 w-3.5" />}
            onClick={() => void handleSave()}
          >
            {t('accessibility.saveBtn')}
          </Button>
        </div>
      </div>
    </Card>
  );
}
