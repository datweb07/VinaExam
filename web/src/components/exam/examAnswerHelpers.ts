import type { AttemptPaperDto } from '../../lib/types';

export type ExamQuestionView = AttemptPaperDto['questions'][number];

export function parseMatchingAnswer(raw?: string | null): Record<string, string> {
  if (!raw?.trim()) return {};
  try {
    const parsed: unknown = JSON.parse(raw);
    if (parsed && typeof parsed === 'object' && !Array.isArray(parsed)) {
      const out: Record<string, string> = {};
      for (const [k, v] of Object.entries(parsed as Record<string, unknown>)) {
        if (typeof v === 'string' && v.trim()) {
          out[k] = v;
        }
      }
      return out;
    }
  } catch {
    // Ignore malformed JSON from legacy drafts.
  }
  return {};
}

export function serializeMatchingAnswer(pairs: Record<string, string>): string {
  const cleaned: Record<string, string> = {};
  for (const [k, v] of Object.entries(pairs)) {
    if (v.trim()) cleaned[k] = v.trim();
  }
  return Object.keys(cleaned).length > 0 ? JSON.stringify(cleaned) : '';
}

export function parseOrderingAnswer(raw: string | null | undefined, fallbackItems: string[]): string[] {
  if (!raw?.trim()) return [...fallbackItems];
  try {
    const parsed: unknown = JSON.parse(raw);
    if (Array.isArray(parsed) && parsed.every((x) => typeof x === 'string')) {
      const list = parsed as string[];
      if (list.length === fallbackItems.length) {
        return list;
      }
    }
  } catch {
    // Fallback to initial shuffled items.
  }
  return [...fallbackItems];
}

export function serializeOrderingAnswer(items: string[]): string {
  return items.length > 0 ? JSON.stringify(items) : '';
}

export function moveOrderItem(items: string[], fromIndex: number, toIndex: number): string[] {
  if (fromIndex < 0 || toIndex < 0 || fromIndex >= items.length || toIndex >= items.length || fromIndex === toIndex) {
    return items;
  }
  const next = [...items];
  const [moved] = next.splice(fromIndex, 1);
  next.splice(toIndex, 0, moved);
  return next;
}

export function countWords(text?: string | null): number {
  if (!text?.trim()) return 0;
  return text.trim().split(/\s+/).filter(Boolean).length;
}

export function isQuestionAnswered(
  q: ExamQuestionView,
  selectedOptionIds: string[] | undefined,
  textAnswer: string | undefined
): boolean {
  if (q.type === 'SingleChoice' || q.type === 'MultipleChoice' || q.type === 'TrueFalse') {
    return (selectedOptionIds?.length ?? 0) > 0;
  }
  if (q.type === 'Matching') {
    return Object.keys(parseMatchingAnswer(textAnswer)).length > 0;
  }
  if (q.type === 'Ordering') {
    return Boolean(textAnswer?.trim());
  }
  return Boolean(textAnswer?.trim());
}
