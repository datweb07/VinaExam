# Student Portal - Phase 8: Reliability, Security, Accessibility & Quality Audit

> **Status:** Completed (Automated unit, architecture, i18n parity, and build verification green; live staging runners provided for Playwright E2E, axe-core, Lighthouse mobile, and k6).

---

## 1. Security, Policy Matrix & Exam Regression Test Coverage

### Backend Unit Tests (`tests/VinaExam.UnitTests/StudentPortalPhase8RegressionTests.cs`)
- **ResultPolicy × ShowCorrectAnswers matrix:** Verified all 6 combinations (`Immediate`, `AfterExamCloses`, `Hidden` × `before/after EndsAt`, plus explicit `PublishResults`).
- **Assignment GradeReleasePolicy matrix:** Verified `Immediate`, `ManualBatch`, and `Scheduled` (1 minute before vs at scheduled timestamp) never leak grades early.
- **Exam regression:** Verified `ExtraTimeMinutes` accommodations extending server deadline, server-anchored expiry, `AutoSubmitted` state, duplicate `Submit` rejection, and post-submit `SaveAnswer` rejection.
- **Exam payload safety (ADR-049):** Reflection guardrail ensuring `AttemptOptionViewDto` and `AttemptQuestionViewDto` never expose `IsCorrect`, `AnswerKey`, or `Explanation`.
- **Practice pool anti-leak (ADR-050):** Verified `Question.IsPracticeEligible` defaults strictly to `false`.

### Backend Integration Security Matrix (`tests/VinaExam.IntegrationTests/StudentPortalPhase8SecurityTests.cs` + `Phase6Tests` + `Phase7Tests`)
- Exhaustive `[Theory]` test asserting `401 Unauthorized` (anonymous) and `403 Forbidden` (Admin, Teacher, Parent) across **all 20 `/api/v1/students/me/*` GET endpoints**.
- IDOR tests across: assignment detail (`404`), signed attachment download (`403`), group assignments (`403`/`409`), session homework (`empty`), report card PDF (`404` for Draft and other students), `session-progress` (`404`), class lesson plan (`404`), accessibility preferences (isolated by JWT `userId`), global search (`0` hits for unenrolled classes), and quiet hours.

### Frontend Regression & CI Guards
- **i18n Parity CI Guard (`web/src/i18n/localeParity.test.ts`):** Recursively verifies 100% identical key sets between `vi.json` and `en.json`.
- **Exam 7-Question-Type Regression (`web/src/components/exam/examFlowRegression.test.ts`):** Covers `SingleChoice`, `MultipleChoice`, `TrueFalse`, `FillInTheBlank`, `Essay`, `Matching`, `Ordering`, plus immutable keyboard reordering.
- **Dead Code Cleanup:** Removed unused `web/src/pages/student/StudentModulePlaceholderPage.tsx` and orphaned `studentPortal.placeholder.*` i18n keys.
- **Client PII Logging Audit:** Audited all files in `web/src/pages/student/*` and `web/src/components/student/*` - **0** `console.*` statements or client analytics calls logging PII.

---

## 2. Minor Privacy Audit Checklist (ADR-051 & ADR-056)

| Screen / Endpoint | Peer Email / Phone Exposed? | Teacher Private Notes / AtRisk Flags Exposed? | Unpublished Grades / Drafts Exposed? | Peer Ranking / Leaderboard? | Status |
| --- | --- | --- | --- | --- | --- |
| `StudentAssignmentsPage` + `/students/me/assignments*` | No | No | No (`AreGradesVisibleToStudent && IsGradePublished`) | No | **PASS** |
| Group Assignments + `/students/me/study-groups` | **No** (DTO has only `FullName`, `IsLeader`, `IsMe`) | No | No | No | **PASS** |
| `StudentSchedulePage` + `/students/me/homework` | No (`AbsentStudentNames` redacted) | No (`GeneralRemarks` redacted) | N/A | No | **PASS** |
| `StudentResultsPage` (Report Cards) + `/students/me/report-cards*` | No | No | No (`Status == Published` only; Draft -> `404`) | No | **PASS** |
| `StudentResultsPage` (CLO) + `/students/me/learning-outcomes` | No | No | No (published assignments & reviewable exams only) | **No** | **PASS** |
| `ClassWorkspacePage` (Syllabus) + `/students/me/classes/{id}/lesson-plan` | No | No | No (only when `ShareLessonPlanWithStudents = true`; unlocked materials only) | No | **PASS** |
| `StudentGlobalSearch` + `/students/me/search` | No | No | No (unlocked non-archived materials; own data only) | No | **PASS** |
| `StudentHelpPage` + `/students/me/onboarding` | No (public center contact only; internal CRM excluded) | No | N/A | No | **PASS** |
| Offline Read Cache (`studentOfflineCache.ts`, ADR-064) | No (schedule & viewed materials list only; cleared on `logout()`) | No | No (no grades/exams/tokens cached) | No | **PASS** |

---

## 3. Database Index Audit (Dashboard & Results)
- Exported additive, idempotent composite indexes in [`docs/migrations/student-portal-phase8-performance-indexes.sql`](../migrations/student-portal-phase8-performance-indexes.sql):
  - `IX_Enrollments_TenantId_StudentId_Status` on `Enrollments`
  - `IX_ExamAttempts_TenantId_StudentId_SubmittedAt` on `ExamAttempts`
  - `IX_AttendanceRecords_TenantId_StudentId` on `AttendanceRecords`
  - `IX_StudentReportCards_TenantId_StudentId_Status` on `StudentReportCards`

---

## 4. Staging Verification Commands (Playwright E2E, axe-core, Lighthouse Mobile, k6)
> **Honest environment note:** Live Docker/browser/k6 execution is not available inside this offline build sandbox, so no synthetic Lighthouse or k6 numbers are fabricated. Run the following commands against a live staging environment before wide release:

1. **Playwright E2E Smoke (`web/e2e/student-portal.spec.ts`):**
   ```bash
   E2E_BASE_URL=https://staging.vinaexam.vn npx playwright test e2e/student-portal.spec.ts
   ```
2. **k6 Concurrent Exam & Dashboard Load Test (`docs/perf/k6-exam-load-test.js`):**
   ```bash
   k6 run -e BASE_URL=https://api-staging.vinaexam.vn -e STUDENT_TOKEN="<jwt>" -e EXAM_ID="<guid>" docs/perf/k6-exam-load-test.js
   ```
   - Target thresholds configured in script: `http_req_failed < 2%`, `p(95) < 600ms`, `p(99) < 1200ms`.
3. **Lighthouse Mobile & axe-core Audit:**
   - Run Chrome Lighthouse (Mobile preset, 4x CPU slowdown) on `/student`, `/student/assignments`, `/student/results`, `/student/schedule`, and `/student/help`; record actual baseline scores before locking CI budgets.
