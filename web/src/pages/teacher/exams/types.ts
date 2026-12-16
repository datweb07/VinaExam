import type { Difficulty } from '../../../lib/types';

export interface MatrixRuleDraft {
  topicId: string;
  difficulty: Difficulty;
  questionCount: number;
  pointsPerQuestion: number;
}

export interface PrePublishCheckItem {
  key: string;
  severity: 'error' | 'warning';
  passed: boolean;
  detail: string;
}

export interface ExamPrePublishChecklistDto {
  examId: string;
  examTitle: string;
  readyToPublish: boolean;
  totalQuestions: number;
  totalPoints: number;
  passScore: number;
  assignedClassCount: number;
  conflictingExamsCount: number;
  checks: PrePublishCheckItem[];
}

export interface ExamClassComparisonRowDto {
  classGroupId: string;
  classCode: string;
  className: string;
  enrolledStudents: number;
  submittedStudents: number;
  averageScore?: number | null;
  highestScore?: number | null;
  lowestScore?: number | null;
  passRatePercent: number;
}

export interface CreateExamFromTemplatePayload {
  title: string;
  startsAt?: string | null;
  endsAt?: string | null;
  assignedClassGroupId?: string | null;
}
