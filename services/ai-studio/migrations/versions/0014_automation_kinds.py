"""automation_schedules: kind + content fields for hands-free posts (S19)"""
from __future__ import annotations

from alembic import op

revision = "0014_automation_kinds"
down_revision = "0013_automation"
branch_labels = None
depends_on = None


def upgrade() -> None:
    op.execute(
        "ALTER TABLE ai_studio.automation_schedules ADD COLUMN IF NOT EXISTS kind varchar(20) NOT NULL DEFAULT 'ai'"
    )
    op.execute(
        "ALTER TABLE ai_studio.automation_schedules ADD COLUMN IF NOT EXISTS title varchar(300)"
    )
    op.execute(
        "ALTER TABLE ai_studio.automation_schedules ADD COLUMN IF NOT EXISTS body_markdown text"
    )
    op.execute(
        "ALTER TABLE ai_studio.automation_schedules ADD COLUMN IF NOT EXISTS excerpt text"
    )


def downgrade() -> None:
    op.execute("ALTER TABLE ai_studio.automation_schedules DROP COLUMN IF EXISTS excerpt")
    op.execute("ALTER TABLE ai_studio.automation_schedules DROP COLUMN IF EXISTS body_markdown")
    op.execute("ALTER TABLE ai_studio.automation_schedules DROP COLUMN IF EXISTS title")
    op.execute("ALTER TABLE ai_studio.automation_schedules DROP COLUMN IF EXISTS kind")
