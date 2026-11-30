"""Alert rules + fired alert events for analytics alerting (feature 8.7/11.5).

The 0004 migration created the `alerts` notification log; this adds the
configurable rule definitions and the fired-event history the analytics
engine evaluates against.

Revision ID: 0005_alert_rules
Revises: 0004_enterprise_features
Create Date: 2026-11-30
"""

from __future__ import annotations

from alembic import op

revision = "0005_alert_rules"
down_revision = "0004_enterprise_features"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.alert_rules (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            tenant_id text NOT NULL DEFAULT 'default',
            metric varchar(40) NOT NULL,
            comparator varchar(4) NOT NULL CHECK (comparator IN ('lt', 'gt', 'eq')),
            threshold numeric NOT NULL,
            window_days integer NOT NULL DEFAULT 30,
            enabled boolean NOT NULL DEFAULT true,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.alert_events (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            rule_id uuid REFERENCES ai_search.alert_rules(id) ON DELETE SET NULL,
            metric varchar(40) NOT NULL,
            value numeric,
            threshold numeric,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS alert_events_created_idx "
        "ON ai_search.alert_events (tenant_id, created_at DESC)"
    )


def downgrade() -> None:
    op.execute("DROP TABLE IF EXISTS ai_search.alert_events")
    op.execute("DROP TABLE IF EXISTS ai_search.alert_rules")
