"""user_ai_providers + user_ai_models — user-supplied model groups (free or paid).

Users can register any OpenAI-compatible endpoint (Groq free tier, OpenRouter,
local Ollama, etc.) with their own key, then attach multiple models that the
router rotates through with the same cooldown queue as platform models.
"""
from __future__ import annotations

from alembic import op

revision = "0005_custom_providers"
down_revision = "0004_model_kwargs_groq"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.user_ai_providers (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            user_id uuid NOT NULL,
            name varchar(100) NOT NULL,
            adapter varchar(50) NOT NULL DEFAULT 'openai-compatible',
            base_url varchar(500) NOT NULL,
            -- optional BYOK key stored encrypted (same envelope as user_provider_keys)
            ciphertext text,
            nonce text,
            auth_tag text,
            key_version integer,
            key_fingerprint varchar(64),
            masked_hint varchar(20),
            status varchar(20) NOT NULL DEFAULT 'active',
            validated_at timestamptz,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz,
            UNIQUE (user_id, name)
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_user_ai_providers_user ON ai_studio.user_ai_providers (user_id)"
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.user_ai_models (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            user_id uuid NOT NULL,
            user_provider_id uuid NOT NULL REFERENCES ai_studio.user_ai_providers(id) ON DELETE CASCADE,
            model_name varchar(200) NOT NULL,
            role varchar(20) NOT NULL DEFAULT 'primary',
            priority integer NOT NULL DEFAULT 0,
            context_window integer NOT NULL DEFAULT 8192,
            model_kwargs jsonb NOT NULL DEFAULT '{}',
            enabled boolean NOT NULL DEFAULT true,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz,
            UNIQUE (user_provider_id, model_name)
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_user_ai_models_role ON ai_studio.user_ai_models (user_id, role, enabled, priority)"
    )


def downgrade() -> None:
    op.execute("DROP TABLE IF EXISTS ai_studio.user_ai_models")
    op.execute("DROP TABLE IF EXISTS ai_studio.user_ai_providers")
