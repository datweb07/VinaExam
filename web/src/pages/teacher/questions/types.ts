import type {
  Difficulty,
  QuestionApprovalStatus,
  QuestionDto,
  QuestionType,
} from '../../../lib/types';

export interface OptionDraft {
  content: string;
  isCorrect: boolean;
}

export interface ImportErrorItem {
  rowNumber: number;
  message: string;
}

export interface ImportQuestionsResponse {
  importedCount: number;
  failedCount: number;
  errors: ImportErrorItem[];
}

export interface SaveQuestionPayload {
  editingQuestion: QuestionDto | null;
  subjectId: string | undefined;
  topicId: string | undefined;
  difficulty: Difficulty;
  type: QuestionType;
  content: string;
  explanation: string;
  tags: string;
  options: OptionDraft[];
}

export interface BulkActionPayload {
  approvalStatus?: QuestionApprovalStatus;
  archive?: boolean;
}

export interface CreateSubjectPayload {
  code: string;
  name: string;
}

export interface CreateTopicPayload {
  name: string;
  description: string;
}

export interface CreatePassagePayload {
  title: string;
  content: string;
  audioUrl: string;
}

export function createDefaultOptions(): OptionDraft[] {
  return [
    { content: '', isCorrect: true },
    { content: '', isCorrect: false },
    { content: '', isCorrect: false },
    { content: '', isCorrect: false },
  ];
}
