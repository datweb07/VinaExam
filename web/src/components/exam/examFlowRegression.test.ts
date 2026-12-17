import { describe, expect, it } from 'vitest';
import {
  isQuestionAnswered,
  parseMatchingAnswer,
  parseOrderingAnswer,
  serializeMatchingAnswer,
  serializeOrderingAnswer,
} from './examAnswerHelpers';
import type { AttemptQuestionViewDto } from '../../lib/types';

function makeQuestion(type: AttemptQuestionViewDto['type'], overrides: Partial<AttemptQuestionViewDto> = {}): AttemptQuestionViewDto {
  return {
    questionId: `q-${type}`,
    order: 1,
    content: `Sample ${type} question`,
    type,
    points: 1,
    options: [
      { optionId: 'opt-1', content: 'Option A', order: 1 },
      { optionId: 'opt-2', content: 'Option B', order: 2 },
    ],
    selectedOptionIds: [],
    ...overrides,
  };
}

describe('Phase 8 - Exam Flow & 7 Question Types Regression', () => {
  it('detects answered state accurately across all 7 question types', () => {
    // 1. SingleChoice
    expect(isQuestionAnswered(makeQuestion('SingleChoice'), [], '')).toBe(false);
    expect(isQuestionAnswered(makeQuestion('SingleChoice'), ['opt-1'], '')).toBe(true);

    // 2. MultipleChoice
    expect(isQuestionAnswered(makeQuestion('MultipleChoice'), [], '')).toBe(false);
    expect(isQuestionAnswered(makeQuestion('MultipleChoice'), ['opt-1', 'opt-2'], '')).toBe(true);

    // 3. TrueFalse
    expect(isQuestionAnswered(makeQuestion('TrueFalse'), [], '')).toBe(false);
    expect(isQuestionAnswered(makeQuestion('TrueFalse'), ['opt-1'], '')).toBe(true);

    // 4. FillInTheBlank
    expect(isQuestionAnswered(makeQuestion('FillInTheBlank', { options: [] }), [], '   ')).toBe(false);
    expect(isQuestionAnswered(makeQuestion('FillInTheBlank', { options: [] }), [], 'Photosynthesis')).toBe(true);

    // 5. Essay
    expect(isQuestionAnswered(makeQuestion('Essay', { options: [] }), [], '')).toBe(false);
    expect(isQuestionAnswered(makeQuestion('Essay', { options: [] }), [], 'My essay response.')).toBe(true);

    // 6. Matching
    const matchJson = serializeMatchingAnswer({ A: '1', B: '2' });
    expect(isQuestionAnswered(makeQuestion('Matching', { options: [] }), [], '')).toBe(false);
    expect(isQuestionAnswered(makeQuestion('Matching', { options: [] }), [], matchJson)).toBe(true);
    expect(parseMatchingAnswer(matchJson)).toEqual({ A: '1', B: '2' });

    // 7. Ordering
    const orderJson = serializeOrderingAnswer(['Step 2', 'Step 1', 'Step 3']);
    expect(isQuestionAnswered(makeQuestion('Ordering', { options: [] }), [], '')).toBe(false);
    expect(isQuestionAnswered(makeQuestion('Ordering', { options: [] }), [], orderJson)).toBe(true);
    expect(parseOrderingAnswer(orderJson, ['Step 1', 'Step 2', 'Step 3'])).toEqual(['Step 2', 'Step 1', 'Step 3']);
  });

  it('supports keyboard-driven reordering logic for Ordering questions without mutating source array', () => {
    const initial = ['First', 'Second', 'Third'];
    const move = (arr: string[], from: number, to: number) => {
      const next = [...arr];
      const [item] = next.splice(from, 1);
      next.splice(to, 0, item);
      return next;
    };

    const movedDown = move(initial, 0, 1);
    expect(movedDown).toEqual(['Second', 'First', 'Third']);
    expect(initial).toEqual(['First', 'Second', 'Third']);

    const roundTripped = parseOrderingAnswer(serializeOrderingAnswer(movedDown), initial);
    expect(roundTripped).toEqual(['Second', 'First', 'Third']);
  });
});
