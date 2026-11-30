"""AI Studio core configuration — pydantic-settings (S03)."""

from functools import lru_cache

from pydantic import Field
from pydantic_settings import BaseSettings, SettingsConfigDict


class Settings(BaseSettings):
    """Environment-driven settings. Secrets come from env only — never defaults."""

    model_config = SettingsConfigDict(env_file=".env", env_file_encoding="utf-8", extra="ignore")

    # Service
    service_name: str = "ai-studio"
    port: int = 5291
    log_level: str = "info"
    # Set AI_RUN_WORKERS=false on the web service; the dedicated worker
    # service (workers.run_all) runs the background loops instead.
    ai_run_workers: bool = True

    # Database (ai_studio role on shared Neon)
    database_url: str = Field(..., description="PostgreSQL DSN for the ai_studio schema role")
    db_pool_size: int = 10
    db_max_overflow: int = 5

    # JWT (HS256 shared-secret; RS256 via JWKS when jwks_url set — S42/M-07)
    jwt_secret: str = Field(..., min_length=32)
    jwt_issuer: str = "auth-service"
    jwt_audience: str = "portfolio-api"
    # Sunset switch: set JWT_ALLOW_HS256=false once all issued tokens are RS256.
    jwt_allow_hs256: bool = True
    jwks_url: str = ""  # e.g. https://auth.example.com/.well-known/jwks.json

    # Inter-service auth (shared key MVP — per-pair keys deferred, D6)
    inter_service_api_key: str = ""

    # Redis
    redis_host: str = ""
    redis_port: int = 6379
    redis_password: str = ""
    redis_user: str = "default"
    redis_db: int = 0

    # Downstream services
    blog_service_url: str = "http://localhost:5290"
    risk_service_url: str = "http://localhost:5292"

    # LLM providers (empty = provider disabled; fakes used in tests)
    openai_api_key: str = ""
    anthropic_api_key: str = ""
    groq_api_key: str = ""

    # BYOK envelope encryption (S13) — 32-byte key as 64-hex or base64
    byok_master_key: str = ""
    byok_key_version: int = 1

    # Limits
    max_request_body_bytes: int = 1_048_576  # 1 MiB
    request_timeout_seconds: float = 30.0

    # S32: content index + semantic duplicate detection
    embedding_provider: str = "fake"  # "openai" | "fake" (fake = deterministic local vectors)
    embedding_model: str = "text-embedding-3-small"
    embedding_dimensions: int = 1536
    blog_index_poll_seconds: float = 15.0
    blog_index_reconcile_every: int = 40  # poll iterations between full re-index diffs
    duplicate_cosine_threshold: float = 0.82  # 0..1, higher = stricter
    duplicate_ngram_threshold: float = 0.6
    duplicate_top_k: int = 5

    # S44: feature flags (config-based rollout)
    feature_voice: bool = True
    feature_images: bool = True
    feature_automation_plans: bool = True
    feature_assist: bool = True

    # S33: research & citations
    web_search_provider: str = "fake"  # "fake" | "duckduckgo"
    research_enabled: bool = False
    research_depth: str = "light"  # "light" | "deep"
    research_max_sources: int = 5
    web_fetch_max_bytes: int = 1_048_576  # 1 MiB
    web_fetch_timeout_seconds: float = 15.0
    web_fetch_max_redirects: int = 3


@lru_cache
def get_settings() -> Settings:
    return Settings()  # type: ignore[call-arg]
