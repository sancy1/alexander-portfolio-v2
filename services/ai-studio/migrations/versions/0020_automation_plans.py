"""automation_plans + automation_runs (S39) — RRULE-driven recurring generation."""
from __future__ import annotations

from alembic import op

revision = "0020_automation_plans"
down_revision = "0019_generated_images"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.automation_plans (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            user_id uuid NOT NULL,
            user_type varchar(20) NOT NULL DEFAULT 'user',
            name varchar(200) NOT NULL,
            status varchar(20) NOT NULL DEFAULT 'active',
            rrule text NOT NULL,
            dtstart timestamptz NOT NULL,
            config jsonb NOT NULL DEFAULT '{}',
            publish_policy varchar(20) NOT NULL DEFAULT 'review',
            next_run_at timestamptz NOT NULL,
            last_run_at timestamptz,
            max_runs_per_day integer NOT NULL DEFAULT 10,
            consecutive_failures integer NOT NULL DEFAULT 0,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_automation_plans_due "
        "ON ai_studio.automation_plans (status, next_run_at)"
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_automation_plans_user "
        "ON ai_studio.automation_plans (user_id)"
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.automation_runs (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            plan_id uuid NOT NULL REFERENCES ai_studio.automation_plans(id) ON DELETE CASCADE,
            user_id uuid NOT NULL,
            status varchar(20) NOT NULL DEFAULT 'queued',
            job_id uuid,
            post_id uuid,
            scheduled_at timestamptz,
            attempt integer NOT NULL DEFAULT 1,
            error text,
            created_at timestamptz NOT NULL DEFAULT now(),
            finished_at timestamptz
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_automation_runs_plan "
        "ON ai_studio.automation_runs (plan_id, created_at DESC)"
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_automation_runs_job "
        "ON ai_studio.automation_runs (job_id)"
    )


def downgrade() -> None:
    op.execute("DROP TABLE IF EXISTS ai_studio.automation_runs")
    op.execute("DROP TABLE IF EXISTS ai_studio.automation_plans")
