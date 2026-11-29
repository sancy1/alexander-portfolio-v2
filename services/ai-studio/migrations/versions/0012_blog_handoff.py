"""generation_jobs: title + blog handoff columns (S18)"""
from __future__ import annotations

from alembic import op

revision = "0012_blog_handoff"
down_revision = "0011_prompts_context"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        "ALTER TABLE ai_studio.generation_jobs ADD COLUMN IF NOT EXISTS title varchar(300)"
    )
    op.execute(
        "ALTER TABLE ai_studio.generation_jobs ADD COLUMN IF NOT EXISTS blog_post_id uuid"
    )
    op.execute(
        "ALTER TABLE ai_studio.generation_jobs ADD COLUMN IF NOT EXISTS blog_status varchar(30)"
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_generation_jobs_handoff ON ai_studio.generation_jobs (status, blog_post_id)"
    )


def downgrade() -> None:
    op.execute("ALTER TABLE ai_studio.generation_jobs DROP COLUMN IF EXISTS blog_status")
    op.execute("ALTER TABLE ai_studio.generation_jobs DROP COLUMN IF EXISTS blog_post_id")
    op.execute("ALTER TABLE ai_studio.generation_jobs DROP COLUMN IF EXISTS title")
