"""ai_models.model_kwargs + groq provider seed (rotation prep)

Revision ID: 0004_model_kwargs_groq
Revises: 0003_byok
Create Date: 2026-11-29
"""
from __future__ import annotations

from alembic import op

revision = "0004_model_kwargs_groq"
down_revision = "0003_byok"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        "ALTER TABLE ai_studio.ai_models ADD COLUMN IF NOT EXISTS model_kwargs jsonb NOT NULL DEFAULT '{}'"
    )
    # Groq is OpenAI-compatible — one adapter covers it; users supply keys via BYOK
    op.execute(
        """
        INSERT INTO ai_studio.ai_providers (name, adapter, base_url, enabled) VALUES
        ('groq', 'openai-compatible', 'https://api.groq.com/openai/v1', true)
        ON CONFLICT (name) DO NOTHING
        """
    )


def downgrade() -> None:
    op.execute("DELETE FROM ai_studio.ai_providers WHERE name = 'groq'")
    op.execute("ALTER TABLE ai_studio.ai_models DROP COLUMN IF EXISTS model_kwargs")
