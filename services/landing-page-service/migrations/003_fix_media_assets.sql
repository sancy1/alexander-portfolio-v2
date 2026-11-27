-- Check and fix media_assets table structure
-- Drop and recreate if needed

-- First, check if table exists and drop it if it does
DROP TABLE IF EXISTS landing_page.media_assets CASCADE;

-- Recreate the table with correct structure
CREATE TABLE landing_page.media_assets (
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

-- Create indexes
CREATE INDEX IF NOT EXISTS idx_media_assets_category ON landing_page.media_assets(category);
CREATE INDEX IF NOT EXISTS idx_media_assets_active ON landing_page.media_assets(is_active);
CREATE INDEX IF NOT EXISTS idx_media_assets_provider ON landing_page.media_assets(storage_provider);

-- Add comment
COMMENT ON TABLE landing_page.media_assets IS 'Stores media assets (images, videos, documents) for the landing page';
