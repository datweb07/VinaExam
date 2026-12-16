import type {
  Difficulty,
  QuestionApprovalStatus,
  QuestionDto,
  QuestionType,
} from '../../../lib/types';

export type QuestionShareScope = 'Private' | 'Subject' | 'Tenant';

export type Phase5QuestionDto = QuestionDto & {
  folderId?: string | null;
  shareScope?: QuestionShareScope;
  audioUrl?: string | null;
  maxAudioPlays?: number;
  isPracticeEligible?: boolean;
};

export interface QuestionFolderDto {
  id: string;
  name: string;
  subjectId?: string | null;
  parentFolderId?: string | null;
  ownerTeacherId: string;
  shareScope: QuestionShareScope;
  questionCount: number;
  createdAt: string;
}

export interface UpsertFolderPayload {
  folderId?: string | null;
  name: string;
  subjectId?: string | null;
  shareScope: QuestionShareScope;
}

export interface DuplicateCandidateDto {
  questionId: string;
  content: string;
  difficulty: Difficulty;
  approvalStatus: QuestionApprovalStatus;
}

export interface BulkPracticeToggleResultDto {
  updatedCount: number;
  openExamWarningQuestionIds: string[];
}

export interface QuestionReviewCandidateDto {
  questionId: string;
  subjectId: string;
  topicName: string;
  difficulty: Difficulty;
  contentPreview: string;
  usageCount: number;
  totalAttempts: number;
  correctRatePercent?: number | null;
  openIssueCount: number;
  flagReason: string;
}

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
  editingQuestion: Phase5QuestionDto | null;
  subjectId: string | undefined;
  topicId: string | undefined;
  difficulty: Difficulty;
  type: QuestionType;
  content: string;
  explanation: string;
  tags: string;
  options: OptionDraft[];
  isPracticeEligible: boolean;
  folderId: string | null;
  shareScope: QuestionShareScope;
  audioUrl: string;
  maxAudioPlays: number;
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

export interface UpdatePassagePayload {
  id: string;
  topicId: string;
  title: string;
  content: string;
  audioUrl: string;
  imageUrl?: string | null;
}

export function createDefaultOptions(): OptionDraft[] {
  return [
    { content: '', isCorrect: true },
    { content: '', isCorrect: false },
    { content: '', isCorrect: false },
    { content: '', isCorrect: false },
  ];
}
