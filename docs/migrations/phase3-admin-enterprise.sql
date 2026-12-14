START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261213101031_AddPhase3AdminEnterpriseModules') THEN
    ALTER TABLE "Classrooms" ADD "BranchId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261213101031_AddPhase3AdminEnterpriseModules') THEN
    ALTER TABLE "ClassGroups" ADD "BranchId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261213101031_AddPhase3AdminEnterpriseModules') THEN
    CREATE TABLE "AdmissionLeads" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "FullName" character varying(200) NOT NULL,
        "Email" character varying(256),
        "Phone" character varying(32) NOT NULL,
        "Source" character varying(64) NOT NULL,
        "Status" character varying(32) NOT NULL,
        "InterestedCourseId" uuid,
        "TrialClassGroupId" uuid,
        "TrialScheduledAt" timestamp with time zone,
        "BranchId" uuid,
        "AssignedStaffUserId" uuid,
        "NextFollowUpAt" timestamp with time zone,
        "Notes" character varying(2000),
        "LostReason" character varying(500),
        "ConvertedStudentId" uuid,
        "ConvertedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        CONSTRAINT "PK_AdmissionLeads" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261213101031_AddPhase3AdminEnterpriseModules') THEN
    CREATE TABLE "Branches" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "Code" character varying(32) NOT NULL,
        "Name" character varying(200) NOT NULL,
        "Address" character varying(500),
        "Phone" character varying(32),
        "ManagerUserId" uuid,
        "IsActive" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        CONSTRAINT "PK_Branches" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261213101031_AddPhase3AdminEnterpriseModules') THEN
    CREATE TABLE "RecurringBillingSchedules" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "ClassGroupId" uuid NOT NULL,
        "Title" character varying(200) NOT NULL,
        "AmountVnd" numeric(18,2) NOT NULL,
        "BillingDayOfMonth" integer NOT NULL,
        "DueDaysAfterIssue" integer NOT NULL,
        "NextRunDate" date NOT NULL,
        "LastRunAt" timestamp with time zone,
        "AutoSendReminder" boolean NOT NULL,
        "IsActive" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        CONSTRAINT "PK_RecurringBillingSchedules" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261213101031_AddPhase3AdminEnterpriseModules') THEN
    CREATE TABLE "StaffPermissionSets" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "Code" character varying(64) NOT NULL,
        "Name" character varying(200) NOT NULL,
        "Description" character varying(500),
        "PermissionsCsv" character varying(2000) NOT NULL,
        "IsSystemPreset" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        CONSTRAINT "PK_StaffPermissionSets" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261213101031_AddPhase3AdminEnterpriseModules') THEN
    CREATE TABLE "UserPermissionGrants" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "UserId" uuid NOT NULL,
        "PermissionSetId" uuid NOT NULL,
        "BranchId" uuid,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_UserPermissionGrants" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_UserPermissionGrants_StaffPermissionSets_PermissionSetId" FOREIGN KEY ("PermissionSetId") REFERENCES "StaffPermissionSets" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261213101031_AddPhase3AdminEnterpriseModules') THEN
    CREATE INDEX "IX_AdmissionLeads_TenantId_BranchId" ON "AdmissionLeads" ("TenantId", "BranchId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261213101031_AddPhase3AdminEnterpriseModules') THEN
    CREATE INDEX "IX_AdmissionLeads_TenantId_Status_NextFollowUpAt" ON "AdmissionLeads" ("TenantId", "Status", "NextFollowUpAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261213101031_AddPhase3AdminEnterpriseModules') THEN
    CREATE UNIQUE INDEX "IX_Branches_TenantId_Code" ON "Branches" ("TenantId", "Code") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261213101031_AddPhase3AdminEnterpriseModules') THEN
    CREATE INDEX "IX_Branches_TenantId_IsActive" ON "Branches" ("TenantId", "IsActive");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261213101031_AddPhase3AdminEnterpriseModules') THEN
    CREATE INDEX "IX_RecurringBillingSchedules_TenantId_ClassGroupId" ON "RecurringBillingSchedules" ("TenantId", "ClassGroupId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261213101031_AddPhase3AdminEnterpriseModules') THEN
    CREATE INDEX "IX_RecurringBillingSchedules_TenantId_IsActive_NextRunDate" ON "RecurringBillingSchedules" ("TenantId", "IsActive", "NextRunDate");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261213101031_AddPhase3AdminEnterpriseModules') THEN
    CREATE UNIQUE INDEX "IX_StaffPermissionSets_TenantId_Code" ON "StaffPermissionSets" ("TenantId", "Code") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261213101031_AddPhase3AdminEnterpriseModules') THEN
    CREATE INDEX "IX_UserPermissionGrants_PermissionSetId" ON "UserPermissionGrants" ("PermissionSetId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261213101031_AddPhase3AdminEnterpriseModules') THEN
    CREATE UNIQUE INDEX "IX_UserPermissionGrants_TenantId_UserId_PermissionSetId_Branch~" ON "UserPermissionGrants" ("TenantId", "UserId", "PermissionSetId", "BranchId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261213101031_AddPhase3AdminEnterpriseModules') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261213101031_AddPhase3AdminEnterpriseModules', '8.0.11');
    END IF;
END $EF$;
COMMIT;

