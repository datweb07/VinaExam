import { Award, CheckCircle2 } from 'lucide-react';
import { useMemo } from 'react';
import { useTranslation } from 'react-i18next';
import { parseRubricCriteria, parseRubricScores } from '../../lib/rubricHelpers';
import { Badge } from '../ui';

interface AssignmentRubricViewProps {
  rubricTitle?: string | null;
  rubricCriteriaJson?: string | null;
  rubricScoresJson?: string | null;
  isGradePublished: boolean;
}

export function AssignmentRubricView({
  rubricTitle,
  rubricCriteriaJson,
  rubricScoresJson,
  isGradePublished,
}: AssignmentRubricViewProps) {
  const { t } = useTranslation();

  const criteria = useMemo(() => parseRubricCriteria(rubricCriteriaJson), [rubricCriteriaJson]);
  const scoresByCriterion = useMemo(
    () => (isGradePublished ? parseRubricScores(rubricScoresJson) : {}),
    [isGradePublished, rubricScoresJson]
  );

  if (criteria.length === 0) return null;

  const totalMax = criteria.reduce((sum, c) => sum + c.maxPoints, 0);
  const totalEarned = isGradePublished
    ? criteria.reduce((sum, c) => sum + (scoresByCriterion[c.id]?.points ?? 0), 0)
    : null;
  const hasAnyEarnedScore = isGradePublished && Object.keys(scoresByCriterion).length > 0;

  return (
    <section
      aria-label={t('studentLms.rubricSectionTitle')}
      className="rounded-card border border-border-subtle bg-surface/50 p-3.5 space-y-3"
    >
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="flex items-center gap-2 min-w-0">
          <Award className="h-4 w-4 text-accent shrink-0" aria-hidden="true" />
          <h3 className="text-ds-sm font-semibold text-fg truncate">
            {rubricTitle || t('studentLms.rubricSectionTitle')}
          </h3>
        </div>
        <div className="flex items-center gap-2">
          {hasAnyEarnedScore && totalEarned !== null ? (
            <Badge tone="success">
              {t('studentLms.rubricTotalEarned', {
                earned: Math.round(totalEarned * 100) / 100,
                max: Math.round(totalMax * 100) / 100,
              })}
            </Badge>
          ) : (
            <Badge tone="neutral">
              {t('studentLms.rubricMaxPoints', { max: Math.round(totalMax * 100) / 100 })}
            </Badge>
          )}
        </div>
      </div>

      {!isGradePublished && (
        <p className="text-ds-xs text-fg-secondary">{t('studentLms.rubricExpectationHint')}</p>
      )}

      <div className="space-y-2.5">
        {criteria.map((criterion) => {
          const earned = hasAnyEarnedScore ? scoresByCriterion[criterion.id] : undefined;
          return (
            <div
              key={criterion.id}
              className="rounded-control border border-border-subtle bg-bg p-3 space-y-2"
            >
              <div className="flex flex-wrap items-start justify-between gap-2">
                <div className="min-w-0">
                  <div className="text-ds-sm font-medium text-fg">{criterion.title}</div>
                  {criterion.description && (
                    <p className="mt-0.5 text-ds-xs text-fg-secondary">{criterion.description}</p>
                  )}
                </div>
                <span className="shrink-0 text-ds-xs font-semibold tabular-nums text-fg">
                  {earned
                    ? `${earned.points} / ${criterion.maxPoints}`
                    : t('studentLms.rubricPointsCap', { max: criterion.maxPoints })}
                </span>
              </div>

              {criterion.levels.length > 0 && (
                <div className="grid grid-cols-1 gap-1.5 sm:grid-cols-2 lg:grid-cols-4">
                  {criterion.levels.map((lvl) => {
                    const isSelected =
                      Boolean(earned) &&
                      (earned?.levelId === lvl.id ||
                        (!earned?.levelId && Math.abs((earned?.points ?? -1) - lvl.points) < 0.001));
                    return (
                      <div
                        key={lvl.id}
                        className={[
                          'rounded-control border px-2.5 py-2 text-ds-xs transition-colors',
                          isSelected
                            ? 'border-accent bg-accent/10 text-fg'
                            : 'border-border-subtle bg-surface/40 text-fg-secondary',
                        ].join(' ')}
                      >
                        <div className="flex items-center justify-between gap-1 font-medium text-fg">
                          <span className="inline-flex items-center gap-1 truncate">
                            {isSelected && (
                              <CheckCircle2 className="h-3.5 w-3.5 text-accent shrink-0" aria-hidden="true" />
                            )}
                            <span className="truncate">{lvl.label}</span>
                          </span>
                          <span className="tabular-nums shrink-0">{lvl.points}</span>
                        </div>
                        {lvl.description && (
                          <p className="mt-1 text-[11px] leading-snug text-fg-secondary">{lvl.description}</p>
                        )}
                      </div>
                    );
                  })}
                </div>
              )}

              {earned?.note && (
                <div className="rounded-control bg-surface/60 px-2.5 py-1.5 text-ds-xs text-fg-secondary">
                  <span className="font-medium text-fg">{t('studentLms.rubricCriterionNote')}: </span>
                  {earned.note}
                </div>
              )}
            </div>
          );
        })}
      </div>
    </section>
  );
}
