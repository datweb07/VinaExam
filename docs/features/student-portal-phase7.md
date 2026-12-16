# Student Portal — Phase 7: Personalization, Accessibility, Onboarding, Search & PWA

> **Status:** In progress (Batch 7.1 completed; Batches 7.2–7.5 pending)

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
