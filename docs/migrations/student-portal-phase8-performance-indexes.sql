-- Student Portal Phase 8: Performance Indexes for Student Dashboard, Results & Report Cards
-- Additive, idempotent PostgreSQL DDL (safe to re-run)

CREATE INDEX IF NOT EXISTS "IX_Enrollments_TenantId_StudentId_Status"
    ON "Enrollments" ("TenantId", "StudentId", "Status");

CREATE INDEX IF NOT EXISTS "IX_ExamAttempts_TenantId_StudentId_SubmittedAt"
    ON "ExamAttempts" ("TenantId", "StudentId", "SubmittedAt" DESC);

CREATE INDEX IF NOT EXISTS "IX_AttendanceRecords_TenantId_StudentId"
    ON "AttendanceRecords" ("TenantId", "StudentId");

CREATE INDEX IF NOT EXISTS "IX_StudentReportCards_TenantId_StudentId_Status"
    ON "StudentReportCards" ("TenantId", "StudentId", "Status");
