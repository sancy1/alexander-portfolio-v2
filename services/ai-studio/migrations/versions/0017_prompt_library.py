"""prompt library extensions + favourites/ratings (S34)"""
from __future__ import annotations

from alembic import op

revision = "0017_prompt_library"
down_revision = "0016_generation_sources"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        """
        ALTER TABLE ai_studio.prompts
            ADD COLUMN IF NOT EXISTS owner_id uuid,
            ADD COLUMN IF NOT EXISTS visibility varchar(20) NOT NULL DEFAULT 'platform',
            ADD COLUMN IF NOT EXISTS category varchar(50),
            ADD COLUMN IF NOT EXISTS tags jsonb NOT NULL DEFAULT '[]',
            ADD COLUMN IF NOT EXISTS examples jsonb NOT NULL DEFAULT '[]',
            ADD COLUMN IF NOT EXISTS rating numeric(3,2) NOT NULL DEFAULT 0,
            ADD COLUMN IF NOT EXISTS rating_count integer NOT NULL DEFAULT 0,
            ADD COLUMN IF NOT EXISTS uses_count integer NOT NULL DEFAULT 0,
            ADD COLUMN IF NOT EXISTS safety_status varchar(20) NOT NULL DEFAULT 'approved',
            ADD COLUMN IF NOT EXISTS created_by varchar(20) NOT NULL DEFAULT 'platform',
            ADD COLUMN IF NOT EXISTS updated_at timestamptz
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_prompts_visibility ON ai_studio.prompts (visibility, safety_status)"
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_prompts_owner ON ai_studio.prompts (owner_id)"
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.prompt_favourites (
            user_id uuid NOT NULL,
            prompt_id uuid NOT NULL REFERENCES ai_studio.prompts(id) ON DELETE CASCADE,
            created_at timestamptz NOT NULL DEFAULT now(),
            PRIMARY KEY (user_id, prompt_id)
        )
        """
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.prompt_ratings (
            user_id uuid NOT NULL,
            prompt_id uuid NOT NULL REFERENCES ai_studio.prompts(id) ON DELETE CASCADE,
            rating smallint NOT NULL CHECK (rating BETWEEN 1 AND 5),
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz NOT NULL DEFAULT now(),
            PRIMARY KEY (user_id, prompt_id)
        )
        """
    )


def downgrade() -> None:
    op.execute("DROP TABLE IF EXISTS ai_studio.prompt_ratings")
    op.execute("DROP TABLE IF EXISTS ai_studio.prompt_favourites")
    op.execute("DROP INDEX IF EXISTS ai_studio.ix_prompts_owner")
    op.execute("DROP INDEX IF EXISTS ai_studio.ix_prompts_visibility")
    op.execute(
        """
        ALTER TABLE ai_studio.prompts
            DROP COLUMN IF EXISTS owner_id,
            DROP COLUMN IF EXISTS visibility,
            DROP COLUMN IF EXISTS category,
            DROP COLUMN IF EXISTS tags,
            DROP COLUMN IF EXISTS examples,
            DROP COLUMN IF EXISTS rating,
            DROP COLUMN IF EXISTS rating_count,
            DROP COLUMN IF EXISTS uses_count,
            DROP COLUMN IF EXISTS safety_status,
            DROP COLUMN IF EXISTS created_by,
            DROP COLUMN IF EXISTS updated_at
        """
    )
