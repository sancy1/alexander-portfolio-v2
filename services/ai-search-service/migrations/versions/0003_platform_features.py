"""Phase 2-4 schema: synonyms, curated answers, feedback, capabilities,
pending actions, audit logs, idempotency keys, usage/budgets, preferences,
integration events, eval questions.

Revision ID: 0003_platform_features
Revises: 0002_conversation_titles
Create Date: 2026-11-30
"""

from __future__ import annotations

from alembic import op

revision = "0003_platform_features"
down_revision = "0002_conversation_titles"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute("CREATE EXTENSION IF NOT EXISTS pg_trgm")

    # Rolling conversation summaries (feature 5.3).
    op.execute("ALTER TABLE ai_search.conversations ADD COLUMN IF NOT EXISTS summary text")

    # Trigram indexes for typo-tolerant search (feature 2.1).
    op.execute(
        "CREATE INDEX IF NOT EXISTS documents_title_trgm "
        "ON ai_search.documents USING gin (title gin_trgm_ops)"
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS chunks_content_trgm "
        "ON ai_search.chunks USING gin (content gin_trgm_ops)"
    )

    # ---- query understanding ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.query_synonyms (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            term text NOT NULL,
            expansion text[] NOT NULL DEFAULT '{}',
            enabled boolean NOT NULL DEFAULT true,
            created_at timestamptz NOT NULL DEFAULT now(),
            UNIQUE (tenant_id, term)
        )
        """
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.curated_answers (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            pattern text NOT NULL,
            match_type varchar(20) NOT NULL DEFAULT 'contains',
            answer text NOT NULL,
            sources jsonb NOT NULL DEFAULT '[]',
            priority integer NOT NULL DEFAULT 0,
            enabled boolean NOT NULL DEFAULT true,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz
        )
        """
    )

    # ---- feedback / eval ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.feedback (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            conversation_id uuid REFERENCES ai_search.conversations(id) ON DELETE SET NULL,
            message_id bigint,
            subject text,
            rating smallint NOT NULL CHECK (rating BETWEEN 1 AND 5),
            reason text,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.eval_questions (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            question text NOT NULL,
            expected_url text,
            expected_title text,
            enabled boolean NOT NULL DEFAULT true,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )

    # ---- capability registry (Phase 3) ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.capabilities (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            tenant_id text NOT NULL DEFAULT 'default',
            name varchar(120) NOT NULL,
            description text NOT NULL DEFAULT '',
            version integer NOT NULL DEFAULT 1,
            method varchar(10) NOT NULL DEFAULT 'GET',
            url_template text NOT NULL,
            auth_type varchar(30) NOT NULL DEFAULT 'none',
            input_schema jsonb NOT NULL DEFAULT '{}',
            output_schema jsonb NOT NULL DEFAULT '{}',
            status varchar(20) NOT NULL DEFAULT 'draft'
                CHECK (status IN ('draft', 'approved', 'disabled')),
            requires_confirmation boolean NOT NULL DEFAULT false,
            timeout_ms integer NOT NULL DEFAULT 10000,
            max_retries integer NOT NULL DEFAULT 1,
            created_by text,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz,
            UNIQUE (tenant_id, name, version)
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS capabilities_status_idx "
        "ON ai_search.capabilities (tenant_id, status)"
    )

    # ---- execution gateway ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.pending_actions (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            tenant_id text NOT NULL DEFAULT 'default',
            capability_id uuid NOT NULL REFERENCES ai_search.capabilities(id) ON DELETE CASCADE,
            subject text NOT NULL,
            conversation_id uuid,
            params jsonb NOT NULL DEFAULT '{}',
            status varchar(20) NOT NULL DEFAULT 'pending'
                CHECK (status IN ('pending', 'confirmed', 'rejected', 'expired', 'executed', 'failed')),
            expires_at timestamptz NOT NULL,
            result jsonb,
            error text,
            created_at timestamptz NOT NULL DEFAULT now(),
            resolved_at timestamptz
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS pending_actions_subject_idx "
        "ON ai_search.pending_actions (tenant_id, subject, status)"
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.audit_logs (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            actor text NOT NULL,
            action varchar(60) NOT NULL,
            capability_id uuid,
            detail jsonb NOT NULL DEFAULT '{}',
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS audit_logs_created_idx "
        "ON ai_search.audit_logs (created_at DESC)"
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.idempotency_keys (
            key text PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            response jsonb NOT NULL,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.integration_events (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            capability_id uuid REFERENCES ai_search.capabilities(id) ON DELETE SET NULL,
            event_type varchar(60) NOT NULL,
            payload jsonb NOT NULL DEFAULT '{}',
            signature varchar(200),
            processed boolean NOT NULL DEFAULT false,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )

    # ---- usage / budgets ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.usage_events (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            subject text,
            kind varchar(20) NOT NULL,
            model_name varchar(200),
            provider_name varchar(100),
            prompt_tokens integer NOT NULL DEFAULT 0,
            completion_tokens integer NOT NULL DEFAULT 0,
            estimated_cost_usd numeric(12,6) NOT NULL DEFAULT 0,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS usage_events_created_idx "
        "ON ai_search.usage_events (created_at DESC)"
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.user_preferences (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            subject text NOT NULL,
            prefs jsonb NOT NULL DEFAULT '{}',
            updated_at timestamptz NOT NULL DEFAULT now(),
            UNIQUE (tenant_id, subject)
        )
        """
    )


def downgrade() -> None:
    for table in (
        "user_preferences",
        "usage_events",
        "integration_events",
        "idempotency_keys",
        "audit_logs",
        "pending_actions",
        "capabilities",
        "eval_questions",
        "feedback",
        "curated_answers",
        "query_synonyms",
    ):
        op.execute(f"DROP TABLE IF EXISTS ai_search.{table} CASCADE")
    op.execute("DROP INDEX IF EXISTS ai_search.chunks_content_trgm")
    op.execute("DROP INDEX IF EXISTS ai_search.documents_title_trgm")
