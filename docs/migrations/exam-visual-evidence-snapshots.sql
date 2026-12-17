START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217140920_AddVisualProctoringEvidenceSnapshots') THEN
    ALTER TABLE "SuspiciousActivityLogs" ADD "CaptureMode" character varying(32);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217140920_AddVisualProctoringEvidenceSnapshots') THEN
    ALTER TABLE "SuspiciousActivityLogs" ADD "SnapshotDataUrl" character varying(200000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217140920_AddVisualProctoringEvidenceSnapshots') THEN
    ALTER TABLE "Exams" ADD "RequireScreenProctoring" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217140920_AddVisualProctoringEvidenceSnapshots') THEN
    CREATE TABLE "ParentTeacherThreads" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "ParentUserId" uuid NOT NULL,
        "StudentId" uuid NOT NULL,
        "ClassGroupId" uuid,
        "TeacherUserId" uuid NOT NULL,
        "Subject" character varying(200) NOT NULL,
        "Status" integer NOT NULL,
        "LastMessageAt" timestamp with time zone NOT NULL,
        "ParentUnreadCount" integer NOT NULL,
        "TeacherUnreadCount" integer NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        CONSTRAINT "PK_ParentTeacherThreads" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217140920_AddVisualProctoringEvidenceSnapshots') THEN
    CREATE TABLE "ParentTeacherMessages" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "ThreadId" uuid NOT NULL,
        "SenderUserId" uuid NOT NULL,
        "SenderRole" integer NOT NULL,
        "Body" character varying(4000) NOT NULL,
        "SentAt" timestamp with time zone NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_ParentTeacherMessages" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ParentTeacherMessages_ParentTeacherThreads_ThreadId" FOREIGN KEY ("ThreadId") REFERENCES "ParentTeacherThreads" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217140920_AddVisualProctoringEvidenceSnapshots') THEN
    CREATE INDEX "IX_ParentTeacherMessages_TenantId_ThreadId_SentAt" ON "ParentTeacherMessages" ("TenantId", "ThreadId", "SentAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217140920_AddVisualProctoringEvidenceSnapshots') THEN
    CREATE INDEX "IX_ParentTeacherMessages_ThreadId" ON "ParentTeacherMessages" ("ThreadId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217140920_AddVisualProctoringEvidenceSnapshots') THEN
    CREATE INDEX "IX_ParentTeacherThreads_TenantId_ParentUserId_LastMessageAt" ON "ParentTeacherThreads" ("TenantId", "ParentUserId", "LastMessageAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217140920_AddVisualProctoringEvidenceSnapshots') THEN
    CREATE INDEX "IX_ParentTeacherThreads_TenantId_StudentId" ON "ParentTeacherThreads" ("TenantId", "StudentId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217140920_AddVisualProctoringEvidenceSnapshots') THEN
    CREATE INDEX "IX_ParentTeacherThreads_TenantId_TeacherUserId_LastMessageAt" ON "ParentTeacherThreads" ("TenantId", "TeacherUserId", "LastMessageAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261217140920_AddVisualProctoringEvidenceSnapshots') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261217140920_AddVisualProctoringEvidenceSnapshots', '8.0.11');
    END IF;
END $EF$;
COMMIT;

