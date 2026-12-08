# VinaExam

Multi-tenant **Online Examination, Mini LMS & Tuition Ledger** SaaS platform built with **.NET 8 Clean Architecture**, **PostgreSQL 16 (Npgsql 8)**, and **React 18 + TypeScript + Tailwind CSS** (VI/EN locale routing, Google-style minimalist UI & Dark Mode).

## Core Capabilities

- **Multi-Tenant SaaS Isolation:** Shared-DB + `TenantId` global query filters (`ITenantEntity`), automated `ArchitectureTests` guardrails, self-service signup, plans/entitlements, narrow-zone `Locked` access (anti-vendor lock-in ZIP export), and persistent PostgreSQL Data Protection key ring.
- **Exam Lifecycle & Pro Question Bank:** Matrix exam generation (seeded Fisher-Yates), 7 question types via Strategy pattern (`IQuestionGradingStrategy`), immutable `QuestionVersion` snapshots, `Draft → Approved` workflow, passage-grouped shuffling, late-entry cutoffs, retake cooldowns, idempotent batch regrading (`xmin`), and 24h/1h `ExamReminderWorker`.
- **Exam Day Operations & Reliability:** Live Monitor (6s polling + weak `ETag`/`304`), 5 idempotent proctor interventions (`AddTime`, `Reopen`, `ForceSubmit`, `Note`, `AdjustScore`), concurrent-session & IP/UA anti-cheat timeline, IndexedDB offline autosave queue, controlled result publishing, QuestPDF scorecards/certificates + public `/verify/{code}`, and PostgreSQL advisory locks (`IDistributedLockService`) for multi-instance workers.
- **Mini LMS & Class Operations:** Courses, classrooms, recurring sessions (auto-skipping `TenantHolidays`), reschedule/cancel/substitute/makeup conflict checks, enrollment hold/resume/transfer, teacher–parent contact book, 360° student profile, weighted Gradebook (filtered strictly by class exams), and RFC 5545 `.ics` export.
- **Tuition Ledger, Payroll & Security:** Append-only `LedgerEntry`, VietQR/SePay idempotent webhook reconciliation, discount coupons, class batch invoicing, counter cash receipts (`PT-YYYYMM-XXXX`), 4-bucket aging receivables, teacher monthly payroll, zero-dependency RFC 6238 2FA TOTP + recovery codes, active session revocation, and GDPR / Decree 13 personal data export & PII anonymization.
- **Performance & Operational Readiness:** 11 ASP.NET Core rate-limiting policies across 100% of endpoints, multi-tenant bounded `IMemoryCache` with single-flight anti-stampede locking, 39 composite/partial PostgreSQL indexes, keyset pagination, Brotli/Gzip compression, Correlation IDs, and k6 BEFORE/AFTER benchmarks.

## Quick Start (1 Command)

```bash
docker compose up --build
```

- **API + Swagger:** `http://localhost:5000/swagger`
- **Frontend:** `cd web && npm install && npm run dev` → `http://localhost:5173`
- **Verify locally:**
  ```bash
  dotnet test VinaExam.sln -p:TreatWarningsAsErrors=true
  cd web && npm test && npm run build
  ```

## Documentation

- [Architecture & Stack](docs/ARCHITECTURE.md) · [ADRs (001–031)](docs/DECISIONS.md) · [Deployment Guide](docs/DEPLOYMENT.md)
- [Performance & k6 Benchmarks](docs/PERFORMANCE.md) · [Rate Limiting](docs/RATE-LIMITING.md) · [Error Codes](docs/ERROR-CODES.md)
- [Operational Runbook (Backup/Restore, Capacity Plan, Exam Day Checklist)](docs/RUNBOOK-OPERATIONS.md)
- [Interview Q&A Guide](docs/INTERVIEW-GUIDE.md) · [Evidence-Backed CV Highlights](docs/CV-HIGHLIGHTS.md)
