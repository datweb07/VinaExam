export type UserRole = 'Admin' | 'Teacher' | 'Student' | 'Parent';

export interface AuthUser {
  id: string;
  email: string;
  fullName: string;
  role: UserRole;
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  refreshTokenExpiresAt: string;
  user: AuthUser;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface TopicDto {
  id: string;
  subjectId: string;
  name: string;
  description?: string | null;
}

export interface SubjectDto {
  id: string;
  code: string;
  name: string;
  topics: TopicDto[];
}

export interface QuestionOptionDto {
  id: string;
  content: string;
  isCorrect: boolean;
  displayOrder: number;
}

export interface QuestionDto {
  id: string;
  subjectId: string;
  topicId: string;
  topicName: string;
  difficulty: 'Easy' | 'Medium' | 'Hard';
  type: 'SingleChoice' | 'MultipleChoice';
  content: string;
  imageUrl?: string | null;
  explanation?: string | null;
  options: QuestionOptionDto[];
}

export interface ExamSummaryDto {
  id: string;
  subjectId: string;
  subjectName: string;
  title: string;
  durationMinutes: number;
  passScore: number;
  totalQuestions: number;
  totalPoints: number;
  isPublished: boolean;
}

export interface AttemptOptionViewDto {
  optionId: string;
  content: string;
  order: number;
}

export interface AttemptQuestionViewDto {
  questionId: string;
  order: number;
  points: number;
  type: 'SingleChoice' | 'MultipleChoice';
  content: string;
  imageUrl?: string | null;
  options: AttemptOptionViewDto[];
  selectedOptionIds: string[];
}

export interface AttemptPaperDto {
  attemptId: string;
  examId: string;
  examTitle: string;
  status: 'InProgress' | 'Submitted' | 'AutoSubmitted';
  startedAt: string;
  expiresAt: string;
  serverTimeUtc: string;
  remainingSeconds: number;
  maxScore: number;
  questions: AttemptQuestionViewDto[];
}

export interface AttemptResultDto {
  attemptId: string;
  examId: string;
  examTitle: string;
  status: string;
  score: number;
  maxScore: number;
  isPassed: boolean;
  autoSubmitted: boolean;
  isLateSubmission: boolean;
  flaggedForReview: boolean;
  suspiciousEventCount: number;
  questions: Array<{
    questionId: string;
    order: number;
    content: string;
    type: string;
    maxPoints: number;
    earnedPoints: number;
    isCorrect: boolean;
    explanation?: string | null;
  }>;
}

export interface ExamStatisticsDto {
  examId: string;
  examTitle: string;
  totalSubmittedAttempts: number;
  passedCount: number;
  passRatePercent: number;
  meanScore: number;
  medianScore: number;
  minScore: number;
  maxScore: number;
  flaggedForReviewCount: number;
  histogram: Array<{ label: string; count: number }>;
  leaderboard: Array<{
    rank: number;
    studentName: string;
    studentEmail: string;
    score: number;
    maxScore: number;
    isPassed: boolean;
    durationSeconds: number;
    flaggedForReview: boolean;
  }>;
}

export interface ExamQuestionAnalyticsDto {
  examId: string;
  totalSubmittedAttempts: number;
  questions: Array<{
    questionId: string;
    topicName: string;
    difficulty: string;
    content: string;
    timesAppeared: number;
    correctCount: number;
    correctRatePercent: number;
    assessment: 'InsufficientData' | 'TooHard' | 'Balanced' | 'TooEasy';
  }>;
}

export interface ClassGroupDto {
  id: string;
  courseName: string;
  code: string;
  name: string;
  teacherId: string;
  teacherName: string;
  maxStudents: number;
  activeStudentCount: number;
  startDate: string;
}

export interface ClassroomDto {
  id: string;
  code: string;
  name: string;
  capacity: number;
}

export interface ClassSessionDto {
  id: string;
  classGroupId: string;
  className: string;
  classroomId: string;
  classroomName: string;
  startsAt: string;
  endsAt: string;
  topicTitle?: string | null;
}

export interface InvoiceSummaryDto {
  id: string;
  invoiceCode: string;
  studentName: string;
  description: string;
  originalAmount: number;
  discountAmount: number;
  netAmount: number;
  paidAmount: number;
  refundedAmount: number;
  balanceDue: number;
  dueDate: string;
  status: string;
}

export interface InvoiceDetailDto extends InvoiceSummaryDto {
  studentEmail: string;
  vietQr?: {
    qrImageUrl: string;
    bankCode: string;
    accountNumber: string;
    accountName: string;
    amount: number;
    transferContent: string;
  } | null;
  ledgerEntries: Array<{
    id: string;
    type: string;
    amount: number;
    signedAmount: number;
    idempotencyKey: string;
    note?: string | null;
    occurredAt: string;
  }>;
}

export interface ChildOverviewDto {
  studentId: string;
  studentName: string;
  studentEmail: string;
  relationship: string;
  enrolledClasses: string[];
  presentCount: number;
  absentCount: number;
  lateCount: number;
  progressGrades: Array<{
    id: string;
    title: string;
    score: number;
    maxScore: number;
    comment?: string | null;
  }>;
  recentExams: Array<{
    attemptId: string;
    examTitle: string;
    score: number;
    maxScore: number;
    isPassed: boolean;
    submittedAt?: string | null;
  }>;
}
