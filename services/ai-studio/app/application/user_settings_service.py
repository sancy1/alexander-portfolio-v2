"""Per-user AI settings + generation rules (S35).

user_ai_settings: model prefs, feature toggles, budgets, retention,
fallback policy. generation_rules: named prompt-prefix/param rules applied
at generation time.
"""

from __future__ import annotations

import json
import uuid

from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession


class UserSettingsError(Exception):
    def __init__(self, code: str, message: str, status: int = 400):
        super().__init__(message)
        self.code = code
        self.status = status


_DEFAULTS = {
    "primary_model": None,
    "secondary_model": None,
    "fallback_model": None,
    "image_model": None,
    "preferred_provider": None,
    "duplicate_prevention": True,
    "internal_linking": True,
    "auto_publish": False,
    "require_image": False,
    "continuous_learning": True,
    "allow_platform_fallback": False,
    "budgets": {},
    "retention_days": 365,
    "fallback_policy": "same_provider",
}

_BOOL_FIELDS = {
    "duplicate_prevention",
    "internal_linking",
    "auto_publish",
    "require_image",
    "continuous_learning",
    "allow_platform_fallback",
}


class UserSettingsService:
    def __init__(self, session: AsyncSession) -> None:
        self._session = session

    async def get(self, user_id: uuid.UUID) -> dict:
        row = (
            (
                await self._session.execute(
                    text("SELECT * FROM ai_studio.user_ai_settings WHERE user_id = :u"),
                    {"u": user_id},
                )
            )
            .mappings()
            .first()
        )
        if not row:
            return {**_DEFAULTS, "userId": str(user_id)}
        out = dict(_DEFAULTS)
        for k in _DEFAULTS:
            v = row.get(k)
            if v is not None:
                out[k] = v
        budgets = row.get("budgets")
        out["budgets"] = budgets if isinstance(budgets, dict) else json.loads(budgets or "{}")
        out["userId"] = str(user_id)
        updated = row.get("updated_at")
        out["updatedAt"] = updated.isoformat() if updated else None
        return out

    async def update(self, user_id: uuid.UUID, patch: dict) -> dict:
        allowed = set(_DEFAULTS)
        unknown = set(patch) - allowed
        if unknown:
            raise UserSettingsError("UNKNOWN_FIELDS", f"unknown settings: {sorted(unknown)}", 400)
        for k in _BOOL_FIELDS & set(patch):
            if not isinstance(patch[k], bool):
                raise UserSettingsError("BAD_TYPE", f"{k} must be boolean", 400)
        if "retention_days" in patch and not (1 <= int(patch["retention_days"]) <= 3650):
            raise UserSettingsError("BAD_VALUE", "retention_days must be 1-3650", 400)
        if "fallback_policy" in patch and patch["fallback_policy"] not in {
            "same_provider",
            "any_provider",
            "fail",
        }:
            raise UserSettingsError("BAD_VALUE", "invalid fallback_policy", 400)

        cols = [k for k in patch if k in allowed]
        if not cols:
            return await self.get(user_id)

        sets = ", ".join(f"{c} = :{c}" for c in cols) + ", updated_at = now()"
        params = {"u": user_id}
        for c in cols:
            v = patch[c]
            params[c] = json.dumps(v) if c == "budgets" else v
        # budgets needs jsonb cast
        if "budgets" in cols:
            sets = sets.replace("budgets = :budgets", "budgets = CAST(:budgets AS jsonb)")

        await self._session.execute(
            text(
                f"""
                INSERT INTO ai_studio.user_ai_settings (user_id, {", ".join(cols)}, created_at, updated_at)
                VALUES (:u, {", ".join(f":{c}" for c in cols)}, now(), now())
                ON CONFLICT (user_id) DO UPDATE SET {sets}
                """
            ),
            params,
        )
        await self._session.commit()
        return await self.get(user_id)

    # ---- generation rules ----

    async def list_rules(self, user_id: uuid.UUID) -> list[dict]:
        rows = (
            (
                await self._session.execute(
                    text(
                        """
                        SELECT id, name, rule_type, config, enabled, created_at, updated_at
                        FROM ai_studio.generation_rules WHERE user_id = :u ORDER BY name
                        """
                    ),
                    {"u": user_id},
                )
            )
            .mappings()
            .all()
        )
        return [
            {
                "id": r["id"],
                "name": r["name"],
                "ruleType": r["rule_type"],
                "config": r["config"]
                if isinstance(r["config"], dict)
                else json.loads(r["config"] or "{}"),
                "enabled": r["enabled"],
                "createdAt": r["created_at"].isoformat() if r["created_at"] else None,
                "updatedAt": r["updated_at"].isoformat() if r["updated_at"] else None,
            }
            for r in rows
        ]

    async def upsert_rule(
        self, user_id: uuid.UUID, name: str, rule_type: str, config: dict, enabled: bool = True
    ) -> dict:
        if rule_type not in {
            "prompt_prefix",
            "prompt_suffix",
            "param_override",
            "model_preference",
        }:
            raise UserSettingsError("BAD_TYPE", f"invalid rule_type '{rule_type}'", 400)
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.generation_rules (user_id, name, rule_type, config, enabled)
                VALUES (:u, :n, :t, CAST(:c AS jsonb), :e)
                ON CONFLICT (user_id, name) DO UPDATE SET
                    rule_type = :t, config = CAST(:c AS jsonb), enabled = :e, updated_at = now()
                """
            ),
            {"u": user_id, "n": name[:100], "t": rule_type, "c": json.dumps(config), "e": enabled},
        )
        await self._session.commit()
        rules = await self.list_rules(user_id)
        return next(r for r in rules if r["name"] == name)

    async def delete_rule(self, user_id: uuid.UUID, rule_id: int) -> None:
        res = await self._session.execute(
            text("DELETE FROM ai_studio.generation_rules WHERE id = :id AND user_id = :u"),
            {"id": rule_id, "u": user_id},
        )
        await self._session.commit()
        if res.rowcount == 0:
            raise UserSettingsError("NOT_FOUND", "rule not found", 404)

    async def enabled_rules(self, user_id: uuid.UUID) -> list[dict]:
        return [r for r in await self.list_rules(user_id) if r["enabled"]]

    # ---- BYOK fallback policy ----

    async def platform_fallback_allowed(self, user_id: uuid.UUID) -> bool:
        """BYOK rule: platform-funded fallback only when explicitly opted in."""
        row = (
            await self._session.execute(
                text(
                    "SELECT allow_platform_fallback FROM ai_studio.user_ai_settings WHERE user_id = :u"
                ),
                {"u": user_id},
            )
        ).first()
        return bool(row[0]) if row else False
