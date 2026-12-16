-- Student Portal Phase 6.2: Private Assignment Submission Attachments
-- Additive, idempotent PostgreSQL DDL (safe to re-run)

CREATE TABLE IF NOT EXISTS "AssignmentSubmissionAttachments" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "AssignmentId" uuid NOT NULL,
    "StudentId" uuid NOT NULL,
    "SubmissionId" uuid NULL,
    "FileName" character varying(255) NOT NULL,
    "ContentType" character varying(120) NOT NULL,
    "SizeBytes" bigint NOT NULL,
    "StorageKey" character varying(500) NOT NULL,
    "Sha256Hash" character varying(64) NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "CreatedBy" uuid NULL,
    "UpdatedAt" timestamp with time zone NULL,
    "UpdatedBy" uuid NULL,
    CONSTRAINT "PK_AssignmentSubmissionAttachments" PRIMARY KEY ("Id")
);

CREATE INDEX IF NOT EXISTS "IX_AssignmentSubmissionAttachments_TenantId_AssignmentId_StudentId"
    ON "AssignmentSubmissionAttachments" ("TenantId", "AssignmentId", "StudentId");

CREATE INDEX IF NOT EXISTS "IX_AssignmentSubmissionAttachments_TenantId_SubmissionId"
    ON "AssignmentSubmissionAttachments" ("TenantId", "SubmissionId");
