export interface GradeRecord {
  id: string;
  studentId: string;
  title: string;
  score: number;
  maxScore: number;
  weight: number;
  isExempt?: boolean;
  gradedAt: string;
  gradeCategoryId?: string | null;
}

export interface GradeColumn {
  key: string;
  title: string;
  maxScore: number;
  weight: number;
  categoryId?: string | null;
}

/** What the teacher typed: a number, empty to clear, or "M" (miễn) / "E" (exempt). */
export type CellValue = { kind: 'empty' } | { kind: 'exempt' } | { kind: 'score'; score: number } | { kind: 'invalid' };

export function parseCell(text: string, maxScore: number): CellValue {
  const value = text.trim().toLowerCase().replace(',', '.');
  if (value === '') return { kind: 'empty' };
  if (value === 'm' || value === 'e') return { kind: 'exempt' };
  const score = Number(value);
  return /^\d+(\.\d+)?$/.test(value) && score <= maxScore ? { kind: 'score', score } : { kind: 'invalid' };
}

export const columnKey = (g: Pick<GradeRecord, 'title' | 'maxScore' | 'weight'>) => `${g.title}\u0000${g.maxScore}\u0000${g.weight}`;

/**
 * One column per title, maximum score and weight, oldest first. When a student has the same grade twice, the newest is
 * shown in the cell and the others are counted, so nothing is hidden silently.
 */
export function toGrid(grades: GradeRecord[]) {
  const columns = new Map<string, GradeColumn>();
  const cells = new Map<string, GradeRecord>();
  let repeated = 0;
  for (const g of [...grades].sort((a, b) => a.gradedAt.localeCompare(b.gradedAt))) {
    const key = columnKey(g);
    if (!columns.has(key)) columns.set(key, { key, title: g.title, maxScore: g.maxScore, weight: g.weight, categoryId: g.gradeCategoryId });
    if (cells.has(`${g.studentId}|${key}`)) repeated += 1;
    cells.set(`${g.studentId}|${key}`, g);
  }
  return { columns: [...columns.values()], cells, repeated };
}
