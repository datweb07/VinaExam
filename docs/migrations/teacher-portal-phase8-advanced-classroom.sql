START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    ALTER TABLE "ClassSessions" ADD "AutoAttendanceOnJoin" boolean NOT NULL DEFAULT TRUE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    ALTER TABLE "ClassSessions" ADD "JoinWindowMinutesBefore" integer NOT NULL DEFAULT 15;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    ALTER TABLE "ClassSessions" ADD "OnlineMeetingProvider" character varying(32);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    ALTER TABLE "ClassSessions" ADD "OnlineMeetingUrl" character varying(1000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    ALTER TABLE "ClassSessions" ADD "QrRotationSalt" character varying(64);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    ALTER TABLE "AssignmentSubmissions" ADD "StudyGroupId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    ALTER TABLE "Assignments" ADD "IsGroupAssignment" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    CREATE TABLE "ClassStudyGroupMembers" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "StudyGroupId" uuid NOT NULL,
        "StudentId" uuid NOT NULL,
        "IsLeader" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        CONSTRAINT "PK_ClassStudyGroupMembers" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    CREATE TABLE "ClassStudyGroups" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "ClassGroupId" uuid NOT NULL,
        "Name" character varying(120) NOT NULL,
        "Description" character varying(500),
        "CreatedByUserId" uuid NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        CONSTRAINT "PK_ClassStudyGroups" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    CREATE TABLE "ClassTeachingAssistants" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "ClassGroupId" uuid NOT NULL,
        "UserId" uuid NOT NULL,
        "CanTakeAttendance" boolean NOT NULL,
        "CanGradeAssignments" boolean NOT NULL,
        "CanManageMaterials" boolean NOT NULL,
        "CanViewRoster" boolean NOT NULL,
        "CanModerateDiscussions" boolean NOT NULL,
        "CanEditGradebook" boolean NOT NULL,
        "IsActive" boolean NOT NULL,
        "AssignedByUserId" uuid NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        CONSTRAINT "PK_ClassTeachingAssistants" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    CREATE TABLE "ConferenceSlots" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "TeacherId" uuid NOT NULL,
        "ClassGroupId" uuid,
        "StartsAt" timestamp with time zone NOT NULL,
        "EndsAt" timestamp with time zone NOT NULL,
        "LocationOrMeetingUrl" character varying(1000),
        "Notes" character varying(1000),
        "Status" character varying(32) NOT NULL DEFAULT 'Open',
        "BookedByParentUserId" uuid,
        "StudentId" uuid,
        "BookedAt" timestamp with time zone,
        "ParentNote" character varying(1000),
        "TeacherSummary" character varying(2000),
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        CONSTRAINT "PK_ConferenceSlots" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    CREATE TABLE "LearningOutcomeMappings" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "LearningOutcomeId" uuid NOT NULL,
        "TargetType" character varying(32) NOT NULL,
        "TargetId" uuid NOT NULL,
        "Weight" numeric(6,2) NOT NULL DEFAULT 1.0,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        CONSTRAINT "PK_LearningOutcomeMappings" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    CREATE TABLE "LearningOutcomes" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "CourseId" uuid NOT NULL,
        "Code" character varying(32) NOT NULL,
        "Title" character varying(200) NOT NULL,
        "Description" character varying(1000),
        "DisplayOrder" integer NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        CONSTRAINT "PK_LearningOutcomes" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    CREATE INDEX "IX_ClassStudyGroupMembers_TenantId_StudentId" ON "ClassStudyGroupMembers" ("TenantId", "StudentId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    CREATE UNIQUE INDEX "IX_ClassStudyGroupMembers_TenantId_StudyGroupId_StudentId" ON "ClassStudyGroupMembers" ("TenantId", "StudyGroupId", "StudentId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    CREATE INDEX "IX_ClassStudyGroups_TenantId_ClassGroupId_Name" ON "ClassStudyGroups" ("TenantId", "ClassGroupId", "Name");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    CREATE UNIQUE INDEX "IX_ClassTeachingAssistants_TenantId_ClassGroupId_UserId" ON "ClassTeachingAssistants" ("TenantId", "ClassGroupId", "UserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    CREATE INDEX "IX_ClassTeachingAssistants_TenantId_UserId_IsActive" ON "ClassTeachingAssistants" ("TenantId", "UserId", "IsActive");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    CREATE INDEX "IX_ConferenceSlots_TenantId_BookedByParentUserId" ON "ConferenceSlots" ("TenantId", "BookedByParentUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    CREATE INDEX "IX_ConferenceSlots_TenantId_ClassGroupId_Status_StartsAt" ON "ConferenceSlots" ("TenantId", "ClassGroupId", "Status", "StartsAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    CREATE INDEX "IX_ConferenceSlots_TenantId_TeacherId_StartsAt" ON "ConferenceSlots" ("TenantId", "TeacherId", "StartsAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    CREATE UNIQUE INDEX "IX_LearningOutcomeMappings_TenantId_LearningOutcomeId_TargetTy~" ON "LearningOutcomeMappings" ("TenantId", "LearningOutcomeId", "TargetType", "TargetId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    CREATE INDEX "IX_LearningOutcomeMappings_TenantId_TargetType_TargetId" ON "LearningOutcomeMappings" ("TenantId", "TargetType", "TargetId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    CREATE UNIQUE INDEX "IX_LearningOutcomes_TenantId_CourseId_Code" ON "LearningOutcomes" ("TenantId", "CourseId", "Code");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    CREATE INDEX "IX_LearningOutcomes_TenantId_CourseId_DisplayOrder" ON "LearningOutcomes" ("TenantId", "CourseId", "DisplayOrder");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261216035413_AddTeacherPortalPhase8AdvancedClassroom') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261216035413_AddTeacherPortalPhase8AdvancedClassroom', '8.0.11');
    END IF;
END $EF$;
COMMIT;

