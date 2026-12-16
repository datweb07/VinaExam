# Student Portal — Phase 6: Teacher Feature Parity

> **Status:** In progress (Batch 6.1 completed; Batches 6.2–6.6 pending)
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
