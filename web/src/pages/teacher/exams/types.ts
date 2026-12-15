import type { Difficulty } from '../../../lib/types';

export interface MatrixRuleDraft {
  topicId: string;
  difficulty: Difficulty;
  questionCount: number;
  pointsPerQuestion: number;
}
