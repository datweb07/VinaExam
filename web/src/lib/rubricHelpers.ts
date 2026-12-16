export interface RubricLevel {
  id: string;
  label: string;
  points: number;
  description: string;
}

export interface RubricCriterion {
  id: string;
  title: string;
  description: string;
  maxPoints: number;
  levels: RubricLevel[];
}

export interface RubricScoreEntry {
  criterionId: string;
  levelId?: string;
  points: number;
  note?: string;
}

export function parseRubricCriteria(json?: string | null): RubricCriterion[] {
  if (!json) return [];
  try {
    const parsed = JSON.parse(json) as unknown;
    const rawList = Array.isArray(parsed)
      ? parsed
      : typeof parsed === 'object' && parsed !== null && Array.isArray((parsed as { criteria?: unknown }).criteria)
        ? (parsed as { criteria: unknown[] }).criteria
        : [];

    return rawList
      .filter((item): item is Record<string, unknown> => typeof item === 'object' && item !== null)
      .map((item, idx) => {
        const rawLevels = Array.isArray(item.levels) ? item.levels : [];
        const levels: RubricLevel[] = rawLevels
          .filter((lvl): lvl is Record<string, unknown> => typeof lvl === 'object' && lvl !== null)
          .map((lvl, lIdx) => ({
            id: typeof lvl.id === 'string' && lvl.id ? lvl.id : `lvl_${idx}_${lIdx}`,
            label: typeof lvl.label === 'string' ? lvl.label : `Level ${lIdx + 1}`,
            points: Number(lvl.points) || 0,
            description: typeof lvl.description === 'string' ? lvl.description : '',
          }));
        const levelMax = levels.reduce((acc, l) => Math.max(acc, l.points), 0);
        const maxPoints = Number(item.maxPoints) || levelMax || 0;
        return {
          id: typeof item.id === 'string' && item.id ? item.id : `crit_${idx}`,
          title: typeof item.title === 'string' ? item.title : `Criterion ${idx + 1}`,
          description: typeof item.description === 'string' ? item.description : '',
          maxPoints,
          levels,
        };
      });
  } catch {
    return [];
  }
}

export function parseRubricScores(json?: string | null): Record<string, RubricScoreEntry> {
  if (!json) return {};
  try {
    const parsed = JSON.parse(json) as unknown;
    const map: Record<string, RubricScoreEntry> = {};
    if (Array.isArray(parsed)) {
      for (const item of parsed) {
        if (typeof item === 'object' && item !== null && typeof (item as { criterionId?: unknown }).criterionId === 'string') {
          const entry = item as RubricScoreEntry;
          map[entry.criterionId] = {
            criterionId: entry.criterionId,
            levelId: entry.levelId,
            points: Number(entry.points) || 0,
            note: entry.note,
          };
        }
      }
    } else if (typeof parsed === 'object' && parsed !== null) {
      for (const [k, v] of Object.entries(parsed as Record<string, unknown>)) {
        if (typeof v === 'number') {
          map[k] = { criterionId: k, points: v };
        } else if (typeof v === 'object' && v !== null) {
          const obj = v as Partial<RubricScoreEntry>;
          map[k] = {
            criterionId: k,
            levelId: obj.levelId,
            points: Number(obj.points) || 0,
            note: obj.note,
          };
        }
      }
    }
    return map;
  } catch {
    return {};
  }
}
