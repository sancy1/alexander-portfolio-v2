"""usage_ledger + free_usage_balances (S14)

Revision ID: 0006_usage_ledger
Revises: 0005_custom_providers
Create Date: 2026-11-29
"""
from __future__ import annotations

from alembic import op

revision = "0006_usage_ledger"
down_revision = "0005_custom_providers"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.usage_ledger (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            user_id uuid NOT NULL,
            job_id uuid,
            provider varchar(100) NOT NULL,
            model varchar(200) NOT NULL,
            prompt_tokens integer NOT NULL DEFAULT 0,
            completion_tokens integer NOT NULL DEFAULT 0,
            total_tokens integer NOT NULL DEFAULT 0,
            cost_usd numeric(12,6) NOT NULL DEFAULT 0,
            source varchar(20) NOT NULL DEFAULT 'platform',
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_usage_ledger_user_time ON ai_studio.usage_ledger (user_id, created_at DESC)"
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.free_usage_balances (
            user_id uuid PRIMARY KEY,
            daily_tokens_used bigint NOT NULL DEFAULT 0,
            monthly_tokens_used bigint NOT NULL DEFAULT 0,
            daily_jobs_used integer NOT NULL DEFAULT 0,
            daily_period date NOT NULL DEFAULT CURRENT_DATE,
            monthly_period date NOT NULL DEFAULT date_trunc('month', CURRENT_DATE)::date,
            updated_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )


def downgrade() -> None:
    op.execute("DROP TABLE IF EXISTS ai_studio.free_usage_balances")
    op.execute("DROP TABLE IF EXISTS ai_studio.usage_ledger")
