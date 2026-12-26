import type { FileAssetDto } from '../../lib/files';

export type ContentItemType =
  | 'Material'
  | 'Assignment'
  | 'Exam'
  | 'Page'
  | 'Label'
  | 'DiscussionTopic'
  | 'OnlineSession';
export type ContentVisibility = 'Visible' | 'Hidden' | 'LinkOnly';
export type ContentCompletionRule = 'None' | 'Manual' | 'View' | 'Submit' | 'MinScore';
export type ContentLockReason = 'None' | 'NotYetOpen' | 'Prerequisite' | 'Group';
export type CourseMaterialType = 'File' | 'Link' | 'Video';

export interface ContentPrerequisite {
  requiredItemId?: string | null;
  requiredSectionId?: string | null;
  requiredTitle?: string | null;
  minScore?: number | null;
  isMet?: boolean;
}

export interface ContentItem {
  id: string;
  sectionId: string;
  type: ContentItemType;
  referenceId?: string | null;
  title?: string | null;
  body?: string | null;
  indent: number;
  visibility: ContentVisibility;
  availableFrom?: string | null;
  availableUntil?: string | null;
  completionRule: ContentCompletionRule;
  completionMinScore?: number | null;
  restrictedToStudyGroupId?: string | null;
  lockReason: ContentLockReason;
  opensAt?: string | null;
  isCompleted: boolean;
  score?: number | null;
  prerequisites: ContentPrerequisite[];
  material?: { type: CourseMaterialType; url: string; description?: string | null } | null;
  assignment?: {
    dueAt: string;
    cutoffAt?: string | null;
    maxScore: number;
    isDraft: boolean;
    myStatus?: 'NotSubmitted' | 'Submitted' | 'Graded' | 'Late' | null;
  } | null;
  exam?: {
    durationMinutes: number;
    startsAt?: string | null;
    endsAt?: string | null;
    isPublished: boolean;
    totalPoints: number;
  } | null;
  session?: { startsAt: string; endsAt: string; status: string; hasOnlineLink: boolean } | null;
  files: FileAssetDto[];
  isFromTemplate: boolean;
}

export interface ContentSection {
  id: string;
  title?: string | null;
  description?: string | null;
  isHidden: boolean;
  availableFrom?: string | null;
  lessonPlanItemId?: string | null;
  items: ContentItem[];
}

export interface ClassContent {
  classGroupId: string;
  classCode: string;
  className: string;
  courseName: string;
  teacherName: string;
  version: number;
  canEdit: boolean;
  isLearnerView: boolean;
  trackedCount: number;
  completedCount: number;
  progressPercent: number;
  nextItemId?: string | null;
  sections: ContentSection[];
  studyGroups: { id: string; name: string }[];
}

export interface ContentChange {
  version: number;
  id?: string | null;
  skipped: number;
}

export type ContentBulkAction = 'Hide' | 'Show' | 'Remove' | 'Restore' | 'Move' | 'Duplicate';

export interface ContentCandidates {
  available: {
    type: ContentItemType;
    referenceId: string;
    title: string;
    date?: string | null;
    isAssignedToClass: boolean;
  }[];
  removed: { id: string; isSection: boolean; type?: ContentItemType | null; title: string; removedAt?: string | null }[];
}

export interface ContentProgress {
  columns: { itemId: string; sectionId: string; title?: string | null; type: ContentItemType }[];
  rows: {
    studentId: string;
    studentName: string;
    avatarUrl?: string | null;
    completedCount: number;
    trackedCount: number;
    progressPercent: number;
    completedItemIds: string[];
  }[];
}

export interface CourseTemplate {
  id: string;
  courseId: string;
  courseName: string;
  name: string;
  version: number;
  sectionCount: number;
  itemCount: number;
  updatedAt: string;
}

export interface TemplateResult {
  version: number;
  applied: boolean;
  changes: {
    sectionTitle: string;
    itemTitle: string;
    type: ContentItemType;
    change: 'Add' | 'Update' | 'KeepTeacherVersion' | 'Unchanged';
  }[];
}

export interface CourseCard {
  classGroupId: string;
  classCode: string;
  className: string;
  courseName: string;
  teacherName: string;
  startDate: string;
  endDate?: string | null;
  isFinished: boolean;
  trackedCount: number;
  completedCount: number;
  progressPercent: number;
  nextItemId?: string | null;
  nextItemTitle?: string | null;
  isPinned: boolean;
  isHidden: boolean;
  lastOpenedAt?: string | null;
}
