# Student Portal — Phase 7: Personalization, Accessibility, Onboarding, Search & PWA

> **Status:** In progress (Batches 7.1–7.2 completed; Batches 7.3–7.5 pending)

---

## Batch 7.1 — Per-Account Accessibility Preferences

### User Stories
- As a **Student (or any authenticated user)**, I can configure my accessibility preferences (`fontScale`, `lineHeight`, `highContrast`, `reducedMotion`, `keyboardShortcutsEnabled`) in `ProfilePage`, reset them to defaults, and have them persisted server-side across devices.
- As a **Student**, my saved accessibility preferences apply globally across the app via `<html>` attributes/classes (`data-font-scale`, `data-line-height`, `.high-contrast`, `.reduced-motion`) and pre-initialize `ExamToolbar` in `TakeExamPage` and `PracticeSessionRunner` without affecting exam timers or grading.

### Permission Matrix
| Endpoint | Rate Limit | Authenticated User (Self) | Anonymous |
| --- | --- | --- | --- |
| `GET /api/v1/auth/me/accessibility` | `api-default` | 200 (scoped to JWT `userId`) | 401 |
| `PUT /api/v1/auth/me/accessibility` | `api-default` | 200 (upserts caller's own row only) | 401 |

### Migration
- Additive table `UserAccessibilityPreferences` (`ITenantEntity`, `IAuditableEntity`, unique index `(TenantId, UserId)`).
- Idempotent SQL exported to [`docs/migrations/student-portal-phase7-accessibility-preferences.sql`](../migrations/student-portal-phase7-accessibility-preferences.sql).

### Acceptance Scenarios (Given / When / Then)
1. **Given** a newly created user with no saved row, **when** calling `GET /api/v1/auth/me/accessibility`, **then** defaults (`md`, `normal`, `false`, `false`, `true`) are returned.
2. **Given** Student A saves `fontScale = "lg"`, `highContrast = true`, `reducedMotion = true`, `lineHeight = "loose"`, `keyboardShortcutsEnabled = false`, **when** opening `TakeExamPage` or `PracticeSessionRunner`, **then** `ExamToolbar` initializes with `lg` and `highContrast = true`, and keyboard shortcuts are disabled.
3. **Given** Student A updates preferences, **when** Student B calls `GET /api/v1/auth/me/accessibility`, **then** Student B's preferences remain untouched.


---

## Batch 7.2 — First-Time Onboarding Checklist & Student Help Center (`/student/help`)

### User Stories
- As a **new Student**, I see a dismissible onboarding checklist on `StudentDashboardPage` that automatically detects my real progress (joined class, notification preferences, parent link) and lets me run a quick device/network/audio check before exams.
- As a **Student**, I can open the lazy-loaded bilingual Help Center at `/student/help` to read guides aligned with actual VinaExam behavior (exam lobby & server clock, offline IndexedDB autosave recovery, grade appeals, VietQR tuition payment, leave/makeup requests) and contact my learning center using real tenant details.

### Permission Matrix
| Endpoint | Rate Limit | Student | Teacher / Admin / Parent | Anonymous |
| --- | --- | --- | --- | --- |
| `GET /api/v1/students/me/onboarding` | `api-default` | 200 (real status flags + public tenant contact only; excludes internal CRM fields) | 403 (`StudentOnly`) | 401 |

### Migration
- None required.
