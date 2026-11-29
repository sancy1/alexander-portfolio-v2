"""Prompt library service (S34) — community prompts, versions, ratings,
favourites, moderation queue.

Visibility model:
  - platform : seeded/admin prompts, visible to everyone (safety_status=approved)
  - shared   : user-submitted, visible to everyone once approved
  - private  : owner-only

Community submissions land with safety_status='pending' and only appear in
the moderation queue until an admin approves them.
"""
from __future__ import annotations

import json
import uuid

from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession


class PromptLibraryError(Exception):
    def __init__(self, code: str, message: str, status: int = 400):
        super().__init__(message)
        self.code = code
        self.status = status


_PROMPT_COLS = """
    p.id, p.name, p.description, p.owner_id, p.visibility, p.category, p.tags,
    p.examples, p.rating, p.rating_count, p.uses_count, p.safety_status,
    p.created_by, p.created_at, p.updated_at,
    (SELECT count(*) FROM ai_studio.prompt_versions pv WHERE pv.prompt_id = p.id) AS version_count,
    EXISTS(SELECT 1 FROM ai_studio.prompt_favourites f
           WHERE f.prompt_id = p.id AND f.user_id = :uid) AS is_favourite
"""


def _row_to_dict(r) -> dict:
    return {
        "id": str(r["id"]),
        "name": r["name"],
        "description": r["description"],
        "ownerId": str(r["owner_id"]) if r["owner_id"] else None,
        "visibility": r["visibility"],
        "category": r["category"],
        "tags": r["tags"] if isinstance(r["tags"], list) else json.loads(r["tags"] or "[]"),
        "examples": r["examples"] if isinstance(r["examples"], list) else json.loads(r["examples"] or "[]"),
        "rating": float(r["rating"] or 0),
        "ratingCount": r["rating_count"],
        "usesCount": r["uses_count"],
        "safetyStatus": r["safety_status"],
        "createdBy": r["created_by"],
        "versionCount": r["version_count"],
        "isFavourite": bool(r["is_favourite"]),
        "createdAt": r["created_at"].isoformat() if r["created_at"] else None,
        "updatedAt": r["updated_at"].isoformat() if r["updated_at"] else None,
    }


class PromptLibraryService:
    def __init__(self, session: AsyncSession) -> None:
        self._session = session

    # ---- queries ----

    async def list_prompts(
        self,
        user_id: uuid.UUID,
        *,
        visibility: str | None = None,
        category: str | None = None,
        tag: str | None = None,
        favourites_only: bool = False,
        search: str | None = None,
        sort: str = "rating",
        limit: int = 50,
        offset: int = 0,
    ) -> list[dict]:
        """Visible prompts: platform+approved, shared+approved, own (any status)."""
        where = [
            "(p.visibility = 'platform' AND p.safety_status = 'approved'",
            " OR (p.visibility = 'shared' AND p.safety_status = 'approved')",
            " OR p.owner_id = :uid)",
        ]
        params: dict = {"uid": user_id, "limit": min(limit, 100), "offset": offset}
        if visibility:
            where.append("p.visibility = :vis")
            params["vis"] = visibility
        if category:
            where.append("p.category = :cat")
            params["cat"] = category
        if tag:
            where.append("p.tags @> CAST(:tag AS jsonb)")
            params["tag"] = json.dumps([tag])
        if favourites_only:
            where.append(
                "EXISTS(SELECT 1 FROM ai_studio.prompt_favourites f "
                "WHERE f.prompt_id = p.id AND f.user_id = :uid)"
            )
        if search:
            where.append("(p.name ILIKE :q OR p.description ILIKE :q)")
            params["q"] = f"%{search}%"

        order = {
            "rating": "p.rating DESC, p.uses_count DESC",
            "uses": "p.uses_count DESC",
            "newest": "p.created_at DESC",
            "name": "p.name ASC",
        }.get(sort, "p.rating DESC")

        rows = (
            (
                await self._session.execute(
                    text(
                        f"""
                        SELECT {_PROMPT_COLS}
                        FROM ai_studio.prompts p
                        WHERE {' AND '.join(where)}
                        ORDER BY {order}
                        LIMIT :limit OFFSET :offset
                        """
                    ),
                    params,
                )
            )
            .mappings()
            .all()
        )
        return [_row_to_dict(r) for r in rows]

    async def get_prompt(self, user_id: uuid.UUID, prompt_id: uuid.UUID) -> dict:
        row = (
            (
                await self._session.execute(
                    text(
                        f"""
                        SELECT {_PROMPT_COLS}
                        FROM ai_studio.prompts p WHERE p.id = :pid
                        """
                    ),
                    {"pid": prompt_id, "uid": user_id},
                )
            )
            .mappings()
            .first()
        )
        if not row:
            raise PromptLibraryError("NOT_FOUND", "prompt not found", 404)
        # visibility check
        if not (
            (row["visibility"] == "platform" and row["safety_status"] == "approved")
            or (row["visibility"] == "shared" and row["safety_status"] == "approved")
            or row["owner_id"] == user_id
        ):
            raise PromptLibraryError("FORBIDDEN", "prompt not visible", 403)
        return _row_to_dict(row)

    async def get_versions(self, prompt_id: uuid.UUID) -> list[dict]:
        rows = (
            (
                await self._session.execute(
                    text(
                        """
                        SELECT id, version, template, variables, created_at
                        FROM ai_studio.prompt_versions
                        WHERE prompt_id = :pid ORDER BY version DESC
                        """
                    ),
                    {"pid": prompt_id},
                )
            )
            .mappings()
            .all()
        )
        return [
            {
                "id": str(r["id"]),
                "version": r["version"],
                "template": r["template"],
                "variables": r["variables"]
                if isinstance(r["variables"], list)
                else json.loads(r["variables"] or "[]"),
                "createdAt": r["created_at"].isoformat() if r["created_at"] else None,
            }
            for r in rows
        ]

    # ---- mutations ----

    async def create_prompt(
        self,
        user_id: uuid.UUID,
        *,
        name: str,
        description: str | None,
        template: str,
        variables: list[str] | None = None,
        category: str | None = None,
        tags: list[str] | None = None,
        examples: list[str] | None = None,
        submit_community: bool = False,
    ) -> dict:
        """Create a user prompt. Community submissions go to moderation."""
        existing = (
            await self._session.execute(
                text("SELECT id FROM ai_studio.prompts WHERE name = :name"), {"name": name}
            )
        ).first()
        if existing:
            raise PromptLibraryError("NAME_TAKEN", "prompt name already exists", 409)

        visibility = "shared" if submit_community else "private"
        safety = "pending" if submit_community else "approved"
        prompt_id = uuid.uuid4()
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.prompts
                    (id, name, description, owner_id, visibility, category, tags,
                     examples, safety_status, created_by, created_at, updated_at)
                VALUES (:id, :name, :desc, :owner, :vis, :cat, CAST(:tags AS jsonb),
                        CAST(:ex AS jsonb), :safety, 'user', now(), now())
                """
            ),
            {
                "id": prompt_id,
                "name": name[:100],
                "desc": description,
                "owner": user_id,
                "vis": visibility,
                "cat": category,
                "tags": json.dumps(tags or []),
                "ex": json.dumps(examples or []),
                "safety": safety,
            },
        )
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.prompt_versions (prompt_id, version, template, variables)
                VALUES (:pid, 1, :tpl, CAST(:vars AS jsonb))
                """
            ),
            {"pid": prompt_id, "tpl": template, "vars": json.dumps(variables or [])},
        )
        await self._session.commit()
        return await self.get_prompt(user_id, prompt_id)

    async def _get_owned_or_platform(self, user_id: uuid.UUID, prompt_id: uuid.UUID) -> dict:
        row = (
            (
                await self._session.execute(
                    text(
                        "SELECT id, owner_id, visibility, created_by FROM ai_studio.prompts WHERE id = :pid"
                    ),
                    {"pid": prompt_id},
                )
            )
            .mappings()
            .first()
        )
        if not row:
            raise PromptLibraryError("NOT_FOUND", "prompt not found", 404)
        is_owner = row["owner_id"] == user_id
        is_platform = row["created_by"] == "platform" and row["owner_id"] is None
        if not (is_owner or is_platform):
            raise PromptLibraryError("FORBIDDEN", "not your prompt", 403)
        return dict(row)

    async def add_version(
        self,
        user_id: uuid.UUID,
        prompt_id: uuid.UUID,
        template: str,
        variables: list[str] | None = None,
    ) -> dict:
        """Rollback/new version — appends a new version row (history kept)."""
        await self._get_owned_or_platform(user_id, prompt_id)
        next_v = (
            await self._session.execute(
                text(
                    "SELECT COALESCE(MAX(version), 0) + 1 FROM ai_studio.prompt_versions WHERE prompt_id = :pid"
                ),
                {"pid": prompt_id},
            )
        ).scalar()
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.prompt_versions (prompt_id, version, template, variables)
                VALUES (:pid, :v, :tpl, CAST(:vars AS jsonb))
                """
            ),
            {"pid": prompt_id, "v": next_v, "tpl": template, "vars": json.dumps(variables or [])},
        )
        await self._session.execute(
            text("UPDATE ai_studio.prompts SET updated_at = now() WHERE id = :pid"),
            {"pid": prompt_id},
        )
        await self._session.commit()
        return {"promptId": str(prompt_id), "version": next_v}

    async def update_meta(
        self,
        user_id: uuid.UUID,
        prompt_id: uuid.UUID,
        *,
        description: str | None = None,
        category: str | None = None,
        tags: list[str] | None = None,
        examples: list[str] | None = None,
    ) -> dict:
        await self._get_owned_or_platform(user_id, prompt_id)
        sets, params = ["updated_at = now()"], {"pid": prompt_id}
        if description is not None:
            sets.append("description = :desc")
            params["desc"] = description
        if category is not None:
            sets.append("category = :cat")
            params["cat"] = category
        if tags is not None:
            sets.append("tags = CAST(:tags AS jsonb)")
            params["tags"] = json.dumps(tags)
        if examples is not None:
            sets.append("examples = CAST(:ex AS jsonb)")
            params["ex"] = json.dumps(examples)
        await self._session.execute(
            text(f"UPDATE ai_studio.prompts SET {', '.join(sets)} WHERE id = :pid"), params
        )
        await self._session.commit()
        return await self.get_prompt(user_id, prompt_id)

    async def delete_prompt(self, user_id: uuid.UUID, prompt_id: uuid.UUID) -> None:
        row = await self._get_owned_or_platform(user_id, prompt_id)
        if row["created_by"] == "platform" and row["owner_id"] is None:
            raise PromptLibraryError("FORBIDDEN", "platform prompts cannot be deleted", 403)
        await self._session.execute(
            text("DELETE FROM ai_studio.prompts WHERE id = :pid"), {"pid": prompt_id}
        )
        await self._session.commit()

    # ---- favourites / ratings / uses ----

    async def toggle_favourite(self, user_id: uuid.UUID, prompt_id: uuid.UUID) -> bool:
        await self.get_prompt(user_id, prompt_id)  # visibility check
        existing = (
            await self._session.execute(
                text(
                    "SELECT 1 FROM ai_studio.prompt_favourites WHERE user_id = :u AND prompt_id = :p"
                ),
                {"u": user_id, "p": prompt_id},
            )
        ).first()
        if existing:
            await self._session.execute(
                text(
                    "DELETE FROM ai_studio.prompt_favourites WHERE user_id = :u AND prompt_id = :p"
                ),
                {"u": user_id, "p": prompt_id},
            )
            await self._session.commit()
            return False
        await self._session.execute(
            text(
                "INSERT INTO ai_studio.prompt_favourites (user_id, prompt_id) VALUES (:u, :p)"
            ),
            {"u": user_id, "p": prompt_id},
        )
        await self._session.commit()
        return True

    async def rate(self, user_id: uuid.UUID, prompt_id: uuid.UUID, rating: int) -> dict:
        if not 1 <= rating <= 5:
            raise PromptLibraryError("BAD_RATING", "rating must be 1-5", 400)
        await self.get_prompt(user_id, prompt_id)
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.prompt_ratings (user_id, prompt_id, rating)
                VALUES (:u, :p, :r)
                ON CONFLICT (user_id, prompt_id)
                DO UPDATE SET rating = :r, updated_at = now()
                """
            ),
            {"u": user_id, "p": prompt_id, "r": rating},
        )
        # recompute aggregate
        await self._session.execute(
            text(
                """
                UPDATE ai_studio.prompts p SET
                    rating = COALESCE((SELECT AVG(rating) FROM ai_studio.prompt_ratings WHERE prompt_id = :p), 0),
                    rating_count = (SELECT count(*) FROM ai_studio.prompt_ratings WHERE prompt_id = :p)
                WHERE p.id = :p
                """
            ),
            {"p": prompt_id},
        )
        await self._session.commit()
        return await self.get_prompt(user_id, prompt_id)

    async def increment_uses(self, prompt_name: str) -> None:
        await self._session.execute(
            text(
                """
                UPDATE ai_studio.prompts p SET uses_count = uses_count + 1
                FROM ai_studio.prompt_versions pv
                WHERE pv.prompt_id = p.id AND p.name = :name
                """
            ),
            {"name": prompt_name},
        )
        await self._session.commit()

    # ---- moderation ----

    async def list_pending(self, *, limit: int = 50, offset: int = 0) -> list[dict]:
        rows = (
            (
                await self._session.execute(
                    text(
                        f"""
                        SELECT {_PROMPT_COLS}
                        FROM ai_studio.prompts p
                        WHERE p.safety_status = 'pending'
                        ORDER BY p.created_at DESC
                        LIMIT :limit OFFSET :offset
                        """
                    ),
                    {"uid": uuid.UUID(int=0), "limit": limit, "offset": offset},
                )
            )
            .mappings()
            .all()
        )
        return [_row_to_dict(r) for r in rows]

    async def moderate(self, prompt_id: uuid.UUID, approve: bool) -> dict:
        status = "approved" if approve else "rejected"
        row = (
            await self._session.execute(
                text(
                    "UPDATE ai_studio.prompts SET safety_status = :s, updated_at = now() "
                    "WHERE id = :pid AND safety_status = 'pending' RETURNING id, owner_id"
                ),
                {"s": status, "pid": prompt_id},
            )
        ).first()
        if not row:
            raise PromptLibraryError("NOT_FOUND", "no pending prompt with that id", 404)
        await self._session.commit()
        return {"promptId": str(prompt_id), "safetyStatus": status}
