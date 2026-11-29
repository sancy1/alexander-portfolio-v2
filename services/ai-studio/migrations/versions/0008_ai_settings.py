"""ai_settings key-value table (admin toggles, e.g. platform_models_enabled)"""
from __future__ import annotations

from alembic import op

revision = "0008_ai_settings"
down_revision = "0007_generation_jobs"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.ai_settings (
            key varchar(100) PRIMARY KEY,
            value jsonb NOT NULL,
            updated_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        """
        INSERT INTO ai_studio.ai_settings (key, value) VALUES
        ('platform_models_enabled', 'true'::jsonb)
        ON CONFLICT (key) DO NOTHING
        """
    )


def downgrade() -> None:
    op.execute("DROP TABLE IF EXISTS ai_studio.ai_settings")
