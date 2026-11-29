"""Prompt template service (S17) — versioned templates with {{var}} rendering."""

from __future__ import annotations

import re

from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

_VAR_RE = re.compile(r"\{\{\s*(\w+)\s*\}\}")


class PromptError(Exception):
    def __init__(self, code: str, message: str, status: int = 400):
        super().__init__(message)
        self.code = code
        self.status = status


class PromptService:
    def __init__(self, session: AsyncSession) -> None:
        self._session = session

    async def render(self, name: str, variables: dict[str, str]) -> str:
        """Render latest version of a named prompt; missing vars -> empty string."""
        row = (
            await self._session.execute(
                text(
                    """
                    SELECT pv.template FROM ai_studio.prompt_versions pv
                    JOIN ai_studio.prompts p ON p.id = pv.prompt_id
                    WHERE p.name = :name
                    ORDER BY pv.version DESC LIMIT 1
                    """
                ),
                {"name": name},
            )
        ).first()
        if not row:
            raise PromptError("PROMPT_NOT_FOUND", f"prompt '{name}' not found", 404)
        template = row[0]
        return _VAR_RE.sub(lambda m: variables.get(m.group(1), ""), template)

    async def create_version(
        self, name: str, template: str, variables: list[str] | None = None
    ) -> int:
        """Add a new version to an existing prompt; returns version number."""
        import json

        prompt = (
            await self._session.execute(
                text("SELECT id FROM ai_studio.prompts WHERE name = :name"),
                {"name": name},
            )
        ).first()
        if not prompt:
            raise PromptError("PROMPT_NOT_FOUND", f"prompt '{name}' not found", 404)
        next_version = (
            await self._session.execute(
                text(
                    "SELECT COALESCE(MAX(version), 0) + 1 FROM ai_studio.prompt_versions WHERE prompt_id = :pid"
                ),
                {"pid": prompt[0]},
            )
        ).scalar_one()
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.prompt_versions (prompt_id, version, template, variables)
                VALUES (:pid, :ver, :tpl, CAST(:vars AS jsonb))
                """
            ),
            {
                "pid": prompt[0],
                "ver": next_version,
                "tpl": template,
                "vars": json.dumps(variables or []),
            },
        )
        await self._session.commit()
        return next_version

    async def list_prompts(self) -> list[dict]:
        rows = (
            (
                await self._session.execute(
                    text(
                        """
                    SELECT p.name, p.description, pv.version, pv.template
                    FROM ai_studio.prompts p
                    JOIN ai_studio.prompt_versions pv ON pv.prompt_id = p.id
                    ORDER BY p.name, pv.version DESC
                    """
                    )
                )
            )
            .mappings()
            .all()
        )
        return [
            {
                "name": r["name"],
                "description": r["description"],
                "version": r["version"],
                "template": r["template"],
            }
            for r in rows
        ]
