import { describe, expect, it } from 'vitest';
import {
  countWords,
  moveOrderItem,
  parseMatchingAnswer,
  parseOrderingAnswer,
  serializeMatchingAnswer,
  serializeOrderingAnswer,
} from './examAnswerHelpers';

describe('examAnswerHelpers', () => {
  it('serializes and parses Matching answers as JSON object matching backend MatchingGradingStrategy', () => {
    const json = serializeMatchingAnswer({ Vietnam: 'Hanoi', Japan: 'Tokyo', Empty: '   ' });
    expect(json).toBe(JSON.stringify({ Vietnam: 'Hanoi', Japan: 'Tokyo' }));
    expect(parseMatchingAnswer(json)).toEqual({ Vietnam: 'Hanoi', Japan: 'Tokyo' });
    expect(parseMatchingAnswer('invalid-json')).toEqual({});
  });

  it('serializes, parses, and reorders Ordering items as JSON array matching backend OrderingGradingStrategy', () => {
    const initial = ['Step 2', 'Step 1', 'Step 3'];
    const moved = moveOrderItem(initial, 1, 0);
    expect(moved).toEqual(['Step 1', 'Step 2', 'Step 3']);
    const json = serializeOrderingAnswer(moved);
    expect(json).toBe(JSON.stringify(['Step 1', 'Step 2', 'Step 3']));
    expect(parseOrderingAnswer(json, initial)).toEqual(['Step 1', 'Step 2', 'Step 3']);
    expect(parseOrderingAnswer(null, initial)).toEqual(initial);
  });

  it('counts Essay words accurately across Vietnamese and English text', () => {
    expect(countWords('')).toBe(0);
    expect(countWords('   ')).toBe(0);
    expect(countWords('Xin chào   các bạn\nhọc sinh')).toBe(6);
  });
});
