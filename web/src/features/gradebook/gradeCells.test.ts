import { describe, expect, it } from 'vitest';
import { columnKey, parseCell, toGrid } from './gradeCells';

describe('parseCell', () => {
  it('reads numbers with a comma or a dot, exemptions and blanks', () => {
    expect(parseCell(' 7,5 ', 10)).toEqual({ kind: 'score', score: 7.5 });
    expect(parseCell('10', 10)).toEqual({ kind: 'score', score: 10 });
    expect(parseCell('m', 10).kind).toBe('exempt');
    expect(parseCell('', 10).kind).toBe('empty');
  });
  it('rejects anything else', () => {
    for (const text of ['11', '-1', '1e1', 'abc', '7..5']) expect(parseCell(text, 10).kind).toBe('invalid');
  });
});

describe('toGrid', () => {
  const grade = (id: string, title: string, gradedAt: string, maxScore = 10) => ({ id, studentId: 's', title, score: 5, maxScore, weight: 1, gradedAt });
  it('keeps the newest grade in a cell and counts repeats', () => {
    const grid = toGrid([grade('new', 'A', '2026-02-01'), grade('b', 'B', '2026-01-15'), grade('old', 'A', '2026-01-01'), grade('c', 'A', '2026-03-01', 100)]);
    expect(grid.columns.map((c) => `${c.title}/${c.maxScore}`)).toEqual(['A/10', 'B/10', 'A/100']);
    expect(grid.cells.get(`s|${columnKey(grade('', 'A', ''))}`)?.id).toBe('new');
    expect(grid.repeated).toBe(1);
  });
});
