-- Student Portal Phase 6.6: Opt-in Lesson Plan / Syllabus Sharing with Students
-- Additive, idempotent PostgreSQL DDL (safe to re-run)

ALTER TABLE "ClassGroups"
    ADD COLUMN IF NOT EXISTS "ShareLessonPlanWithStudents" boolean NOT NULL DEFAULT false;
