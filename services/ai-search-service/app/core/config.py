"""Environment-driven settings. Secrets come from env only — never defaults."""

from __future__ import annotations

from functools import lru_cache

from pydantic import Field
from pydantic_settings import BaseSettings, SettingsConfigDict


class Settings(BaseSettings):
    model_config = SettingsConfigDict(env_file=".env", env_file_encoding="utf-8", extra="ignore")

    # Service
    service_name: str = "ai-search-service"
    port: int = 5293
    log_level: str = "info"

    # Database (ai_search schema on shared Neon Postgres)
    database_url: str = Field(..., description="PostgreSQL DSN for the ai_search schema role")
    db_pool_size: int = 10
    db_max_overflow: int = 5

    # Vector store
    embedding_dimensions: int = 1536

    # JWT (HS256 shared secret; RS256 via JWKS when jwks_url set)
    jwt_secret: str = Field(..., min_length=32)
    jwt_issuer: str = "auth-service"
    jwt_audience: str = "portfolio-api"
    jwt_allow_hs256: bool = True
    jwks_url: str = ""

    # Inter-service auth
    inter_service_api_key: str = ""

    # Provider credential envelope encryption (Fernet key, urlsafe-base64 32 bytes)
    provider_key_master_key: str = ""

    # Env-fallback provider keys: OPENAI_API_KEY, ANTHROPIC_API_KEY, GROQ_API_KEY, ...
    # Resolved dynamically by name — declared here so pydantic keeps them.
    openai_api_key: str = ""
    anthropic_api_key: str = ""
    groq_api_key: str = ""
    openrouter_api_key: str = ""
    together_api_key: str = ""

    # Downstream services
    blog_service_url: str = "http://localhost:5290"
    landing_page_service_url: str = "http://localhost:5294"
    risk_service_url: str = ""
    notification_service_url: str = "http://localhost:8081"
    site_base_url: str = "http://localhost:5287"

    # Indexing
    index_poll_seconds: float = 300.0
    index_batch_size: int = 20
    # Run the in-process indexer inside the web service. Default on for local
    # dev; production sets AI_RUN_WORKERS=false when a dedicated worker runs
    # workers.indexer.
    ai_run_workers: bool = True

    # Data retention (days; 0 disables)
    retention_conversations_days: int = 90
    retention_search_queries_days: int = 30

    # Cost budgets & agent actions
    daily_cost_budget_usd: float = 0.0  # 0 disables; estimated spend cap per 24h
    actions_disabled: bool = False  # global kill switch for capability execution

    # Signed business-event webhook (feature 5.5/7.5)
    integration_webhook_secret: str = ""  # HMAC-SHA256 secret; empty disables /events/business

    # Rate limits (requests per minute per IP)
    rate_limit_search_per_min: int = 60
    rate_limit_chat_per_min: int = 10
    rate_limit_knowledge_per_min: int = 30
    rate_limit_general_per_min: int = 240

    # Risk gate
    risk_fail_closed: bool = False

    # Anonymous session cookie
    session_cookie_name: str = "ais_sid"
    session_ttl_days: int = 30

    # Search tuning
    search_top_k: int = 5
    search_max_distance: float = 0.6
    chat_max_tokens: int = 900
    chat_temperature: float = 0.3

    # CORS
    cors_allowed_origins: str = ""


@lru_cache
def get_settings() -> Settings:
    return Settings()  # type: ignore[call-arg]
