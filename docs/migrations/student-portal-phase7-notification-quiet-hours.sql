-- Student Portal Phase 7.4: Per-User Notification Quiet Hours
-- Additive, idempotent PostgreSQL DDL (safe to re-run)

CREATE TABLE IF NOT EXISTS "UserNotificationSettings" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "QuietHoursEnabled" boolean NOT NULL DEFAULT false,
    "QuietHoursStart" character varying(5) NOT NULL DEFAULT '22:00',
    "QuietHoursEnd" character varying(5) NOT NULL DEFAULT '07:00',
    "UpdatedAt" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserNotificationSettings" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_UserNotificationSettings_TenantId_UserId"
    ON "UserNotificationSettings" ("TenantId", "UserId");
