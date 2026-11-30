"""Phase 3-5 completion schema: tenants, integrations, capability versions and
permissions, tool executions, eval cases/runs, search results/clicks, answer
cache, ranking rules, agent skills, handoffs, conversation state, document
language, capability scope/kind/health, governance flags.

Revision ID: 0004_enterprise_features
Revises: 0003_platform_features
Create Date: 2026-11-30
"""

from __future__ import annotations

from alembic import op

revision = "0004_enterprise_features"
down_revision = "0003_platform_features"
branch_labels = None
depends_on = None


def upgrade() -> None:
    # ---- tenancy & integrations (blueprint 7.3 data model) ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.tenants (
            id text PRIMARY KEY,
            name text NOT NULL,
            settings jsonb NOT NULL DEFAULT '{}',
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "INSERT INTO ai_search.tenants (id, name) VALUES ('default', 'Default') ON CONFLICT DO NOTHING"
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.integrations (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            tenant_id text NOT NULL DEFAULT 'default',
            name text NOT NULL,
            kind varchar(30) NOT NULL DEFAULT 'api',
            base_url text,
            status varchar(20) NOT NULL DEFAULT 'active'
                CHECK (status IN ('active', 'disabled', 'error')),
            config jsonb NOT NULL DEFAULT '{}',
            created_by text,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz
        )
        """
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.integration_services (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            integration_id uuid NOT NULL REFERENCES ai_search.integrations(id) ON DELETE CASCADE,
            tenant_id text NOT NULL DEFAULT 'default',
            name text NOT NULL,
            base_url text NOT NULL,
            status varchar(20) NOT NULL DEFAULT 'active',
            last_health_check timestamptz,
            health_status varchar(20) NOT NULL DEFAULT 'unknown',
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.api_specifications (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            service_id uuid NOT NULL REFERENCES ai_search.integration_services(id) ON DELETE CASCADE,
            tenant_id text NOT NULL DEFAULT 'default',
            spec jsonb NOT NULL,
            version integer NOT NULL DEFAULT 1,
            fetched_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )

    # ---- capability lifecycle completion ----
    # Widen status check to the full blueprint lifecycle.
    op.execute(
        "ALTER TABLE ai_search.capabilities DROP CONSTRAINT IF EXISTS capabilities_status_check"
    )
    op.execute(
        "ALTER TABLE ai_search.capabilities ADD CONSTRAINT capabilities_status_check "
        "CHECK (status IN ('proposed','pending_review','approved','active','deprecated','disabled','draft'))"
    )
    op.execute("ALTER TABLE ai_search.capabilities ADD COLUMN IF NOT EXISTS scope text")
    op.execute(
        "ALTER TABLE ai_search.capabilities ADD COLUMN IF NOT EXISTS kind varchar(20) NOT NULL DEFAULT 'read'"
    )
    op.execute("ALTER TABLE ai_search.capabilities ADD COLUMN IF NOT EXISTS when_not_to_use text")
    op.execute(
        "ALTER TABLE ai_search.capabilities ADD COLUMN IF NOT EXISTS health_status varchar(20) NOT NULL DEFAULT 'unknown'"
    )
    op.execute(
        "ALTER TABLE ai_search.capabilities ADD COLUMN IF NOT EXISTS last_health_check timestamptz"
    )
    op.execute(
        "ALTER TABLE ai_search.capabilities ADD COLUMN IF NOT EXISTS shadow_mode boolean NOT NULL DEFAULT false"
    )
    op.execute("ALTER TABLE ai_search.capabilities ADD COLUMN IF NOT EXISTS integration_id uuid")

    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.capability_versions (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            capability_id uuid NOT NULL REFERENCES ai_search.capabilities(id) ON DELETE CASCADE,
            tenant_id text NOT NULL DEFAULT 'default',
            version integer NOT NULL,
            definition jsonb NOT NULL,
            status varchar(20) NOT NULL DEFAULT 'active',
            created_at timestamptz NOT NULL DEFAULT now(),
            UNIQUE (capability_id, version)
        )
        """
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.capability_permissions (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            capability_id uuid NOT NULL REFERENCES ai_search.capabilities(id) ON DELETE CASCADE,
            tenant_id text NOT NULL DEFAULT 'default',
            scope text NOT NULL,
            effect varchar(10) NOT NULL DEFAULT 'allow'
                CHECK (effect IN ('allow', 'deny')),
            UNIQUE (capability_id, scope)
        )
        """
    )

    # ---- execution records ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.tool_executions (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            capability_id uuid,
            capability_name varchar(120),
            actor text NOT NULL,
            params_summary jsonb NOT NULL DEFAULT '{}',
            status varchar(20) NOT NULL,
            latency_ms integer,
            http_status integer,
            idempotency_key text,
            error text,
            dry_run boolean NOT NULL DEFAULT false,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS tool_executions_created_idx "
        "ON ai_search.tool_executions (created_at DESC)"
    )
    op.execute("ALTER TABLE ai_search.pending_actions ADD COLUMN IF NOT EXISTS preview jsonb")

    # ---- evaluation ----
    op.execute(
        "ALTER TABLE ai_search.eval_questions ADD COLUMN IF NOT EXISTS kind varchar(20) NOT NULL DEFAULT 'standard'"
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.eval_runs (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            triggered_by text NOT NULL DEFAULT 'manual',
            total integer NOT NULL DEFAULT 0,
            hits integer NOT NULL DEFAULT 0,
            hit_rate numeric(5,4),
            groundedness numeric(5,4),
            citation_accuracy numeric(5,4),
            details jsonb NOT NULL DEFAULT '[]',
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )

    # ---- search analytics depth ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.search_results (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            query_id bigint,
            query text NOT NULL,
            document_id bigint,
            rank integer NOT NULL,
            score numeric(10,6),
            clicked boolean NOT NULL DEFAULT false,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS search_results_query_idx "
        "ON ai_search.search_results (tenant_id, query)"
    )

    # ---- answer cache (permission-safe, feature 4.8) ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.answer_cache (
            cache_key text PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            visibility text NOT NULL DEFAULT 'public',
            answer text NOT NULL,
            sources jsonb NOT NULL DEFAULT '[]',
            model_name varchar(200),
            created_at timestamptz NOT NULL DEFAULT now(),
            expires_at timestamptz NOT NULL
        )
        """
    )

    # ---- ranking rules (feature 3.9 boost/bury) ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.ranking_rules (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            kind varchar(10) NOT NULL CHECK (kind IN ('boost', 'bury')),
            match_field varchar(30) NOT NULL DEFAULT 'title',
            match_pattern text NOT NULL,
            weight numeric(6,3) NOT NULL DEFAULT 1.0,
            enabled boolean NOT NULL DEFAULT true,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )

    # ---- agent skills (feature 6.7) ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.agent_skills (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            name varchar(120) NOT NULL,
            description text NOT NULL DEFAULT '',
            content text NOT NULL,
            enabled boolean NOT NULL DEFAULT true,
            created_at timestamptz NOT NULL DEFAULT now(),
            UNIQUE (tenant_id, name)
        )
        """
    )

    # ---- human handoff (feature 9.6) ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.handoffs (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            tenant_id text NOT NULL DEFAULT 'default',
            subject text NOT NULL,
            conversation_id uuid,
            summary text NOT NULL,
            status varchar(20) NOT NULL DEFAULT 'open'
                CHECK (status IN ('open', 'claimed', 'resolved', 'cancelled')),
            created_at timestamptz NOT NULL DEFAULT now(),
            resolved_at timestamptz
        )
        """
    )

    # ---- signed event receiver support (feature 5.5/7.5) ----
    op.execute("ALTER TABLE ai_search.integration_events ADD COLUMN IF NOT EXISTS event_id text")
    op.execute(
        "ALTER TABLE ai_search.integration_events ADD COLUMN IF NOT EXISTS processed_at timestamptz"
    )
    op.execute(
        "CREATE UNIQUE INDEX IF NOT EXISTS integration_events_event_id_idx "
        "ON ai_search.integration_events (tenant_id, event_id) WHERE event_id IS NOT NULL"
    )

    # ---- conversation state (feature 5.1) ----
    op.execute(
        "ALTER TABLE ai_search.conversations ADD COLUMN IF NOT EXISTS state jsonb NOT NULL DEFAULT '{}'"
    )
    op.execute(
        "ALTER TABLE ai_search.conversations ADD COLUMN IF NOT EXISTS shared_token varchar(64)"
    )

    # ---- document language & governance (features 1.4, 1.8, 1.11) ----
    op.execute(
        "ALTER TABLE ai_search.documents ADD COLUMN IF NOT EXISTS language varchar(10) NOT NULL DEFAULT 'en'"
    )
    op.execute(
        "ALTER TABLE ai_search.documents ADD COLUMN IF NOT EXISTS governance_flags text[] NOT NULL DEFAULT '{}'"
    )
    op.execute("ALTER TABLE ai_search.documents ADD COLUMN IF NOT EXISTS published_at timestamptz")
    op.execute(
        "ALTER TABLE ai_search.documents ADD COLUMN IF NOT EXISTS index_version integer NOT NULL DEFAULT 1"
    )

    # ---- content governance rules (feature 1.8) ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.governance_rules (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            rule_type varchar(20) NOT NULL CHECK (rule_type IN ('include', 'exclude')),
            field varchar(30) NOT NULL DEFAULT 'url',
            pattern text NOT NULL,
            enabled boolean NOT NULL DEFAULT true,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )

    # ---- config versioning (feature 12.2) ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.config_versions (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            key varchar(100) NOT NULL,
            value jsonb NOT NULL,
            version integer NOT NULL,
            created_by text,
            created_at timestamptz NOT NULL DEFAULT now(),
            UNIQUE (tenant_id, key, version)
        )
        """
    )

    # ---- alerts (feature 11.5) ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.alerts (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            kind varchar(40) NOT NULL,
            severity varchar(10) NOT NULL DEFAULT 'warning'
                CHECK (severity IN ('info', 'warning', 'critical')),
            message text NOT NULL,
            metric_value numeric,
            threshold numeric,
            acknowledged boolean NOT NULL DEFAULT false,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )


def downgrade() -> None:
    for table in (
        "alerts",
        "config_versions",
        "governance_rules",
        "agent_skills",
        "ranking_rules",
        "answer_cache",
        "search_results",
        "eval_runs",
        "tool_executions",
        "capability_permissions",
        "capability_versions",
        "api_specifications",
        "integration_services",
        "integrations",
        "tenants",
    ):
        op.execute(f"DROP TABLE IF EXISTS ai_search.{table} CASCADE")
    op.execute("ALTER TABLE ai_search.documents DROP COLUMN IF EXISTS index_version")
    op.execute("ALTER TABLE ai_search.documents DROP COLUMN IF EXISTS published_at")
    op.execute("ALTER TABLE ai_search.documents DROP COLUMN IF EXISTS governance_flags")
    op.execute("ALTER TABLE ai_search.documents DROP COLUMN IF EXISTS language")
    op.execute("ALTER TABLE ai_search.conversations DROP COLUMN IF EXISTS shared_token")
    op.execute("ALTER TABLE ai_search.conversations DROP COLUMN IF EXISTS state")
    op.execute("ALTER TABLE ai_search.eval_questions DROP COLUMN IF EXISTS kind")
    op.execute("ALTER TABLE ai_search.pending_actions DROP COLUMN IF EXISTS preview")
    for col in (
        "shadow_mode",
        "integration_id",
        "health_status",
        "last_health_check",
        "when_not_to_use",
        "kind",
        "scope",
    ):
        op.execute(f"ALTER TABLE ai_search.capabilities DROP COLUMN IF EXISTS {col}")
