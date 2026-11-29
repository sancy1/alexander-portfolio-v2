"""automation_schedules (S19) — recurring generation jobs"""
from __future__ import annotations

from alembic import op

revision = "0013_automation"
down_revision = "0012_blog_handoff"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.automation_schedules (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            user_id uuid NOT NULL,
            user_type varchar(20) NOT NULL DEFAULT 'user',
            name varchar(200) NOT NULL,
            prompt text NOT NULL,
            role varchar(20) NOT NULL DEFAULT 'primary',
            interval_seconds integer NOT NULL,
            enabled boolean NOT NULL DEFAULT true,
            last_run_at timestamptz,
            next_run_at timestamptz NOT NULL,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_automation_due ON ai_studio.automation_schedules (enabled, next_run_at)"
    )


def downgrade() -> None:
    op.execute("DROP TABLE IF EXISTS ai_studio.automation_schedules")
