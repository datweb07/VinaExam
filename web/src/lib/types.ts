import type { FileAssetDto } from './files';

export type UserRole = 'SuperAdmin' | 'Admin' | 'Teacher' | 'Student' | 'Parent';

export interface AuthUser {
  id: string;
  email: string;
  fullName: string;
  role: UserRole;
  avatarUrl?: string | null;
  tenantId?: string | null;
  tenantSlug?: string | null;
  hasPassword?: boolean;
}

export interface UserDto {
  id: string;
  email: string;
  fullName: string;
  role: UserRole;
  isActive: boolean;
  lastLoginAt?: string | null;
  createdAt: string;
  twoFactorEnabled?: boolean;
}

export interface UserActiveSessionDto {
  id: string;
  createdByIp?: string | null;
  createdAt: string;
  expiresAt: string;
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

export type Difficulty = 'Easy' | 'Medium' | 'Hard';
export type QuestionType =
  | 'SingleChoice'
  | 'MultipleChoice'
  | 'TrueFalse'
  | 'FillInTheBlank'
  | 'Essay'
  | 'Matching'
  | 'Ordering';

export type ResultVisibilityPolicy = 'Immediate' | 'AfterExamCloses' | 'Hidden';
export type AttemptScoringMethod = 'Highest' | 'Latest' | 'Average';
export type RegradeAction = 'ChangeCorrectOptions' | 'AcceptMultipleOptions' | 'VoidQuestionAwardAll';
export type QuestionApprovalStatus = 'Draft' | 'Approved' | 'Rejected';
export type QuestionIssueStatus = 'Open' | 'Reviewed' | 'Resolved' | 'Dismissed';

export interface QuestionDto {
  id: string;
  subjectId: string;
  topicId: string;
  topicName: string;
  difficulty: Difficulty;
  type: QuestionType;
  content: string;
  imageUrl?: string | null;
  explanation?: string | null;
  options: QuestionOptionDto[];
  tags?: string[] | null;
  usageCount?: number;
  metadataJson?: string | null;
  currentVersion?: number;
  approvalStatus?: QuestionApprovalStatus;
  reviewNotes?: string | null;
  passageId?: string | null;
  passageTitle?: string | null;
}

export interface QuestionVersionDto {
  id: string;
  questionId: string;
  versionNumber: number;
  difficulty: Difficulty;
  type: QuestionType;
  content: string;
  imageUrl?: string | null;
  explanation?: string | null;
  metadataJson?: string | null;
  options: Array<{ optionId: string; content: string; isCorrect: boolean; displayOrder: number }>;
  createdAt: string;
  createdByUserId?: string | null;
}

export interface QuestionPassageDto {
  id: string;
  subjectId: string;
  topicId: string;
  title: string;
  content: string;
  audioUrl?: string | null;
  imageUrl?: string | null;
  questionCount: number;
  createdAt: string;
}

export interface QuestionIssueReportDto {
  id: string;
  questionId: string;
  questionContentPreview: string;
  examId: string;
  examTitle: string;
  attemptId: string;
  reportedByStudentId: string;
  studentName: string;
  reason: string;
  status: QuestionIssueStatus;
  resolutionNotes?: string | null;
  createdAt: string;
  resolvedAt?: string | null;
}

export interface ExamMatrixRuleDto {
  id: string;
  topicId: string;
  topicName: string;
  difficulty: Difficulty;
  questionCount: number;
  pointsPerQuestion: number;
}

export interface ExamSummaryDto {
  id: string;
  subjectId: string;
  subjectName: string;
  title: string;
  durationMinutes: number;
  startsAt?: string | null;
  endsAt?: string | null;
  passScore: number;
  totalQuestions: number;
  totalPoints: number;
  isPublished: boolean;
  createdAt?: string;
  maxAttempts?: number;
  wrongAnswerPenaltyRatio?: number;
  resultPolicy?: ResultVisibilityPolicy;
  showCorrectAnswers?: boolean;
  hasAccessCode?: boolean;
  assignedClassGroupId?: string | null;
  isArchived?: boolean;
  isTemplate?: boolean;
  lateEntryMinutes?: number | null;
  cooldownMinutes?: number;
  scoringMethod?: AttemptScoringMethod;
  attemptCount?: number;
  requireScreenProctoring?: boolean;
}

export interface ExamAssignmentDto {
  id: string;
  examId: string;
  classGroupId?: string | null;
  classGroupName?: string | null;
  studentId?: string | null;
  studentName?: string | null;
  studentEmail?: string | null;
  assignedAt: string;
}

export interface RegradeAttemptDeltaDto {
  attemptId: string;
  studentId: string;
  oldScore: number;
  newScore: number;
  oldPassed: boolean;
  newPassed: boolean;
}

export interface RegradeRunDto {
  id: string;
  examId: string;
  questionId: string;
  action: RegradeAction;
  reason: string;
  triggeredByUserId: string;
  triggeredAt: string;
  affectedAttemptCount: number;
  scoreChangedCount: number;
  idempotencyKey?: string | null;
  deltas: RegradeAttemptDeltaDto[];
}

export interface LiveMonitorStudentRowDto {
  studentId: string;
  studentName: string;
  studentEmail: string;
  monitorStatus: 'NotStarted' | 'InProgress' | 'Submitted' | 'AutoSubmitted';
  attemptId?: string | null;
  answeredCount: number;
  totalQuestions: number;
  remainingSeconds: number;
  suspiciousEventCount: number;
  suspicionScore: number;
  flaggedForReview: boolean;
  lastHeartbeatAt?: string | null;
  submittedAt?: string | null;
  score?: number | null;
  maxScore?: number | null;
  incidentNotes?: string | null;
}

export interface ExamLiveMonitorDto {
  examId: string;
  examTitle: string;
  serverTimeUtc: string;
  resultsPublishedAt?: string | null;
  notStartedCount: number;
  inProgressCount: number;
  submittedCount: number;
  flaggedCount: number;
  students: LiveMonitorStudentRowDto[];
}

export interface SuspiciousActivityDto {
  id: string;
  eventType: string;
  details?: string | null;
  occurredAt: string;
  snapshotDataUrl?: string | null;
  captureMode?: string | null;
}

export interface HeartbeatAttemptResponse {
  attemptId: string;
  status: string;
  serverTimeUtc: string;
  remainingSeconds: number;
  suspiciousEventCount: number;
  suspicionScore: number;
  flaggedForReview: boolean;
  latestTriggeredLogId?: string | null;
}

export interface AttemptEvidenceTimelineDto {
  attemptId: string;
  examId: string;
  studentId: string;
  studentName: string;
  suspiciousEventCount: number;
  suspicionScore: number;
  flaggedForReview: boolean;
  lastClientIp?: string | null;
  lastUserAgent?: string | null;
  lastHeartbeatAt?: string | null;
  incidentNotes?: string | null;
  reviewNotes?: string | null;
  reviewedAt?: string | null;
  suspiciousEvents: SuspiciousActivityDto[];
  interventions: Array<{
    id: string;
    action: string;
    deltaMinutes?: number | null;
    scoreDelta?: number | null;
    reason: string;
    performedAt: string;
  }>;
}

export interface PublicCertificateVerificationDto {
  verificationCode: string;
  tenantName: string;
  studentName: string;
  examTitle: string;
  subjectName: string;
  score: number;
  maxScore: number;
  scaledScore10: number;
  percentage: number;
  isPassed: boolean;
  submittedAtUtc: string;
  isValid: boolean;
}

export interface ExamAccommodationDto {
  id: string;
  examId: string;
  studentId: string;
  studentName: string;
  studentEmail: string;
  extraMinutes: number;
  extraAttempts: number;
  reason?: string | null;
}

export interface ExamDetailDto extends ExamSummaryDto {
  description?: string | null;
  shuffleQuestions: boolean;
  shuffleOptions: boolean;
  matrixRules: ExamMatrixRuleDto[];
}

export interface GeneratedExamPaperDto {
  seed: number;
  totalPoints: number;
  submittedAt?: string | null;
  resultsVisible?: boolean;
  correctAnswersVisible?: boolean;
  resultsPublishedAt?: string | null;
  questions: Array<{
    questionId: string;
    order: number;
    points: number;
    type: QuestionType;
    content: string;
    imageUrl?: string | null;
    options: Array<{ optionId: string; content: string; order: number }>;
  }>;
}

export interface AttemptOptionViewDto {
  optionId: string;
  content: string;
  order: number;
}

export interface AttemptPassageViewDto {
  passageId: string;
  title: string;
  content: string;
  audioUrl?: string | null;
  imageUrl?: string | null;
}

export interface AttemptQuestionViewDto {
  questionId: string;
  order: number;
  points: number;
  type: QuestionType;
  content: string;
  imageUrl?: string | null;
  options: AttemptOptionViewDto[];
  selectedOptionIds: string[];
  textAnswer?: string | null;
  passage?: AttemptPassageViewDto | null;
  matchingLeftItems?: string[] | null;
  matchingRightItems?: string[] | null;
  orderingItems?: string[] | null;
  sectionOrder?: number | null;
}

export interface ExamSectionViewDto {
  order: number;
  title: string;
  instructions?: string | null;
}

export interface StudentExamLobbyDto {
  examId: string;
  examTitle: string;
  subjectName: string;
  durationMinutes: number;
  extraMinutes: number;
  effectiveDurationMinutes: number;
  totalQuestions: number;
  totalPoints: number;
  passScore: number;
  startsAt?: string | null;
  endsAt?: string | null;
  lateEntryMinutes?: number | null;
  isLateEntryWarning: boolean;
  hasAccessCode: boolean;
  maxAttempts: number;
  extraAttempts: number;
  completedAttempts: number;
  remainingAttempts?: number | null;
  cooldownMinutes: number;
  nextRetakeAvailableAt?: string | null;
  resultPolicy: ResultVisibilityPolicy;
  accommodationReason?: string | null;
  activeAttemptId?: string | null;
  serverTimeUtc: string;
  requireScreenProctoring?: boolean;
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
  sections?: ExamSectionViewDto[] | null;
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
  submittedAt?: string | null;
  resultsVisible?: boolean;
  correctAnswersVisible?: boolean;
  resultsPublishedAt?: string | null;
  questions: Array<{
    questionId: string;
    order: number;
    content: string;
    type: string;
    maxPoints: number;
    earnedPoints: number;
    isCorrect: boolean;
    selectedOptionIds?: string[];
    correctOptionIds?: string[];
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
    attemptId?: string;
    studentId?: string;
    studentName: string;
    studentEmail: string;
    score: number;
    maxScore: number;
    isPassed: boolean;
    durationSeconds: number;
    submittedAt?: string | null;
    flaggedForReview: boolean;
  }>;
}

export interface ExamQuestionAnalyticsDto {
  examId: string;
  totalSubmittedAttempts: number;
  submittedAt?: string | null;
  resultsVisible?: boolean;
  correctAnswersVisible?: boolean;
  resultsPublishedAt?: string | null;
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

export interface CourseDto {
  id: string;
  code: string;
  name: string;
  description?: string | null;
  tuitionFee: number;
  totalSessions: number;
}

export interface ClassGroupDto {
  id: string;
  courseId: string;
  courseName: string;
  code: string;
  name: string;
  teacherId: string;
  teacherName: string;
  maxStudents: number;
  activeStudentCount: number;
  startDate: string;
  endDate?: string | null;
  isActive: boolean;
  branchId?: string | null;
  academicTermId?: string | null;
}

export interface ClassroomDto {
  id: string;
  code: string;
  name: string;
  capacity: number;
  location?: string | null;
}

export type ClassSessionStatus = 'Scheduled' | 'Completed' | 'Cancelled' | 'Rescheduled';

export interface ClassSessionDto {
  id: string;
  classGroupId: string;
  className: string;
  classroomId: string;
  classroomName: string;
  teacherId: string;
  startsAt: string;
  endsAt: string;
  topicTitle?: string | null;
  teacherName?: string | null;
  status?: ClassSessionStatus;
  isMakeup?: boolean;
  hasSubstituteTeacher?: boolean;
  cancelReason?: string | null;
  onlineMeetingUrl?: string | null;
  onlineMeetingProvider?: string | null;
}

export interface StudentExamAttemptBriefDto {
  attemptId: string;
  score: number;
  maxScore: number;
  isPassed: boolean;
  submittedAt?: string | null;
}

export interface StudentExamSummaryDto {
  examId: string;
  scoringMethod: AttemptScoringMethod;
  officialScore?: number | null;
  passScore: number;
  isPassed: boolean;
  completedAttempts: number;
  maxAttempts: number;
  remainingAttempts?: number | null;
  nextRetakeAvailableAt?: string | null;
  attempts: StudentExamAttemptBriefDto[];
  resultsVisible?: boolean;
  resultsPublishedAt?: string | null;
}

export interface PersonalDataExportDto {
  exportedAt: string;
  profile: {
    id: string;
    email: string;
    fullName: string;
    role: string;
    status: string;
    twoFactorEnabled: boolean;
    lastLoginAt?: string | null;
    createdAt: string;
  };
  enrollments: Array<{ classGroupId: string; className: string; status: string; enrolledAt: string }>;
  examAttempts: Array<{
    attemptId: string;
    examId: string;
    examTitle: string;
    status: string;
    score?: number | null;
    maxScore: number;
    startedAt: string;
    submittedAt?: string | null;
  }>;
  invoices: Array<{
    invoiceId: string;
    invoiceCode: string;
    status: string;
    netAmount: number;
    paidAmount: number;
    balanceDue: number;
    dueDate: string;
    createdAt: string;
  }>;
  contactBookEntries: Array<{
    id: string;
    category: string;
    content: string;
    createdAt: string;
    parentAcknowledgedAt?: string | null;
  }>;
  recentNotifications: Array<{
    id: string;
    type: string;
    title: string;
    message: string;
    isRead: boolean;
    createdAt: string;
  }>;
  activeSessions: Array<{
    sessionId: string;
    createdAt: string;
    expiresAt: string;
    createdByIp?: string | null;
  }>;
}

export interface AnonymizeMyAccountResult {
  userId: string;
  anonymizedAt: string;
  revokedSessionCount: number;
}

export interface StudentDashboardMetricsDto {
  recentAverageScore10?: number | null;
  completedExamsCount: number;
  attendanceRatePercent?: number | null;
  activeClassesCount: number;
}

export interface StudentTodoItemDto {
  kind: 'Session' | 'Assignment' | 'Exam' | 'Invoice' | string;
  id: string;
  title: string;
  subtitle?: string | null;
  dueAt?: string | null;
  linkUrl: string;
  tone: 'info' | 'warning' | 'danger' | string;
}

export interface StudentDashboardClassDto {
  classGroupId: string;
  classCode: string;
  className: string;
  teacherName: string;
  completedSessions: number;
  plannedTotalSessions: number;
}

export interface StudentDashboardResultDto {
  attemptId: string;
  examId: string;
  examTitle: string;
  subjectName: string;
  status: string;
  resultsVisible: boolean;
  score?: number | null;
  maxScore: number;
  isPassed?: boolean | null;
  submittedAt?: string | null;
  resultsPublishedAt?: string | null;
}

export interface StudentDashboardNotificationDto {
  id: string;
  type: string;
  title: string;
  message: string;
  isRead: boolean;
  createdAt: string;
  linkUrl?: string | null;
}

export interface StudentDashboardDto {
  metrics: StudentDashboardMetricsDto;
  todos: StudentTodoItemDto[];
  classes: StudentDashboardClassDto[];
  recentResults: StudentDashboardResultDto[];
  recentNotifications: StudentDashboardNotificationDto[];
}

export interface StudentAttemptHistoryItemDto {
  attemptId: string;
  examId: string;
  examTitle: string;
  subjectId: string;
  subjectName: string;
  status: string;
  resultsVisible: boolean;
  score?: number | null;
  maxScore: number;
  percentage?: number | null;
  isPassed?: boolean | null;
  startedAt: string;
  submittedAt?: string | null;
  resultsPublishedAt?: string | null;
}

export interface StudentScoreTrendPointDto {
  attemptId: string;
  examTitle: string;
  subjectName: string;
  submittedAt: string;
  score: number;
  maxScore: number;
  percentage: number;
  anonymousClassAveragePercent?: number | null;
}

export interface StudentSubjectProgressDto {
  subjectId: string;
  subjectName: string;
  attemptCount: number;
  averagePercentage: number;
  bestPercentage: number;
}

export interface StudentTopicMasteryDto {
  topicId: string;
  topicName: string;
  subjectName: string;
  answeredCount: number;
  correctCount: number;
  accuracyPercent: number;
}

export interface StudentProgressDto {
  trend: StudentScoreTrendPointDto[];
  bySubject: StudentSubjectProgressDto[];
  byTopic: StudentTopicMasteryDto[];
}

export interface StudentGradeComponentItemDto {
  kind: 'Assignment' | 'Exam' | 'Progress' | string;
  title: string;
  score: number;
  maxScore: number;
  recordedAt?: string | null;
}

export interface StudentClassGradesDto {
  classGroupId: string;
  classCode: string;
  className: string;
  weights: {
    attendanceWeight: number;
    assignmentWeight: number;
    examWeight: number;
    progressWeight: number;
  };
  attendanceScore10: number;
  assignmentScore10: number;
  examScore10: number;
  progressScore10: number;
  finalScore10: number;
  components: StudentGradeComponentItemDto[];
  groups?: Array<{ name: string; weight: number; score10: number }> | null;
}

export interface StudentClassAttendanceSummaryDto {
  classGroupId: string;
  classCode: string;
  className: string;
  presentCount: number;
  lateCount: number;
  absentCount: number;
  excusedCount: number;
  totalRecorded: number;
  attendanceRatePercent?: number | null;
  isLowAttendance: boolean;
}

export interface StudentAttendanceRecordItemDto {
  sessionId: string;
  classGroupId: string;
  className: string;
  startsAt: string;
  topicTitle?: string | null;
  status: 'Present' | 'Late' | 'Absent' | 'Excused';
  note?: string | null;
}

export interface StudentAttendanceOverviewDto {
  overallAttendanceRatePercent?: number | null;
  totalRecorded: number;
  byClass: StudentClassAttendanceSummaryDto[];
  records: StudentAttendanceRecordItemDto[];
}

export interface StudentCertificateDto {
  attemptId: string;
  examId: string;
  examTitle: string;
  subjectName: string;
  score: number;
  maxScore: number;
  scaledScore10: number;
  percentage: number;
  submittedAt: string;
  verificationCode?: string | null;
}

export type PracticeMode = 'Study' | 'MockExam';
export type PracticeSessionStatus = 'InProgress' | 'Completed';

export interface PracticeSessionPaperDto {
  sessionId: string;
  mode: PracticeMode;
  status: PracticeSessionStatus;
  durationMinutes?: number | null;
  startedAt: string;
  totalQuestions: number;
  questions: AttemptQuestionViewDto[];
}

export interface PracticeAnswerFeedbackDto {
  questionId: string;
  isCorrect: boolean;
  correctOptionIds: string[];
  explanation?: string | null;
  answeredCount: number;
  correctCount: number;
}

export interface PracticeTopicBreakdownDto {
  topicId: string;
  topicName: string;
  total: number;
  correct: number;
  accuracyPercent: number;
}

export interface PracticeQuestionReviewDto {
  questionId: string;
  order: number;
  content: string;
  type: QuestionType;
  topicName: string;
  isCorrect: boolean;
  selectedOptionIds: string[];
  correctOptionIds: string[];
  explanation?: string | null;
}

export interface PracticeSessionResultDto {
  sessionId: string;
  mode: PracticeMode;
  totalQuestions: number;
  answeredCount: number;
  correctCount: number;
  accuracyPercent: number;
  completedAt: string;
  byTopic: PracticeTopicBreakdownDto[];
  questions: PracticeQuestionReviewDto[];
}

export interface PracticeSessionSummaryDto {
  sessionId: string;
  mode: PracticeMode;
  status: PracticeSessionStatus;
  totalQuestions: number;
  answeredCount: number;
  correctCount: number;
  accuracyPercent: number;
  startedAt: string;
  completedAt?: string | null;
}

export interface StudentPracticeHistoryDto {
  totalSessions: number;
  totalQuestionsPracticed: number;
  sessionsThisWeek: number;
  currentStreakDays: number;
  recentSessions: PracticeSessionSummaryDto[];
}

export interface StudentMistakeItemDto {
  questionId: string;
  subjectId: string;
  subjectName: string;
  topicId: string;
  topicName: string;
  difficulty: Difficulty;
  type: QuestionType;
  content: string;
  explanation?: string | null;
  wrongCount: number;
  lastWrongAt: string;
  personalNote?: string | null;
  isMastered: boolean;
  reviewStage: number;
  nextReviewAt?: string | null;
  isDueForReview: boolean;
}

export interface StudentStudyGroupMemberDto {
  fullName: string;
  isLeader: boolean;
  isMe: boolean;
}

export interface StudentStudyGroupDto {
  studyGroupId: string;
  classGroupId: string;
  classCode: string;
  className: string;
  groupName: string;
  description?: string | null;
  isLeader: boolean;
  members: StudentStudyGroupMemberDto[];
}

export interface StudentSessionHomeworkDto {
  sessionId: string;
  classGroupId: string;
  classCode: string;
  className: string;
  startsAt: string;
  endsAt: string;
  topicTaught: string;
  lessonSummary: string;
  homeworkAssigned?: string | null;
  recordedAt: string;
}

export interface StudentPublishedReportCardDto {
  id: string;
  classGroupId: string;
  classCode: string;
  className: string;
  periodLabel: string;
  attendanceScore10: number;
  assignmentScore10: number;
  examScore10: number;
  progressScore10: number;
  finalScore10: number;
  attendanceRatePercent: number;
  teacherRemark?: string | null;
  publishedAt: string;
  canDownloadPdf: boolean;
}

export interface StudentOutcomeEvidenceDto {
  targetType: 'Assignment' | 'Question' | string;
  targetId: string;
  title: string;
  scorePercent: number;
  recordedAt?: string | null;
}

export interface StudentLearningOutcomeItemDto {
  outcomeId: string;
  code: string;
  title: string;
  description?: string | null;
  attainmentPercent?: number | null;
  status: 'Achieved' | 'NearTarget' | 'NeedsImprovement' | 'NoEvidence' | string;
  evidenceCount: number;
  evidences: StudentOutcomeEvidenceDto[];
}

export interface StudentCourseOutcomesDto {
  courseId: string;
  courseName: string;
  classGroupId: string;
  classCode: string;
  className: string;
  outcomes: StudentLearningOutcomeItemDto[];
}

export interface StudentLearningOutcomesOverviewDto {
  hasProFeature: boolean;
  courses: StudentCourseOutcomesDto[];
}

export interface StudentLessonPlanItemDto {
  id: string;
  orderIndex: number;
  sessionNumber: number;
  title: string;
  objectives?: string | null;
  isCompleted: boolean;
  completedAt?: string | null;
  linkedMaterialId?: string | null;
  linkedMaterialTitle?: string | null;
  linkedMaterialUrl?: string | null;
  linkedAssignmentId?: string | null;
  linkedAssignmentTitle?: string | null;
}

export interface StudentClassLessonPlanDto {
  hasProFeature: boolean;
  isShared: boolean;
  classGroupId: string;
  classCode: string;
  className: string;
  plannedSessionsCount: number;
  taughtSessionsCount: number;
  totalItems: number;
  completedItems: number;
  items: StudentLessonPlanItemDto[];
}

export interface StudentCenterContactDto {
  centerName: string;
  contactEmail?: string | null;
  contactPhone?: string | null;
  address?: string | null;
  website?: string | null;
}

export interface StudentOnboardingStatusDto {
  hasJoinedClass: boolean;
  hasConfiguredNotifications: boolean;
  hasLinkedParent: boolean;
  centerContact: StudentCenterContactDto;
}

export interface StudentSearchHitDto {
  category: 'class' | 'assignment' | 'material' | 'exam' | 'notification' | 'invoice' | string;
  id: string;
  title: string;
  subtitle?: string | null;
  linkUrl: string;
}

export interface StudentGlobalSearchResultDto {
  query: string;
  totalHits: number;
  classes: StudentSearchHitDto[];
  assignments: StudentSearchHitDto[];
  materials: StudentSearchHitDto[];
  exams: StudentSearchHitDto[];
  notifications: StudentSearchHitDto[];
  invoices: StudentSearchHitDto[];
}

// --- Phase 9: Optional Student Portal DTOs (ADR-065) ---

export type ExtensionRequestStatus = 'Pending' | 'Approved' | 'Rejected';

export interface AssignmentExtensionRequestDto {
  id: string;
  assignmentId: string;
  assignmentTitle: string;
  classGroupId: string;
  className: string;
  studentId: string;
  studentName: string;
  originalDueAt: string;
  requestedDueAt: string;
  reason: string;
  status: ExtensionRequestStatus;
  teacherNote?: string | null;
  createdAt: string;
  resolvedAt?: string | null;
}

export interface StudentSessionNoteDto {
  classSessionId: string;
  content: string;
  keyTakeaways?: string | null;
  updatedAt?: string | null;
}

export interface StudentParentConsentDto {
  linkId: string;
  parentFullName: string;
  relationship: string;
  shareGradesConsent: boolean;
  shareAttendanceConsent: boolean;
  shareScheduleConsent: boolean;
  consentUpdatedAt?: string | null;
}

export interface ExternalCalendarEventDto {
  externalEventId: string;
  summary: string;
  startsAt: string;
  endsAt: string;
  isAllDay: boolean;
  htmlLink?: string | null;
}

export interface StudentGoogleCalendarStatusDto {
  isServerConfigured: boolean;
  isConnected: boolean;
  externalAccountEmail?: string | null;
  lastSyncedAt?: string | null;
  lastSyncSummary?: string | null;
}

export interface StudentGoogleCalendarSyncResultDto {
  pushedEventsCount: number;
  externalEvents: ExternalCalendarEventDto[];
  syncedAt: string;
}

export interface StudentOutcomeGoalDto {
  id: string;
  learningOutcomeId: string;
  targetPercent: number;
  targetDate?: string | null;
  personalPlan?: string | null;
  updatedAt: string;
}

export interface SelfStudyGroupMemberDto {
  studentId: string;
  fullName: string;
  isLeader: boolean;
  joinedAt: string;
}

export interface SelfStudyGroupDto {
  id: string;
  classGroupId: string;
  name: string;
  studyGoal?: string | null;
  joinCode?: string | null;
  maxMembers: number;
  isMember: boolean;
  isLeader: boolean;
  members: SelfStudyGroupMemberDto[];
  createdAt: string;
}

export interface AssignmentAttachmentDto {
  id: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  downloadUrl: string;
  createdAt: string;
}

export interface StudentAssignmentItemDto {
  assignmentId: string;
  classGroupId: string;
  classCode: string;
  className: string;
  title: string;
  description?: string | null;
  dueAt: string;
  maxScore: number;
  allowLateSubmission: boolean;
  submissionStatus: 'NotSubmitted' | 'Submitted' | 'Late' | 'AwaitingRelease' | 'Graded' | string;
  submittedAt?: string | null;
  score?: number | null;
  feedback?: string | null;
  myTextContent?: string | null;
  myFileUrl?: string | null;
  canSubmitOrResubmit: boolean;
  latePenaltyPercentPerDay?: number;
  allowResubmission?: boolean;
  gradeReleasePolicy?: 'Immediate' | 'ManualBatch' | 'Scheduled' | string;
  gradesPublishedAt?: string | null;
  isGradePublished?: boolean;
  gradeVisibilityState?: 'NotGraded' | 'PendingRelease' | 'Scheduled' | 'Published' | string;
  latePenaltyApplied?: number;
  rubricId?: string | null;
  rubricTitle?: string | null;
  rubricCriteriaJson?: string | null;
  rubricScoresJson?: string | null;
  gradedAt?: string | null;
  isGroupAssignment?: boolean;
  studyGroupId?: string | null;
  attachments?: AssignmentAttachmentDto[];
  studyGroupName?: string | null;
  studyGroupMembers?: StudentStudyGroupMemberDto[] | null;
  submittedByStudentName?: string | null;
  cutoffAt?: string | null;
  allowedSubmissionKinds?: string;
  allowedFileExtensions?: string[] | null;
  maxFiles?: number;
  maxSubmissions?: number;
  submissionCount?: number;
}

export interface StudentMaterialItemDto {
  materialId: string;
  classGroupId: string;
  classCode: string;
  className: string;
  chapterName: string;
  title: string;
  type: MaterialType;
  url: string;
  description?: string | null;
  createdAt: string;
  isCompleted: boolean;
  isFavorite: boolean;
}

export interface ClassDiscussionPostDto {
  id: string;
  classGroupId: string;
  parentPostId?: string | null;
  authorDisplayName: string;
  authorRole: string;
  title?: string | null;
  content: string;
  isHiddenByModerator: boolean;
  reportCount: number;
  createdAt: string;
}

export type StudentRequestStatus = 'Pending' | 'Approved' | 'Rejected';
export type EnrollmentRequestType = 'Enroll' | 'Hold' | 'Transfer';

export interface StudentLeaveRequestDto {
  id: string;
  classGroupId: string;
  className: string;
  classSessionId?: string | null;
  studentId: string;
  studentName: string;
  reason: string;
  attachmentUrl?: string | null;
  makeupPreference?: string | null;
  status: StudentRequestStatus;
  reviewNote?: string | null;
  createdAt: string;
  reviewedAt?: string | null;
}

export interface OpenClassCatalogItemDto {
  classGroupId: string;
  code: string;
  name: string;
  courseName: string;
  teacherName: string;
  maxStudents: number;
  activeStudentCount: number;
  availableSeats: number;
  startDate: string;
  endDate?: string | null;
  myEnrollmentStatus?: string | null;
}

export interface StudentEnrollmentRequestDto {
  id: string;
  studentId: string;
  studentName: string;
  requestType: EnrollmentRequestType;
  targetClassGroupId?: string | null;
  targetClassName?: string | null;
  fromClassGroupId?: string | null;
  fromClassName?: string | null;
  reason?: string | null;
  status: StudentRequestStatus;
  reviewNote?: string | null;
  createdAt: string;
  reviewedAt?: string | null;
  review?: {
    targetActiveCount?: number | null;
    targetMaxStudents?: number | null;
    conflictingClassName?: string | null;
    conflictStartsAt?: string | null;
    outstandingBalance: number;
  } | null;
}

export type ClassGroupStatus = 'Active' | 'Completed' | 'Cancelled';

export interface ClassSessionProgressDto {
  classGroupId: string;
  className: string;
  status: ClassGroupStatus;
  plannedTotalSessions: number;
  scheduledCount: number;
  completedCount: number;
  cancelledCount: number;
  rescheduledCount: number;
  makeupCount: number;
  remainingSessions: number;
}

export interface TenantHolidayDto {
  id: string;
  date: string;
  name: string;
  isRecurringAnnual: boolean;
}

export type EnrollmentStatus = 'Active' | 'Completed' | 'Dropped' | 'Waitlisted' | 'OnHold';

export interface ClassEnrollmentDetailDto {
  id: string;
  classGroupId: string;
  studentId: string;
  studentName: string;
  studentEmail: string;
  status: EnrollmentStatus;
  holdUntil?: string | null;
  statusReason?: string | null;
  transferredFromClassId?: string | null;
  enrolledAt: string;
}
export type ContactBookCategory = 'General' | 'Praise' | 'Warning' | 'Homework' | 'Attendance';

export interface ContactBookEntryDto {
  id: string;
  classGroupId: string;
  studentId: string;
  studentName: string;
  authorUserId: string;
  authorName: string;
  category: ContactBookCategory;
  content: string;
  visibleToParent: boolean;
  parentAcknowledgedAt?: string | null;
  createdAt: string;
}

export interface StudentProfileSummaryDto {
  studentId: string;
  fullName: string;
  email: string;
  totalSessionsAttended: number;
  totalSessionsRecorded: number;
  attendanceRatePercent: number;
  enrollments: Array<{
    enrollmentId: string;
    classGroupId: string;
    classCode: string;
    className: string;
    status: EnrollmentStatus;
    holdUntil?: string | null;
    statusReason?: string | null;
    enrolledAt: string;
  }>;
  recentAttempts: Array<{
    attemptId: string;
    examId: string;
    examTitle: string;
    score: number;
    maxScore: number;
    isPassed: boolean;
    submittedAt?: string | null;
  }>;
  recentContactBookEntries: ContactBookEntryDto[];
}

export type AttendanceStatus = 'Present' | 'Absent' | 'Late';

export type DiscountType = 'Percent' | 'FixedAmount';
export type CashPaymentMethod = 'Cash' | 'BankTransfer' | 'Card';
export type LedgerEntryType = 'Charge' | 'Discount' | 'Payment' | 'Refund';

export interface DiscountCouponDto {
  id: string;
  code: string;
  name: string;
  discountType: DiscountType;
  value: number;
  maxDiscountAmount?: number | null;
  minOrderAmount?: number | null;
  maxRedemptions?: number | null;
  redeemedCount: number;
  validFrom?: string | null;
  validTo?: string | null;
  isActive: boolean;
}

export interface GenerateClassInvoicesResultDto {
  classGroupId: string;
  createdCount: number;
  skippedExistingCount: number;
  createdInvoiceIds: string[];
}

export interface CashPaymentReceiptDto {
  invoiceId: string;
  invoiceCode: string;
  receiptNumber: string;
  paymentMethod: CashPaymentMethod;
  amountPaid: number;
  remainingBalance: number;
  invoiceStatus: string;
  paidAtUtc: string;
}

export interface AgingBucketDto {
  bucket: string;
  invoiceCount: number;
  totalBalance: number;
}

export interface AgingReceivablesReportDto {
  asOfDate: string;
  totalReceivable: number;
  buckets: AgingBucketDto[];
}

export interface LedgerStreamItemDto {
  id: string;
  invoiceId: string;
  invoiceCode: string;
  type: LedgerEntryType;
  amount: number;
  signedAmount: number;
  idempotencyKey: string;
  externalTransactionId?: string | null;
  note?: string | null;
  occurredAt: string;
}

export interface KeysetPageResult<T> {
  items: T[];
  pageSize: number;
  hasNext: boolean;
  nextCursor?: string | null;
}

export interface TeacherPayRateDto {
  id: string;
  teacherId: string;
  teacherName: string;
  ratePerSession: number;
  makeupBonusPerSession: number;
  effectiveFrom: string;
  ratePerHour: number;
  ratePerStudent: number;
}

export interface TeacherPayrollRowDto {
  teacherId: string;
  teacherName: string;
  regularSessionsCount: number;
  substituteSessionsCount: number;
  makeupSessionsCount: number;
  totalTaughtSessions: number;
  ratePerSession: number;
  makeupBonusPerSession: number;
  totalPayVnd: number;
  ratePerHour: number;
  ratePerStudent: number;
  taughtHours: number;
  attendedStudents: number;
  sessionsWithoutAttendance: number;
  adjustments: Array<{ id: string; amount: number; reason: string }>;
}

export interface MonthlyPayrollSummaryDto {
  year: number;
  month: number;
  grandTotalPayVnd: number;
  teachers: TeacherPayrollRowDto[];
  closedAt?: string | null;
}

export interface InvoiceSummaryDto {
  id: string;
  invoiceCode: string;
  studentId: string;
  studentName: string;
  classGroupId?: string | null;
  description: string;
  originalAmount: number;
  discountAmount: number;
  netAmount: number;
  paidAmount: number;
  refundedAmount: number;
  balanceDue: number;
  dueDate: string;
  status: string;
  createdAt?: string;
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
    externalTransactionId?: string | null;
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
    weight?: number;
    comment?: string | null;
    gradedAt?: string;
  }>;
  recentExams: Array<{
    attemptId: string;
    examTitle: string;
    score: number;
    maxScore: number;
    isPassed: boolean;
    submittedAt?: string | null;
  }>;
  shareGradesConsent?: boolean;
  shareAttendanceConsent?: boolean;
  shareScheduleConsent?: boolean;
}

export type NotificationType =
  | 'System'
  | 'ExamUpcoming'
  | 'GradePublished'
  | 'AssignmentDue'
  | 'InvoiceIssued'
  | 'InvoiceOverdue'
  | 'PaymentSucceeded'
  | 'AppealResolved';

export interface NotificationDto {
  id: string;
  type: NotificationType;
  title: string;
  message: string;
  linkUrl?: string | null;
  isRead: boolean;
  readAt?: string | null;
  createdAt: string;
}

export interface NotificationFeedResponse {
  unreadCount: number;
  page: PagedResult<NotificationDto>;
}

export interface NotificationPreferenceDto {
  type: NotificationType;
  inAppEnabled: boolean;
  emailEnabled: boolean;
}

export interface AuditLogDto {
  id: string;
  userId?: string | null;
  userEmail?: string | null;
  action: string;
  entityName: string;
  entityId: string;
  oldValues?: string | null;
  newValues?: string | null;
  ipAddress?: string | null;
  traceId?: string | null;
  occurredAt: string;
}

export interface DeletedRecordDto {
  id: string;
  entityType: string;
  label: string;
  deletedAt?: string | null;
}

export interface ManualGradingItemDto {
  answerId: string;
  attemptId: string;
  examId: string;
  examTitle: string;
  studentId: string;
  studentName: string;
  questionId: string;
  questionContent: string;
  studentTextAnswer?: string | null;
  maxPoints: number;
  earnedPoints?: number | null;
  teacherComment?: string | null;
  requiresManualGrading: boolean;
  submittedAt?: string | null;
}

export interface ManualGradingQueueResponse {
  pendingCount: number;
  gradedCount: number;
  items: ManualGradingItemDto[];
}

export type AppealStatus = 'Pending' | 'Approved' | 'Rejected';

export interface GradeAppealDto {
  id: string;
  attemptId: string;
  examTitle: string;
  questionId?: string | null;
  studentId: string;
  studentName: string;
  reason: string;
  status: AppealStatus;
  originalScore: number;
  adjustedScore?: number | null;
  teacherResponse?: string | null;
  createdAt: string;
  resolvedAt?: string | null;
}

export interface FlaggedAttemptDto {
  attemptId: string;
  examId: string;
  examTitle: string;
  studentId: string;
  studentName: string;
  studentEmail: string;
  score: number;
  maxScore: number;
  suspiciousEventCount: number;
  suspicionScore: number;
  flaggedForReview: boolean;
  reviewNotes?: string | null;
  reviewedAt?: string | null;
  submittedAt?: string | null;
}

export interface ItemAnalysisRowDto {
  questionId: string;
  topicName: string;
  content: string;
  sampleSize: number;
  difficultyIndex: number;
  discriminationIndex: number;
  shouldReview: boolean;
  recommendation: string;
}

export interface ExamItemAnalysisDto {
  examId: string;
  examTitle: string;
  totalAttempts: number;
  items: ItemAnalysisRowDto[];
}

export interface ClassAnnouncementDto {
  files?: FileAssetDto[] | null;
  id: string;
  classGroupId: string;
  authorName: string;
  title: string;
  content: string;
  isPinned: boolean;
  isArchived?: boolean;
  createdAt: string;
}

export type MaterialType = 'File' | 'Link' | 'Video';

export interface LearningMaterialDto {
  id: string;
  classGroupId: string;
  chapterName: string;
  title: string;
  type: MaterialType;
  url: string;
  description?: string | null;
  isArchived?: boolean;
  createdAt: string;
}

export interface AssignmentDto {
  id: string;
  classGroupId: string;
  title: string;
  description?: string | null;
  dueAt: string;
  maxScore: number;
  allowLateSubmission: boolean;
  submissionCount: number;
  myStatus?: string | null;
  myScore?: number | null;
  isArchived?: boolean;
}

export interface AssignmentSubmissionDto {
  id: string;
  assignmentId: string;
  studentId: string;
  studentName: string;
  textContent?: string | null;
  fileUrl?: string | null;
  status: string;
  submittedAt: string;
  score?: number | null;
  feedback?: string | null;
}

export interface ClassGradebookDto {
  classGroupId: string;
  className: string;
  weights: {
    attendanceWeight: number;
    assignmentWeight: number;
    examWeight: number;
    progressWeight: number;
  };
  options: { dropLowestAssignments: number; dropLowestProgress: number; lockedAt?: string | null };
  rows: Array<{
    studentId: string;
    studentName: string;
    studentEmail: string;
    attendanceScore10: number;
    assignmentScore10: number;
    examScore10: number;
    progressScore10: number;
    finalScore10: number;
    categoryScores?: Array<{ categoryId: string; score10: number }> | null;
  }>;
  categories?: Array<{ id: string; name: string; weight: number; dropLowest: number }> | null;
}

export interface InvoiceInstallmentDto {
  id: string;
  invoiceId: string;
  installmentNumber: number;
  amount: number;
  dueDate: string;
  status: 'Pending' | 'Paid' | 'Overdue';
  paidAt?: string | null;
}

export interface FinancialSummaryDto {
  totalBilled: number;
  totalCollected: number;
  totalRefunded: number;
  netRevenue: number;
  totalOutstanding: number;
  totalInvoices: number;
  paidInvoicesCount: number;
  overdueInvoicesCount: number;
  monthlyRevenue: Array<{
    month: string;
    collectedAmount: number;
    refundedAmount: number;
    netRevenue: number;
  }>;
  revenueByClass: Array<{
    classGroupId?: string | null;
    className: string;
    billedAmount: number;
    collectedAmount: number;
    outstandingAmount: number;
  }>;
}

export interface RefundApprovalRequestDto {
  id: string;
  invoiceId: string;
  invoiceCode: string;
  studentName: string;
  amount: number;
  reason: string;
  status: 'Pending' | 'Approved' | 'Rejected';
  reviewNote?: string | null;
  createdAt: string;
  reviewedAt?: string | null;
}

export interface CloneClassContentResultDto {
  announcementsCopied: number;
  materialsCopied: number;
  assignmentsCopied: number;
  lessonPlanItemsCopied: number;
}

export interface SessionLogbookEntryDto {
  logbookId?: string | null;
  classSessionId: string;
  classGroupId: string;
  className: string;
  startsAt: string;
  endsAt: string;
  sessionStatus: string;
  sessionTopicTitle?: string | null;
  topicTaught?: string | null;
  lessonSummary?: string | null;
  homeworkAssigned?: string | null;
  generalRemarks?: string | null;
  shareHomeworkWithStudents: boolean;
  loggedAt?: string | null;
  absentStudentNames: string[];
  presentCount: number;
  absentCount: number;
}

export type TeacherScheduleRequestType = 'Leave' | 'Reschedule';
export type TeacherScheduleRequestStatus = 'Pending' | 'Approved' | 'Rejected';

export interface TeacherScheduleRequestDto {
  id: string;
  teacherId: string;
  teacherName: string;
  classSessionId: string;
  classGroupId: string;
  className: string;
  sessionStartsAt: string;
  sessionEndsAt: string;
  requestType: TeacherScheduleRequestType;
  reason: string;
  proposedSubstituteTeacherId?: string | null;
  proposedSubstituteTeacherName?: string | null;
  proposedMakeupStartsAt?: string | null;
  proposedMakeupEndsAt?: string | null;
  status: TeacherScheduleRequestStatus;
  adminNote?: string | null;
  createdAt: string;
  reviewedAt?: string | null;
}

// --- Parent Portal DTOs ---

export interface ParentNavBadgesDto {
  unreadNotificationsCount: number;
  unacknowledgedContactBookCount: number;
  unpaidInvoicesCount: number;
  upcomingConferencesCount: number;
  pendingLeaveRequestsCount: number;
  unreadMessagesCount: number;
}

export interface ParentUpcomingSessionDto {
  sessionId: string;
  classGroupId: string;
  className: string;
  classroomName: string;
  teacherName?: string | null;
  topicTitle?: string | null;
  startsAt: string;
  endsAt: string;
  status: string;
  studentIds: string[];
}

export interface ParentUpcomingConferenceDto {
  slotId: string;
  teacherName: string;
  studentId?: string | null;
  studentName?: string | null;
  startsAt: string;
  endsAt: string;
  meetingUrl?: string | null;
  parentNote?: string | null;
}

export interface ParentDashboardDto {
  children: ChildOverviewDto[];
  upcomingSessions: ParentUpcomingSessionDto[];
  upcomingConferences: ParentUpcomingConferenceDto[];
  recentContactBook: ContactBookEntryDto[];
  unreadNotificationsCount: number;
  unacknowledgedContactBookCount: number;
  unpaidInvoicesCount: number;
  unpaidInvoicesTotal: number;
  pendingLeaveRequestsCount: number;
}

export interface ParentAttendanceRecordDto {
  id: string;
  studentId: string;
  studentName: string;
  classGroupId: string;
  className: string;
  classSessionId: string;
  sessionStartsAt: string;
  sessionEndsAt: string;
  topicTitle?: string | null;
  teacherName?: string | null;
  status: 'Present' | 'Absent' | 'Late' | 'Excused';
  note?: string | null;
  recordedAt: string;
}

export interface ParentAttendanceMonthlySummaryDto {
  monthKey: string;
  total: number;
  present: number;
  late: number;
  absent: number;
  excused: number;
  attendanceRatePercent: number;
}

export interface ParentAttendanceOverviewDto {
  consentRevoked: boolean;
  totalSessions: number;
  presentCount: number;
  lateCount: number;
  absentCount: number;
  excusedCount: number;
  attendanceRatePercent: number;
  monthlyBreakdown: ParentAttendanceMonthlySummaryDto[];
  records: ParentAttendanceRecordDto[];
}

export interface ConferenceSlotDto {
  id: string;
  teacherId: string;
  teacherName: string;
  classGroupId?: string | null;
  className?: string | null;
  startsAt: string;
  endsAt: string;
  meetingUrl?: string | null;
  status: 'Available' | 'Booked' | 'Cancelled' | 'Completed';
  bookedByParentId?: string | null;
  bookedByParentName?: string | null;
  bookedForStudentId?: string | null;
  bookedForStudentName?: string | null;
  parentNote?: string | null;
  bookedAt?: string | null;
}

export interface ParentEnrolledClassDto {
  classGroupId: string;
  code: string;
  name: string;
  courseName: string;
  teacherName: string;
  studentId: string;
  studentName: string;
  enrollmentStatus: string;
  startDate: string;
  endDate?: string | null;
}

export interface ParentClassAnnouncementDto {
  id: string;
  classGroupId: string;
  className: string;
  authorName: string;
  title: string;
  content: string;
  isPinned: boolean;
  createdAt: string;
}

export interface ParentLearningMaterialDto {
  id: string;
  classGroupId: string;
  className: string;
  chapterName: string;
  title: string;
  type: string;
  url: string;
  description?: string | null;
  createdAt: string;
}

export interface ParentAssignmentProgressDto {
  assignmentId: string;
  classGroupId: string;
  className: string;
  studentId: string;
  studentName: string;
  title: string;
  description?: string | null;
  dueAt: string;
  maxScore: number;
  submissionStatus: 'NotSubmitted' | 'Submitted' | 'Late' | 'Graded';
  submittedAt?: string | null;
  isOverdue: boolean;
  publishedScore?: number | null;
  publishedFeedback?: string | null;
  gradeHiddenByConsent: boolean;
  gradeNotYetPublished: boolean;
}

export interface ParentLearningOverviewDto {
  scheduleConsentRevoked: boolean;
  totalAssignments: number;
  completedAssignments: number;
  upcomingAssignments: number;
  overdueAssignments: number;
  gradedAssignments: number;
  classes: ParentEnrolledClassDto[];
  announcements: ParentClassAnnouncementDto[];
  materials: ParentLearningMaterialDto[];
  assignments: ParentAssignmentProgressDto[];
}

export interface ParentExamResultItemDto {
  attemptId: string;
  examId: string;
  examTitle: string;
  studentId: string;
  studentName: string;
  subjectName?: string | null;
  classGroupId?: string | null;
  className?: string | null;
  score: number;
  maxScore: number;
  percent: number;
  isPassed: boolean;
  submittedAt: string;
}

export interface ParentExamResultsOverviewDto {
  gradesConsentRevoked: boolean;
  totalExams: number;
  passedCount: number;
  averagePercent: number;
  results: ParentExamResultItemDto[];
}

export interface ParentReportCardDto {
  id: string;
  studentId: string;
  studentName: string;
  classGroupId: string;
  classCode: string;
  className: string;
  periodLabel: string;
  attendanceScore10?: number | null;
  assignmentScore10?: number | null;
  examScore10?: number | null;
  progressScore10?: number | null;
  finalScore10?: number | null;
  attendanceRatePercent?: number | null;
  teacherRemark?: string | null;
  publishedAt: string;
  attendanceHiddenByConsent: boolean;
}

export interface ParentReportCardsOverviewDto {
  gradesConsentRevoked: boolean;
  canDownloadPdf: boolean;
  reportCards: ParentReportCardDto[];
}

export interface ParentContactBookItemDto {
  id: string;
  classGroupId: string;
  className: string;
  studentId: string;
  studentName: string;
  authorUserId: string;
  authorName: string;
  category: string;
  content: string;
  parentAcknowledgedAt?: string | null;
  createdAt: string;
}

export interface ParentMessageRecipientDto {
  teacherUserId: string;
  teacherName: string;
  studentId: string;
  studentName: string;
  classGroupId?: string | null;
  className?: string | null;
  roleLabel: string;
}

export type ParentThreadStatus = 'Open' | 'Resolved' | 'Closed';

export interface ParentThreadSummaryDto {
  id: string;
  parentUserId: string;
  parentName: string;
  studentId: string;
  studentName: string;
  classGroupId?: string | null;
  className?: string | null;
  teacherUserId: string;
  teacherName: string;
  subject: string;
  status: ParentThreadStatus;
  lastMessageAt: string;
  unreadCount: number;
  createdAt: string;
}

export interface ParentThreadMessageDto {
  id: string;
  threadId: string;
  senderUserId: string;
  senderName: string;
  senderRole: UserRole;
  body: string;
  sentAt: string;
  files?: FileAssetDto[] | null;
}

export interface ParentThreadDetailDto {
  thread: ParentThreadSummaryDto;
  messages: ParentThreadMessageDto[];
}
