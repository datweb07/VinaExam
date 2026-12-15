START TRANSACTION;

ALTER TABLE "AssignmentSubmissions"
    ADD COLUMN IF NOT EXISTS "IsGradePublished" boolean NOT NULL DEFAULT TRUE;

ALTER TABLE "AssignmentSubmissions"
    ADD COLUMN IF NOT EXISTS "LatePenaltyApplied" numeric(10,2) NOT NULL DEFAULT 0.0;

ALTER TABLE "AssignmentSubmissions"
    ADD COLUMN IF NOT EXISTS "RubricScoresJson" text;

ALTER TABLE "Assignments"
    ADD COLUMN IF NOT EXISTS "AllowResubmission" boolean NOT NULL DEFAULT TRUE;

ALTER TABLE "Assignments"
    ADD COLUMN IF NOT EXISTS "GradeReleasePolicy" character varying(32) NOT NULL DEFAULT 'Immediate';

ALTER TABLE "Assignments"
    ADD COLUMN IF NOT EXISTS "GradesPublishedAt" timestamp with time zone;

ALTER TABLE "Assignments"
    ADD COLUMN IF NOT EXISTS "LatePenaltyPercentPerDay" numeric(5,2) NOT NULL DEFAULT 0.0;

ALTER TABLE "Assignments"
    ADD COLUMN IF NOT EXISTS "RubricId" uuid;

CREATE TABLE IF NOT EXISTS "CommentBankEntries" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "Title" character varying(200) NOT NULL,
    "Content" character varying(2000) NOT NULL,
    "Category" character varying(64) NOT NULL,
    "TagsCsv" character varying(500),
    "OwnerTeacherId" uuid NOT NULL,
    "IsSharedWithTenant" boolean NOT NULL,
    "UsageCount" integer NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "CreatedBy" uuid,
    "UpdatedAt" timestamp with time zone,
    "UpdatedBy" uuid,
    "IsDeleted" boolean NOT NULL,
    "DeletedAt" timestamp with time zone,
    CONSTRAINT "PK_CommentBankEntries" PRIMARY KEY ("Id")
);

CREATE TABLE IF NOT EXISTS "GradeChangeLogs" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "TargetType" character varying(64) NOT NULL,
    "TargetId" uuid NOT NULL,
    "StudentId" uuid NOT NULL,
    "ClassGroupId" uuid,
    "ExamId" uuid,
    "OldScore" numeric(8,2),
    "NewScore" numeric(8,2) NOT NULL,
    "MaxScore" numeric(8,2) NOT NULL,
    "Reason" character varying(1000),
    "ChangedByUserId" uuid NOT NULL,
    "WasPublishedAtChange" boolean NOT NULL,
    "ChangedAt" timestamp with time zone NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "CreatedBy" uuid,
    "UpdatedAt" timestamp with time zone,
    "UpdatedBy" uuid,
    CONSTRAINT "PK_GradeChangeLogs" PRIMARY KEY ("Id")
);

CREATE TABLE IF NOT EXISTS "GradingRubrics" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "Title" character varying(200) NOT NULL,
    "Description" character varying(1000),
    "SubjectId" uuid,
    "MaxTotalPoints" numeric(8,2) NOT NULL,
    "CriteriaJson" text NOT NULL,
    "CreatedByTeacherId" uuid NOT NULL,
    "IsSharedWithTenant" boolean NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "CreatedBy" uuid,
    "UpdatedAt" timestamp with time zone,
    "UpdatedBy" uuid,
    "IsDeleted" boolean NOT NULL,
    "DeletedAt" timestamp with time zone,
    CONSTRAINT "PK_GradingRubrics" PRIMARY KEY ("Id")
);

CREATE INDEX IF NOT EXISTS "IX_CommentBankEntries_TenantId_IsSharedWithTenant"
    ON "CommentBankEntries" ("TenantId", "IsSharedWithTenant");

CREATE INDEX IF NOT EXISTS "IX_CommentBankEntries_TenantId_OwnerTeacherId"
    ON "CommentBankEntries" ("TenantId", "OwnerTeacherId");

CREATE INDEX IF NOT EXISTS "IX_GradeChangeLogs_TenantId_StudentId_ChangedAt"
    ON "GradeChangeLogs" ("TenantId", "StudentId", "ChangedAt");

CREATE INDEX IF NOT EXISTS "IX_GradeChangeLogs_TenantId_TargetType_TargetId"
    ON "GradeChangeLogs" ("TenantId", "TargetType", "TargetId");

CREATE INDEX IF NOT EXISTS "IX_GradingRubrics_TenantId_CreatedByTeacherId"
    ON "GradingRubrics" ("TenantId", "CreatedByTeacherId");

CREATE INDEX IF NOT EXISTS "IX_GradingRubrics_TenantId_IsSharedWithTenant"
    ON "GradingRubrics" ("TenantId", "IsSharedWithTenant");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261215083535_AddTeacherPortalPhase3GradingAndRubrics', '8.0.11')
ON CONFLICT ("MigrationId") DO NOTHING;

COMMIT;
