"""voice_sessions (S40) — voice-to-post transcription staging."""
from __future__ import annotations

from alembic import op

revision = "0021_voice_sessions"
down_revision = "0020_automation_plans"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.voice_sessions (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            user_id uuid NOT NULL,
            status varchar(20) NOT NULL DEFAULT 'ready',
            filename varchar(300) NOT NULL,
            mime varchar(100) NOT NULL,
            size_bytes integer NOT NULL,
            duration_seconds integer,
            language varchar(20),
            transcript text,
            structured_html text,
            confidence numeric(4,3),
            provider varchar(50) NOT NULL,
            model varchar(100) NOT NULL,
            cost_usd numeric(10,6) NOT NULL DEFAULT 0,
            job_id uuid,
            post_id uuid,
            expires_at timestamptz NOT NULL,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_voice_sessions_user "
        "ON ai_studio.voice_sessions (user_id, created_at DESC)"
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_voice_sessions_expires "
        "ON ai_studio.voice_sessions (expires_at)"
    )


def downgrade() -> None:
    op.execute("DROP TABLE IF EXISTS ai_studio.voice_sessions")
