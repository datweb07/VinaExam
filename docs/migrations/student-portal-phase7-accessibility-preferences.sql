-- Student Portal Phase 7.1: Per-User Accessibility Preferences
-- Additive, idempotent PostgreSQL DDL (safe to re-run)

CREATE TABLE IF NOT EXISTS "UserAccessibilityPreferences" (
    "Id" uuid NOT NULL,
    "TenantId" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "FontScale" character varying(16) NOT NULL DEFAULT 'md',
    "HighContrast" boolean NOT NULL DEFAULT false,
    "ReducedMotion" boolean NOT NULL DEFAULT false,
    "LineHeight" character varying(16) NOT NULL DEFAULT 'normal',
    "KeyboardShortcutsEnabled" boolean NOT NULL DEFAULT true,
    "CreatedAt" timestamp with time zone NOT NULL,
    "CreatedBy" uuid NULL,
    "UpdatedAt" timestamp with time zone NULL,
    "UpdatedBy" uuid NULL,
    CONSTRAINT "PK_UserAccessibilityPreferences" PRIMARY KEY ("Id")
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_UserAccessibilityPreferences_TenantId_UserId"
    ON "UserAccessibilityPreferences" ("TenantId", "UserId");
