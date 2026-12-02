"""Learning & intelligence schema: user profiles, query reformulations,
A/B tests, capability usage stats, related topics, suggested questions,
feedback signals, click patterns.

Revision ID: 0006_learning_intelligence
Revises: 0005_alert_rules
Create Date: 2026-12-02
"""

from __future__ import annotations

from alembic import op

revision = "0006_learning_intelligence"
down_revision = "0005_alert_rules"
branch_labels = None
depends_on = None


def upgrade() -> None:
    # ---- user profiles for personalization ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.user_profiles (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            subject text NOT NULL,
            interests jsonb NOT NULL DEFAULT '{}',
            search_history jsonb NOT NULL DEFAULT '[]',
            clicked_documents jsonb NOT NULL DEFAULT '[]',
            feedback_history jsonb NOT NULL DEFAULT '[]',
            preferred_topics text[] NOT NULL DEFAULT '{}',
            preferred_content_types text[] NOT NULL DEFAULT '{}',
            avg_rating numeric(3,2),
            total_searches integer NOT NULL DEFAULT 0,
            total_clicks integer NOT NULL DEFAULT 0,
            last_active timestamptz,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz NOT NULL DEFAULT now(),
            UNIQUE (tenant_id, subject)
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS user_profiles_tenant_idx "
        "ON ai_search.user_profiles (tenant_id, subject)"
    )

    # ---- query reformulation learning ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.query_reformulations (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            original_query text NOT NULL,
            resolved_query text NOT NULL,
            context_used text,
            success boolean NOT NULL DEFAULT false,
            click_through boolean NOT NULL DEFAULT false,
            feedback_rating smallint,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS query_reformulations_tenant_idx "
        "ON ai_search.query_reformulations (tenant_id, created_at DESC)"
    )

    # ---- A/B testing framework ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.ab_tests (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            tenant_id text NOT NULL DEFAULT 'default',
            name varchar(200) NOT NULL,
            description text,
            status varchar(20) NOT NULL DEFAULT 'draft'
                CHECK (status IN ('draft', 'running', 'paused', 'completed')),
            variant_a jsonb NOT NULL DEFAULT '{}',
            variant_b jsonb NOT NULL DEFAULT '{}',
            traffic_split numeric(3,2) NOT NULL DEFAULT 0.5,
            metric varchar(50) NOT NULL DEFAULT 'ctr',
            start_date timestamptz,
            end_date timestamptz,
            winner_variant varchar(10),
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ab_tests_tenant_idx ON ai_search.ab_tests (tenant_id, status)"
    )

    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.ab_test_assignments (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            test_id uuid NOT NULL REFERENCES ai_search.ab_tests(id) ON DELETE CASCADE,
            tenant_id text NOT NULL DEFAULT 'default',
            subject text NOT NULL,
            variant varchar(10) NOT NULL,
            assigned_at timestamptz NOT NULL DEFAULT now(),
            UNIQUE (test_id, subject)
        )
        """
    )

    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.ab_test_events (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            test_id uuid NOT NULL REFERENCES ai_search.ab_tests(id) ON DELETE CASCADE,
            tenant_id text NOT NULL DEFAULT 'default',
            subject text NOT NULL,
            variant varchar(10) NOT NULL,
            event_type varchar(50) NOT NULL,
            metric_value numeric,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ab_test_events_test_idx "
        "ON ai_search.ab_test_events (test_id, created_at DESC)"
    )

    # ---- capability usage statistics ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.capability_usage_stats (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            capability_id uuid NOT NULL,
            capability_name varchar(120) NOT NULL,
            total_invocations integer NOT NULL DEFAULT 0,
            successful_invocations integer NOT NULL DEFAULT 0,
            failed_invocations integer NOT NULL DEFAULT 0,
            avg_latency_ms numeric(10,2),
            success_rate numeric(5,4),
            last_used timestamptz,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz NOT NULL DEFAULT now(),
            UNIQUE (tenant_id, capability_id)
        )
        """
    )

    # ---- related topics / similar searches ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.related_topics (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            query text NOT NULL,
            related_query text NOT NULL,
            summary text,
            similarity_score numeric(5,4) NOT NULL DEFAULT 0,
            co_occurrence_count integer NOT NULL DEFAULT 1,
            last_seen timestamptz NOT NULL DEFAULT now(),
            created_at timestamptz NOT NULL DEFAULT now(),
            UNIQUE (tenant_id, query, related_query)
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS related_topics_query_idx "
        "ON ai_search.related_topics (tenant_id, query, similarity_score DESC)"
    )

    # ---- suggested questions (dynamic based on content) ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.suggested_questions (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            question text NOT NULL,
            category varchar(50),
            priority integer NOT NULL DEFAULT 0,
            source varchar(50) NOT NULL DEFAULT 'manual',
            enabled boolean NOT NULL DEFAULT true,
            click_count integer NOT NULL DEFAULT 0,
            last_clicked timestamptz,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS suggested_questions_tenant_idx "
        "ON ai_search.suggested_questions (tenant_id, enabled, priority DESC)"
    )

    # ---- feedback signals for learning ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.feedback_signals (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            subject text,
            conversation_id uuid,
            message_id bigint,
            signal_type varchar(30) NOT NULL,
            document_id bigint,
            query text,
            weight numeric(5,4) NOT NULL DEFAULT 1.0,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS feedback_signals_tenant_idx "
        "ON ai_search.feedback_signals (tenant_id, created_at DESC)"
    )

    # ---- click patterns for learning ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.click_patterns (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            subject text,
            query text NOT NULL,
            document_id bigint NOT NULL,
            rank integer NOT NULL,
            clicked boolean NOT NULL DEFAULT true,
            time_to_click_ms integer,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS click_patterns_query_idx "
        "ON ai_search.click_patterns (tenant_id, query, document_id)"
    )

    # ---- document co-occurrence for auto-synonyms ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.document_cooccurrence (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            term_a text NOT NULL,
            term_b text NOT NULL,
            co_occurrence_count integer NOT NULL DEFAULT 1,
            last_seen timestamptz NOT NULL DEFAULT now(),
            created_at timestamptz NOT NULL DEFAULT now(),
            UNIQUE (tenant_id, term_a, term_b)
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS document_cooccurrence_terms_idx "
        "ON ai_search.document_cooccurrence (tenant_id, term_a, term_b)"
    )


def downgrade() -> None:
    for table in (
        "document_cooccurrence",
        "click_patterns",
        "feedback_signals",
        "suggested_questions",
        "related_topics",
        "capability_usage_stats",
        "ab_test_events",
        "ab_test_assignments",
        "ab_tests",
        "query_reformulations",
        "user_profiles",
    ):
        op.execute(f"DROP TABLE IF EXISTS ai_search.{table} CASCADE")
