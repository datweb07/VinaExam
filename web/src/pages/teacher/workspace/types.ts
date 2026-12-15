import type { MaterialType } from '../../../lib/types';

export type {
  AssignmentDto,
  ClassAnnouncementDto,
  ClassGradebookDto,
  ClassGroupDto,
  ClassSessionProgressDto,
  ContactBookEntryDto,
  LearningMaterialDto,
  MaterialType,
} from '../../../lib/types';

export interface CreateAnnouncementInput {
  title: string;
  content: string;
  isPinned: boolean;
}

export interface CreateMaterialInput {
  chapterName: string;
  title: string;
  type: MaterialType;
  url: string;
}

export interface CreateAssignmentInput {
  title: string;
  description: string;
  dueAt: string;
  maxScore: number;
  allowLateSubmission: boolean;
}

export interface SubmitAssignmentInput {
  assignmentId: string;
  textContent: string;
}
