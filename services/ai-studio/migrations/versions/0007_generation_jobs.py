"""generation_jobs (S15)"""
from __future__ import annotations

from alembic import op

revision = "0007_generation_jobs"
down_revision = "0006_usage_ledger"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.generation_jobs (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            user_id uuid NOT NULL,
            status varchar(20) NOT NULL DEFAULT 'queued',
            prompt text NOT NULL,
            role varchar(20) NOT NULL DEFAULT 'primary',
            max_tokens integer,
            temperature numeric(3,2) NOT NULL DEFAULT 0.7,
            result_text text,
            error_code varchar(50),
            error_message text,
            provider varchar(100),
            model varchar(200),
            prompt_tokens integer NOT NULL DEFAULT 0,
            completion_tokens integer NOT NULL DEFAULT 0,
            attempts integer NOT NULL DEFAULT 0,
            max_attempts integer NOT NULL DEFAULT 3,
            correlation_id uuid,
            created_at timestamptz NOT NULL DEFAULT now(),
            started_at timestamptz,
            finished_at timestamptz,
            updated_at timestamptz
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_generation_jobs_status ON ai_studio.generation_jobs (status, created_at)"
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_generation_jobs_user ON ai_studio.generation_jobs (user_id, created_at DESC)"
    )


def downgrade() -> None:
    op.execute("DROP TABLE IF EXISTS ai_studio.generation_jobs")
