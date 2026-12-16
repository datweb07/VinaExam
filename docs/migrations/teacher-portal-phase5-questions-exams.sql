START TRANSACTION;

ALTER TABLE "Questions"
    ADD COLUMN IF NOT EXISTS "AudioUrl" character varying(1000);

ALTER TABLE "Questions"
    ADD COLUMN IF NOT EXISTS "FolderId" uuid;

ALTER TABLE "Questions"
    ADD COLUMN IF NOT EXISTS "MaxAudioPlays" integer NOT NULL DEFAULT 2;

ALTER TABLE "Questions"
    ADD COLUMN IF NOT EXISTS "ShareScope" character varying(32) NOT NULL DEFAULT 'Tenant';

CREATE TABLE IF NOT EXISTS "QuestionFolders" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "Name" character varying(160) NOT NULL,
    "SubjectId" uuid,
    "ParentFolderId" uuid,
    "OwnerTeacherId" uuid NOT NULL,
    "ShareScope" character varying(32) NOT NULL DEFAULT 'Private',
    "CreatedAt" timestamp with time zone NOT NULL,
    "CreatedBy" uuid,
    "UpdatedAt" timestamp with time zone,
    "UpdatedBy" uuid,
    "IsDeleted" boolean NOT NULL,
    "DeletedAt" timestamp with time zone,
    CONSTRAINT "PK_QuestionFolders" PRIMARY KEY ("Id")
);

CREATE INDEX IF NOT EXISTS "IX_Questions_TenantId_FolderId"
    ON "Questions" ("TenantId", "FolderId");

CREATE INDEX IF NOT EXISTS "IX_Questions_TenantId_ShareScope"
    ON "Questions" ("TenantId", "ShareScope");

CREATE INDEX IF NOT EXISTS "IX_QuestionFolders_TenantId_OwnerTeacherId"
    ON "QuestionFolders" ("TenantId", "OwnerTeacherId");

CREATE INDEX IF NOT EXISTS "IX_QuestionFolders_TenantId_SubjectId"
    ON "QuestionFolders" ("TenantId", "SubjectId");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261216024246_AddTeacherPortalPhase5QuestionBankAndExams', '8.0.11')
ON CONFLICT ("MigrationId") DO NOTHING;

COMMIT;
