START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    ALTER TABLE "ProgressGrades" ADD "GradeCategoryId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    ALTER TABLE "ExamMatrixRules" ADD "SectionOrder" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    ALTER TABLE "ClassGroups" ADD "AcademicTermId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    ALTER TABLE "AttemptQuestions" ADD "SectionOrder" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE TABLE "AcademicTerms" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "SchoolYear" character varying(20) NOT NULL,
        "Name" character varying(100) NOT NULL,
        "StartDate" date NOT NULL,
        "EndDate" date NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_AcademicTerms" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE TABLE "DemoDataItems" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "BatchId" uuid NOT NULL,
        "EntityName" character varying(100) NOT NULL,
        "EntityId" uuid NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_DemoDataItems" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE TABLE "ExamFixedQuestions" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "ExamId" uuid NOT NULL,
        "QuestionId" uuid NOT NULL,
        "Points" numeric(10,2) NOT NULL,
        "DisplayOrder" integer NOT NULL,
        "SectionOrder" integer,
        CONSTRAINT "PK_ExamFixedQuestions" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ExamFixedQuestions_Exams_ExamId" FOREIGN KEY ("ExamId") REFERENCES "Exams" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_ExamFixedQuestions_Questions_QuestionId" FOREIGN KEY ("QuestionId") REFERENCES "Questions" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE TABLE "ExamSections" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "ExamId" uuid NOT NULL,
        "DisplayOrder" integer NOT NULL,
        "Title" character varying(200) NOT NULL,
        "Instructions" character varying(2000),
        CONSTRAINT "PK_ExamSections" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ExamSections_Exams_ExamId" FOREIGN KEY ("ExamId") REFERENCES "Exams" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE TABLE "GradeCategories" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "ClassGroupId" uuid NOT NULL,
        "Name" character varying(100) NOT NULL,
        "Weight" numeric(5,2) NOT NULL,
        "DropLowest" integer NOT NULL,
        "DisplayOrder" integer NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_GradeCategories" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_GradeCategories_ClassGroups_ClassGroupId" FOREIGN KEY ("ClassGroupId") REFERENCES "ClassGroups" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE TABLE "PlacementBands" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "ExamId" uuid NOT NULL,
        "MinPercent" integer NOT NULL,
        "CourseId" uuid NOT NULL,
        CONSTRAINT "PK_PlacementBands" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_PlacementBands_Courses_CourseId" FOREIGN KEY ("CourseId") REFERENCES "Courses" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_PlacementBands_Exams_ExamId" FOREIGN KEY ("ExamId") REFERENCES "Exams" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE TABLE "PlacementTests" (
        "Id" uuid NOT NULL,
        "TenantId" uuid NOT NULL,
        "LeadId" uuid NOT NULL,
        "ExamId" uuid NOT NULL,
        "TokenHash" character varying(64) NOT NULL,
        "ExpiresAt" timestamp with time zone NOT NULL,
        "RevokedAt" timestamp with time zone,
        "StartedAt" timestamp with time zone,
        "DeadlineAt" timestamp with time zone,
        "SubmittedAt" timestamp with time zone,
        "PaperJson" text,
        "AnswersJson" text,
        "Score" numeric(10,2),
        "MaxScore" numeric(10,2),
        "HasUngradedAnswers" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "CreatedBy" uuid,
        "UpdatedAt" timestamp with time zone,
        "UpdatedBy" uuid,
        CONSTRAINT "PK_PlacementTests" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_PlacementTests_AdmissionLeads_LeadId" FOREIGN KEY ("LeadId") REFERENCES "AdmissionLeads" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_PlacementTests_Exams_ExamId" FOREIGN KEY ("ExamId") REFERENCES "Exams" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE INDEX "IX_ProgressGrades_GradeCategoryId" ON "ProgressGrades" ("GradeCategoryId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE INDEX "IX_ClassGroups_AcademicTermId" ON "ClassGroups" ("AcademicTermId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE UNIQUE INDEX "IX_AcademicTerms_TenantId_SchoolYear_Name" ON "AcademicTerms" ("TenantId", "SchoolYear", "Name");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE UNIQUE INDEX "IX_DemoDataItems_TenantId_EntityId" ON "DemoDataItems" ("TenantId", "EntityId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE INDEX "IX_ExamFixedQuestions_ExamId" ON "ExamFixedQuestions" ("ExamId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE INDEX "IX_ExamFixedQuestions_QuestionId" ON "ExamFixedQuestions" ("QuestionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE INDEX "IX_ExamFixedQuestions_TenantId_ExamId" ON "ExamFixedQuestions" ("TenantId", "ExamId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE INDEX "IX_ExamFixedQuestions_TenantId_QuestionId" ON "ExamFixedQuestions" ("TenantId", "QuestionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE INDEX "IX_ExamSections_ExamId" ON "ExamSections" ("ExamId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE INDEX "IX_ExamSections_TenantId_ExamId" ON "ExamSections" ("TenantId", "ExamId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE INDEX "IX_GradeCategories_ClassGroupId" ON "GradeCategories" ("ClassGroupId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE INDEX "IX_GradeCategories_TenantId_ClassGroupId" ON "GradeCategories" ("TenantId", "ClassGroupId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE INDEX "IX_PlacementBands_CourseId" ON "PlacementBands" ("CourseId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE INDEX "IX_PlacementBands_ExamId" ON "PlacementBands" ("ExamId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE UNIQUE INDEX "IX_PlacementBands_TenantId_ExamId_MinPercent" ON "PlacementBands" ("TenantId", "ExamId", "MinPercent");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE INDEX "IX_PlacementTests_ExamId" ON "PlacementTests" ("ExamId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE INDEX "IX_PlacementTests_LeadId" ON "PlacementTests" ("LeadId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE INDEX "IX_PlacementTests_TenantId_LeadId" ON "PlacementTests" ("TenantId", "LeadId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    CREATE UNIQUE INDEX "IX_PlacementTests_TenantId_TokenHash" ON "PlacementTests" ("TenantId", "TokenHash");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    ALTER TABLE "ClassGroups" ADD CONSTRAINT "FK_ClassGroups_AcademicTerms_AcademicTermId" FOREIGN KEY ("AcademicTermId") REFERENCES "AcademicTerms" ("Id") ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    ALTER TABLE "ProgressGrades" ADD CONSTRAINT "FK_ProgressGrades_GradeCategories_GradeCategoryId" FOREIGN KEY ("GradeCategoryId") REFERENCES "GradeCategories" ("Id") ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261226131454_AddTermsPlacementAndExamSections') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261226131454_AddTermsPlacementAndExamSections', '8.0.11');
    END IF;
END $EF$;
COMMIT;

