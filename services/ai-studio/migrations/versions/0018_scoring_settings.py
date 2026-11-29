"""content_scores + user_ai_settings + generation_rules + user_style_profiles (S35)"""
from __future__ import annotations

from alembic import op

revision = "0018_scoring_settings"
down_revision = "0017_prompt_library"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.content_scores (
            id             bigserial PRIMARY KEY,
            job_id         uuid REFERENCES ai_studio.generation_jobs(id) ON DELETE SET NULL,
            post_id        uuid,
            user_id        uuid NOT NULL,
            overall        smallint NOT NULL CHECK (overall BETWEEN 0 AND 100),
            seo            smallint NOT NULL DEFAULT 0 CHECK (seo BETWEEN 0 AND 100),
            readability    smallint NOT NULL DEFAULT 0 CHECK (readability BETWEEN 0 AND 100),
            engagement     smallint NOT NULL DEFAULT 0 CHECK (engagement BETWEEN 0 AND 100),
            structure      smallint NOT NULL DEFAULT 0 CHECK (structure BETWEEN 0 AND 100),
            details        jsonb NOT NULL DEFAULT '{}',
            user_rating    smallint CHECK (user_rating BETWEEN 1 AND 5),
            user_feedback  text,
            created_at     timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_content_scores_user ON ai_studio.content_scores (user_id, created_at DESC)"
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.user_ai_settings (
            user_id                uuid PRIMARY KEY,
            primary_model          varchar(100),
            secondary_model        varchar(100),
            fallback_model         varchar(100),
            image_model            varchar(100),
            preferred_provider     varchar(50),
            duplicate_prevention   boolean NOT NULL DEFAULT true,
            internal_linking       boolean NOT NULL DEFAULT true,
            auto_publish           boolean NOT NULL DEFAULT false,
            require_image          boolean NOT NULL DEFAULT false,
            continuous_learning    boolean NOT NULL DEFAULT true,
            allow_platform_fallback boolean NOT NULL DEFAULT false,
            budgets                jsonb NOT NULL DEFAULT '{}',
            retention_days         integer NOT NULL DEFAULT 365,
            fallback_policy        varchar(30) NOT NULL DEFAULT 'same_provider',
            created_at             timestamptz NOT NULL DEFAULT now(),
            updated_at             timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.generation_rules (
            id          bigserial PRIMARY KEY,
            user_id     uuid NOT NULL,
            name        varchar(100) NOT NULL,
            rule_type   varchar(30) NOT NULL DEFAULT 'prompt_prefix',
            config      jsonb NOT NULL DEFAULT '{}',
            enabled     boolean NOT NULL DEFAULT true,
            created_at  timestamptz NOT NULL DEFAULT now(),
            updated_at  timestamptz NOT NULL DEFAULT now(),
            UNIQUE (user_id, name)
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_generation_rules_user ON ai_studio.generation_rules (user_id)"
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.user_style_profiles (
            user_id            uuid PRIMARY KEY,
            avg_sentence_len   numeric(6,2),
            avg_word_len       numeric(6,2),
            vocab_richness     numeric(6,3),
            heading_style      varchar(20),
            tone_markers       jsonb NOT NULL DEFAULT '[]',
            sample_count       integer NOT NULL DEFAULT 0,
            opted_out          boolean NOT NULL DEFAULT false,
            created_at         timestamptz NOT NULL DEFAULT now(),
            updated_at         timestamptz NOT NULL DEFAULT now()
        )
        """
    )


def downgrade() -> None:
    op.execute("DROP TABLE IF EXISTS ai_studio.user_style_profiles")
    op.execute("DROP TABLE IF EXISTS ai_studio.generation_rules")
    op.execute("DROP TABLE IF EXISTS ai_studio.user_ai_settings")
    op.execute("DROP TABLE IF EXISTS ai_studio.content_scores")
