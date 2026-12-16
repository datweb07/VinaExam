-- VinaExam Parent Portal Phase 4 — Parent–Teacher Messaging (Idempotent PostgreSQL Migration)
-- ADR-066: DB-backed two-way Parent–Teacher messaging with React Query polling ($0 architecture).
-- Uses PascalCase quoted identifiers matching VinaExam EF Core Npgsql conventions.

CREATE TABLE IF NOT EXISTS "ParentTeacherThreads" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "ParentUserId" uuid NOT NULL,
    "StudentId" uuid NOT NULL,
    "ClassGroupId" uuid NULL,
    "TeacherUserId" uuid NOT NULL,
    "Subject" character varying(200) NOT NULL,
    "Status" integer NOT NULL DEFAULT 0,
    "LastMessageAt" timestamp with time zone NOT NULL,
    "ParentUnreadCount" integer NOT NULL DEFAULT 0,
    "TeacherUnreadCount" integer NOT NULL DEFAULT 0,
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT now(),
    "CreatedBy" uuid NULL,
    "UpdatedAt" timestamp with time zone NULL,
    "UpdatedBy" uuid NULL,
    "IsDeleted" boolean NOT NULL DEFAULT false,
    "DeletedAt" timestamp with time zone NULL,
    CONSTRAINT "PK_ParentTeacherThreads" PRIMARY KEY ("Id")
);

CREATE INDEX IF NOT EXISTS "IX_ParentTeacherThreads_TenantId_ParentUserId_LastMessageAt"
    ON "ParentTeacherThreads" ("TenantId", "ParentUserId", "LastMessageAt" DESC);

CREATE INDEX IF NOT EXISTS "IX_ParentTeacherThreads_TenantId_TeacherUserId_LastMessageAt"
    ON "ParentTeacherThreads" ("TenantId", "TeacherUserId", "LastMessageAt" DESC);

CREATE INDEX IF NOT EXISTS "IX_ParentTeacherThreads_TenantId_StudentId"
    ON "ParentTeacherThreads" ("TenantId", "StudentId");

CREATE TABLE IF NOT EXISTS "ParentTeacherMessages" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "ThreadId" uuid NOT NULL,
    "SenderUserId" uuid NOT NULL,
    "SenderRole" integer NOT NULL,
    "Body" character varying(4000) NOT NULL,
    "SentAt" timestamp with time zone NOT NULL,
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT now(),
    "CreatedBy" uuid NULL,
    "UpdatedAt" timestamp with time zone NULL,
    "UpdatedBy" uuid NULL,
    CONSTRAINT "PK_ParentTeacherMessages" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_ParentTeacherMessages_ParentTeacherThreads_ThreadId"
        FOREIGN KEY ("ThreadId") REFERENCES "ParentTeacherThreads" ("Id") ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS "IX_ParentTeacherMessages_TenantId_ThreadId_SentAt"
    ON "ParentTeacherMessages" ("TenantId", "ThreadId", "SentAt" ASC);
