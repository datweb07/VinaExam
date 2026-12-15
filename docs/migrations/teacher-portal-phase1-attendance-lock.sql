START TRANSACTION;

ALTER TABLE "Tenants"
    ADD COLUMN IF NOT EXISTS "AttendanceEditWindowDays" integer NOT NULL DEFAULT 7;

ALTER TABLE "Tenants"
    ADD COLUMN IF NOT EXISTS "NotifyParentsOnAbsence" boolean NOT NULL DEFAULT TRUE;

ALTER TABLE "ClassSessions"
    ADD COLUMN IF NOT EXISTS "AttendanceUnlockedByAdminId" uuid;

ALTER TABLE "ClassSessions"
    ADD COLUMN IF NOT EXISTS "AttendanceUnlockedUntil" timestamp with time zone;

ALTER TABLE "AttendanceRecords"
    ADD COLUMN IF NOT EXISTS "LateEditReason" character varying(500);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261215042553_AddTeacherPortalPhase1AttendanceLock', '8.0.11')
ON CONFLICT ("MigrationId") DO NOTHING;

COMMIT;
