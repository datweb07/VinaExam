import { describe, expect, it } from 'vitest';
import { parseRubricCriteria, parseRubricScores } from './rubricHelpers';

describe('rubricHelpers', () => {
  it('parses rubric criteria array and computes maxPoints from levels fallback', () => {
    const json = JSON.stringify([
      {
        id: 'c1',
        title: 'Clarity',
        description: 'Clear writing',
        levels: [
          { id: 'l1', label: 'Good', points: 4, description: 'Well written' },
          { id: 'l2', label: 'Needs work', points: 2, description: 'Unclear' },
        ],
      },
    ]);

    const criteria = parseRubricCriteria(json);
    expect(criteria).toHaveLength(1);
    expect(criteria[0].id).toBe('c1');
    expect(criteria[0].maxPoints).toBe(4);
    expect(criteria[0].levels).toHaveLength(2);
  });

  it('parses rubric scores from both array and object formats safely', () => {
    const arrayScores = parseRubricScores(
      JSON.stringify([{ criterionId: 'c1', levelId: 'l1', points: 4, note: 'Nice' }])
    );
    expect(arrayScores.c1).toEqual({ criterionId: 'c1', levelId: 'l1', points: 4, note: 'Nice' });

    const mapScores = parseRubricScores(JSON.stringify({ c2: 3.5 }));
    expect(mapScores.c2).toEqual({ criterionId: 'c2', points: 3.5 });

    expect(parseRubricScores('not-json')).toEqual({});
  });
});
