START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    ALTER TABLE "StudentMaterialProgresses" ALTER COLUMN "LearningMaterialId" DROP NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    ALTER TABLE "StudentMaterialProgresses" ADD "ContentItemId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    ALTER TABLE "AssignmentSubmissions" ADD "SubmissionCount" integer NOT NULL DEFAULT 1;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    ALTER TABLE "AssignmentSubmissionAttachments" ADD "IsSuperseded" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    ALTER TABLE "Assignments" ADD "AllowedFileExtensions" character varying(200);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    ALTER TABLE "Assignments" ADD "AllowedSubmissionKinds" integer NOT NULL DEFAULT 7;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    ALTER TABLE "Assignments" ADD "CutoffAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    ALTER TABLE "Assignments" ADD "IsDraft" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    ALTER TABLE "Assignments" ADD "MaxFiles" integer NOT NULL DEFAULT 5;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    ALTER TABLE "Assignments" ADD "MaxSubmissions" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    ALTER TABLE "Assignments" ADD "OnlyForOverrides" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    ALTER TABLE "Assignments" ADD "OpensAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE TABLE "AssignmentOverrides" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "AssignmentId" uuid NOT NULL,
        "StudentId" uuid,
        "StudyGroupId" uuid,
        "DueAt" timestamp with time zone,
        "CutoffAt" timestamp with time zone,
        "ExtraSubmissions" integer NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_AssignmentOverrides" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_AssignmentOverrides_Assignments_AssignmentId" FOREIGN KEY ("AssignmentId") REFERENCES "Assignments" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE TABLE "AssignmentSubmissionVersions" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "AssignmentId" uuid NOT NULL,
        "StudentId" uuid NOT NULL,
        "VersionNumber" integer NOT NULL,
        "TextContent" text,
        "FileUrl" text,
        "FilesJson" jsonb NOT NULL,
        "IsLate" boolean NOT NULL,
        "SubmittedByStudentId" uuid NOT NULL,
        "SubmittedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_AssignmentSubmissionVersions" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE TABLE "ClassContentLayouts" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "ClassGroupId" uuid NOT NULL,
        "Version" integer NOT NULL,
        "AppliedTemplateId" uuid,
        "AppliedTemplateVersion" integer,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_ClassContentLayouts" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE TABLE "ClassContentSections" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "ClassGroupId" uuid NOT NULL,
        "Title" character varying(200) NOT NULL,
        "Description" character varying(2000),
        "SortOrder" integer NOT NULL,
        "IsHidden" boolean NOT NULL,
        "AvailableFrom" timestamp with time zone,
        "LessonPlanItemId" uuid,
        "TemplateKey" uuid,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        CONSTRAINT "PK_ClassContentSections" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ClassContentSections_ClassGroups_ClassGroupId" FOREIGN KEY ("ClassGroupId") REFERENCES "ClassGroups" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE TABLE "CourseContentTemplates" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "CourseId" uuid NOT NULL,
        "Name" character varying(200) NOT NULL,
        "Version" integer NOT NULL,
        "SnapshotJson" jsonb NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        CONSTRAINT "PK_CourseContentTemplates" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_CourseContentTemplates_Courses_CourseId" FOREIGN KEY ("CourseId") REFERENCES "Courses" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE TABLE "FileAssets" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "UploadedByUserId" uuid NOT NULL,
        "FileName" character varying(255) NOT NULL,
        "ContentType" character varying(150) NOT NULL,
        "SizeBytes" bigint NOT NULL,
        "Sha256Hash" character varying(64) NOT NULL,
        "StorageKey" character varying(500) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        CONSTRAINT "PK_FileAssets" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE TABLE "StudentCoursePreferences" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "StudentId" uuid NOT NULL,
        "ClassGroupId" uuid NOT NULL,
        "IsPinned" boolean NOT NULL,
        "IsHidden" boolean NOT NULL,
        "LastOpenedAt" timestamp with time zone,
        CONSTRAINT "PK_StudentCoursePreferences" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE TABLE "SubmissionComments" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "AssignmentId" uuid NOT NULL,
        "StudentId" uuid NOT NULL,
        "AuthorUserId" uuid NOT NULL,
        "Body" character varying(2000) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_SubmissionComments" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_SubmissionComments_Assignments_AssignmentId" FOREIGN KEY ("AssignmentId") REFERENCES "Assignments" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE TABLE "ClassContentItems" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "ClassGroupId" uuid NOT NULL,
        "SectionId" uuid NOT NULL,
        "Type" character varying(32) NOT NULL,
        "ReferenceId" uuid,
        "Title" character varying(250),
        "Body" text,
        "SortOrder" integer NOT NULL,
        "Indent" integer NOT NULL,
        "Visibility" character varying(16) NOT NULL,
        "AvailableFrom" timestamp with time zone,
        "AvailableUntil" timestamp with time zone,
        "CompletionRule" character varying(16) NOT NULL,
        "CompletionMinScore" numeric(10,2),
        "RestrictedToStudyGroupId" uuid,
        "TemplateKey" uuid,
        "TemplateHash" character varying(64),
        "ArchivedReferenceOnRemoval" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        CONSTRAINT "PK_ClassContentItems" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ClassContentItems_ClassContentSections_SectionId" FOREIGN KEY ("SectionId") REFERENCES "ClassContentSections" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE TABLE "FileAssetUsages" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "FileAssetId" uuid NOT NULL,
        "OwnerType" character varying(32) NOT NULL,
        "OwnerId" uuid NOT NULL,
        "SortOrder" integer NOT NULL,
        CONSTRAINT "PK_FileAssetUsages" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_FileAssetUsages_FileAssets_FileAssetId" FOREIGN KEY ("FileAssetId") REFERENCES "FileAssets" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE TABLE "ContentItemPrerequisites" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "ClassGroupId" uuid NOT NULL,
        "ItemId" uuid NOT NULL,
        "RequiredItemId" uuid,
        "RequiredSectionId" uuid,
        "MinScore" numeric(10,2),
        CONSTRAINT "PK_ContentItemPrerequisites" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ContentItemPrerequisites_ClassContentItems_ItemId" FOREIGN KEY ("ItemId") REFERENCES "ClassContentItems" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE UNIQUE INDEX "IX_StudentMaterialProgresses_TenantId_StudentId_ContentItemId" ON "StudentMaterialProgresses" ("TenantId", "StudentId", "ContentItemId") WHERE "ContentItemId" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE INDEX "IX_AssignmentOverrides_AssignmentId" ON "AssignmentOverrides" ("AssignmentId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE UNIQUE INDEX "IX_AssignmentOverrides_TenantId_AssignmentId_StudentId" ON "AssignmentOverrides" ("TenantId", "AssignmentId", "StudentId") WHERE "StudentId" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE UNIQUE INDEX "IX_AssignmentOverrides_TenantId_AssignmentId_StudyGroupId" ON "AssignmentOverrides" ("TenantId", "AssignmentId", "StudyGroupId") WHERE "StudyGroupId" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE UNIQUE INDEX "IX_AssignmentSubmissionVersions_TenantId_AssignmentId_StudentI~" ON "AssignmentSubmissionVersions" ("TenantId", "AssignmentId", "StudentId", "VersionNumber");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE INDEX "IX_ClassContentItems_ReferenceId" ON "ClassContentItems" ("ReferenceId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE INDEX "IX_ClassContentItems_SectionId" ON "ClassContentItems" ("SectionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE INDEX "IX_ClassContentItems_TenantId_ClassGroupId_SectionId_SortOrder" ON "ClassContentItems" ("TenantId", "ClassGroupId", "SectionId", "SortOrder");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE UNIQUE INDEX "IX_ClassContentItems_TenantId_ClassGroupId_Type_ReferenceId" ON "ClassContentItems" ("TenantId", "ClassGroupId", "Type", "ReferenceId") WHERE "ReferenceId" IS NOT NULL AND NOT "IsDeleted";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE UNIQUE INDEX "IX_ClassContentLayouts_TenantId_ClassGroupId" ON "ClassContentLayouts" ("TenantId", "ClassGroupId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE INDEX "IX_ClassContentSections_ClassGroupId" ON "ClassContentSections" ("ClassGroupId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE INDEX "IX_ClassContentSections_TenantId_ClassGroupId_SortOrder" ON "ClassContentSections" ("TenantId", "ClassGroupId", "SortOrder");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE INDEX "IX_ContentItemPrerequisites_ItemId" ON "ContentItemPrerequisites" ("ItemId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE INDEX "IX_ContentItemPrerequisites_TenantId_ClassGroupId" ON "ContentItemPrerequisites" ("TenantId", "ClassGroupId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE INDEX "IX_CourseContentTemplates_CourseId" ON "CourseContentTemplates" ("CourseId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE UNIQUE INDEX "IX_CourseContentTemplates_TenantId_CourseId" ON "CourseContentTemplates" ("TenantId", "CourseId") WHERE NOT "IsDeleted";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE INDEX "IX_FileAssets_TenantId_UploadedByUserId_CreatedAt" ON "FileAssets" ("TenantId", "UploadedByUserId", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE UNIQUE INDEX "IX_FileAssetUsages_FileAssetId_OwnerType_OwnerId" ON "FileAssetUsages" ("FileAssetId", "OwnerType", "OwnerId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE INDEX "IX_FileAssetUsages_TenantId_OwnerType_OwnerId" ON "FileAssetUsages" ("TenantId", "OwnerType", "OwnerId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE UNIQUE INDEX "IX_StudentCoursePreferences_TenantId_StudentId_ClassGroupId" ON "StudentCoursePreferences" ("TenantId", "StudentId", "ClassGroupId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE INDEX "IX_SubmissionComments_AssignmentId" ON "SubmissionComments" ("AssignmentId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    CREATE INDEX "IX_SubmissionComments_TenantId_AssignmentId_StudentId_CreatedAt" ON "SubmissionComments" ("TenantId", "AssignmentId", "StudentId", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    UPDATE "Tenants" AS t
    SET "StorageUsedBytes" = f.total
    FROM (SELECT "TenantId", SUM("SizeBytes")::bigint AS total
          FROM "AssignmentSubmissionAttachments" GROUP BY "TenantId") AS f
    WHERE f."TenantId" = t."Id" AND t."StorageUsedBytes" < f.total;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226102558_AddCourseContentAndFileLibrary') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261226102558_AddCourseContentAndFileLibrary', '8.0.11');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE TABLE "AdmissionPages" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "IsEnabled" boolean NOT NULL,
        "Introduction" character varying(4000),
        "Address" character varying(500),
        "Phone" character varying(32),
        "ShowSchedule" boolean NOT NULL,
        "ShowTeachers" boolean NOT NULL,
        "ShowFees" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_AdmissionPages" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE TABLE "CashVouchers" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "Code" character varying(32) NOT NULL,
        "Direction" character varying(16) NOT NULL,
        "Category" character varying(100) NOT NULL,
        "Amount" numeric(18,0) NOT NULL,
        "BranchId" uuid,
        "OccurredOn" date NOT NULL,
        "Counterparty" character varying(200),
        "Description" character varying(1000),
        "VoidedAt" timestamp with time zone,
        "VoidReason" character varying(500),
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_CashVouchers" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE TABLE "CenterFeedbacks" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "ParentUserId" uuid NOT NULL,
        "StudentId" uuid,
        "IsComplaint" boolean NOT NULL,
        "Subject" character varying(200) NOT NULL,
        "Status" character varying(16) NOT NULL,
        "LastMessageAt" timestamp with time zone NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_CenterFeedbacks" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE TABLE "ChildAlertLogs" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "RuleId" uuid NOT NULL,
        "EventKey" character varying(120) NOT NULL,
        "SentAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_ChildAlertLogs" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE TABLE "ChildAlertRules" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "ParentUserId" uuid NOT NULL,
        "StudentId" uuid NOT NULL,
        "AbsencesInMonth" integer,
        "ScoreBelowPercent" integer,
        "OnMissingWork" boolean NOT NULL,
        "FeeDueInDays" integer,
        "WeeklyEmail" boolean NOT NULL,
        "UnsubscribeToken" uuid NOT NULL,
        "LastWeeklyEmailAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_ChildAlertRules" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE TABLE "ConsentForms" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "ClassGroupId" uuid,
        "Title" character varying(200) NOT NULL,
        "Body" character varying(4000) NOT NULL,
        "Purpose" character varying(1000) NOT NULL,
        "ClosesAt" timestamp with time zone,
        "ClosedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_ConsentForms" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE TABLE "CourseCertificateRules" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "CourseId" uuid NOT NULL,
        "MinProgressPercent" integer NOT NULL,
        "MinAttendancePercent" integer NOT NULL,
        "MinAverageScore" numeric(5,2) NOT NULL,
        "IsEnabled" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_CourseCertificateRules" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE TABLE "CourseCertificates" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "Code" character varying(32) NOT NULL,
        "StudentId" uuid NOT NULL,
        "ClassGroupId" uuid NOT NULL,
        "StudentName" character varying(200) NOT NULL,
        "CourseName" character varying(200) NOT NULL,
        "IssuedAt" timestamp with time zone NOT NULL,
        "IssuedByUserId" uuid NOT NULL,
        "RevokedAt" timestamp with time zone,
        "RevokeReason" character varying(500),
        CONSTRAINT "PK_CourseCertificates" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE TABLE "LeadActivities" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "LeadId" uuid NOT NULL,
        "AuthorUserId" uuid NOT NULL,
        "Kind" character varying(16) NOT NULL,
        "Content" character varying(2000) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_LeadActivities" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE TABLE "ReleaseNotes" (
        "Id" uuid NOT NULL,
        "Version" character varying(32) NOT NULL,
        "TitleVi" character varying(200) NOT NULL,
        "TitleEn" character varying(200) NOT NULL,
        "BodyVi" character varying(4000) NOT NULL,
        "BodyEn" character varying(4000) NOT NULL,
        "Roles" character varying(100) NOT NULL,
        "PublishedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_ReleaseNotes" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE TABLE "StudentRecords" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "StudentId" uuid NOT NULL,
        "StudentCode" character varying(40),
        "DateOfBirth" date,
        "Phone" character varying(32),
        "School" character varying(200),
        "Grade" character varying(40),
        "GuardianName" character varying(200),
        "GuardianPhone" character varying(32),
        "EmergencyContactName" character varying(200),
        "EmergencyContactPhone" character varying(32),
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_StudentRecords" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE TABLE "CenterFeedbackMessages" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "FeedbackId" uuid NOT NULL,
        "AuthorUserId" uuid NOT NULL,
        "FromCenter" boolean NOT NULL,
        "Body" character varying(4000) NOT NULL,
        "SentAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_CenterFeedbackMessages" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_CenterFeedbackMessages_CenterFeedbacks_FeedbackId" FOREIGN KEY ("FeedbackId") REFERENCES "CenterFeedbacks" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE TABLE "ConsentFormResponses" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "ConsentFormId" uuid NOT NULL,
        "StudentId" uuid NOT NULL,
        "ParentUserId" uuid NOT NULL,
        "Agreed" boolean NOT NULL,
        "Note" character varying(1000),
        "RespondedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_ConsentFormResponses" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ConsentFormResponses_ConsentForms_ConsentFormId" FOREIGN KEY ("ConsentFormId") REFERENCES "ConsentForms" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE UNIQUE INDEX "IX_AdmissionPages_TenantId" ON "AdmissionPages" ("TenantId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE UNIQUE INDEX "IX_CashVouchers_TenantId_Code" ON "CashVouchers" ("TenantId", "Code");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE INDEX "IX_CashVouchers_TenantId_OccurredOn" ON "CashVouchers" ("TenantId", "OccurredOn");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE INDEX "IX_CenterFeedbackMessages_FeedbackId" ON "CenterFeedbackMessages" ("FeedbackId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE INDEX "IX_CenterFeedbackMessages_TenantId_FeedbackId_SentAt" ON "CenterFeedbackMessages" ("TenantId", "FeedbackId", "SentAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE INDEX "IX_CenterFeedbacks_TenantId_ParentUserId" ON "CenterFeedbacks" ("TenantId", "ParentUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE INDEX "IX_CenterFeedbacks_TenantId_Status_LastMessageAt" ON "CenterFeedbacks" ("TenantId", "Status", "LastMessageAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE UNIQUE INDEX "IX_ChildAlertLogs_TenantId_RuleId_EventKey" ON "ChildAlertLogs" ("TenantId", "RuleId", "EventKey");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE UNIQUE INDEX "IX_ChildAlertRules_TenantId_ParentUserId_StudentId" ON "ChildAlertRules" ("TenantId", "ParentUserId", "StudentId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE UNIQUE INDEX "IX_ChildAlertRules_UnsubscribeToken" ON "ChildAlertRules" ("UnsubscribeToken");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE INDEX "IX_ConsentFormResponses_ConsentFormId" ON "ConsentFormResponses" ("ConsentFormId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE INDEX "IX_ConsentFormResponses_TenantId_ConsentFormId_StudentId_Respo~" ON "ConsentFormResponses" ("TenantId", "ConsentFormId", "StudentId", "RespondedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE INDEX "IX_ConsentForms_TenantId_ClassGroupId" ON "ConsentForms" ("TenantId", "ClassGroupId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE UNIQUE INDEX "IX_CourseCertificateRules_TenantId_CourseId" ON "CourseCertificateRules" ("TenantId", "CourseId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE UNIQUE INDEX "IX_CourseCertificates_Code" ON "CourseCertificates" ("Code");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE UNIQUE INDEX "IX_CourseCertificates_TenantId_ClassGroupId_StudentId" ON "CourseCertificates" ("TenantId", "ClassGroupId", "StudentId") WHERE "RevokedAt" IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE INDEX "IX_CourseCertificates_TenantId_StudentId" ON "CourseCertificates" ("TenantId", "StudentId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE INDEX "IX_LeadActivities_TenantId_LeadId_CreatedAt" ON "LeadActivities" ("TenantId", "LeadId", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE INDEX "IX_ReleaseNotes_PublishedAt" ON "ReleaseNotes" ("PublishedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE UNIQUE INDEX "IX_StudentRecords_TenantId_StudentCode" ON "StudentRecords" ("TenantId", "StudentCode") WHERE "StudentCode" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    CREATE UNIQUE INDEX "IX_StudentRecords_TenantId_StudentId" ON "StudentRecords" ("TenantId", "StudentId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226105516_AddCenterCare') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261226105516_AddCenterCare', '8.0.11');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226115624_AddPayrollPeriodsAndGradebookRules') THEN
    ALTER TABLE "TeacherPayRates" ADD "RatePerHour" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226115624_AddPayrollPeriodsAndGradebookRules') THEN
    ALTER TABLE "TeacherPayRates" ADD "RatePerStudent" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226115624_AddPayrollPeriodsAndGradebookRules') THEN
    ALTER TABLE "ProgressGrades" ADD "IsExempt" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226115624_AddPayrollPeriodsAndGradebookRules') THEN
    ALTER TABLE "GradebookWeightConfigs" ADD "DropLowestAssignments" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226115624_AddPayrollPeriodsAndGradebookRules') THEN
    ALTER TABLE "GradebookWeightConfigs" ADD "DropLowestProgress" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226115624_AddPayrollPeriodsAndGradebookRules') THEN
    ALTER TABLE "GradebookWeightConfigs" ADD "LockedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226115624_AddPayrollPeriodsAndGradebookRules') THEN
    CREATE TABLE "PayrollAdjustments" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "TeacherId" uuid NOT NULL,
        "Year" integer NOT NULL,
        "Month" integer NOT NULL,
        "Amount" numeric(18,2) NOT NULL,
        "Reason" character varying(200) NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_PayrollAdjustments" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226115624_AddPayrollPeriodsAndGradebookRules') THEN
    CREATE TABLE "PayrollPeriods" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "Year" integer NOT NULL,
        "Month" integer NOT NULL,
        "SnapshotJson" text NOT NULL,
        "ClosedAt" timestamp with time zone NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_PayrollPeriods" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226115624_AddPayrollPeriodsAndGradebookRules') THEN
    CREATE INDEX "IX_PayrollAdjustments_TenantId_Year_Month_TeacherId" ON "PayrollAdjustments" ("TenantId", "Year", "Month", "TeacherId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226115624_AddPayrollPeriodsAndGradebookRules') THEN
    CREATE UNIQUE INDEX "IX_PayrollPeriods_TenantId_Year_Month" ON "PayrollPeriods" ("TenantId", "Year", "Month");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226115624_AddPayrollPeriodsAndGradebookRules') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261226115624_AddPayrollPeriodsAndGradebookRules', '8.0.11');
    END IF;
END $EF$;
COMMIT;

