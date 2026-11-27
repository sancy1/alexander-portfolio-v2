-- Migration: Create content, media, config, and analytics tables for landing-page-service
-- This enables real data persistence instead of hardcoded responses

-- Content sections table
CREATE TABLE IF NOT EXISTS landing_page.content_sections (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    section_type VARCHAR(50) NOT NULL,
    content JSONB NOT NULL,
    is_published BOOLEAN NOT NULL DEFAULT true,
    display_order INTEGER NOT NULL DEFAULT 0,
    version INTEGER NOT NULL DEFAULT 1,
    created_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT NOW(),
    updated_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT NOW(),
    updated_by UUID
);

-- Indexes for content_sections
CREATE INDEX IF NOT EXISTS idx_content_sections_type ON landing_page.content_sections(section_type);
CREATE INDEX IF NOT EXISTS idx_content_sections_published ON landing_page.content_sections(is_published);
CREATE INDEX IF NOT EXISTS idx_content_sections_type_order ON landing_page.content_sections(section_type, display_order);

-- Media assets table
CREATE TABLE IF NOT EXISTS landing_page.media_assets (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    file_name VARCHAR(255) NOT NULL,
    content_type VARCHAR(100) NOT NULL,
    file_size BIGINT NOT NULL,
    storage_provider VARCHAR(50) NOT NULL,
    storage_path VARCHAR(500) NOT NULL,
    public_url VARCHAR(1000) NOT NULL,
    category VARCHAR(50) NOT NULL,
    alt_text VARCHAR(500),
    is_active BOOLEAN NOT NULL DEFAULT true,
    version INTEGER NOT NULL DEFAULT 1,
    created_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT NOW(),
    updated_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT NOW(),
    uploaded_by UUID
);

-- Indexes for media_assets
CREATE INDEX IF NOT EXISTS idx_media_assets_category ON landing_page.media_assets(category);
CREATE INDEX IF NOT EXISTS idx_media_assets_active ON landing_page.media_assets(is_active);
CREATE INDEX IF NOT EXISTS idx_media_assets_provider ON landing_page.media_assets(storage_provider);

-- Site configs table
CREATE TABLE IF NOT EXISTS landing_page.site_configs (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    config_key VARCHAR(100) NOT NULL UNIQUE,
    config_value JSONB NOT NULL,
    description VARCHAR(500),
    is_active BOOLEAN NOT NULL DEFAULT true,
    version INTEGER NOT NULL DEFAULT 1,
    created_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT NOW(),
    updated_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT NOW(),
    updated_by UUID
);

-- Indexes for site_configs
CREATE INDEX IF NOT EXISTS idx_site_configs_key ON landing_page.site_configs(config_key);
CREATE INDEX IF NOT EXISTS idx_site_configs_active ON landing_page.site_configs(is_active);

-- Analytics events table
CREATE TABLE IF NOT EXISTS landing_page.analytics_events (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    event_type VARCHAR(50) NOT NULL,
    page_path VARCHAR(500),
    content_section VARCHAR(50),
    session_id VARCHAR(100),
    user_id UUID,
    user_type VARCHAR(20),
    ip_address VARCHAR(45),
    user_agent VARCHAR(500),
    referrer VARCHAR(1000),
    metadata JSONB,
    event_time TIMESTAMP WITH TIME ZONE NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT NOW()
);

-- Indexes for analytics_events
CREATE INDEX IF NOT EXISTS idx_analytics_events_type ON landing_page.analytics_events(event_type);
CREATE INDEX IF NOT EXISTS idx_analytics_events_time ON landing_page.analytics_events(event_time);
CREATE INDEX IF NOT EXISTS idx_analytics_events_session ON landing_page.analytics_events(session_id);
CREATE INDEX IF NOT EXISTS idx_analytics_events_user ON landing_page.analytics_events(user_id);
CREATE INDEX IF NOT EXISTS idx_analytics_events_section ON landing_page.analytics_events(content_section);

-- Comments
COMMENT ON TABLE landing_page.content_sections IS 'Stores landing page content sections (intro, identity, story, etc.)';
COMMENT ON TABLE landing_page.media_assets IS 'Stores media assets (images, videos, documents) for the landing page';
COMMENT ON TABLE landing_page.site_configs IS 'Stores site-wide configuration settings';
COMMENT ON TABLE landing_page.analytics_events IS 'Tracks analytics events for the landing page';
