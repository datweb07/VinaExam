# Student Portal — Phase 6: Teacher Feature Parity

> **Status:** Completed (Batches 6.1–6.6 all verified)
> **Scope:** Surface teacher-authored grading rubrics, late penalties, grade release policies, file/camera submissions, group assignments, session logbook/homework, published report cards, and Pro CLO/syllabus views to Students with strict privacy and entitlement boundaries.

---

## Batch 6.1 — Assignments: Detail View, Rubric, Late Penalty & Grade Release Visibility

### User Stories
- As a **Student**, I can view full assignment details (prompt, countdown, late penalty per day, resubmission rule, max score, and grading rubric criteria × levels) **before submitting** so I know expectations upfront.
- As a **Student**, after submitting an assignment with `ManualBatch` or `Scheduled` grade release, I see a clear status ("Awaiting teacher release" or "Grades will be published at ...") without any premature score, feedback, or rubric score leakage.
- As a **Student**, once grades are published, I see my final score, raw-vs-late-penalty breakdown (`LatePenaltyApplied`), per-criterion rubric scores and teacher notes (`RubricScoresJson`), and overall teacher feedback.
- As a **Student**, I can filter assignments by `DueSoon`, `NotSubmitted`, `Submitted`, `Late`, `AwaitingRelease`, and `Graded`.

### Permission Matrix
| Endpoint | Student (Enrolled) | Student (Not Enrolled / IDOR) | Teacher / Admin / Parent |
| --- | --- | --- | --- |
| `GET /api/v1/students/me/assignments` | 200 (enrolled classes only; unpublished grades redacted) | 200 (only own enrolled classes) | 403 (`StudentOnly`) |
| `GET /api/v1/students/me/assignments/{assignmentId}` | 200 (unpublished grades redacted) | 404 (`RESOURCE_NOT_FOUND`) | 403 (`StudentOnly`) |
| `GET /api/v1/students/me/grades` | 200 (only published assignment grades included) | 200 (only own enrolled classes) | 403 (`StudentOnly`) |

### API Contract (Additive)
- `GET /api/v1/students/me/assignments?classGroupId=&status=`
  - Supported `status` values: `DueSoon` (unsubmitted & due within 48h), `NotSubmitted`, `Submitted`, `Late`, `AwaitingRelease`, `Graded`.
- `GET /api/v1/students/me/assignments/{assignmentId:guid}`
  - Returns `StudentAssignmentItemDto` with additive fields:
    `latePenaltyPercentPerDay`, `allowResubmission`, `gradeReleasePolicy`, `gradesPublishedAt`, `isGradePublished`, `gradeVisibilityState` (`NotGraded | PendingRelease | Scheduled | Published`), `latePenaltyApplied`, `rubricId`, `rubricTitle`, `rubricCriteriaJson`, `rubricScoresJson`, `gradedAt`, `isGroupAssignment`, `studyGroupId`.
  - When `isGradePublished == false`: `score = null`, `feedback = null`, `rubricScoresJson = null`, `latePenaltyApplied = 0`, `gradedAt = null`.

### Migration
- None required (all columns already exist on `Assignments`, `AssignmentSubmissions`, and `GradingRubrics`).

### Acceptance Scenarios (Given / When / Then)
1. **Given** an assignment with `GradeReleasePolicy = ManualBatch` and a graded submission (`IsGradePublished = false`), **when** the student calls `GET /students/me/assignments`, `GET /students/me/assignments/{id}`, or `GET /students/me/grades`, **then** `score`, `feedback`, `rubricScoresJson` are `null`, `latePenaltyApplied` is `0`, `submissionStatus` is `"AwaitingRelease"`, and the assignment does not appear in `/students/me/grades`.
2. **Given** the teacher publishes grades (`POST /assignments/{id}/publish-grades`), **when** the student reloads the assignment detail, **then** `isGradePublished` is `true`, and final score, late penalty breakdown, rubric criterion scores, and feedback are displayed.
3. **Given** an assignment with `GradeReleasePolicy = Scheduled` and `GradesPublishedAt` in the future, **when** the student checks the assignment before that timestamp, **then** `gradeVisibilityState` is `"Scheduled"` and score/feedback remain hidden until `now >= GradesPublishedAt`.
4. **Given** Student B is not enrolled in Class A, **when** Student B requests `GET /students/me/assignments/{assignmentIdInClassA}`, **then** the API returns `404`.


---

## Batch 6.2 — Assignment Submissions: Real File Upload, Mobile Camera, Signed URLs & Draft Autosave

### User Stories
- As a **Student**, I can drag-and-drop files, pick files from my device, or capture a photo directly with my phone camera (`capture="environment"`), attach up to 5 files (max 10 MB each), preview/remove files before submission, and retry failed uploads without losing my work.
- As a **Student**, I can write my text submission with a live word counter and automatic local draft saving (`localStorage`), so accidental refreshes or network drops do not lose my essay.
- As a **Center Admin / Security Engineer**, uploaded student files are validated by extension + magic bytes, counted against `Tenant.MaxStorageBytes`, never served via public static URLs, and downloaded exclusively via authenticated short-lived (15 min) HMAC-SHA256 signed URLs bound to `(attachmentId, tenantId, userId)`.

### Permission Matrix
| Endpoint | Rate Limit | Student (Owner) | Other Student (IDOR) | Teacher / Admin | Parent |
| --- | --- | --- | --- | --- | --- |
| `POST /api/v1/students/me/assignments/{assignmentId}/attachments` | `upload` | 201 (enrolled, ungraded) | 404 (not enrolled) | 403 (`StudentOnly`) | 403 |
| `DELETE /api/v1/students/me/assignments/{assignmentId}/attachments/{attachmentId}` | `api-default` | 204 (owner, ungraded) | 404 | 403 (`StudentOnly`) | 403 |
| `GET /api/v1/assignments/attachments/{attachmentId}/download?exp=&sig=` | `api-default` | 200 (valid user-bound sig) | 403 (sig mismatch) | 200 (valid staff-bound sig) | 403 |

### Migration
- Additive table `AssignmentSubmissionAttachments` (`ITenantEntity`, `IAuditableEntity`, `IAuditLogged`), indexes `(TenantId, AssignmentId, StudentId)` and `(TenantId, SubmissionId)`.
- Idempotent SQL exported to [`docs/migrations/student-portal-phase6-attachments.sql`](../migrations/student-portal-phase6-attachments.sql).

### Acceptance Scenarios (Given / When / Then)
1. **Given** an enrolled student uploads a valid PDF (`%PDF-`) ≤ 10 MB, **when** they re-upload the exact same file after a network retry, **then** SHA-256 idempotency returns the existing attachment without duplicating storage usage.
2. **Given** a student uploads a spoofed `.pdf` containing Windows PE (`MZ`) bytes or a file > 10 MB or a 6th file, **when** the request reaches the API, **then** it is rejected with `422` (`FILE_TYPE_NOT_ALLOWED`, `FILE_TOO_LARGE`, or `ASSIGNMENT_ATTACHMENT_LIMIT_EXCEEDED`).
3. **Given** Student A obtains a signed download URL for their attachment, **when** Student B tries to call that URL with Student B's JWT, **then** HMAC validation fails and returns `403`.
4. **Given** a student attaches a file with no text and no external URL, **when** they submit the assignment, **then** submission succeeds and links the attachment to the submission.


---

## Batch 6.3 — Group Assignments (`ClassStudyGroups`, `IsGroupAssignment`, `StudyGroupId`)

### User Stories
- As a **Student**, I can view my study group name and teammates' full names (strictly **no** email, phone, or other PII per ADR-051).
- As a **Student**, I can submit a group assignment once on behalf of my entire study group; every teammate sees who submitted and when, receives an in-app notification, and receives the shared group score when graded.
- As a **Student**, duplicate submissions by teammates are blocked (`409 Conflict`) when `AllowResubmission = false`, and students outside a group cannot view or submit for another group.

### Permission Matrix
| Endpoint | Student (Group Member) | Student (Outsider / IDOR) | Teacher / Admin / Parent |
| --- | --- | --- | --- |
| `GET /api/v1/students/me/study-groups` | 200 (own groups, full names only) | 200 (only own groups, never others') | 403 (`StudentOnly`) |
| `POST /api/v1/assignments/{id}/submissions` (group mode) | 201 (syncs all group members, notifies teammates); 409 on duplicate if `!AllowResubmission` | 403 (not enrolled) / 422 (not assigned to a group) | 403 (`StudentOnly`) |

### Migration
- Additive column `"SubmittedByStudentId" uuid NULL` + index `IX_AssignmentSubmissions_TenantId_AssignmentId_StudyGroupId` on `"AssignmentSubmissions"`.
- Idempotent SQL exported to [`docs/migrations/student-portal-phase6-group-submissions.sql`](../migrations/student-portal-phase6-group-submissions.sql).

### Acceptance Scenarios (Given / When / Then)
1. **Given** Student A and Student B are in Study Group 1, **when** Student A calls `GET /students/me/study-groups`, **then** only `FullName`, `IsLeader`, and `IsMe` are returned (no email/phone).
2. **Given** a group assignment with `AllowResubmission = false`, **when** Student A submits, **then** both A and B have submissions linked to `StudyGroupId` with `SubmittedByStudentName = A`, Student B receives an in-app notification, and a duplicate submission attempt by Student B returns `409 Conflict`.
3. **Given** the teacher grades Student A's submission, **then** the shared score is automatically propagated to Student B's submission.
4. **Given** Student C is not in Group 1, **when** Student C calls `GET /students/me/study-groups` or attempts to download Group 1's attachment, **then** Group 1 is never exposed and attachment download returns `403`.


---

## Batch 6.4 — Session Logbook & Shared Homework

### User Stories
- As a **Student**, I can view the taught topic, lesson summary, and assigned homework inside past session details on `StudentSchedulePage` whenever the teacher has enabled `ShareHomeworkWithStudents`.
- As a **Student**, I see a "Recent homework" widget on `StudentDashboardPage` summarizing recent shared homework across my enrolled classes.
- As a **Student**, I receive an in-app notification when a teacher publishes shared homework for a session (without duplicate spam on minor edits).

### Permission Matrix
| Endpoint | Student (Enrolled) | Student (Outsider / IDOR) | Teacher / Admin / Parent |
| --- | --- | --- | --- |
| `GET /api/v1/students/me/homework?classGroupId=&sessionId=&limit=` | 200 (occurred sessions with `ShareHomeworkWithStudents = true` only; `GeneralRemarks` & `AbsentStudentNames` never projected) | 200 (empty for unenrolled classes/sessions) | 403 (`StudentOnly`) |

### Minor Teacher-Side Change
- `UpsertSessionLogbookCommandHandler` (`TeachingLmsFeatures.cs`): sends an in-app notification (`NotificationType.AssignmentDue`, link `/student/schedule`) to active/on-hold students in the class only when transitioning from unshared/empty homework to shared non-empty homework.

### Migration
- None required.


---

## Batch 6.5 — Published Report Cards & Branded PDF Export

### User Stories
- As a **Student**, I can view all published term report cards for my classes (weighted scores, attendance rate, final score, teacher remarks) under the "Report Cards" tab in `StudentResultsPage`.
- As a **Student** in a Pro-plan organization (`certificates.pdf`), I can download a branded A4 PDF report card displaying my center's name, brand accent color, and logo.
- As a **Teacher / Admin**, Draft report cards are strictly hidden from students (never listed and return `404` on `/pdf`), and students can never access another student's report card.

### Permission Matrix
| Endpoint | Rate Limit | Student (Owner, Published) | Student (Draft or Other Student) | Teacher / Admin / Parent |
| --- | --- | --- | --- | --- |
| `GET /api/v1/students/me/report-cards` | `api-default` | 200 (own Published cards only) | Drafts excluded | 403 (`StudentOnly`) |
| `GET /api/v1/students/me/report-cards/{id}/pdf` | `heavy-export` | 200 PDF (Pro `certificates.pdf`) / 403 (Free) | 404 (`RESOURCE_NOT_FOUND`) | 403 (`StudentOnly`) |

### Migration
- None required.


---

## Batch 6.6 — Personal CLO Mastery & Opt-In Syllabus Sharing (ADR-063)

### User Stories
- As a **Student** in a Pro-plan organization (`analytics.clo_mapping`), I can view my personal Course Learning Outcomes attainment (`Achieved` / `NearTarget` / `NeedsImprovement` / `NoEvidence`) along with supporting evidence strictly from published assignment grades and reviewable exams — with zero peer comparison or ranking.
- As a **Teacher** on Pro (`lms.lesson_plans`), I can opt in to share my class lesson plan with enrolled students via a compact toggle on `TeacherLogbookPage` (`ClassGroups.ShareLessonPlanWithStudents`, default `false`).
- As a **Student**, once my teacher enables syllabus sharing, I can read the session-by-session course roadmap, real session progress, and linked unlocked materials inside `ClassWorkspacePage`.

### Permission Matrix
| Endpoint | Student (Enrolled) | Student (Unenrolled / IDOR) | Teacher / Admin | Parent |
| --- | --- | --- | --- | --- |
| `GET /api/v1/students/me/learning-outcomes` | 200 (Pro `analytics.clo_mapping`; own published evidence only) | 200 (only own enrolled classes) | 403 (`StudentOnly`) | 403 |
| `GET /api/v1/students/me/classes/{classId}/lesson-plan` | 200 (Pro `lms.lesson_plans` & `ShareLessonPlanWithStudents = true`) | 404 (`RESOURCE_NOT_FOUND`) | 403 (`StudentOnly`) | 403 |
| `PUT /api/v1/classes/{classId}/lesson-plan/sharing` | 403 | 403 | 204 (Pro `lms.lesson_plans`, class teacher/admin) | 403 |
| `GET /api/v1/classes/{classId}/session-progress` | 200 (enrolled only — IDOR patched) | 404 (`RESOURCE_NOT_FOUND`) | 200 | 200 |

### Minor Teacher-Side Change
- `ClassGroup.ShareLessonPlanWithStudents` (default `false`) + `PUT /api/v1/classes/{classId}/lesson-plan/sharing` + checkbox toggle on `TeacherLogbookPage` (Lesson Plan tab).

### Migration
- Additive column `"ShareLessonPlanWithStudents" boolean NOT NULL DEFAULT false` on `"ClassGroups"`.
- Idempotent SQL exported to [`docs/migrations/student-portal-phase6-lesson-plan-sharing.sql`](../migrations/student-portal-phase6-lesson-plan-sharing.sql).
