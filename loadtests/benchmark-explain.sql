-- Phase 20 benchmark: seeds synthetic rows into the default demo tenant, runs VACUUM ANALYZE,
-- then EXPLAIN (ANALYZE, BUFFERS) on 8 hot queries (Q1-Q8). See docs/PERFORMANCE.md.
-- WARNING: LOCAL DOCKER DATABASE ONLY. Never run against Supabase/production.
-- Reset afterwards with: docker compose down -v
\timing off
DO $$
DECLARE
    v_tenant uuid := '11111111-1111-1111-1111-111111111111';
    v_exam uuid;
    v_subject uuid;
    v_topic uuid;
    v_teacher uuid;
    v_student uuid;
    v_invoice uuid;
    v_target_family uuid := 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa';
    v_q_ids uuid[];
    v_att_ids uuid[];
BEGIN
    SELECT "Id" INTO v_exam FROM "Exams" WHERE "TenantId" = v_tenant LIMIT 1;
    SELECT "Id" INTO v_subject FROM "Subjects" WHERE "TenantId" = v_tenant LIMIT 1;
    SELECT "Id" INTO v_topic FROM "Topics" WHERE "TenantId" = v_tenant LIMIT 1;
    SELECT "Id" INTO v_teacher FROM "Users" WHERE "TenantId" = v_tenant AND "Role" = 'Teacher' LIMIT 1;
    SELECT "Id" INTO v_student FROM "Users" WHERE "TenantId" = v_tenant AND "Role" = 'Student' LIMIT 1;
    SELECT "Id" INTO v_invoice FROM "Invoices" WHERE "TenantId" = v_tenant LIMIT 1;

    -- 1. Seed 5,000 Questions (50 soft-deleted = 1%)
    INSERT INTO "Questions" ("Id","SubjectId","TopicId","Difficulty","Type","Content","TagsCsv","UsageCount","CreatedByTeacherId","CreatedAt","IsDeleted","DeletedAt","TenantId")
    SELECT
        md5('bench-q-' || g)::uuid,
        v_subject,
        v_topic,
        CASE (g % 3) WHEN 0 THEN 'Easy' WHEN 1 THEN 'Medium' ELSE 'Hard' END,
        CASE (g % 5) WHEN 0 THEN 'Essay' ELSE 'SingleChoice' END,
        'Benchmark question content #' || g || ' ' || repeat('sample text ', 8),
        CASE (g % 4) WHEN 0 THEN 'grammar,ielts' WHEN 1 THEN 'vocab,smart' ELSE 'art,reading' END,
        g % 25,
        v_teacher,
        TIMESTAMPTZ '2026-01-01 00:00:00Z' + (g || ' minutes')::interval,
        (g <= 50),
        CASE WHEN g <= 50 THEN TIMESTAMPTZ '2026-06-01 00:00:00Z' + (g || ' hours')::interval ELSE NULL END,
        v_tenant
    FROM generate_series(1, 5000) AS g
    ON CONFLICT ("Id") DO NOTHING;

    -- 2. Seed 2,500 ExamAttempts (25 flagged = 1%, deterministic active slots)
    INSERT INTO "ExamAttempts" ("Id","ExamId","StudentId","Seed","StartedAt","ExpiresAt","SubmittedAt","Status","ActiveSlot","Score","MaxScore","IsPassed","AutoSubmitted","IsLateSubmission","FlaggedForReview","SuspiciousEventCount","SuspicionScore","CreatedAt","TenantId")
    SELECT
        md5('bench-att-' || g)::uuid,
        v_exam,
        v_student,
        g,
        TIMESTAMPTZ '2026-01-01 00:00:00Z' + (g || ' hours')::interval,
        TIMESTAMPTZ '2026-01-01 00:30:00Z' + (g || ' hours')::interval,
        TIMESTAMPTZ '2026-01-01 00:20:00Z' + (g || ' hours')::interval,
        'Submitted',
        md5('bench-att-' || g)::uuid,
        (g % 11)::numeric,
        10.0,
        (g % 11) >= 5,
        false,
        false,
        (g <= 25),
        CASE WHEN g <= 25 THEN (g % 5) + 1 ELSE 0 END,
        CASE WHEN g <= 25 THEN g * 3 ELSE 0 END,
        TIMESTAMPTZ '2026-01-01 00:00:00Z' + (g || ' hours')::interval,
        v_tenant
    FROM generate_series(1, 2500) AS g
    ON CONFLICT ("Id") DO NOTHING;

    -- 3. Seed 25,000 AttemptAnswers (2,500 attempts x 10 questions; ~250 require manual grading = 1%)
    INSERT INTO "AttemptAnswers" ("Id","AttemptId","QuestionId","SelectedOptionIdsCsv","TextAnswer","UpdatedAt","EarnedPoints","IsCorrect","RequiresManualGrading","TenantId")
    SELECT
        md5('bench-ans-' || a || '-' || q)::uuid,
        md5('bench-att-' || a)::uuid,
        md5('bench-q-' || (q + 100))::uuid,
        '',
        CASE WHEN (a % 100 = 0 AND q = 1) THEN 'Essay response text...' ELSE NULL END,
        TIMESTAMPTZ '2026-01-01 00:15:00Z' + (a || ' hours')::interval,
        1.0,
        true,
        (a % 100 = 0 AND q = 1),
        v_tenant
    FROM generate_series(1, 2500) AS a
    CROSS JOIN generate_series(1, 10) AS q
    ON CONFLICT ("Id") DO NOTHING;

    -- 4. Seed 10,000 OutboxMessages (9,950 processed, 50 pending)
    INSERT INTO "OutboxMessages" ("Id","Type","PayloadJson","OccurredAt","ProcessedAt","Attempts","TenantId")
    SELECT
        md5('bench-outbox-' || g)::uuid,
        'Email',
        '{"ToEmail":"bench@vinaexam.vn","Subject":"Bench","HtmlBody":"<p>ok</p>"}',
        TIMESTAMPTZ '2026-01-01 00:00:00Z' + (g || ' seconds')::interval,
        CASE WHEN g <= 9950 THEN TIMESTAMPTZ '2026-01-01 00:01:00Z' + (g || ' seconds')::interval ELSE NULL END,
        CASE WHEN g <= 9950 THEN 1 ELSE 0 END,
        v_tenant
    FROM generate_series(1, 10000) AS g
    ON CONFLICT ("Id") DO NOTHING;

    -- 5. Seed 10,000 RefreshTokens (5 tokens in target family)
    INSERT INTO "RefreshTokens" ("Id","UserId","TokenHash","FamilyId","CreatedAt","ExpiresAt","RevokedAt","TenantId")
    SELECT
        md5('bench-rt-' || g)::uuid,
        v_student,
        md5('bench-rt-hash-' || g),
        CASE WHEN g <= 5 THEN v_target_family ELSE md5('bench-fam-' || (g / 5))::uuid END,
        TIMESTAMPTZ '2026-01-01 00:00:00Z' + (g || ' minutes')::interval,
        TIMESTAMPTZ '2026-02-01 00:00:00Z' + (g || ' minutes')::interval,
        CASE WHEN g % 3 = 0 THEN NULL ELSE TIMESTAMPTZ '2026-01-02 00:00:00Z' END,
        v_tenant
    FROM generate_series(1, 10000) AS g
    ON CONFLICT ("Id") DO NOTHING;

    -- 6. Seed 20,000 AuditLogs
    INSERT INTO "AuditLogs" ("Id","UserId","UserEmail","Action","EntityName","EntityId","OccurredAt","TenantId")
    SELECT
        md5('bench-audit-' || g)::uuid,
        v_student,
        'student@vinaexam.vn',
        CASE (g % 5) WHEN 0 THEN 'Login' WHEN 1 THEN 'ExamSubmitted' WHEN 2 THEN 'InvoicePaid' WHEN 3 THEN 'UserCreated' ELSE 'ManualGrade' END,
        'ExamAttempt',
        g::text,
        TIMESTAMPTZ '2026-01-01 00:00:00Z' + (g || ' minutes')::interval,
        v_tenant
    FROM generate_series(1, 20000) AS g
    ON CONFLICT ("Id") DO NOTHING;

    -- 7. Seed 15,000 LedgerEntries
    INSERT INTO "LedgerEntries" ("Id","InvoiceId","Type","Amount","SignedAmount","IdempotencyKey","OccurredAt","TenantId")
    SELECT
        md5('bench-ledger-' || g)::uuid,
        v_invoice,
        CASE (g % 10) WHEN 0 THEN 'Refund' WHEN 1 THEN 'Discount' WHEN 2 THEN 'Charge' ELSE 'Payment' END,
        500000,
        CASE (g % 10) WHEN 0 THEN 500000 WHEN 2 THEN 500000 ELSE -500000 END,
        'BENCH-LEDGER-' || g,
        TIMESTAMPTZ '2025-07-01 00:00:00Z' + (g || ' hours')::interval,
        v_tenant
    FROM generate_series(1, 15000) AS g
    ON CONFLICT ("Id") DO NOTHING;
END $$;

VACUUM ANALYZE "Questions", "ExamAttempts", "AttemptAnswers", "OutboxMessages", "RefreshTokens", "AuditLogs", "LedgerEntries";

\echo '=== Q1: AttemptAnswers Manual Grading Queue (1% selectivity on 25k rows) ==='
EXPLAIN (ANALYZE, BUFFERS)
SELECT "Id", "AttemptId", "QuestionId", "EarnedPoints"
FROM "AttemptAnswers"
WHERE "TenantId" = '11111111-1111-1111-1111-111111111111'
  AND ("RequiresManualGrading" = true OR "ManuallyGradedAt" IS NOT NULL)
LIMIT 100;

\echo '=== Q2: OutboxMessages Global Pending Poll (0.5% pending on 10k rows) ==='
EXPLAIN (ANALYZE, BUFFERS)
SELECT "Id", "PayloadJson", "OccurredAt"
FROM "OutboxMessages"
WHERE "ProcessedAt" IS NULL
  AND "Type" = 'Email'
  AND "Attempts" < 5
ORDER BY "OccurredAt" ASC
LIMIT 20;

\echo '=== Q3: RefreshTokens Family Revocation Lookup (10k rows) ==='
EXPLAIN (ANALYZE, BUFFERS)
SELECT "Id", "TokenHash"
FROM "RefreshTokens"
WHERE "FamilyId" = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa'
  AND "RevokedAt" IS NULL;

\echo '=== Q4: ExamAttempts Student Recent Submitted (2.5k+ rows) ==='
EXPLAIN (ANALYZE, BUFFERS)
SELECT "Id", "ExamId", "Score", "SubmittedAt"
FROM "ExamAttempts"
WHERE "TenantId" = '11111111-1111-1111-1111-111111111111'
  AND "StudentId" = (SELECT "Id" FROM "Users" WHERE "TenantId" = '11111111-1111-1111-1111-111111111111' AND "Role" = 'Student' LIMIT 1)
  AND "Status" <> 'InProgress'
ORDER BY "SubmittedAt" DESC
LIMIT 10;

\echo '=== Q5: ExamAttempts Flagged Anti-Cheat Queue (1% flagged on 2.5k+ rows) ==='
EXPLAIN (ANALYZE, BUFFERS)
SELECT "Id", "ExamId", "SuspicionScore", "SuspiciousEventCount"
FROM "ExamAttempts"
WHERE "TenantId" = '11111111-1111-1111-1111-111111111111'
  AND ("FlaggedForReview" = true OR "SuspiciousEventCount" > 0)
ORDER BY "SuspicionScore" DESC
LIMIT 50;

\echo '=== Q6a: AuditLogs Filtered by Action - Deep OFFSET 3000 (20k rows) ==='
EXPLAIN (ANALYZE, BUFFERS)
SELECT "Id", "Action", "OccurredAt"
FROM "AuditLogs"
WHERE "TenantId" = '11111111-1111-1111-1111-111111111111'
  AND "Action" = 'Login'
ORDER BY "OccurredAt" DESC, "Id" DESC
OFFSET 3000 LIMIT 20;

\echo '=== Q6b: AuditLogs Filtered by Action - Keyset Pagination (20k rows) ==='
EXPLAIN (ANALYZE, BUFFERS)
SELECT "Id", "Action", "OccurredAt"
FROM "AuditLogs"
WHERE "TenantId" = '11111111-1111-1111-1111-111111111111'
  AND "Action" = 'Login'
  AND ("OccurredAt", "Id") < (TIMESTAMPTZ '2026-01-04 12:00:00Z', 'ffffffff-ffff-ffff-ffff-ffffffffffff'::uuid)
ORDER BY "OccurredAt" DESC, "Id" DESC
LIMIT 20;

\echo '=== Q7: LedgerEntries Monthly Revenue Aggregation (15k rows) ==='
EXPLAIN (ANALYZE, BUFFERS)
SELECT date_trunc('month', "OccurredAt" AT TIME ZONE 'UTC') AS month_utc, "Type", SUM("Amount")
FROM "LedgerEntries"
WHERE "TenantId" = '11111111-1111-1111-1111-111111111111'
  AND "Type" IN ('Payment', 'Refund')
  AND "OccurredAt" >= TIMESTAMPTZ '2026-01-01 00:00:00Z'
GROUP BY 1, 2
ORDER BY 1;

\echo '=== Q8: Questions Soft-Delete Trash Bin (1% deleted on 5k rows) ==='
EXPLAIN (ANALYZE, BUFFERS)
SELECT "Id", "Content", "DeletedAt"
FROM "Questions"
WHERE "TenantId" = '11111111-1111-1111-1111-111111111111'
  AND "IsDeleted" = true
ORDER BY "DeletedAt" DESC
LIMIT 50;
