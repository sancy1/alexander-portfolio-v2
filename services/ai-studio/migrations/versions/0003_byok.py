"""user_provider_keys + ai_audit (S13)

Revision ID: 0003_byok
Revises: 0002_providers_models
Create Date: 2026-11-29
"""
from __future__ import annotations

from alembic import op

revision = "0003_byok"
down_revision = "0002_providers_models"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.user_provider_keys (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            user_id uuid NOT NULL,
            provider_id uuid NOT NULL REFERENCES ai_studio.ai_providers(id) ON DELETE CASCADE,
            ciphertext text NOT NULL,
            nonce text NOT NULL,
            auth_tag text NOT NULL,
            key_version integer NOT NULL DEFAULT 1,
            key_fingerprint varchar(64) NOT NULL,
            masked_hint varchar(20) NOT NULL,
            status varchar(20) NOT NULL DEFAULT 'active',
            validated_at timestamptz,
            last_used_at timestamptz,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz,
            UNIQUE (user_id, provider_id)
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_user_provider_keys_user ON ai_studio.user_provider_keys (user_id)"
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_studio.ai_audit (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            user_id uuid,
            action varchar(100) NOT NULL,
            resource_type varchar(50) NOT NULL,
            resource_id varchar(100),
            metadata_json jsonb,
            ip_address varchar(45),
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_ai_audit_user ON ai_studio.ai_audit (user_id, created_at DESC)"
    )


def downgrade() -> None:
    op.execute("DROP TABLE IF EXISTS ai_studio.ai_audit")
    op.execute("DROP TABLE IF EXISTS ai_studio.user_provider_keys")
