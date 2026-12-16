-- Student Portal Phase 6.3: Group Assignment Submission Attribution
-- Additive, idempotent PostgreSQL DDL (safe to re-run)

ALTER TABLE "AssignmentSubmissions"
    ADD COLUMN IF NOT EXISTS "SubmittedByStudentId" uuid NULL;

CREATE INDEX IF NOT EXISTS "IX_AssignmentSubmissions_TenantId_AssignmentId_StudyGroupId"
    ON "AssignmentSubmissions" ("TenantId", "AssignmentId", "StudyGroupId");
