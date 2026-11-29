"""prompts, prompt_versions, ai_job_artifacts, agent_sessions (S17)"""

from __future__ import annotations

from alembic import op

revision = "0011_prompts_context"
down_revision = "0010_job_events"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.prompts (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            name varchar(100) NOT NULL UNIQUE,
            description text,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.prompt_versions (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            prompt_id uuid NOT NULL REFERENCES ai_studio.prompts(id) ON DELETE CASCADE,
            version integer NOT NULL,
            template text NOT NULL,
            variables jsonb NOT NULL DEFAULT '[]',
            created_at timestamptz NOT NULL DEFAULT now(),
            UNIQUE (prompt_id, version)
        )
        """
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.ai_job_artifacts (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            job_id uuid NOT NULL REFERENCES ai_studio.generation_jobs(id) ON DELETE CASCADE,
            kind varchar(50) NOT NULL,
            data jsonb NOT NULL,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_ai_job_artifacts_job ON ai_studio.ai_job_artifacts (job_id, kind)"
    )
    op.execute(
        "ALTER TABLE ai_studio.generation_jobs ADD COLUMN IF NOT EXISTS context_post_ids jsonb NOT NULL DEFAULT '[]'"
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.agent_sessions (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            user_id uuid NOT NULL,
            job_id uuid,
            context_window_limit integer NOT NULL DEFAULT 0,
            context_window_used integer NOT NULL DEFAULT 0,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz
        )
        """
    )
    # Seed default prompt templates
    op.execute(
        """
        INSERT INTO ai_studio.prompts (name, description) VALUES
        ('outline', 'Article outline generation'),
        ('draft', 'Full article drafting'),
        ('seo', 'SEO metadata generation')
        ON CONFLICT (name) DO NOTHING
        """
    )
    op.execute(
        """
        INSERT INTO ai_studio.prompt_versions (prompt_id, version, template, variables)
        SELECT p.id, 1,
            'You are a blog outline generator. Given the brief below, produce a structured outline with H2/H3 headings, key points per section, and a suggested title.\n\nBrief: {{brief}}\n{{context}}',
            '["brief", "context"]'::jsonb
        FROM ai_studio.prompts p WHERE p.name = 'outline'
        ON CONFLICT DO NOTHING
        """
    )
    op.execute(
        """
        INSERT INTO ai_studio.prompt_versions (prompt_id, version, template, variables)
        SELECT p.id, 1,
            'You are a blog writer. Write a complete article following this outline.\n\nOutline:\n{{outline}}\n\nBrief: {{brief}}\n{{context}}',
            '["outline", "brief", "context"]'::jsonb
        FROM ai_studio.prompts p WHERE p.name = 'draft'
        ON CONFLICT DO NOTHING
        """
    )
    op.execute(
        """
        INSERT INTO ai_studio.prompt_versions (prompt_id, version, template, variables)
        SELECT p.id, 1,
            'Generate SEO metadata for this article: meta title (<=60 chars), meta description (<=155 chars), slug suggestion, and 3-5 tags.\n\nTitle: {{title}}\nContent excerpt: {{excerpt}}',
            '["title", "excerpt"]'::jsonb
        FROM ai_studio.prompts p WHERE p.name = 'seo'
        ON CONFLICT DO NOTHING
        """
    )


def downgrade() -> None:
    op.execute("ALTER TABLE ai_studio.generation_jobs DROP COLUMN IF EXISTS context_post_ids")
    op.execute("DROP TABLE IF EXISTS ai_studio.agent_sessions")
    op.execute("DROP TABLE IF EXISTS ai_studio.ai_job_artifacts")
    op.execute("DROP TABLE IF EXISTS ai_studio.prompt_versions")
    op.execute("DROP TABLE IF EXISTS ai_studio.prompts")
