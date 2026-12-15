START TRANSACTION;

ALTER TABLE "LearningMaterials"
    ADD COLUMN IF NOT EXISTS "AttachmentsJson" text;

ALTER TABLE "LearningMaterials"
    ADD COLUMN IF NOT EXISTS "IsArchived" boolean NOT NULL DEFAULT FALSE;

ALTER TABLE "LearningMaterials"
    ADD COLUMN IF NOT EXISTS "SortOrder" integer NOT NULL DEFAULT 0;

ALTER TABLE "LearningMaterials"
    ADD COLUMN IF NOT EXISTS "UnlockAt" timestamp with time zone;

ALTER TABLE "ClassAnnouncements"
    ADD COLUMN IF NOT EXISTS "AttachmentsJson" text;

ALTER TABLE "ClassAnnouncements"
    ADD COLUMN IF NOT EXISTS "IsArchived" boolean NOT NULL DEFAULT FALSE;

ALTER TABLE "ClassAnnouncements"
    ADD COLUMN IF NOT EXISTS "ScheduledPublishAt" timestamp with time zone;

ALTER TABLE "Assignments"
    ADD COLUMN IF NOT EXISTS "AttachmentsJson" text;

ALTER TABLE "Assignments"
    ADD COLUMN IF NOT EXISTS "IsArchived" boolean NOT NULL DEFAULT FALSE;

CREATE TABLE IF NOT EXISTS "LessonPlanItems" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "ClassGroupId" uuid NOT NULL,
    "OrderIndex" integer NOT NULL,
    "SessionNumber" integer NOT NULL,
    "Title" character varying(300) NOT NULL,
    "Objectives" character varying(2000),
    "LinkedMaterialId" uuid,
    "LinkedAssignmentId" uuid,
    "IsCompleted" boolean NOT NULL,
    "CompletedAt" timestamp with time zone,
    "CreatedAt" timestamp with time zone NOT NULL,
    "CreatedBy" uuid,
    "UpdatedAt" timestamp with time zone,
    "UpdatedBy" uuid,
    "IsDeleted" boolean NOT NULL,
    "DeletedAt" timestamp with time zone,
    CONSTRAINT "PK_LessonPlanItems" PRIMARY KEY ("Id")
);

CREATE TABLE IF NOT EXISTS "SessionLogbooks" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "ClassSessionId" uuid NOT NULL,
    "ClassGroupId" uuid NOT NULL,
    "TeacherId" uuid NOT NULL,
    "TopicTaught" character varying(300) NOT NULL,
    "LessonSummary" character varying(4000) NOT NULL,
    "HomeworkAssigned" character varying(2000),
    "GeneralRemarks" character varying(2000),
    "ShareHomeworkWithStudents" boolean NOT NULL,
    "LoggedAt" timestamp with time zone NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL,
    "CreatedBy" uuid,
    "UpdatedAt" timestamp with time zone,
    "UpdatedBy" uuid,
    CONSTRAINT "PK_SessionLogbooks" PRIMARY KEY ("Id")
);

CREATE TABLE IF NOT EXISTS "TeacherScheduleRequests" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "TeacherId" uuid NOT NULL,
    "ClassSessionId" uuid NOT NULL,
    "ClassGroupId" uuid NOT NULL,
    "RequestType" character varying(32) NOT NULL,
    "Reason" character varying(1500) NOT NULL,
    "ProposedSubstituteTeacherId" uuid,
    "ProposedMakeupStartsAt" timestamp with time zone,
    "ProposedMakeupEndsAt" timestamp with time zone,
    "ProposedClassroomId" uuid,
    "Status" character varying(32) NOT NULL,
    "ReviewedByAdminId" uuid,
    "ReviewedAt" timestamp with time zone,
    "AdminNote" character varying(1000),
    "CreatedAt" timestamp with time zone NOT NULL,
    "CreatedBy" uuid,
    "UpdatedAt" timestamp with time zone,
    "UpdatedBy" uuid,
    CONSTRAINT "PK_TeacherScheduleRequests" PRIMARY KEY ("Id")
);

CREATE INDEX IF NOT EXISTS "IX_LessonPlanItems_TenantId_ClassGroupId_OrderIndex"
    ON "LessonPlanItems" ("TenantId", "ClassGroupId", "OrderIndex");

CREATE INDEX IF NOT EXISTS "IX_SessionLogbooks_TenantId_ClassGroupId_LoggedAt"
    ON "SessionLogbooks" ("TenantId", "ClassGroupId", "LoggedAt");

CREATE UNIQUE INDEX IF NOT EXISTS "IX_SessionLogbooks_TenantId_ClassSessionId"
    ON "SessionLogbooks" ("TenantId", "ClassSessionId");

CREATE INDEX IF NOT EXISTS "IX_TeacherScheduleRequests_TenantId_Status_CreatedAt"
    ON "TeacherScheduleRequests" ("TenantId", "Status", "CreatedAt");

CREATE INDEX IF NOT EXISTS "IX_TeacherScheduleRequests_TenantId_TeacherId_CreatedAt"
    ON "TeacherScheduleRequests" ("TenantId", "TeacherId", "CreatedAt");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261215091033_AddTeacherPortalPhase4LmsTeaching', '8.0.11')
ON CONFLICT ("MigrationId") DO NOTHING;

COMMIT;
