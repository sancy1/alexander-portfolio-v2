"""Initial schema: providers, models, credentials, sources, documents, chunks,
conversations, messages, search_queries, index_jobs, health events.

Revision ID: 0001_initial
Revises:
Create Date: 2026-11-30
"""
from __future__ import annotations

import os

from alembic import op

revision = "0001_initial"
down_revision = None
branch_labels = None
depends_on = None

EMBEDDING_DIMENSIONS = int(os.environ.get("EMBEDDING_DIMENSIONS", "1536"))


def upgrade() -> None:
    op.execute("CREATE SCHEMA IF NOT EXISTS ai_search")
    op.execute("CREATE EXTENSION IF NOT EXISTS vector")

    # ---- providers / models / credentials ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.ai_providers (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            name varchar(100) NOT NULL UNIQUE,
            adapter varchar(50) NOT NULL DEFAULT 'openai-compatible',
            base_url varchar(500),
            enabled boolean NOT NULL DEFAULT true,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz
        )
        """
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.ai_models (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            provider_id uuid NOT NULL REFERENCES ai_search.ai_providers(id) ON DELETE CASCADE,
            model_name varchar(200) NOT NULL,
            role varchar(20) NOT NULL DEFAULT 'chat',
            context_window integer NOT NULL DEFAULT 8192,
            max_output_tokens integer NOT NULL DEFAULT 4096,
            priority integer NOT NULL DEFAULT 0,
            enabled boolean NOT NULL DEFAULT true,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz,
            UNIQUE (provider_id, model_name, role)
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS ix_ai_models_role ON ai_search.ai_models (role, enabled, priority)"
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.provider_credentials (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            provider_id uuid NOT NULL REFERENCES ai_search.ai_providers(id) ON DELETE CASCADE,
            label varchar(100) NOT NULL DEFAULT 'default',
            ciphertext text NOT NULL,
            masked_hint varchar(20),
            priority integer NOT NULL DEFAULT 0,
            status varchar(20) NOT NULL DEFAULT 'active',
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz
        )
        """
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.provider_health_events (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            provider_id uuid REFERENCES ai_search.ai_providers(id) ON DELETE SET NULL,
            model_name varchar(200),
            event_type varchar(50) NOT NULL,
            latency_ms integer,
            error_message text,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )

    # ---- content sources / index jobs ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.content_sources (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            name varchar(100) NOT NULL UNIQUE,
            type varchar(30) NOT NULL,
            base_url varchar(1000),
            config jsonb NOT NULL DEFAULT '{}',
            enabled boolean NOT NULL DEFAULT true,
            poll_interval_seconds integer NOT NULL DEFAULT 300,
            last_synced_at timestamptz,
            last_status varchar(20),
            last_error text,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.index_jobs (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            source_id bigint REFERENCES ai_search.content_sources(id) ON DELETE SET NULL,
            status varchar(20) NOT NULL DEFAULT 'running',
            stats jsonb,
            error text,
            started_at timestamptz NOT NULL DEFAULT now(),
            finished_at timestamptz
        )
        """
    )

    # ---- documents / chunks ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.documents (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            source varchar(100) NOT NULL DEFAULT 'push',
            external_id text NOT NULL,
            url text NOT NULL,
            title text NOT NULL,
            content_type text NOT NULL DEFAULT 'article',
            visibility text NOT NULL DEFAULT 'public'
                CHECK (visibility IN ('public', 'authenticated', 'restricted')),
            content_hash text NOT NULL,
            metadata jsonb NOT NULL DEFAULT '{}',
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz NOT NULL DEFAULT now(),
            UNIQUE (tenant_id, external_id)
        )
        """
    )
    op.execute(
        f"""
        CREATE TABLE IF NOT EXISTS ai_search.chunks (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            document_id bigint NOT NULL REFERENCES ai_search.documents(id) ON DELETE CASCADE,
            tenant_id text NOT NULL,
            position integer NOT NULL,
            content text NOT NULL,
            embedding vector({EMBEDDING_DIMENSIONS}) NOT NULL,
            tsv tsvector GENERATED ALWAYS AS (to_tsvector('english', content)) STORED
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS chunks_embedding_idx ON ai_search.chunks USING hnsw (embedding vector_cosine_ops)"
    )
    op.execute("CREATE INDEX IF NOT EXISTS chunks_tsv_idx ON ai_search.chunks USING gin (tsv)")
    op.execute("CREATE INDEX IF NOT EXISTS chunks_tenant_idx ON ai_search.chunks (tenant_id)")
    op.execute("CREATE INDEX IF NOT EXISTS documents_tenant_idx ON ai_search.documents (tenant_id)")
    op.execute("CREATE INDEX IF NOT EXISTS documents_source_idx ON ai_search.documents (source)")

    # ---- conversations / messages ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.conversations (
            id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
            tenant_id text NOT NULL DEFAULT 'default',
            subject text NOT NULL,
            created_at timestamptz NOT NULL DEFAULT now(),
            updated_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS conversations_subject_idx ON ai_search.conversations (tenant_id, subject)"
    )
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.messages (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            conversation_id uuid NOT NULL REFERENCES ai_search.conversations(id) ON DELETE CASCADE,
            role varchar(20) NOT NULL,
            content text NOT NULL,
            sources jsonb NOT NULL DEFAULT '[]',
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS messages_conv_idx ON ai_search.messages (conversation_id, id)"
    )

    # ---- analytics ----
    op.execute(
        """
        CREATE TABLE IF NOT EXISTS ai_search.search_queries (
            id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id text NOT NULL DEFAULT 'default',
            query text NOT NULL,
            result_count integer NOT NULL DEFAULT 0,
            session_id text,
            created_at timestamptz NOT NULL DEFAULT now()
        )
        """
    )
    op.execute(
        "CREATE INDEX IF NOT EXISTS search_queries_created_idx ON ai_search.search_queries (created_at DESC)"
    )

    # ---- seed: providers + models (keys come from env or admin-added credentials) ----
    op.execute(
        """
        INSERT INTO ai_search.ai_providers (name, adapter, base_url, enabled) VALUES
        ('openai', 'openai-compatible', 'https://api.openai.com/v1', true),
        ('groq', 'openai-compatible', 'https://api.groq.com/openai/v1', true),
        ('openrouter', 'openai-compatible', 'https://openrouter.ai/api/v1', true),
        ('ollama', 'openai-compatible', 'http://localhost:11434/v1', true),
        ('fake', 'fake', NULL, true)
        ON CONFLICT (name) DO NOTHING
        """
    )
    op.execute(
        """
        INSERT INTO ai_search.ai_models
            (provider_id, model_name, role, context_window, max_output_tokens, priority, enabled)
        SELECT p.id, m.model_name, m.role, m.context_window, m.max_output_tokens, m.prio, m.en
        FROM ai_search.ai_providers p
        JOIN (VALUES
            ('openai', 'gpt-4o-mini', 'chat', 128000, 2048, 1, true),
            ('openai', 'text-embedding-3-small', 'embedding', 8192, 0, 1, true),
            ('groq', 'llama-3.3-70b-versatile', 'chat', 128000, 2048, 2, true),
            ('openrouter', 'meta-llama/llama-3.3-70b-instruct', 'chat', 128000, 2048, 3, true),
            ('ollama', 'llama3.2', 'chat', 128000, 2048, 4, true),
            ('ollama', 'nomic-embed-text', 'embedding', 8192, 0, 2, true),
            ('fake', 'fake-chat', 'chat', 8192, 2048, 99, true),
            ('fake', 'fake-embed', 'embedding', 8192, 0, 99, true)
        ) AS m(provider_name, model_name, role, context_window, max_output_tokens, prio, en)
          ON m.provider_name = p.name
        ON CONFLICT (provider_id, model_name, role) DO NOTHING
        """
    )

    # ---- seed: default blog content source ----
    op.execute(
        """
        INSERT INTO ai_search.content_sources (name, type, base_url, config, enabled, poll_interval_seconds)
        VALUES ('blog', 'blog', 'http://localhost:5290',
                '{"public_base_url": "http://localhost:5287", "url_template": "/blog/{slug}"}'::jsonb,
                true, 300)
        ON CONFLICT (name) DO NOTHING
        """
    )


def downgrade() -> None:
    op.execute("DROP SCHEMA IF EXISTS ai_search CASCADE")
