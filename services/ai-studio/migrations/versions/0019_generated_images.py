"""generated_images — AI image generation/import staging (S37).

Revision ID: 0019_generated_images
Revises: 0018_scoring_settings
"""

from __future__ import annotations

import sqlalchemy as sa
from alembic import op
from sqlalchemy.dialects import postgresql

revision = "0019_generated_images"
down_revision = "0018_scoring_settings"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.create_table(
        "generated_images",
        sa.Column("id", postgresql.UUID(as_uuid=True), primary_key=True),
        sa.Column("user_id", postgresql.UUID(as_uuid=True), nullable=False),
        sa.Column("job_id", postgresql.UUID(as_uuid=True), nullable=True),
        sa.Column("prompt", sa.Text(), nullable=False),
        sa.Column("provider", sa.String(50), nullable=False),
        sa.Column("model", sa.String(100), nullable=False),
        sa.Column("status", sa.String(20), nullable=False, server_default="ready"),
        sa.Column("mime", sa.String(50), nullable=False, server_default="image/png"),
        sa.Column("image_data", sa.LargeBinary(), nullable=True),
        sa.Column("source_url", sa.String(2048), nullable=True),
        sa.Column("width", sa.Integer(), nullable=True),
        sa.Column("height", sa.Integer(), nullable=True),
        sa.Column("cost_usd", sa.Numeric(10, 6), nullable=False, server_default="0"),
        sa.Column("error", sa.Text(), nullable=True),
        sa.Column("attached_media_id", postgresql.UUID(as_uuid=True), nullable=True),
        sa.Column("attached_post_id", postgresql.UUID(as_uuid=True), nullable=True),
        sa.Column(
            "created_at", sa.DateTime(timezone=True), server_default=sa.func.now(), nullable=False
        ),
        sa.Column(
            "updated_at", sa.DateTime(timezone=True), server_default=sa.func.now(), nullable=False
        ),
        sa.CheckConstraint(
            "status IN ('pending','ready','attached','failed')", name="ck_generated_images_status"
        ),
        schema="ai_studio",
    )
    op.create_index("ix_generated_images_user", "generated_images", ["user_id"], schema="ai_studio")
    op.create_index("ix_generated_images_job", "generated_images", ["job_id"], schema="ai_studio")
    op.create_index(
        "ix_generated_images_status", "generated_images", ["status"], schema="ai_studio"
    )

    # S37: per-job image strategy (ask | library | generate) + optional prompt.
    op.execute(
        "ALTER TABLE ai_studio.generation_jobs ADD COLUMN IF NOT EXISTS image_mode varchar(20)"
    )
    op.execute("ALTER TABLE ai_studio.generation_jobs ADD COLUMN IF NOT EXISTS image_prompt text")


def downgrade() -> None:
    op.execute("ALTER TABLE ai_studio.generation_jobs DROP COLUMN IF EXISTS image_prompt")
    op.execute("ALTER TABLE ai_studio.generation_jobs DROP COLUMN IF EXISTS image_mode")
    op.drop_table("generated_images", schema="ai_studio")
