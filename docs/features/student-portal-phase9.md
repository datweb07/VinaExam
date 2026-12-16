# Student Portal — Phase 9 (Optional Capabilities & 100% Free-Tier Deployment)

**ADR:** `ADR-065` in `docs/DECISIONS.md`  
**Additive Idempotent Migration:** `docs/migrations/student-portal-phase9.sql`

## 1. User Stories
- **9.1 Assignment Extension Requests:** As a student, I can request a due-date extension with a reason; as a teacher, I can approve or reject pending requests in a lightweight queue on `TeacherAssignmentsPage`, and approved extensions automatically update the student's effective due date for submission/late-penalty calculation.
- **9.2 Personal Session Study Journal:** As a student, I can save private notes and key takeaways on any class session in `StudentSchedulePage`; no teacher, parent, or peer can view them.
- **9.3 Student-Consented Parent Progress Sharing:** As a student, I can toggle per-parent consent for grades, attendance, and schedule in `ProfilePage`; `GET /api/v1/parents/me/children` honors these flags.
- **9.4 Two-Way Google Calendar Sync (100% Free):** As a student, I can connect my Google Calendar via Google Calendar API v3 OAuth 2.0 (free tier), push upcoming sessions & assignment deadlines idempotently, and view my personal external busy events in `StudentSchedulePage` (with automatic `.ics` fallback if OAuth is unconfigured).
- **9.5 Personal CLO Learning Goals:** As a student, I can set a target percentage (1–100%), optional target date, and personal study plan for each Course Learning Outcome in the CLO tab of `StudentResultsPage`.
- **9.6 Student-Created Self-Study Groups:** As a student, I can create a self-study group inside an enrolled class, share its join code, join by code, or leave. Per ADR-051, rosters show **full names only** (never email or phone).

## 2. Permission Matrix
| Endpoint | Student | Teacher | Parent | Admin |
|---|---|---|---|---|
| `GET /api/v1/students/me/extension-requests` | Own only | 403 | 403 | 403 |
| `POST /api/v1/students/me/assignments/{id}/extension-requests` | Enrolled only | 403 | 403 | 403 |
| `GET /api/v1/teachers/me/extension-requests` | 403 | Own/TA classes | 403 | Tenant-wide |
| `POST /api/v1/teachers/me/extension-requests/{id}/resolve` | 403 | Own/TA classes | 403 | Tenant-wide |
| `GET/PUT /api/v1/students/me/sessions/{id}/note` | Enrolled, own only | 403 | 403 | 403 |
| `GET/PUT /api/v1/students/me/parent-consents` | Own links only | 403 | 403 | 403 |
| `GET/POST/DELETE /api/v1/students/me/google-calendar/*` | Own only | 403 | 403 | 403 |
| `GET/PUT/DELETE /api/v1/students/me/learning-outcome-goals` | Own only | 403 | 403 | 403 |
| `GET/POST /api/v1/students/me/classes/{id}/self-study-groups` | Enrolled only | 403 | 403 | 403 |
| `POST /api/v1/students/me/self-study-groups/join` | Enrolled in class | 403 | 403 | 403 |
| `DELETE /api/v1/students/me/self-study-groups/{id}/leave` | Member only | 403 | 403 | 403 |

## 3. Minimal Non-Student Touchpoints
- **Teacher (`TeacherPortalController`, `TeacherAssignmentsPage.tsx`):** Added `GET /teachers/me/extension-requests`, `POST /teachers/me/extension-requests/{id}/resolve`, and `<TeacherExtensionRequestsPanel />` banner (hidden automatically when 0 pending requests).
- **Parent (`ParentPortal.cs`):** `GetMyChildrenOverviewQueryHandler` now respects `ParentStudentLink.StudentShareGradesConsent`, `StudentShareAttendanceConsent`, and `StudentShareScheduleConsent`.

## 4. Given / When / Then Verification
- **Extension approval:** Given an approved `AssignmentExtensionRequest` with `RequestedDueAt > Assignment.DueAt`, when the student submits before `RequestedDueAt`, then `SubmitAssignmentCommandHandler` uses `RequestedDueAt` as the effective due date and does not mark the submission late.
- **Private session notes:** Given Student A saves a note on Session X, when Student B queries `GET /students/me/sessions/{X}/note`, then Student B receives an empty note (never Student A's content).
- **Parent consent:** Given a student disables `ShareGradesConsent` on a `ParentStudentLink`, when that parent calls `GET /parents/me/children`, then `ProgressGrades` and `RecentExams` return empty lists `[]`.
- **Minor safety (ADR-051):** `SelfStudyGroupMemberDto` exposes only `StudentId`, `FullName`, `IsLeader`, and `JoinedAt` (verified by reflection unit test).
- **OAuth token safety:** `UserCalendarConnection` does not implement `IAuditLogged`, ensuring access/refresh tokens are never serialized to `AuditLogs`.

## 5. 100% Free-Tier Production Setup (Vercel + Render + Neon + Free Google Cloud)
1. **Neon (Free PostgreSQL):** Run `docs/migrations/student-portal-phase9.sql` in Neon SQL Editor (100% idempotent).
2. **Google Cloud Console (100% Free — no billing required):**
   - Enable **Google Calendar API** (free quota: 1,000,000 queries/day).
   - In *APIs & Services → Credentials*, open your OAuth 2.0 Web Client and add Authorized Redirect URI: `https://<your-vercel-domain>/student/schedule`.
   - Copy **Client ID** and **Client Secret**.
3. **Render (Free Web Service — Backend API):** Set environment variables:
   - `Google__Enabled=true`
   - `Google__ClientId=<your-google-client-id>`
   - `Google__ClientSecret=<your-google-client-secret>`
   - `Google__CalendarRedirectUri=https://<your-vercel-domain>/student/schedule`
4. **Vercel (Free Frontend):** No new env vars required (uses existing `VITE_API_URL`).
5. **Zero-Config Fallback:** If `Google__ClientSecret` or `Google__CalendarRedirectUri` are omitted, all other Phase 9 features work immediately and Google Calendar gracefully falls back to `.ics` export.
