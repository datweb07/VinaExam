-- Student Portal Phase 9 — Additive Idempotent PostgreSQL Migration (ADR-065)
-- Safe to run multiple times on Neon PostgreSQL (Free tier) and local PostgreSQL.

-- 9.3 ParentStudentLinks consent columns (default true for backward compatibility)
ALTER TABLE "ParentStudentLinks"
    ADD COLUMN IF NOT EXISTS "StudentShareGradesConsent" boolean NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS "StudentShareAttendanceConsent" boolean NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS "StudentShareScheduleConsent" boolean NOT NULL DEFAULT true,
    ADD COLUMN IF NOT EXISTS "ConsentUpdatedAt" timestamp with time zone NULL;

-- 9.1 AssignmentExtensionRequests
CREATE TABLE IF NOT EXISTS "AssignmentExtensionRequests" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "AssignmentId" uuid NOT NULL,
    "StudentId" uuid NOT NULL,
    "OriginalDueAt" timestamp with time zone NOT NULL,
    "RequestedDueAt" timestamp with time zone NOT NULL,
    "Reason" character varying(1000) NOT NULL,
    "Status" character varying(32) NOT NULL DEFAULT 'Pending',
    "ResolvedByTeacherId" uuid NULL,
    "ResolvedAt" timestamp with time zone NULL,
    "TeacherNote" character varying(1000) NULL,
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT now(),
    "CreatedBy" uuid NULL,
    "UpdatedAt" timestamp with time zone NULL,
    "UpdatedBy" uuid NULL,
    CONSTRAINT "PK_AssignmentExtensionRequests" PRIMARY KEY ("Id")
);

CREATE INDEX IF NOT EXISTS "IX_AssignmentExtensionRequests_TenantId_AssignmentId_StudentId_CreatedAt"
    ON "AssignmentExtensionRequests" ("TenantId", "AssignmentId", "StudentId", "CreatedAt" DESC);

CREATE INDEX IF NOT EXISTS "IX_AssignmentExtensionRequests_TenantId_Status_CreatedAt"
    ON "AssignmentExtensionRequests" ("TenantId", "Status", "CreatedAt" DESC);

-- 9.2 StudentSessionNotes (private per-session study journal)
CREATE TABLE IF NOT EXISTS "StudentSessionNotes" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "ClassSessionId" uuid NOT NULL,
    "StudentId" uuid NOT NULL,
    "Content" character varying(4000) NOT NULL,
    "KeyTakeaways" character varying(1000) NULL,
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT now(),
    "CreatedBy" uuid NULL,
    "UpdatedAt" timestamp with time zone NULL,
    "UpdatedBy" uuid NULL,
    CONSTRAINT "PK_StudentSessionNotes" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_StudentSessionNotes_TenantId_ClassSessionId_StudentId"
    ON "StudentSessionNotes" ("TenantId", "ClassSessionId", "StudentId");

CREATE INDEX IF NOT EXISTS "IX_StudentSessionNotes_TenantId_StudentId_UpdatedAt"
    ON "StudentSessionNotes" ("TenantId", "StudentId", "UpdatedAt");

-- 9.4 UserCalendarConnections (Free Google Calendar API v3 OAuth 2.0)
CREATE TABLE IF NOT EXISTS "UserCalendarConnections" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "Provider" character varying(32) NOT NULL DEFAULT 'Google',
    "ExternalAccountEmail" character varying(256) NULL,
    "CalendarId" character varying(128) NOT NULL DEFAULT 'primary',
    "AccessToken" character varying(4096) NOT NULL,
    "RefreshToken" character varying(2048) NULL,
    "TokenExpiresAt" timestamp with time zone NOT NULL,
    "SyncTwoWayEnabled" boolean NOT NULL DEFAULT true,
    "LastSyncedAt" timestamp with time zone NULL,
    "LastSyncSummary" character varying(500) NULL,
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT now(),
    "CreatedBy" uuid NULL,
    "UpdatedAt" timestamp with time zone NULL,
    "UpdatedBy" uuid NULL,
    CONSTRAINT "PK_UserCalendarConnections" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_UserCalendarConnections_TenantId_UserId_Provider"
    ON "UserCalendarConnections" ("TenantId", "UserId", "Provider");

-- 9.5 StudentOutcomeGoals (personal CLO targets)
CREATE TABLE IF NOT EXISTS "StudentOutcomeGoals" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "StudentId" uuid NOT NULL,
    "LearningOutcomeId" uuid NOT NULL,
    "TargetPercent" numeric(5,1) NOT NULL DEFAULT 80.0,
    "TargetDate" date NULL,
    "PersonalPlan" character varying(500) NULL,
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT now(),
    "CreatedBy" uuid NULL,
    "UpdatedAt" timestamp with time zone NULL,
    "UpdatedBy" uuid NULL,
    CONSTRAINT "PK_StudentOutcomeGoals" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_StudentOutcomeGoals_TenantId_StudentId_LearningOutcomeId"
    ON "StudentOutcomeGoals" ("TenantId", "StudentId", "LearningOutcomeId");

-- 9.6 StudentSelfStudyGroups & Members (minor-safe peer study groups)
CREATE TABLE IF NOT EXISTS "StudentSelfStudyGroups" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "ClassGroupId" uuid NOT NULL,
    "CreatorStudentId" uuid NOT NULL,
    "Name" character varying(120) NOT NULL,
    "StudyGoal" character varying(400) NULL,
    "JoinCode" character varying(16) NOT NULL,
    "MaxMembers" integer NOT NULL DEFAULT 8,
    "IsDeleted" boolean NOT NULL DEFAULT false,
    "DeletedAt" timestamp with time zone NULL,
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT now(),
    "CreatedBy" uuid NULL,
    "UpdatedAt" timestamp with time zone NULL,
    "UpdatedBy" uuid NULL,
    CONSTRAINT "PK_StudentSelfStudyGroups" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_StudentSelfStudyGroups_TenantId_JoinCode"
    ON "StudentSelfStudyGroups" ("TenantId", "JoinCode");

CREATE INDEX IF NOT EXISTS "IX_StudentSelfStudyGroups_TenantId_ClassGroupId_IsDeleted"
    ON "StudentSelfStudyGroups" ("TenantId", "ClassGroupId", "IsDeleted");

CREATE TABLE IF NOT EXISTS "StudentSelfStudyGroupMembers" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "SelfStudyGroupId" uuid NOT NULL,
    "StudentId" uuid NOT NULL,
    "IsLeader" boolean NOT NULL DEFAULT false,
    "JoinedAt" timestamp with time zone NOT NULL DEFAULT now(),
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT now(),
    "CreatedBy" uuid NULL,
    "UpdatedAt" timestamp with time zone NULL,
    "UpdatedBy" uuid NULL,
    CONSTRAINT "PK_StudentSelfStudyGroupMembers" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_StudentSelfStudyGroupMembers_TenantId_SelfStudyGroupId_StudentId"
    ON "StudentSelfStudyGroupMembers" ("TenantId", "SelfStudyGroupId", "StudentId");

CREATE INDEX IF NOT EXISTS "IX_StudentSelfStudyGroupMembers_TenantId_StudentId"
    ON "StudentSelfStudyGroupMembers" ("TenantId", "StudentId");
