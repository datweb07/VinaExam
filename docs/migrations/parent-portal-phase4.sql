-- VinaExam Parent Portal Phase 4 — Parent–Teacher Messaging (Idempotent PostgreSQL Migration)
-- ADR-066: DB-backed two-way Parent–Teacher messaging with React Query polling ($0 architecture).

CREATE TABLE IF NOT EXISTS parent_teacher_threads (
    id uuid NOT NULL PRIMARY KEY,
    tenant_id uuid NOT NULL,
    parent_user_id uuid NOT NULL,
    student_id uuid NOT NULL,
    class_group_id uuid NULL,
    teacher_user_id uuid NOT NULL,
    subject varchar(200) NOT NULL,
    status integer NOT NULL DEFAULT 0,
    last_message_at timestamp with time zone NOT NULL,
    parent_unread_count integer NOT NULL DEFAULT 0,
    teacher_unread_count integer NOT NULL DEFAULT 0,
    created_at timestamp with time zone NOT NULL,
    created_by uuid NULL,
    updated_at timestamp with time zone NULL,
    updated_by uuid NULL,
    is_deleted boolean NOT NULL DEFAULT false,
    deleted_at timestamp with time zone NULL
);

CREATE INDEX IF NOT EXISTS ix_parent_teacher_threads_tenant_parent_last_msg
    ON parent_teacher_threads (tenant_id, parent_user_id, last_message_at DESC);

CREATE INDEX IF NOT EXISTS ix_parent_teacher_threads_tenant_teacher_last_msg
    ON parent_teacher_threads (tenant_id, teacher_user_id, last_message_at DESC);

CREATE INDEX IF NOT EXISTS ix_parent_teacher_threads_tenant_student
    ON parent_teacher_threads (tenant_id, student_id);

CREATE TABLE IF NOT EXISTS parent_teacher_messages (
    id uuid NOT NULL PRIMARY KEY,
    tenant_id uuid NOT NULL,
    thread_id uuid NOT NULL REFERENCES parent_teacher_threads (id) ON DELETE CASCADE,
    sender_user_id uuid NOT NULL,
    sender_role integer NOT NULL,
    body varchar(4000) NOT NULL,
    sent_at timestamp with time zone NOT NULL,
    created_at timestamp with time zone NOT NULL,
    created_by uuid NULL,
    updated_at timestamp with time zone NULL,
    updated_by uuid NULL
);

CREATE INDEX IF NOT EXISTS ix_parent_teacher_messages_tenant_thread_sent
    ON parent_teacher_messages (tenant_id, thread_id, sent_at ASC);
