"""ai_models.visibility + generation_jobs.user_type (admin-managed models)

Revision ID: 0009_admin_models
Revises: 0008_ai_settings
Create Date: 2026-11-29
"""
from __future__ import annotations

from alembic import op

revision = "0009_admin_models"
down_revision = "0008_ai_settings"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        "ALTER TABLE ai_studio.ai_models ADD COLUMN IF NOT EXISTS visibility varchar(20) NOT NULL DEFAULT 'platform'"
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_ai_models_visibility ON ai_studio.ai_models (visibility, enabled)"
    )
    op.execute(
        "ALTER TABLE ai_studio.generation_jobs ADD COLUMN IF NOT EXISTS user_type varchar(20) NOT NULL DEFAULT 'user'"
    )


def downgrade() -> None:
    op.execute("ALTER TABLE ai_studio.generation_jobs DROP COLUMN IF EXISTS user_type")
    op.execute("ALTER TABLE ai_studio.ai_models DROP COLUMN IF EXISTS visibility")
