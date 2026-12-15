export interface CommentBankEntryDto {
  id: string;
  title: string;
  content: string;
  category: string;
  tagsCsv?: string | null;
  ownerTeacherId: string;
  isSharedWithTenant: boolean;
  usageCount: number;
  createdAt: string;
}

export interface GradeChangeLogDto {
  id: string;
  targetType: string;
  targetId: string;
  studentId: string;
  studentName: string;
  classGroupId?: string | null;
  examId?: string | null;
  oldScore?: number | null;
  newScore: number;
  maxScore: number;
  reason?: string | null;
  changedByUserId: string;
  changedByName: string;
  wasPublishedAtChange: boolean;
  changedAt: string;
}

export interface AssistEssayGradingRequest {
  questionPrompt: string;
  rubric: string;
  studentAnswer: string;
  maxScore: number;
  language: string;
}

export interface EssayGradingAssistResultDto {
  suggestedScore: number;
  maxScore: number;
  feedback: string;
  strengths: string[];
  improvements: string[];
  provider: string;
  model: string;
  remainingQuota: number;
}

export interface TenantEntitlementsDto {
  planCode?: string;
  planName?: string;
  features?: string[];
}

export type GradingViewMode = 'queue' | 'by-question';
export type QueueStatusFilter = 'all' | 'pending' | 'graded';

export interface EssayDraft {
  score: string;
  comment: string;
  updatedAt: number;
}

export function getEssayDraftKey(answerId: string): string {
  return `vinaexam_essay_draft_${answerId}`;
}

export function loadEssayDraft(answerId: string): EssayDraft | null {
  try {
    const raw = localStorage.getItem(getEssayDraftKey(answerId));
    if (!raw) return null;
    const parsed = JSON.parse(raw) as Partial<EssayDraft>;
    if (typeof parsed.score !== 'string' || typeof parsed.comment !== 'string') {
      return null;
    }
    return {
      score: parsed.score,
      comment: parsed.comment,
      updatedAt: typeof parsed.updatedAt === 'number' ? parsed.updatedAt : Date.now(),
    };
  } catch {
    return null;
  }
}

export function saveEssayDraft(answerId: string, score: string, comment: string): void {
  try {
    const payload: EssayDraft = { score, comment, updatedAt: Date.now() };
    localStorage.setItem(getEssayDraftKey(answerId), JSON.stringify(payload));
  } catch {
    // Ignore storage quota or private-mode errors.
  }
}

export function clearEssayDraft(answerId: string): void {
  try {
    localStorage.removeItem(getEssayDraftKey(answerId));
  } catch {
    // Ignore storage errors.
  }
}

export function hasEssayDraft(answerId: string): boolean {
  try {
    return localStorage.getItem(getEssayDraftKey(answerId)) !== null;
  } catch {
    return false;
  }
}
