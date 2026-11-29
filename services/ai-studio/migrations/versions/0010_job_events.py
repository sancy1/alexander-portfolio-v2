"""ai_job_events — persisted job lifecycle events for SSE replay (S16)"""
from __future__ import annotations

from alembic import op

revision = "0010_job_events"
down_revision = "0009_admin_models"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.ai_job_events (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            job_id uuid NOT NULL REFERENCES ai_studio.generation_jobs(id) ON DELETE CASCADE,
            seq bigint NOT NULL,
            event_type varchar(50) NOT NULL,
            data jsonb NOT NULL DEFAULT '{}',
            created_at timestamptz NOT NULL DEFAULT now(),
            UNIQUE (job_id, seq)
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_ai_job_events_job ON ai_studio.ai_job_events (job_id, seq)"
    )


def downgrade() -> None:
    op.execute("DROP TABLE IF EXISTS ai_studio.ai_job_events")
