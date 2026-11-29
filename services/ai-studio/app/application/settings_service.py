"""Admin settings service — ai_settings key-value store."""
from __future__ import annotations

import json

from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

PLATFORM_MODELS_ENABLED = "platform_models_enabled"


class SettingsService:
    def __init__(self, session: AsyncSession) -> None:
        self._session = session

    async def get(self, key: str, default=None):
        row = (
            await self._session.execute(
                text("SELECT value FROM ai_studio.ai_settings WHERE key = :k"),
                {"k": key},
            )
        ).first()
        if not row:
            return default
        return row[0]

    async def get_bool(self, key: str, default: bool = True) -> bool:
        value = await self.get(key, default)
        if isinstance(value, bool):
            return value
        if isinstance(value, str):
            return value.lower() in ("true", "1", "yes")
        return bool(value)

    async def set(self, key: str, value) -> None:
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.ai_settings (key, value, updated_at)
                VALUES (:k, CAST(:v AS jsonb), now())
                ON CONFLICT (key) DO UPDATE SET value = EXCLUDED.value, updated_at = now()
                """
            ),
            {"k": key, "v": json.dumps(value)},
        )
        await self._session.commit()
