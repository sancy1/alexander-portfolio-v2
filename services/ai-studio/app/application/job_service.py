"""Generation job service (S15) — enqueue, poll, execute via ModelRouter."""

from __future__ import annotations

import json
import uuid
from dataclasses import dataclass
from datetime import datetime

import structlog
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.application.custom_provider_service import CustomProviderService
from app.application.model_router import AllModelsRateLimitedError, ModelRouter
from app.application.usage_service import UsageLimitExceeded, UsageService

logger = structlog.get_logger("job_service")


class JobError(Exception):
    def __init__(self, code: str, message: str, status: int = 400):
        super().__init__(message)
        self.code = code
        self.status = status


@dataclass
class JobView:
    id: uuid.UUID
    status: str
    prompt: str
    role: str
    result_text: str | None
    error_code: str | None
    error_message: str | None
    provider: str | None
    model: str | None
    prompt_tokens: int
    completion_tokens: int
    title: str | None
    blog_post_id: uuid.UUID | None
    blog_status: str | None
    duplicate_warning: dict | None
    created_at: datetime
    finished_at: datetime | None


def _row_to_view(r) -> JobView:
    return JobView(
        id=r["id"],
        status=r["status"],
        prompt=r["prompt"],
        role=r["role"],
        result_text=r["result_text"],
        error_code=r["error_code"],
        error_message=r["error_message"],
        provider=r["provider"],
        model=r["model"],
        prompt_tokens=r["prompt_tokens"],
        completion_tokens=r["completion_tokens"],
        title=r.get("title"),
        blog_post_id=r.get("blog_post_id"),
        blog_status=r.get("blog_status"),
        duplicate_warning=r.get("duplicate_warning"),
        created_at=r["created_at"],
        finished_at=r["finished_at"],
    )


_JOB_COLS = """
    id, status, prompt, role, result_text, error_code, error_message,
    provider, model, prompt_tokens, completion_tokens, title, blog_post_id,
    blog_status, duplicate_warning, created_at, finished_at
"""


class JobService:
    def __init__(self, session: AsyncSession) -> None:
        self._session = session

    async def enqueue(
        self,
        user_id: uuid.UUID,
        prompt: str,
        role: str = "primary",
        max_tokens: int | None = None,
        temperature: float = 0.7,
        correlation_id: uuid.UUID | None = None,
        user_type: str = "user",
        context_post_ids: list[str] | None = None,
        title: str | None = None,
        image_mode: str | None = None,
        image_prompt: str | None = None,
    ) -> JobView:
        """Reserve allowance slot + insert queued job atomically."""
        usage = UsageService(self._session)
        await usage.reserve_job_slot(user_id)  # raises UsageLimitExceeded
        await usage.check_allowance(user_id)

        row = (
            (
                await self._session.execute(
                    text(
                        f"""
                    INSERT INTO ai_studio.generation_jobs
                        (user_id, prompt, role, max_tokens, temperature,
                         correlation_id, user_type, context_post_ids, title,
                         image_mode, image_prompt)
                    VALUES (:uid, :prompt, :role, :max_tokens, :temp, :corr, :utype,
                            CAST(:ctx AS jsonb), :title, :img_mode, :img_prompt)
                    RETURNING {_JOB_COLS}
                    """
                    ),
                    {
                        "uid": user_id,
                        "prompt": prompt,
                        "role": role,
                        "max_tokens": max_tokens,
                        "temp": temperature,
                        "corr": correlation_id,
                        "utype": user_type,
                        "ctx": json.dumps(context_post_ids or []),
                        "title": title,
                        "img_mode": image_mode,
                        "img_prompt": image_prompt,
                    },
                )
            )
            .mappings()
            .one()
        )
        await self._session.commit()
        from app.core.metrics import metrics

        metrics.incr("jobs_enqueued")
        await self.emit_event(row["id"], "queued", {"role": role})
        return _row_to_view(row)

    async def emit_event(self, job_id: uuid.UUID, event_type: str, data: dict) -> None:
        """Persist a job event with monotonic per-job seq (SSE replay source)."""
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.ai_job_events (job_id, seq, event_type, data)
                SELECT :jid, COALESCE(MAX(seq), 0) + 1, :etype, CAST(:data AS jsonb)
                FROM ai_studio.ai_job_events WHERE job_id = :jid
                """
            ),
            {"jid": job_id, "etype": event_type, "data": json.dumps(data)},
        )

    async def get_events(
        self, job_id: uuid.UUID, after_seq: int = 0, limit: int = 200
    ) -> list[dict]:
        rows = (
            (
                await self._session.execute(
                    text(
                        """
                    SELECT seq, event_type, data, created_at
                    FROM ai_studio.ai_job_events
                    WHERE job_id = :jid AND seq > :after
                    ORDER BY seq LIMIT :lim
                    """
                    ),
                    {"jid": job_id, "after": after_seq, "lim": limit},
                )
            )
            .mappings()
            .all()
        )
        return [
            {
                "seq": r["seq"],
                "type": r["event_type"],
                "data": r["data"],
                "createdAt": r["created_at"].isoformat() if r["created_at"] else None,
            }
            for r in rows
        ]

    async def retry(self, user_id: uuid.UUID, job_id: uuid.UUID) -> JobView:
        """Requeue a failed/cancelled job (attempts reset)."""
        row = (
            (
                await self._session.execute(
                    text(
                        f"""
                    UPDATE ai_studio.generation_jobs
                    SET status = 'queued', attempts = 0, error_code = NULL,
                        error_message = NULL, result_text = NULL,
                        started_at = NULL, finished_at = NULL, updated_at = now()
                    WHERE id = :id AND user_id = :uid
                      AND status IN ('failed', 'cancelled')
                    RETURNING {_JOB_COLS}
                    """
                    ),
                    {"id": job_id, "uid": user_id},
                )
            )
            .mappings()
            .first()
        )
        if not row:
            raise JobError("JOB_NOT_RETRYABLE", "job not found or not in a retryable state", 409)
        await self._session.commit()
        await self.emit_event(job_id, "retried", {})
        await self._session.commit()
        return _row_to_view(row)

    async def save_artifact(self, job_id: uuid.UUID, kind: str, data: dict) -> None:
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.ai_job_artifacts (job_id, kind, data)
                VALUES (:jid, :kind, CAST(:data AS jsonb))
                """
            ),
            {"jid": job_id, "kind": kind, "data": json.dumps(data)},
        )
        await self._session.commit()

    async def list_artifacts(self, job_id: uuid.UUID) -> list[dict]:
        rows = (
            (
                await self._session.execute(
                    text(
                        """
                    SELECT kind, data, created_at FROM ai_studio.ai_job_artifacts
                    WHERE job_id = :jid ORDER BY created_at
                    """
                    ),
                    {"jid": job_id},
                )
            )
            .mappings()
            .all()
        )
        return [
            {
                "kind": r["kind"],
                "data": r["data"],
                "createdAt": r["created_at"].isoformat() if r["created_at"] else None,
            }
            for r in rows
        ]

    async def get(self, user_id: uuid.UUID, job_id: uuid.UUID) -> JobView:
        row = (
            (
                await self._session.execute(
                    text(
                        f"""
                    SELECT {_JOB_COLS} FROM ai_studio.generation_jobs
                    WHERE id = :id AND user_id = :uid
                    """
                    ),
                    {"id": job_id, "uid": user_id},
                )
            )
            .mappings()
            .first()
        )
        if not row:
            raise JobError("JOB_NOT_FOUND", "job not found", 404)
        return _row_to_view(row)

    async def list_jobs(
        self, user_id: uuid.UUID, limit: int = 20, status: str | None = None
    ) -> list[JobView]:
        sql = f"SELECT {_JOB_COLS} FROM ai_studio.generation_jobs WHERE user_id = :uid"
        params: dict = {"uid": user_id, "lim": limit}
        if status:
            sql += " AND status = :status"
            params["status"] = status
        sql += " ORDER BY created_at DESC LIMIT :lim"
        rows = (await self._session.execute(text(sql), params)).mappings().all()
        return [_row_to_view(r) for r in rows]

    async def cancel(self, user_id: uuid.UUID, job_id: uuid.UUID) -> JobView:
        row = (
            (
                await self._session.execute(
                    text(
                        f"""
                    UPDATE ai_studio.generation_jobs
                    SET status = 'cancelled', finished_at = now(), updated_at = now()
                    WHERE id = :id AND user_id = :uid AND status = 'queued'
                    RETURNING {_JOB_COLS}
                    """
                    ),
                    {"id": job_id, "uid": user_id},
                )
            )
            .mappings()
            .first()
        )
        if not row:
            raise JobError("JOB_NOT_CANCELLABLE", "job not found or already running", 409)
        await self._session.commit()
        return _row_to_view(row)

    # ---- worker-side execution ----

    async def claim_next(self) -> dict | None:
        """Atomically claim one queued job (SKIP LOCKED for multi-worker safety)."""
        row = (
            (
                await self._session.execute(
                    text(
                        """
                    UPDATE ai_studio.generation_jobs
                    SET status = 'running', started_at = now(),
                        attempts = attempts + 1, updated_at = now()
                    WHERE id = (
                        SELECT id FROM ai_studio.generation_jobs
                        WHERE status = 'queued'
                        ORDER BY created_at
                        LIMIT 1
                        FOR UPDATE SKIP LOCKED
                    )
                    RETURNING id, user_id, user_type, prompt, role, max_tokens, temperature,
                              attempts, max_attempts, correlation_id
                    """
                    )
                )
            )
            .mappings()
            .first()
        )
        await self._session.commit()
        if row:
            await self.emit_event(row["id"], "running", {"attempt": row["attempts"]})
            await self._session.commit()
        return dict(row) if row else None

    async def execute_job(self, job: dict) -> None:
        """Run one claimed job through the router; record usage + outbox event."""
        job_id = job["id"]
        user_id = job["user_id"]
        try:
            from app.core.config import get_settings

            settings = get_settings()
            api_keys = {
                k: v
                for k, v in {
                    "openai": settings.openai_api_key,
                    "anthropic": settings.anthropic_api_key,
                    "groq": settings.groq_api_key,
                }.items()
                if v
            }
            router = ModelRouter(
                self._session,
                api_keys=api_keys,
                user_id=user_id,
                custom_service=CustomProviderService(self._session),
                include_admin_models=(job.get("user_type") == "admin"),
            )
            # S32: semantic duplicate check before generation (review signal only).
            await self._duplicate_check(
                job["id"], job["prompt"], job["prompt"], stage="pre_generation"
            )

            # S33: research step — search + fetch sources, enrich the prompt.
            effective_prompt = job["prompt"]
            try:
                from app.application.research_service import ResearchService

                research_ctx, _sources = await ResearchService(self._session).research(
                    job["id"], job["prompt"]
                )
                if research_ctx:
                    effective_prompt = f"{job['prompt']}\n\n{research_ctx}"
            except Exception as exc:  # noqa: BLE001 — research is best-effort
                logger.warning("research step failed", job_id=str(job_id), error=str(exc))

            # S35: user generation rules (prompt prefix/suffix).
            try:
                from app.application.user_settings_service import UserSettingsService

                rules = await UserSettingsService(self._session).enabled_rules(user_id)
                for rule in rules:
                    cfg = rule.get("config") or {}
                    if rule["rule_type"] == "prompt_prefix" and cfg.get("text"):
                        effective_prompt = f"{cfg['text']}\n\n{effective_prompt}"
                    elif rule["rule_type"] == "prompt_suffix" and cfg.get("text"):
                        effective_prompt = f"{effective_prompt}\n\n{cfg['text']}"
            except Exception as exc:  # noqa: BLE001 — rules are best-effort
                logger.warning("generation rules failed", job_id=str(job_id), error=str(exc))

            completion, entry = await router.generate(
                effective_prompt,
                role=job["role"],
                max_tokens=job["max_tokens"],
                temperature=float(job["temperature"]),
            )
            usage = UsageService(self._session)
            await usage.record_usage(
                user_id,
                entry.provider_name,
                entry.model_name,
                completion.prompt_tokens,
                completion.completion_tokens,
                job_id=job_id,
                source="byok" if entry.custom else "platform",
            )
            await self._finish(
                job_id,
                status="succeeded",
                result=completion.text,
                provider=entry.provider_name,
                model=entry.model_name,
                pt=completion.prompt_tokens,
                ct=completion.completion_tokens,
            )
            await self.emit_event(
                job_id,
                "succeeded",
                {
                    "provider": entry.provider_name,
                    "model": entry.model_name,
                    "promptTokens": completion.prompt_tokens,
                    "completionTokens": completion.completion_tokens,
                },
            )
            await self._session.commit()
            from app.core.metrics import metrics

            metrics.incr("jobs_succeeded")
            metrics.incr("tokens_prompt", completion.prompt_tokens)
            metrics.incr("tokens_completion", completion.completion_tokens)
            # S35: content scoring (best-effort).
            try:
                from app.application.scoring_service import ScoringService

                await ScoringService(self._session).score_job(
                    job_id, user_id, job.get("title") or job["prompt"][:80], completion.text
                )
            except Exception as exc:  # noqa: BLE001 — scoring is best-effort
                logger.warning("content scoring failed", job_id=str(job_id), error=str(exc))
            await self._emit_completed(
                job_id, user_id, entry.provider_name, entry.model_name, completion
            )
            seo = await self._seo_pass(job, user_id, completion.text)
            await self._hand_off_to_blog(job, user_id, completion.text, seo)
        except AllModelsRateLimitedError as exc:
            await self._fail_or_retry(job, "RATE_LIMITED", str(exc)[:500])
            await self.emit_event(
                job_id,
                "retrying" if job["attempts"] < job["max_attempts"] else "failed",
                {"code": "RATE_LIMITED"},
            )
            await self._session.commit()
        except UsageLimitExceeded as exc:
            await self._finish(
                job_id, status="failed", error_code=exc.code, error_message=str(exc)[:500]
            )
        except Exception as exc:  # job-level failure boundary
            logger.exception("job failed", job_id=str(job_id))
            await self._fail_or_retry(job, "GENERATION_FAILED", str(exc)[:500])
            await self.emit_event(
                job_id,
                "retrying" if job["attempts"] < job["max_attempts"] else "failed",
                {"code": "GENERATION_FAILED"},
            )
            await self._session.commit()

    async def _duplicate_check(
        self, job_id: uuid.UUID, title: str, body_text: str, *, stage: str
    ) -> None:
        """Run the S32 duplicate review signal; never fails the job."""
        try:
            from app.application.content_index_service import ContentIndexService

            report = await ContentIndexService(self._session).check_duplicates(title, body_text)
            if report.checked:
                await ContentIndexService(self._session).record_job_check(job_id, stage, report)
                if report.is_duplicate:
                    logger.info(
                        "duplicate warning recorded",
                        job_id=str(job_id),
                        stage=stage,
                        matches=len(report.matches),
                    )
        except Exception as exc:  # noqa: BLE001 — review signal must not break the pipeline
            logger.warning(
                "duplicate check failed", job_id=str(job_id), stage=stage, error=str(exc)
            )

    async def _apply_citations(self, job_id: uuid.UUID, text_body: str) -> str:
        """S33: validate [n] citations against fetched sources; strip invented
        refs, append a '## Sources' section, and record a citation_check event."""
        try:
            from app.agents.tools.sources import (
                render_sources_section,
                strip_invented_citations,
                validate_citations,
            )
            from app.application.research_service import ResearchService

            sources = await ResearchService(self._session).get_sources(job_id)
            if not sources:
                return text_body
            report = validate_citations(text_body, sources)
            if report["invented"]:
                logger.warning(
                    "invented citations stripped",
                    job_id=str(job_id),
                    invented=report["invented"],
                )
                text_body = strip_invented_citations(text_body, report["invented"])
            await self.emit_event(
                job_id,
                "citation_check",
                {
                    "valid": report["valid"],
                    "invented": report["invented"],
                    "uncitedSources": report["uncited_sources"],
                    "sourceCount": len(sources),
                },
            )
            return text_body + render_sources_section(sources)
        except Exception as exc:  # noqa: BLE001 — citations are best-effort
            logger.warning("citation pass failed", job_id=str(job_id), error=str(exc))
            return text_body

    # ---- S18: Blog handoff ----

    @staticmethod
    def _derive_title(prompt: str, text: str, explicit: str | None = None) -> str:
        if explicit:
            return explicit[:300]
        for line in text.splitlines():
            line = line.strip()
            if line.startswith("#"):
                return line.lstrip("#").strip()[:300]
        return prompt[:300] or "Untitled"

    async def _seo_pass(self, job: dict, user_id: uuid.UUID, text_body: str) -> dict | None:
        """Generate SEO metadata (meta title/description, slug, tags); non-fatal."""
        try:
            from app.application.custom_provider_service import CustomProviderService
            from app.application.model_router import ModelRouter
            from app.application.prompt_service import PromptService
            from app.core.config import get_settings

            title = self._derive_title(job["prompt"], text_body)
            rendered = await PromptService(self._session).render(
                "seo",
                {
                    "title": title,
                    "excerpt": " ".join(text_body.split())[:500],
                },
            )
            settings = get_settings()
            api_keys = {
                k: v
                for k, v in {
                    "openai": settings.openai_api_key,
                    "anthropic": settings.anthropic_api_key,
                    "groq": settings.groq_api_key,
                }.items()
                if v
            }
            router = ModelRouter(
                self._session,
                api_keys=api_keys,
                user_id=user_id,
                custom_service=CustomProviderService(self._session),
                include_admin_models=(job.get("user_type") == "admin"),
            )
            completion, _ = await router.generate(rendered, role=job["role"], max_tokens=512)
            seo = {"text": completion.text, "title": title}
            await self.save_artifact(job["id"], "seo", seo)
            await self.emit_event(job["id"], "seo_generated", {})
            await self._session.commit()
            return seo
        except Exception as exc:  # SEO is best-effort
            logger.warning("seo pass failed", job_id=str(job["id"]), error=str(exc))
            return None

    async def _generate_and_attach_image(
        self, job_id: uuid.UUID, user_id: uuid.UUID, post_id: str, prompt: str
    ) -> None:
        """S37: generate a cover image and attach it to the Blog draft. Best-effort."""
        try:
            from app.application.image_service import ImageService

            svc = ImageService(self._session)
            gen = await svc.generate(user_id, prompt, job_id=job_id)
            await svc.attach(uuid.UUID(gen["imageId"]), user_id, post_id=uuid.UUID(post_id))
            await self.emit_event(job_id, "image_attached", {"postId": post_id})
        except Exception as exc:  # noqa: BLE001 — image failure must not fail the job
            logger.warning("image generate/attach failed", job_id=str(job_id), error=str(exc))

    async def _hand_off_to_blog(
        self, job: dict, user_id: uuid.UUID, text_body: str, seo: dict | None = None
    ) -> None:
        """Create a Blog draft via internal API; idempotent on job_id."""
        from app.infrastructure.blog_client import get_blog_client

        job_id = job["id"]
        try:
            row = (
                await self._session.execute(
                    text(
                        "SELECT title, prompt, image_mode, image_prompt "
                        "FROM ai_studio.generation_jobs WHERE id = :id"
                    ),
                    {"id": job_id},
                )
            ).first()
            title = self._derive_title(job["prompt"], text_body, row[0] if row else None)
            image_mode = row[2] if row is not None and len(row) > 2 else None
            image_prompt = row[3] if row is not None and len(row) > 3 else None
            excerpt = " ".join(text_body.split())[:300]
            if seo and seo.get("text"):
                # prefer SEO meta description line if present
                for line in seo["text"].splitlines():
                    if "description" in line.lower() and ":" in line:
                        excerpt = line.split(":", 1)[1].strip()[:300]
                        break
            # S33: citation validation + sources section on the draft body.
            text_body = await self._apply_citations(job_id, text_body)

            payload = {
                "job_id": str(job_id),
                "user_id": str(user_id),
                "origin": "ai_assisted",
                "result": {
                    "title": title,
                    "body_markdown": text_body,
                    "excerpt": excerpt,
                },
                "usage": {
                    "provider": job.get("provider"),
                    "model": job.get("model"),
                },
            }
            # S32: re-check against the index right before hand-off.
            await self._duplicate_check(job_id, title, text_body, stage="pre_handoff")
            resp = await get_blog_client().create_draft(payload)
            post_id = resp.get("post_id") or resp.get("postId")
            # S37: image_mode=generate → produce cover image and attach to draft.
            if image_mode == "generate" and post_id:
                await self._generate_and_attach_image(
                    job_id, user_id, post_id, image_prompt or title
                )
            await self._session.execute(
                text(
                    """
                    UPDATE ai_studio.generation_jobs
                    SET blog_post_id = :pid, blog_status = :st, updated_at = now()
                    WHERE id = :id
                    """
                ),
                {"pid": post_id, "st": resp.get("status", "draft"), "id": job_id},
            )
            await self.emit_event(job_id, "blog_draft_created", {"postId": post_id})
            await self._session.commit()
            from app.core.metrics import metrics

            metrics.incr("blog_handoffs_ok")
        except Exception as exc:  # handoff failure must not fail the job
            logger.warning("blog handoff failed", job_id=str(job_id), error=str(exc))
            await self._session.execute(
                text(
                    "UPDATE ai_studio.generation_jobs SET blog_status = 'handoff_failed', updated_at = now() WHERE id = :id"
                ),
                {"id": job_id},
            )
            await self.emit_event(job_id, "handoff_failed", {"error": str(exc)[:200]})
            await self._session.commit()
            from app.core.metrics import metrics

            metrics.incr("blog_handoffs_failed")

    async def reconcile_handoffs(self, limit: int = 10) -> int:
        """Retry Blog draft creation for succeeded jobs missing a post (idempotent)."""
        rows = (
            (
                await self._session.execute(
                    text(
                        """
                    SELECT id, user_id, prompt, result_text FROM ai_studio.generation_jobs
                    WHERE status = 'succeeded' AND blog_post_id IS NULL
                      AND (blog_status IS NULL OR blog_status = 'handoff_failed')
                    ORDER BY finished_at LIMIT :lim
                    """
                    ),
                    {"lim": limit},
                )
            )
            .mappings()
            .all()
        )
        for r in rows:
            await self._hand_off_to_blog(
                {"id": r["id"], "prompt": r["prompt"], "provider": None, "model": None},
                r["user_id"],
                r["result_text"] or "",
            )
        return len(rows)

    async def _fail_or_retry(self, job: dict, code: str, message: str) -> None:
        if job["attempts"] < job["max_attempts"]:
            await self._session.execute(
                text(
                    """
                    UPDATE ai_studio.generation_jobs
                    SET status = 'queued', error_code = :code,
                        error_message = :msg, updated_at = now()
                    WHERE id = :id
                    """
                ),
                {"id": job["id"], "code": code, "msg": message},
            )
        else:
            await self._finish(job["id"], status="failed", error_code=code, error_message=message)
        await self._session.commit()

    async def _finish(
        self,
        job_id: uuid.UUID,
        *,
        status: str,
        result: str | None = None,
        error_code: str | None = None,
        error_message: str | None = None,
        provider: str | None = None,
        model: str | None = None,
        pt: int = 0,
        ct: int = 0,
    ) -> None:
        await self._session.execute(
            text(
                """
                UPDATE ai_studio.generation_jobs
                SET status = :status, result_text = :result, error_code = :ecode,
                    error_message = :emsg, provider = :provider, model = :model,
                    prompt_tokens = :pt, completion_tokens = :ct,
                    finished_at = now(), updated_at = now()
                WHERE id = :id
                """
            ),
            {
                "id": job_id,
                "status": status,
                "result": result,
                "ecode": error_code,
                "emsg": error_message,
                "provider": provider,
                "model": model,
                "pt": pt,
                "ct": ct,
            },
        )
        await self._session.commit()

    async def _emit_completed(
        self, job_id: uuid.UUID, user_id: uuid.UUID, provider: str, model: str, completion
    ) -> None:
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.ai_outbox_messages
                    (event_id, event_type, routing_key, source_service,
                     correlation_id, payload)
                VALUES (:eid, 'ai.generation.completed', 'ai.generation',
                        'ai-studio', :corr, CAST(:payload AS jsonb))
                """
            ),
            {
                "eid": uuid.uuid4(),
                "corr": job_id,
                "payload": json.dumps(
                    {
                        "jobId": str(job_id),
                        "userId": str(user_id),
                        "provider": provider,
                        "model": model,
                        "promptTokens": completion.prompt_tokens,
                        "completionTokens": completion.completion_tokens,
                        "text": completion.text[:2000],
                    }
                ),
            },
        )
        await self._session.commit()
