# Parent Portal - VinaExam

## Overview
The Parent Portal provides a dedicated, read-mostly guardian workspace under `/parent/*` for tracking one or multiple linked children across academics, attendance, schedule, communication, and tuition billing - strictly enforcing tenant isolation, ownership (`ParentStudentLink`), student-managed privacy consents (ADR-065), and publication policies.

## Modules Implemented
1. **Family Dashboard (`/parent`)**: Family KPI strip, multi-child selector (`ParentChildContext`), per-child summary cards, upcoming sessions, recent Contact Book entries, upcoming conferences, and quick links.
2. **Linked Children & Permissions (`/parent/children`)**: View linked students, relationship, active classes, read-only consent matrix (`ShareGradesConsent`, `ShareAttendanceConsent`, `ShareScheduleConsent`), and redeem link codes via `POST /api/v1/onboarding/parent-link`.
3. **Timetable (`/parent/schedule`)**: Week/Month/List views via `ScheduleCalendar`, child & class filters, session detail dialog, and `.ics` export (`GET /api/v1/sessions/ical`).
4. **Attendance (`/parent/attendance`)**: Backend-computed attendance statistics, monthly breakdown, filters by child/class/status/date range, and session history (`GET /api/v1/parents/me/attendance`).
5. **Leave Requests (`/parent/leave-requests`)**: Extends `StudentLeaveRequest` so parents can submit absence requests for linked children (`POST /api/v1/parents/me/leave-requests`) and track approval status & teacher notes (`GET /api/v1/parents/me/leave-requests`). Teacher resolution also notifies linked parents.
6. **Classes, Materials, Announcements & Assignments (`/parent/learning`)**: Read-only observer view (`GET /api/v1/parents/me/learning`) with assignment progress stats, published scores/feedback only, and zero submission/edit actions.
7. **Exam Results (`/parent/results`)**: Published exam results (`GET /api/v1/parents/me/exam-results`) respecting `Exam.ResultPolicy` and `ShareGradesConsent`, with an SVG score trend chart rendered only when ≥2 real data points exist for a selected child.
8. **Published Report Cards (`/parent/report-cards`)**: Published-only report cards (`GET /api/v1/parents/me/report-cards`) with PDF export (`GET /api/v1/parents/me/report-cards/{reportCardId}/pdf`) gated by `certificates.pdf` entitlement at the backend.
9. **Contact Book (`/parent/contact-book`)**: Aggregated entries (`GET /api/v1/parents/me/contact-book`) filtered to `VisibleToParent == true`, with server-verified acknowledgement (`POST /api/v1/contact-book/{entryId}/acknowledge`).
10. **Notifications (`/parent/notifications`)**: Full notification history with type/unread filters, mark read / mark all read, deep links, and link to Profile notification preferences.
11. **Parent–Teacher Messages (`/parent/messages`)**: Two-way threaded messaging (`parent_teacher_threads`, `parent_teacher_messages`) using DB storage + React Query polling ($0 architecture), recipient verification against enrolled class teachers, unread counters, and in-app notifications.
12. **Parent–Teacher Conferences (`/parent/conferences`)**: Available / Booked / Past tabs reusing `GET /conferences/available`, `POST /conferences/{slotId}/book`, and `POST /conferences/{slotId}/cancel`.
13. **Tuition & Invoices (`/parent/invoices`)**: Dedicated `ParentInvoicesPage` using `InvoiceDocumentView` (VietQR, installments, immutable ledger, auto-refresh while unpaid, zero Admin actions).
14. **Profile & Sharing Status (`/profile`)**: Existing profile, password, 2FA, sessions, notification preferences, privacy controls, plus read-only `ParentLinkedChildrenCard` displaying each child's current consent settings.

## Database Migration
Apply the idempotent SQL migration before deploying Phase 4 messaging to PostgreSQL:
- `docs/migrations/parent-portal-phase4.sql`
