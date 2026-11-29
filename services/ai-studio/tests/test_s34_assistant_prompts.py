"""S34 tests: assistant actions + prompt library."""

from __future__ import annotations

import os
import uuid
from unittest.mock import AsyncMock, MagicMock, patch

import pytest

os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"

from app.application.assistant_service import (  # noqa: E402
    ACTIONS,
    AssistantError,
    AssistantService,
    list_actions,
)
from app.application.prompt_library_service import (  # noqa: E402
    PromptLibraryError,
    PromptLibraryService,
)


def _session(rows=None, first=None, scalar=None):
    session = AsyncMock()
    result = MagicMock()
    result.mappings.return_value.all.return_value = rows or []
    result.mappings.return_value.first.return_value = first
    result.first.return_value = first
    result.scalar.return_value = scalar
    session.execute = AsyncMock(return_value=result)
    session.commit = AsyncMock()
    return session


# ---- assistant ----


def test_all_plan_actions_present():
    expected = {
        "improve_section",
        "conclusion",
        "code_example",
        "engaging",
        "related_topics",
        "shorten_20",
        "grammar_tone",
        "meta_description",
        "expand",
        "simplify",
        "technical_example",
        "verify_claims",
        "suggest_citations",
        "faqs",
        "headings",
        "notes",
        "rewrite_for_audience",
        "compare_versions",
        "social_summary",
        "newsletter_excerpt",
    }
    assert set(ACTIONS) == expected
    assert len(ACTIONS) == 20


def test_list_actions_shape():
    actions = list_actions()
    assert len(actions) == 20
    assert all("action" in a and "needsSelection" in a for a in actions)
    assert next(a for a in actions if a["action"] == "compare_versions")["needsSelection"] is True


@pytest.mark.asyncio
async def test_assist_unknown_action_rejected():
    svc = AssistantService(_session())
    with pytest.raises(AssistantError) as exc:
        await svc.assist(uuid.uuid4(), "user", "nonsense", "content")
    assert exc.value.code == "UNKNOWN_ACTION"


@pytest.mark.asyncio
async def test_assist_empty_content_rejected():
    svc = AssistantService(_session())
    with pytest.raises(AssistantError) as exc:
        await svc.assist(uuid.uuid4(), "user", "expand", "   ")
    assert exc.value.code == "EMPTY_CONTENT"


@pytest.mark.asyncio
async def test_assist_compare_versions_requires_selection():
    svc = AssistantService(_session())
    with pytest.raises(AssistantError) as exc:
        await svc.assist(uuid.uuid4(), "user", "compare_versions", "version A text")
    assert exc.value.code == "SELECTION_REQUIRED"


@pytest.mark.asyncio
async def test_assist_returns_proposal_and_diff():
    """Full-rewrite actions return proposal + unified diff, never silent overwrite."""
    completion = MagicMock()
    completion.text = "improved text here"
    completion.prompt_tokens = 10
    completion.completion_tokens = 5
    entry = MagicMock()
    entry.model_name = "fake-model"
    entry.provider_name = "fake"

    with (
        patch("app.application.assistant_service.ModelRouter") as MockRouter,
        patch("app.application.assistant_service.CustomProviderService"),
    ):
        MockRouter.return_value.generate = AsyncMock(return_value=(completion, entry))
        svc = AssistantService(_session())
        result = await svc.assist(uuid.uuid4(), "user", "grammar_tone", "origional text")

    assert result["action"] == "grammar_tone"
    assert result["proposal"] == "improved text here"
    assert result["isFullRewrite"] is True
    assert "origional" in result["diff"] or "improved" in result["diff"]
    assert result["model"] == "fake-model"


@pytest.mark.asyncio
async def test_assist_analysis_action_no_diff():
    completion = MagicMock()
    completion.text = "- claim 1 needs checking"
    completion.prompt_tokens = 10
    completion.completion_tokens = 5
    entry = MagicMock()
    entry.model_name = "m"
    entry.provider_name = "p"

    with (
        patch("app.application.assistant_service.ModelRouter") as MockRouter,
        patch("app.application.assistant_service.CustomProviderService"),
    ):
        MockRouter.return_value.generate = AsyncMock(return_value=(completion, entry))
        svc = AssistantService(_session())
        result = await svc.assist(uuid.uuid4(), "user", "verify_claims", "some claims")

    assert result["isFullRewrite"] is False
    assert result["diff"] == ""


# ---- prompt library ----


@pytest.mark.asyncio
async def test_create_prompt_name_taken():
    svc = PromptLibraryService(_session(first={"id": uuid.uuid4()}))
    with pytest.raises(PromptLibraryError) as exc:
        await svc.create_prompt(uuid.uuid4(), name="dup", description=None, template="t")
    assert exc.value.code == "NAME_TAKEN"


@pytest.mark.asyncio
async def test_create_community_prompt_pending():
    session = _session(first=None)
    svc = PromptLibraryService(session)
    user_id = uuid.uuid4()
    # get_prompt after insert returns a row
    row = {
        "id": uuid.uuid4(),
        "name": "my prompt",
        "description": None,
        "owner_id": user_id,
        "visibility": "shared",
        "category": None,
        "tags": [],
        "examples": [],
        "rating": 0,
        "rating_count": 0,
        "uses_count": 0,
        "safety_status": "pending",
        "created_by": "user",
        "created_at": None,
        "updated_at": None,
        "version_count": 1,
        "is_favourite": False,
    }
    session.execute = AsyncMock(
        side_effect=[
            MagicMock(first=MagicMock(return_value=None)),  # name check
            MagicMock(),  # INSERT prompt
            MagicMock(),  # INSERT version
            MagicMock(
                mappings=MagicMock(return_value=MagicMock(first=MagicMock(return_value=row)))
            ),
        ]
    )
    result = await svc.create_prompt(
        user_id,
        name="my prompt",
        description=None,
        template="t",
        submit_community=True,
    )
    assert result["safetyStatus"] == "pending"
    assert result["visibility"] == "shared"


@pytest.mark.asyncio
async def test_rate_validates_range():
    svc = PromptLibraryService(_session())
    with pytest.raises(PromptLibraryError) as exc:
        await svc.rate(uuid.uuid4(), uuid.uuid4(), 9)
    assert exc.value.code == "BAD_RATING"


@pytest.mark.asyncio
async def test_delete_platform_prompt_forbidden():
    row = {"id": uuid.uuid4(), "owner_id": None, "visibility": "platform", "created_by": "platform"}
    svc = PromptLibraryService(_session(first=row))
    with pytest.raises(PromptLibraryError) as exc:
        await svc.delete_prompt(uuid.uuid4(), row["id"])
    assert exc.value.code == "FORBIDDEN"


@pytest.mark.asyncio
async def test_moderate_approve():
    session = _session(first={"id": uuid.uuid4(), "owner_id": uuid.uuid4()})
    svc = PromptLibraryService(session)
    result = await svc.moderate(uuid.uuid4(), approve=True)
    assert result["safetyStatus"] == "approved"
