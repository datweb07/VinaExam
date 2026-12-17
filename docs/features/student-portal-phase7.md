# Student Portal - Phase 7: Personalization, Accessibility, Onboarding, Search & PWA

> **Status:** Completed (Batches 7.1–7.5 all verified)

---

## Batch 7.1 - Per-Account Accessibility Preferences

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

## Batch 7.2 - First-Time Onboarding Checklist & Student Help Center (`/student/help`)

### User Stories
- As a **new Student**, I see a dismissible onboarding checklist on `StudentDashboardPage` that automatically detects my real progress (joined class, notification preferences, parent link) and lets me run a quick device/network/audio check before exams.
- As a **Student**, I can open the lazy-loaded bilingual Help Center at `/student/help` to read guides aligned with actual VinaExam behavior (exam lobby & server clock, offline IndexedDB autosave recovery, grade appeals, VietQR tuition payment, leave/makeup requests) and contact my learning center using real tenant details.

### Permission Matrix
| Endpoint | Rate Limit | Student | Teacher / Admin / Parent | Anonymous |
| --- | --- | --- | --- | --- |
| `GET /api/v1/students/me/onboarding` | `api-default` | 200 (real status flags + public tenant contact only; excludes internal CRM fields) | 403 (`StudentOnly`) | 401 |

### Migration
- None required.


---

## Batch 7.3 - Global Student Search (`Ctrl/Cmd+K`)

### User Stories
- As a **Student**, I can press `Ctrl/Cmd+K` (or click the top search trigger on desktop/mobile) to search across my own enrolled classes, assignments, unlocked materials, assigned published exams, personal notifications, and invoices with grouped results and full keyboard navigation (`↑/↓/Enter/Esc`).
- As a **Security Engineer**, search strictly scopes every group to the authenticated student's JWT `userId`, requires at least 2 characters, caps results per group (`1..10`, default `5`), excludes archived/locked (`UnlockAt > now`) materials, and never exposes unpublished grades or other students' data.

### Permission Matrix
| Endpoint | Rate Limit | Student | Teacher / Admin / Parent | Anonymous |
| --- | --- | --- | --- | --- |
| `GET /api/v1/students/me/search?q=&limitPerGroup=5` | `api-default` | 200 (own data only; `< 2` chars returns empty) | 403 (`StudentOnly`) | 401 |

### Migration
- None required.


---

## Batch 7.4 - Enhanced Notifications (Quiet Hours, Grouping & Cross-Tab/Device Sync)

### User Stories
- As a **Student**, I can set account-level quiet hours (`QuietHoursEnabled`, `QuietHoursStart`, `QuietHoursEnd`) without per-class clutter, and manage per-type preferences in my Profile.
- As a **Student**, notifications in `StudentNotificationsPage` are grouped by category with collapsible headers and a one-click "Mark group read" action (`POST /api/v1/notifications/read-by-type/{type}`).
- As a **Student**, read states automatically stay in sync across browser tabs (`BroadcastChannel` + `storage` event) and devices (`visibilitychange` + `refetchOnWindowFocus`).

### Permission Matrix
| Endpoint | Rate Limit | Authenticated User (Self) | Anonymous |
| --- | --- | --- | --- |
| `GET /api/v1/notifications/quiet-hours` | `api-default` | 200 (JWT `userId` only) | 401 |
| `PUT /api/v1/notifications/quiet-hours` | `api-default` | 200 (validates `HH:mm`; 422 on invalid) | 401 |
| `POST /api/v1/notifications/read-by-type/{type}` | `api-default` | 204 (caller's unread items of `type` only) | 401 |

### Migration
- Additive table `UserNotificationSettings` (`ITenantEntity`, unique index `(TenantId, UserId)`).
- Idempotent SQL exported to [`docs/migrations/student-portal-phase7-notification-quiet-hours.sql`](../migrations/student-portal-phase7-notification-quiet-hours.sql).


---

## Batch 7.5 - PWA Install (A2HS) & Safe Offline Read Cache (ADR-064)

### User Stories
- As a **Student on mobile/desktop**, I can install VinaExam to my home screen via a dismissible banner (`beforeinstallprompt` on Chrome/Edge/Android, Safari hint on iOS) and see a friendly bilingual offline page when disconnected.
- As a **Student**, I can view my previously loaded class schedule (`StudentSchedulePage`) and viewed materials list (`StudentMaterialsPage`) even when offline, with a clear timestamped offline banner.
- As a **Security Engineer**, `sw.js` (`vinaexam-shell-v2`) strictly skips all `/api/*` and `Authorization` requests, never caches exam papers, answer keys, tokens, or grades, preserves Teacher Offline Attendance (`offlineAttendanceQueue.ts`), and wipes student offline caches automatically on `logout()`.
- **Web Push (VAPID):** Deferred per ADR-064 (no backend push infrastructure or VAPID env vars required).
