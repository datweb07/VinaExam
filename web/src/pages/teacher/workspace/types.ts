import type { MaterialType } from '../../../lib/types';

export type {
  AssignmentDto,
  ClassAnnouncementDto,
  ClassGradebookDto,
  ClassGroupDto,
  ClassSessionProgressDto,
  CloneClassContentResultDto,
  ContactBookEntryDto,
  LearningMaterialDto,
  MaterialType,
  SessionLogbookEntryDto,
} from '../../../lib/types';

export interface CreateAnnouncementInput {
  title: string;
  content: string;
  isPinned: boolean;
  fileIds: string[];
}

export interface UpdateAnnouncementInput {
  id: string;
  title: string;
  content: string;
  isPinned: boolean;
}

export interface CreateMaterialInput {
  chapterName: string;
  title: string;
  type: MaterialType;
  url: string;
  fileIds: string[];
}

export interface UpdateMaterialInput {
  id: string;
  chapterName: string;
  title: string;
  type: MaterialType;
  url: string;
  description?: string | null;
}

export interface CreateAssignmentInput {
  title: string;
  description: string;
  dueAt: string;
  maxScore: number;
  allowLateSubmission: boolean;
}

export interface UpdateAssignmentInput {
  id: string;
  title: string;
  description: string;
}

export interface SubmitAssignmentInput {
  assignmentId: string;
  textContent: string;
}

export interface ArchiveToggleInput {
  id: string;
  archived: boolean;
}

export interface CloneClassContentInput {
  sourceClassGroupId: string;
  includeAnnouncements: boolean;
  includeMaterials: boolean;
  includeAssignments: boolean;
  includeLessonPlan: boolean;
}
