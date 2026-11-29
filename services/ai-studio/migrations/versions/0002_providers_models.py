"""ai_providers, ai_models, provider_health_events (S12)

Revision ID: 0002_providers_models
Revises: 0001_initial
Create Date: 2026-11-29
"""
from __future__ import annotations

from alembic import op

revision = "0002_providers_models"
down_revision = "0001_initial"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.ai_providers (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            name varchar(100) NOT NULL UNIQUE,
            adapter varchar(50) NOT NULL,
            base_url varchar(500),
            enabled boolean NOT NULL DEFAULT true,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz
        )
        """
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.ai_models (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            provider_id uuid NOT NULL REFERENCES ai_studio.ai_providers(id) ON DELETE CASCADE,
            model_name varchar(200) NOT NULL,
            role varchar(20) NOT NULL DEFAULT 'primary',
            context_window integer NOT NULL DEFAULT 8192,
            max_output_tokens integer NOT NULL DEFAULT 4096,
            capabilities jsonb NOT NULL DEFAULT '{}',
            input_price_per_1m numeric(10,4) NOT NULL DEFAULT 0,
            output_price_per_1m numeric(10,4) NOT NULL DEFAULT 0,
            enabled boolean NOT NULL DEFAULT true,
            priority integer NOT NULL DEFAULT 0,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz,
            UNIQUE (provider_id, model_name)
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_ai_models_role ON ai_studio.ai_models (role, enabled, priority)"
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.provider_health_events (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            provider_id uuid NOT NULL REFERENCES ai_studio.ai_providers(id) ON DELETE CASCADE,
            model_name varchar(200),
            event_type varchar(50) NOT NULL,
            latency_ms integer,
            error_message text,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_provider_health ON ai_studio.provider_health_events (provider_id, created_at DESC)"
    )

    # Seed providers + models
    op.execute(
        """
        INSERT INTO ai_studio.ai_providers (name, adapter, base_url, enabled) VALUES
        ('openai', 'openai-compatible', 'https://api.openai.com/v1', true),
        ('anthropic', 'anthropic', NULL, true)
        ON CONFLICT (name) DO NOTHING
        """
    )
    op.execute(
        """
        INSERT INTO ai_studio.ai_models (provider_id, model_name, role, context_window, max_output_tokens, input_price_per_1m, output_price_per_1m, priority)
        SELECT p.id, m.model_name, m.role, m.context_window, m.max_output_tokens, m.in_price, m.out_price, m.prio
        FROM ai_studio.ai_providers p
        JOIN (VALUES
            ('openai', 'gpt-4o-mini', 'primary', 128000, 16384, 0.15, 0.60, 1),
            ('openai', 'gpt-4o', 'secondary', 128000, 16384, 2.50, 10.00, 2),
            ('anthropic', 'claude-haiku-4-5', 'fallback', 200000, 8192, 1.00, 5.00, 3)
        ) AS m(provider_name, model_name, role, context_window, max_output_tokens, in_price, out_price, prio)
          ON m.provider_name = p.name
        ON CONFLICT (provider_id, model_name) DO NOTHING
        """
    )


def downgrade() -> None:
    op.execute("DROP TABLE IF EXISTS ai_studio.provider_health_events")
    op.execute("DROP TABLE IF EXISTS ai_studio.ai_models")
    op.execute("DROP TABLE IF EXISTS ai_studio.ai_providers")
