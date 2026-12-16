START TRANSACTION;

ALTER TABLE "ClassGroups"
    ADD COLUMN IF NOT EXISTS "AtRiskAbsenceThreshold" integer NOT NULL DEFAULT 3;

ALTER TABLE "ClassGroups"
    ADD COLUMN IF NOT EXISTS "AtRiskMinScore10" numeric(5,2) NOT NULL DEFAULT 5.0;

CREATE TABLE IF NOT EXISTS "StudentReportCards" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "ClassGroupId" uuid NOT NULL,
    "StudentId" uuid NOT NULL,
    "PeriodLabel" character varying(100) NOT NULL,
    "AttendanceScore10" numeric(5,2) NOT NULL,
    "AssignmentScore10" numeric(5,2) NOT NULL,
    "ExamScore10" numeric(5,2) NOT NULL,
    "ProgressScore10" numeric(5,2) NOT NULL,
    "FinalScore10" numeric(5,2) NOT NULL,
    "AttendanceRatePercent" numeric(5,2) NOT NULL,
    "TeacherRemark" character varying(2000),
    "Status" character varying(32) NOT NULL DEFAULT 'Draft',
    "CreatedByTeacherId" uuid NOT NULL,
    "PublishedAt" timestamp with time zone,
    "PublishedByUserId" uuid,
    "CreatedAt" timestamp with time zone NOT NULL,
    "CreatedBy" uuid,
    "UpdatedAt" timestamp with time zone,
    "UpdatedBy" uuid,
    CONSTRAINT "PK_StudentReportCards" PRIMARY KEY ("Id")
);

CREATE TABLE IF NOT EXISTS "TeacherPrivateNotes" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "AuthorTeacherId" uuid NOT NULL,
    "StudentId" uuid NOT NULL,
    "ClassGroupId" uuid,
    "ClassSessionId" uuid,
    "Content" character varying(2000) NOT NULL,
    "TagsCsv" character varying(300),
    "CreatedAt" timestamp with time zone NOT NULL,
    "CreatedBy" uuid,
    "UpdatedAt" timestamp with time zone,
    "UpdatedBy" uuid,
    "IsDeleted" boolean NOT NULL,
    "DeletedAt" timestamp with time zone,
    CONSTRAINT "PK_TeacherPrivateNotes" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_StudentReportCards_TenantId_ClassGroupId_PeriodLabel_Studen~"
    ON "StudentReportCards" ("TenantId", "ClassGroupId", "PeriodLabel", "StudentId");

CREATE INDEX IF NOT EXISTS "IX_StudentReportCards_TenantId_StudentId_Status"
    ON "StudentReportCards" ("TenantId", "StudentId", "Status");

CREATE INDEX IF NOT EXISTS "IX_TeacherPrivateNotes_TenantId_AuthorTeacherId_StudentId"
    ON "TeacherPrivateNotes" ("TenantId", "AuthorTeacherId", "StudentId");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261216032719_AddTeacherPortalPhase6StudentsAndReportCards', '8.0.11')
ON CONFLICT ("MigrationId") DO NOTHING;

COMMIT;
