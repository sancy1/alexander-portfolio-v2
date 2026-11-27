SET search_path TO notification;
--
-- PostgreSQL database dump
--

\restrict NDdEqmSnOcdkNgBjfi3VLxcL7HcAa5KjuhR35eEepImbcYtw8a581CIf1UFEsF9

-- Dumped from database version 18.6 (c5250a2)
-- Dumped by pg_dump version 18.6

SET statement_timeout = 0;
SET lock_timeout = 0;
SET idle_in_transaction_session_timeout = 0;
SET transaction_timeout = 0;
SET client_encoding = 'UTF8';
SET standard_conforming_strings = on;
SELECT pg_catalog.set_config('search_path', '', false);
SET check_function_bodies = false;
SET xmloption = content;
SET client_min_messages = warning;
SET row_security = off;

--
-- Name: fn_archive_old_outbox_messages(integer); Type: FUNCTION; Schema: public; Owner: -
--

CREATE FUNCTION notification.fn_archive_old_outbox_messages(retention_days integer DEFAULT 7) RETURNS integer
    LANGUAGE plpgsql
    AS $$

DECLARE

    archived_count INTEGER := 0;

BEGIN

    DELETE FROM outbox_messages

    WHERE status = 'sent' 

      AND published_at < (CURRENT_TIMESTAMP - (retention_days || ' days')::INTERVAL);

      

    GET DIAGNOSTICS archived_count = ROW_COUNT;

    RETURN archived_count;

END;

$$;


--
-- Name: fn_auto_archive_read_notifications(); Type: FUNCTION; Schema: public; Owner: -
--

CREATE FUNCTION notification.fn_auto_archive_read_notifications() RETURNS integer
    LANGUAGE plpgsql
    AS $$

DECLARE

    archived_count INTEGER := 0;

BEGIN

    WITH to_archive AS (

        SELECT n.id

        FROM notifications n

        INNER JOIN user_notification_preferences p ON n.user_id = p.user_id

        WHERE n.is_read = TRUE 

          AND n.is_archived = FALSE 

          AND n.is_deleted = FALSE 

          AND p.auto_archive_read_days IS NOT NULL 

          AND n.read_at < (CURRENT_TIMESTAMP - (p.auto_archive_read_days || ' days')::INTERVAL)

        LIMIT 1000

    )

    UPDATE notifications n

    SET 

        is_archived = TRUE,

        archived_at = CURRENT_TIMESTAMP

    FROM to_archive ta

    WHERE n.id = ta.id;

    

    GET DIAGNOSTICS archived_count = ROW_COUNT;

    RETURN archived_count;

END;

$$;


--
-- Name: fn_auto_delete_expired_notifications(); Type: FUNCTION; Schema: public; Owner: -
--

CREATE FUNCTION notification.fn_auto_delete_expired_notifications() RETURNS integer
    LANGUAGE plpgsql
    AS $$

DECLARE

    deleted_count INTEGER := 0;

BEGIN

    WITH to_soft_delete AS (

        SELECT id

        FROM notifications

        WHERE expires_at IS NOT NULL 

          AND expires_at < CURRENT_TIMESTAMP 

          AND is_deleted = FALSE

        LIMIT 5000

    )

    UPDATE notifications n

    SET 

        is_deleted = TRUE,

        deleted_at = CURRENT_TIMESTAMP

    FROM to_soft_delete td

    WHERE n.id = td.id;

    

    GET DIAGNOSTICS deleted_count = ROW_COUNT;

    RETURN deleted_count;

END;

$$;


--
-- Name: fn_get_notification_stats(uuid, integer); Type: FUNCTION; Schema: public; Owner: -
--

CREATE FUNCTION notification.fn_get_notification_stats(p_user_id uuid DEFAULT NULL::uuid, p_days_back integer DEFAULT 30) RETURNS jsonb
    LANGUAGE plpgsql
    AS $$

DECLARE

    result JSONB;

    v_by_service JSONB;

BEGIN

    -- Separate aggregation query block to prevent GROUP BY collision boundaries

    SELECT COALESCE(jsonb_object_agg(src, stats), '{}'::jsonb)

    INTO v_by_service

    FROM (

        SELECT 

            COALESCE(source_service, 'unknown') as src,

            jsonb_build_object(

                'count', COUNT(*),

                'unread', COUNT(*) FILTER (WHERE is_read = FALSE AND is_deleted = FALSE)

            ) as stats

        FROM notifications

        WHERE (p_user_id IS NULL OR user_id = p_user_id)

          AND created_at > CURRENT_TIMESTAMP - (p_days_back || ' days')::INTERVAL

        GROUP BY source_service

    ) sub;



    SELECT jsonb_build_object(

        'total_sent', COUNT(*),

        'total_read', COUNT(*) FILTER (WHERE is_read = TRUE),

        'total_archived', COUNT(*) FILTER (WHERE is_archived = TRUE),

        'total_deleted', COUNT(*) FILTER (WHERE is_deleted = TRUE),

        'unread_count', COUNT(*) FILTER (WHERE is_read = FALSE AND is_deleted = FALSE AND is_archived = FALSE),

        'by_service', v_by_service,

        'by_priority', jsonb_build_object(

            'urgent', COUNT(*) FILTER (WHERE priority = 'urgent'),

            'high', COUNT(*) FILTER (WHERE priority = 'high'),

            'normal', COUNT(*) FILTER (WHERE priority = 'normal'),

            'low', COUNT(*) FILTER (WHERE priority = 'low')

        )

    )

    INTO result

    FROM notifications

    WHERE (p_user_id IS NULL OR user_id = p_user_id)

      AND created_at > CURRENT_TIMESTAMP - (p_days_back || ' days')::INTERVAL;

        

    RETURN COALESCE(result, '{}'::jsonb);

END;

$$;


--
-- Name: fn_permanent_delete_old_notifications(integer); Type: FUNCTION; Schema: public; Owner: -
--

CREATE FUNCTION notification.fn_permanent_delete_old_notifications(retention_days integer DEFAULT 30) RETURNS integer
    LANGUAGE plpgsql
    AS $$

DECLARE

    deleted_count INTEGER := 0;

BEGIN

    DELETE FROM notifications

    WHERE is_deleted = TRUE 

      AND deleted_at < (CURRENT_TIMESTAMP - (retention_days || ' days')::INTERVAL);

      

    GET DIAGNOSTICS deleted_count = ROW_COUNT;

    RETURN deleted_count;

END;

$$;


--
-- Name: fn_run_notification_maintenance(); Type: FUNCTION; Schema: public; Owner: -
--

CREATE FUNCTION notification.fn_run_notification_maintenance() RETURNS jsonb
    LANGUAGE plpgsql
    AS $$

DECLARE

    archived_read INTEGER;

    expired_deleted INTEGER;

    permanent_deleted INTEGER;

    outbox_archived INTEGER;

    result JSONB;

BEGIN

    archived_read := fn_auto_archive_read_notifications();

    expired_deleted := fn_auto_delete_expired_notifications();

    permanent_deleted := fn_permanent_delete_old_notifications(30);

    outbox_archived := fn_archive_old_outbox_messages(7);

        

    result := jsonb_build_object(

        'timestamp', CURRENT_TIMESTAMP,

        'archived_read_count', archived_read,

        'expired_deleted_count', expired_deleted,

        'permanent_deleted_count', permanent_deleted,

        'outbox_archived_count', outbox_archived

    );

        

    RETURN result;

END;

$$;


--
-- Name: fn_update_updated_at_column(); Type: FUNCTION; Schema: public; Owner: -
--

CREATE FUNCTION notification.fn_update_updated_at_column() RETURNS trigger
    LANGUAGE plpgsql
    AS $$

BEGIN

    NEW.updated_at = CURRENT_TIMESTAMP;

    RETURN NEW;

END;

$$;


SET default_tablespace = '';

SET default_table_access_method = heap;

--
-- Name: event_routing_config; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE notification.event_routing_config (
    id integer NOT NULL,
    source_service character varying(100) NOT NULL,
    event_type character varying(200) NOT NULL,
    event_version character varying(20) DEFAULT '1.0'::character varying NOT NULL,
    notification_type character varying(100) NOT NULL,
    priority character varying(20) DEFAULT 'normal'::character varying NOT NULL,
    title_template text NOT NULL,
    message_template text NOT NULL,
    short_message_template text,
    action_template jsonb DEFAULT '{}'::jsonb,
    metadata_mapping jsonb DEFAULT '{}'::jsonb,
    condition_expression text,
    rate_limit_per_user integer DEFAULT 0 NOT NULL,
    rate_limit_per_service integer DEFAULT 0 NOT NULL,
    delivery_channels jsonb DEFAULT '["in_app"]'::jsonb NOT NULL,
    require_confirmation boolean DEFAULT false NOT NULL,
    default_expires_days integer DEFAULT 30 NOT NULL,
    default_auto_delete_days integer DEFAULT 90 NOT NULL,
    is_active boolean DEFAULT true NOT NULL,
    is_deprecated boolean DEFAULT false NOT NULL,
    description text,
    example_payload jsonb DEFAULT '{}'::jsonb,
    created_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    updated_at timestamp with time zone,
    created_by character varying(255),
    CONSTRAINT valid_limits CHECK (((rate_limit_per_user >= 0) AND (rate_limit_per_service >= 0))),
    CONSTRAINT valid_priority CHECK (((priority)::text = ANY ((ARRAY['low'::character varying, 'normal'::character varying, 'high'::character varying, 'urgent'::character varying])::text[])))
);


--
-- Name: event_routing_config_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE notification.event_routing_config_id_seq
    AS integer
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: event_routing_config_id_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE notification.event_routing_config_id_seq OWNED BY notification.event_routing_config.id;


--
-- Name: inbox_messages; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE notification.inbox_messages (
    id uuid DEFAULT gen_random_uuid() NOT NULL,
    event_id uuid NOT NULL,
    event_type character varying(255) NOT NULL,
    routing_key character varying(255) NOT NULL,
    payload jsonb NOT NULL,
    received_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    processed boolean DEFAULT false,
    created_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: notification_analytics_daily; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE notification.notification_analytics_daily (
    id bigint NOT NULL,
    analytics_date date NOT NULL,
    source_service character varying(100),
    notification_type character varying(100),
    user_type character varying(50),
    total_sent integer DEFAULT 0 NOT NULL,
    total_delivered integer DEFAULT 0 NOT NULL,
    total_read integer DEFAULT 0 NOT NULL,
    total_clicked integer DEFAULT 0 NOT NULL,
    total_dismissed integer DEFAULT 0 NOT NULL,
    total_archived integer DEFAULT 0 NOT NULL,
    total_deleted integer DEFAULT 0 NOT NULL,
    unique_users_reached integer DEFAULT 0 NOT NULL,
    unique_users_read integer DEFAULT 0 NOT NULL,
    read_rate numeric(5,2),
    click_through_rate numeric(5,2),
    avg_time_to_read_seconds integer,
    avg_time_to_dismiss_seconds integer,
    in_app_count integer DEFAULT 0 NOT NULL,
    email_count integer DEFAULT 0 NOT NULL,
    push_count integer DEFAULT 0 NOT NULL,
    sms_count integer DEFAULT 0 NOT NULL,
    created_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: notification_analytics_daily_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE notification.notification_analytics_daily_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: notification_analytics_daily_id_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE notification.notification_analytics_daily_id_seq OWNED BY notification.notification_analytics_daily.id;


--
-- Name: notification_delivery_status; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE notification.notification_delivery_status (
    id bigint NOT NULL,
    notification_id uuid NOT NULL,
    user_id uuid NOT NULL,
    channel character varying(50) NOT NULL,
    status character varying(50) DEFAULT 'pending'::character varying NOT NULL,
    status_message text,
    retry_count smallint DEFAULT 0 NOT NULL,
    max_retries smallint DEFAULT 3 NOT NULL,
    next_retry_at timestamp with time zone,
    created_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    updated_at timestamp with time zone,
    sent_at timestamp with time zone,
    delivered_at timestamp with time zone,
    failed_at timestamp with time zone,
    provider_reference character varying(500),
    provider_response jsonb,
    ip_address inet,
    user_agent text,
    device_id character varying(255)
);


--
-- Name: notification_delivery_status_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE notification.notification_delivery_status_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: notification_delivery_status_id_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE notification.notification_delivery_status_id_seq OWNED BY notification.notification_delivery_status.id;


--
-- Name: notification_digests; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE notification.notification_digests (
    id uuid DEFAULT gen_random_uuid() NOT NULL,
    user_id uuid NOT NULL,
    user_type character varying(50) NOT NULL,
    digest_frequency character varying(20) NOT NULL,
    digest_period_start timestamp with time zone NOT NULL,
    digest_period_end timestamp with time zone NOT NULL,
    notification_ids uuid[] NOT NULL,
    summary jsonb NOT NULL,
    total_count integer DEFAULT 0 NOT NULL,
    unread_count integer DEFAULT 0 NOT NULL,
    urgent_count integer DEFAULT 0 NOT NULL,
    high_priority_count integer DEFAULT 0 NOT NULL,
    normal_priority_count integer DEFAULT 0 NOT NULL,
    low_priority_count integer DEFAULT 0 NOT NULL,
    services_breakdown jsonb DEFAULT '{}'::jsonb NOT NULL,
    delivered_at timestamp with time zone,
    read_at timestamp with time zone,
    status character varying(50) DEFAULT 'pending'::character varying NOT NULL,
    created_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: notification_templates; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE notification.notification_templates (
    id uuid DEFAULT gen_random_uuid() NOT NULL,
    template_name character varying(100) NOT NULL,
    template_category character varying(50),
    version integer DEFAULT 1 NOT NULL,
    is_active boolean DEFAULT true NOT NULL,
    title_template text NOT NULL,
    message_template text NOT NULL,
    short_message_template text,
    email_html_template text,
    push_template text,
    sms_template text,
    default_priority character varying(20) DEFAULT 'normal'::character varying NOT NULL,
    default_channels jsonb DEFAULT '["in_app"]'::jsonb NOT NULL,
    default_expires_days integer DEFAULT 30 NOT NULL,
    required_placeholders jsonb DEFAULT '[]'::jsonb NOT NULL,
    optional_placeholders jsonb DEFAULT '[]'::jsonb NOT NULL,
    created_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    updated_at timestamp with time zone,
    created_by character varying(255)
);


--
-- Name: notification_user_actions_log; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE notification.notification_user_actions_log (
    id bigint NOT NULL,
    notification_id uuid NOT NULL,
    user_id uuid NOT NULL,
    user_type character varying(50) NOT NULL,
    action character varying(50) NOT NULL,
    action_details jsonb DEFAULT '{}'::jsonb NOT NULL,
    previous_state jsonb,
    new_state jsonb,
    source character varying(50) DEFAULT 'user'::character varying NOT NULL,
    channel character varying(50),
    ip_address inet,
    user_agent text,
    session_id character varying(255),
    request_id character varying(255),
    created_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: notification_user_actions_log_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE notification.notification_user_actions_log_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: notification_user_actions_log_id_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE notification.notification_user_actions_log_id_seq OWNED BY notification.notification_user_actions_log.id;


--
-- Name: notifications; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE notification.notifications (
    id uuid DEFAULT gen_random_uuid() NOT NULL,
    user_id uuid NOT NULL,
    user_type character varying(50) NOT NULL,
    source_service character varying(100) NOT NULL,
    event_type character varying(200) NOT NULL,
    notification_type character varying(100) NOT NULL,
    event_id character varying(255),
    title character varying(500) NOT NULL,
    message text NOT NULL,
    short_message character varying(255),
    priority character varying(20) DEFAULT 'normal'::character varying,
    is_critical boolean DEFAULT false NOT NULL,
    metadata jsonb DEFAULT '{}'::jsonb NOT NULL,
    actions jsonb DEFAULT '{}'::jsonb NOT NULL,
    is_read boolean DEFAULT false NOT NULL,
    is_archived boolean DEFAULT false NOT NULL,
    is_deleted boolean DEFAULT false NOT NULL,
    is_dismissed boolean DEFAULT false NOT NULL,
    is_flagged boolean DEFAULT false NOT NULL,
    is_pinned boolean DEFAULT false NOT NULL,
    read_at timestamp with time zone,
    delivered_at timestamp with time zone,
    seen_at timestamp with time zone,
    dismissed_at timestamp with time zone,
    archived_at timestamp with time zone,
    deleted_at timestamp with time zone,
    flagged_at timestamp with time zone,
    pinned_at timestamp with time zone,
    expires_at timestamp with time zone,
    auto_delete_at timestamp with time zone,
    group_key character varying(255),
    batch_id uuid,
    reference_id character varying(255),
    reference_type character varying(100),
    created_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    created_by character varying(255),
    updated_at timestamp with time zone,
    version integer DEFAULT 1 NOT NULL,
    search_vector tsvector GENERATED ALWAYS AS (to_tsvector('english'::regconfig, (((COALESCE(title, ''::character varying))::text || ' '::text) || COALESCE(message, ''::text)))) STORED,
    CONSTRAINT valid_dates CHECK (((read_at IS NULL) OR (read_at >= created_at))),
    CONSTRAINT valid_priority CHECK (((priority)::text = ANY ((ARRAY['low'::character varying, 'normal'::character varying, 'high'::character varying, 'urgent'::character varying])::text[]))),
    CONSTRAINT valid_user_type CHECK (((user_type)::text = ANY ((ARRAY['admin'::character varying, 'social-user'::character varying, 'social_user'::character varying, 'blog_author'::character varying, 'system'::character varying, 'user'::character varying])::text[])))
);


--
-- Name: outbox_consumer_offset_tracking; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE notification.outbox_consumer_offset_tracking (
    id integer NOT NULL,
    consumer_group character varying(100) NOT NULL,
    broker character varying(50) NOT NULL,
    topic character varying(100) NOT NULL,
    partition_id integer NOT NULL,
    last_processed_offset bigint,
    last_processed_id uuid,
    last_processed_at timestamp with time zone,
    messages_processed_total bigint DEFAULT 0 CONSTRAINT outbox_consumer_offset_tracki_messages_processed_total_not_null NOT NULL,
    messages_failed_total bigint DEFAULT 0 NOT NULL,
    last_error text,
    created_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    updated_at timestamp with time zone
);


--
-- Name: outbox_consumer_offset_tracking_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE notification.outbox_consumer_offset_tracking_id_seq
    AS integer
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: outbox_consumer_offset_tracking_id_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE notification.outbox_consumer_offset_tracking_id_seq OWNED BY notification.outbox_consumer_offset_tracking.id;


--
-- Name: outbox_messages; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE notification.outbox_messages (
    id uuid DEFAULT gen_random_uuid() NOT NULL,
    event_type character varying(100) NOT NULL,
    event_id character varying(255) NOT NULL,
    correlation_id character varying(255),
    causation_id character varying(255),
    routing_key character varying(100) NOT NULL,
    broker character varying(50) NOT NULL,
    payload jsonb NOT NULL,
    payload_size_bytes integer,
    status character varying(50) DEFAULT 'pending'::character varying NOT NULL,
    processed_at timestamp with time zone,
    published_at timestamp with time zone,
    retry_count smallint DEFAULT 0 NOT NULL,
    max_retries smallint DEFAULT 3 NOT NULL,
    next_retry_at timestamp with time zone,
    last_error text,
    error_details jsonb,
    partition_key character varying(255),
    headers jsonb DEFAULT '{}'::jsonb NOT NULL,
    delivery_guarantee character varying(20) DEFAULT 'at_least_once'::character varying NOT NULL,
    created_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    updated_at timestamp with time zone
);


--
-- Name: user_device_registry; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE notification.user_device_registry (
    id uuid DEFAULT gen_random_uuid() NOT NULL,
    user_id uuid NOT NULL,
    user_type character varying(50) NOT NULL,
    device_id character varying(255) NOT NULL,
    device_name character varying(255),
    device_type character varying(50),
    device_model character varying(100),
    os_version character varying(50),
    app_version character varying(50),
    push_token character varying(500) NOT NULL,
    push_provider character varying(50),
    last_active_at timestamp with time zone,
    last_failed_at timestamp with time zone,
    is_active boolean DEFAULT true NOT NULL,
    last_known_latitude numeric(10,8),
    last_known_longitude numeric(11,8),
    timezone character varying(50),
    language character varying(10),
    created_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    updated_at timestamp with time zone
);


--
-- Name: user_notification_preferences; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE notification.user_notification_preferences (
    id uuid DEFAULT gen_random_uuid() NOT NULL,
    user_id uuid NOT NULL,
    user_type character varying(50) NOT NULL,
    in_app_enabled boolean DEFAULT true NOT NULL,
    email_enabled boolean DEFAULT true NOT NULL,
    push_enabled boolean DEFAULT true NOT NULL,
    sms_enabled boolean DEFAULT false NOT NULL,
    webhook_enabled boolean DEFAULT false NOT NULL,
    email_address character varying(255),
    phone_number character varying(50),
    webhook_url character varying(500),
    muted_services text[] DEFAULT '{}'::text[] NOT NULL,
    muted_notification_types text[] DEFAULT '{}'::text[] NOT NULL,
    muted_priorities text[] DEFAULT '{}'::text[] NOT NULL,
    quiet_hours_enabled boolean DEFAULT false NOT NULL,
    quiet_hours_start time without time zone,
    quiet_hours_end time without time zone,
    quiet_hours_timezone character varying(50) DEFAULT 'UTC'::character varying NOT NULL,
    digest_enabled boolean DEFAULT false NOT NULL,
    digest_frequency character varying(20) DEFAULT 'daily'::character varying NOT NULL,
    digest_time time without time zone DEFAULT '09:00:00'::time without time zone NOT NULL,
    last_digest_sent_at timestamp with time zone,
    auto_delete_enabled boolean DEFAULT true NOT NULL,
    auto_delete_days integer DEFAULT 90 NOT NULL,
    auto_delete_read_only boolean DEFAULT true NOT NULL,
    auto_archive_read_days integer DEFAULT 30 NOT NULL,
    email_batch_enabled boolean DEFAULT true NOT NULL,
    email_batch_interval_hours smallint DEFAULT 1 CONSTRAINT user_notification_preferenc_email_batch_interval_hours_not_null NOT NULL,
    push_sound_enabled boolean DEFAULT true NOT NULL,
    push_badge_enabled boolean DEFAULT true NOT NULL,
    default_page_size smallint DEFAULT 20 NOT NULL,
    sort_order character varying(20) DEFAULT 'desc'::character varying NOT NULL,
    group_by_service boolean DEFAULT false NOT NULL,
    unsubscribe_token character varying(255),
    unsubscribe_all boolean DEFAULT false NOT NULL,
    created_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    updated_at timestamp with time zone,
    last_updated_by character varying(255),
    CONSTRAINT valid_frequency CHECK (((digest_frequency)::text = ANY ((ARRAY['hourly'::character varying, 'daily'::character varying, 'weekly'::character varying])::text[]))),
    CONSTRAINT valid_sort_order CHECK (((sort_order)::text = ANY ((ARRAY['asc'::character varying, 'desc'::character varying])::text[])))
);


--
-- Name: v_user_recent_notifications; Type: VIEW; Schema: public; Owner: -
--

CREATE VIEW notification.v_user_recent_notifications AS
 SELECT n.id,
    n.user_id,
    n.user_type,
    n.source_service,
    n.notification_type,
    n.title,
    n.message,
    n.priority,
    n.is_read,
    n.is_archived,
    n.created_at,
    n.read_at,
    ds.status AS delivery_status,
    ds.channel AS delivery_channel
   FROM (notification.notifications n
     LEFT JOIN LATERAL ( SELECT notification_delivery_status.status,
            notification_delivery_status.channel
           FROM notification.notification_delivery_status
          WHERE (notification_delivery_status.notification_id = n.id)
          ORDER BY notification_delivery_status.created_at DESC
         LIMIT 1) ds ON (true))
  WHERE (n.is_deleted = false);


--
-- Name: v_user_unread_notification_counts; Type: VIEW; Schema: public; Owner: -
--

CREATE VIEW notification.v_user_unread_notification_counts AS
 SELECT user_id,
    user_type,
    count(*) AS total_unread,
    count(*) FILTER (WHERE ((priority)::text = 'urgent'::text)) AS urgent_unread,
    count(*) FILTER (WHERE ((priority)::text = 'high'::text)) AS high_unread,
    count(*) FILTER (WHERE ((priority)::text = 'normal'::text)) AS normal_unread,
    max(created_at) AS oldest_unread_at,
    min(created_at) AS newest_unread_at
   FROM notification.notifications
  WHERE ((is_read = false) AND (is_deleted = false) AND (is_archived = false))
  GROUP BY user_id, user_type;


--
-- Name: event_routing_config id; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.event_routing_config ALTER COLUMN id SET DEFAULT nextval('notification.event_routing_config_id_seq'::regclass);


--
-- Name: notification_analytics_daily id; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.notification_analytics_daily ALTER COLUMN id SET DEFAULT nextval('notification.notification_analytics_daily_id_seq'::regclass);


--
-- Name: notification_delivery_status id; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.notification_delivery_status ALTER COLUMN id SET DEFAULT nextval('notification.notification_delivery_status_id_seq'::regclass);


--
-- Name: notification_user_actions_log id; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.notification_user_actions_log ALTER COLUMN id SET DEFAULT nextval('notification.notification_user_actions_log_id_seq'::regclass);


--
-- Name: outbox_consumer_offset_tracking id; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.outbox_consumer_offset_tracking ALTER COLUMN id SET DEFAULT nextval('notification.outbox_consumer_offset_tracking_id_seq'::regclass);


--
-- Name: event_routing_config event_routing_config_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.event_routing_config
    ADD CONSTRAINT event_routing_config_pkey PRIMARY KEY (id);


--
-- Name: inbox_messages inbox_messages_event_id_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.inbox_messages
    ADD CONSTRAINT inbox_messages_event_id_key UNIQUE (event_id);


--
-- Name: inbox_messages inbox_messages_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.inbox_messages
    ADD CONSTRAINT inbox_messages_pkey PRIMARY KEY (id);


--
-- Name: notification_analytics_daily notification_analytics_daily_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.notification_analytics_daily
    ADD CONSTRAINT notification_analytics_daily_pkey PRIMARY KEY (id);


--
-- Name: notification_delivery_status notification_delivery_status_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.notification_delivery_status
    ADD CONSTRAINT notification_delivery_status_pkey PRIMARY KEY (id);


--
-- Name: notification_digests notification_digests_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.notification_digests
    ADD CONSTRAINT notification_digests_pkey PRIMARY KEY (id);


--
-- Name: notification_templates notification_templates_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.notification_templates
    ADD CONSTRAINT notification_templates_pkey PRIMARY KEY (id);


--
-- Name: notification_templates notification_templates_template_name_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.notification_templates
    ADD CONSTRAINT notification_templates_template_name_key UNIQUE (template_name);


--
-- Name: notification_user_actions_log notification_user_actions_log_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.notification_user_actions_log
    ADD CONSTRAINT notification_user_actions_log_pkey PRIMARY KEY (id);


--
-- Name: notifications notifications_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.notifications
    ADD CONSTRAINT notifications_pkey PRIMARY KEY (id);


--
-- Name: outbox_consumer_offset_tracking outbox_consumer_offset_tracking_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.outbox_consumer_offset_tracking
    ADD CONSTRAINT outbox_consumer_offset_tracking_pkey PRIMARY KEY (id);


--
-- Name: outbox_messages outbox_messages_event_id_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.outbox_messages
    ADD CONSTRAINT outbox_messages_event_id_key UNIQUE (event_id);


--
-- Name: outbox_messages outbox_messages_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.outbox_messages
    ADD CONSTRAINT outbox_messages_pkey PRIMARY KEY (id);


--
-- Name: notification_analytics_daily uniq_analytics_composite; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.notification_analytics_daily
    ADD CONSTRAINT uniq_analytics_composite UNIQUE (analytics_date, source_service, notification_type, user_type);


--
-- Name: outbox_consumer_offset_tracking uniq_consumer_surface; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.outbox_consumer_offset_tracking
    ADD CONSTRAINT uniq_consumer_surface UNIQUE (consumer_group, broker, topic, partition_id);


--
-- Name: event_routing_config unique_service_event_version; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.event_routing_config
    ADD CONSTRAINT unique_service_event_version UNIQUE (source_service, event_type, event_version);


--
-- Name: user_device_registry user_device_registry_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.user_device_registry
    ADD CONSTRAINT user_device_registry_pkey PRIMARY KEY (id);


--
-- Name: user_device_registry user_device_registry_user_id_device_id_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.user_device_registry
    ADD CONSTRAINT user_device_registry_user_id_device_id_key UNIQUE (user_id, device_id);


--
-- Name: user_notification_preferences user_notification_preferences_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.user_notification_preferences
    ADD CONSTRAINT user_notification_preferences_pkey PRIMARY KEY (id);


--
-- Name: user_notification_preferences user_notification_preferences_user_id_key; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.user_notification_preferences
    ADD CONSTRAINT user_notification_preferences_user_id_key UNIQUE (user_id);


--
-- Name: idx_actions_action; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_actions_action ON notification.notification_user_actions_log USING btree (action, created_at DESC);


--
-- Name: idx_actions_notification; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_actions_notification ON notification.notification_user_actions_log USING btree (notification_id);


--
-- Name: idx_actions_request; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_actions_request ON notification.notification_user_actions_log USING btree (request_id);


--
-- Name: idx_actions_source; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_actions_source ON notification.notification_user_actions_log USING btree (source, created_at DESC);


--
-- Name: idx_actions_user; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_actions_user ON notification.notification_user_actions_log USING btree (user_id, created_at DESC);


--
-- Name: idx_analytics_date; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_analytics_date ON notification.notification_analytics_daily USING btree (analytics_date);


--
-- Name: idx_analytics_service; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_analytics_service ON notification.notification_analytics_daily USING btree (source_service, analytics_date);


--
-- Name: idx_delivery_channel_status; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_delivery_channel_status ON notification.notification_delivery_status USING btree (channel, status, created_at DESC);


--
-- Name: idx_delivery_notification; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_delivery_notification ON notification.notification_delivery_status USING btree (notification_id);


--
-- Name: idx_delivery_pending; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_delivery_pending ON notification.notification_delivery_status USING btree (status, next_retry_at) WHERE ((status)::text = 'pending'::text);


--
-- Name: idx_delivery_provider; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_delivery_provider ON notification.notification_delivery_status USING btree (provider_reference);


--
-- Name: idx_delivery_user; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_delivery_user ON notification.notification_delivery_status USING btree (user_id, created_at DESC);


--
-- Name: idx_devices_last_active; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_devices_last_active ON notification.user_device_registry USING btree (last_active_at DESC);


--
-- Name: idx_devices_token; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_devices_token ON notification.user_device_registry USING btree (push_token);


--
-- Name: idx_devices_user; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_devices_user ON notification.user_device_registry USING btree (user_id, is_active);


--
-- Name: idx_digests_period; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_digests_period ON notification.notification_digests USING btree (digest_period_start, digest_period_end);


--
-- Name: idx_digests_status; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_digests_status ON notification.notification_digests USING btree (status, created_at DESC);


--
-- Name: idx_digests_user; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_digests_user ON notification.notification_digests USING btree (user_id, digest_period_start DESC);


--
-- Name: idx_inbox_created_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_inbox_created_at ON notification.inbox_messages USING btree (created_at);


--
-- Name: idx_inbox_event_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_inbox_event_id ON notification.inbox_messages USING btree (event_id);


--
-- Name: idx_inbox_processed; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_inbox_processed ON notification.inbox_messages USING btree (processed);


--
-- Name: idx_notifications_actions; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notifications_actions ON notification.notifications USING gin (actions);


--
-- Name: idx_notifications_auto_delete_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notifications_auto_delete_at ON notification.notifications USING btree (auto_delete_at) WHERE (auto_delete_at IS NOT NULL);


--
-- Name: idx_notifications_batch_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notifications_batch_id ON notification.notifications USING btree (batch_id) WHERE (batch_id IS NOT NULL);


--
-- Name: idx_notifications_created_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notifications_created_at ON notification.notifications USING btree (created_at DESC);


--
-- Name: idx_notifications_expires_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notifications_expires_at ON notification.notifications USING btree (expires_at) WHERE ((expires_at IS NOT NULL) AND (is_deleted = false));


--
-- Name: idx_notifications_flagged; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notifications_flagged ON notification.notifications USING btree (user_id, flagged_at DESC) WHERE ((is_flagged = true) AND (is_deleted = false));


--
-- Name: idx_notifications_group_key; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notifications_group_key ON notification.notifications USING btree (group_key, created_at DESC) WHERE (group_key IS NOT NULL);


--
-- Name: idx_notifications_metadata; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notifications_metadata ON notification.notifications USING gin (metadata);


--
-- Name: idx_notifications_pinned; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notifications_pinned ON notification.notifications USING btree (user_id, pinned_at DESC) WHERE ((is_pinned = true) AND (is_deleted = false));


--
-- Name: idx_notifications_reference; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notifications_reference ON notification.notifications USING btree (reference_type, reference_id) WHERE (reference_id IS NOT NULL);


--
-- Name: idx_notifications_search; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notifications_search ON notification.notifications USING gin (search_vector);


--
-- Name: idx_notifications_source_service; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notifications_source_service ON notification.notifications USING btree (source_service, user_id, created_at DESC);


--
-- Name: idx_notifications_type; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notifications_type ON notification.notifications USING btree (user_id, notification_type, created_at DESC);


--
-- Name: idx_notifications_user_active; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notifications_user_active ON notification.notifications USING btree (user_id, created_at DESC) WHERE ((is_deleted = false) AND (is_archived = false));


--
-- Name: idx_notifications_user_archived; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notifications_user_archived ON notification.notifications USING btree (user_id, created_at DESC) WHERE ((is_deleted = false) AND (is_archived = true));


--
-- Name: idx_notifications_user_deleted; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notifications_user_deleted ON notification.notifications USING btree (user_id, deleted_at DESC) WHERE (is_deleted = true);


--
-- Name: idx_notifications_user_priority_date; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notifications_user_priority_date ON notification.notifications USING btree (user_id, priority, created_at DESC) WHERE (is_deleted = false);


--
-- Name: idx_notifications_user_unread; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notifications_user_unread ON notification.notifications USING btree (user_id, created_at DESC) WHERE ((is_read = false) AND (is_deleted = false) AND (is_archived = false));


--
-- Name: idx_outbox_broker; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_outbox_broker ON notification.outbox_messages USING btree (broker, status, created_at DESC);


--
-- Name: idx_outbox_event_type; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_outbox_event_type ON notification.outbox_messages USING btree (event_type, status);


--
-- Name: idx_outbox_pending; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_outbox_pending ON notification.outbox_messages USING btree (status, next_retry_at, created_at) WHERE ((status)::text = 'pending'::text);


--
-- Name: idx_outbox_published; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_outbox_published ON notification.outbox_messages USING btree (published_at) WHERE ((status)::text = 'sent'::text);


--
-- Name: idx_outbox_retry; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_outbox_retry ON notification.outbox_messages USING btree (retry_count, next_retry_at) WHERE ((status)::text = 'pending'::text);


--
-- Name: idx_preferences_auto_delete; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_preferences_auto_delete ON notification.user_notification_preferences USING btree (auto_delete_enabled, auto_delete_days);


--
-- Name: idx_preferences_digest; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_preferences_digest ON notification.user_notification_preferences USING btree (digest_enabled, digest_frequency, digest_time);


--
-- Name: idx_preferences_muted_services; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_preferences_muted_services ON notification.user_notification_preferences USING gin (muted_services);


--
-- Name: idx_preferences_muted_types; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_preferences_muted_types ON notification.user_notification_preferences USING gin (muted_notification_types);


--
-- Name: idx_preferences_unsubscribe; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_preferences_unsubscribe ON notification.user_notification_preferences USING btree (unsubscribe_token);


--
-- Name: idx_preferences_user_type; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_preferences_user_type ON notification.user_notification_preferences USING btree (user_type);


--
-- Name: idx_routing_event_type; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_routing_event_type ON notification.event_routing_config USING btree (event_type, is_active);


--
-- Name: idx_routing_notification_type; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_routing_notification_type ON notification.event_routing_config USING btree (notification_type);


--
-- Name: idx_routing_service_active; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_routing_service_active ON notification.event_routing_config USING btree (source_service, is_active);


--
-- Name: idx_templates_category; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_templates_category ON notification.notification_templates USING btree (template_category);


--
-- Name: idx_templates_name; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_templates_name ON notification.notification_templates USING btree (template_name, is_active);


--
-- Name: event_routing_config trg_event_routing_config_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_event_routing_config_updated_at BEFORE UPDATE ON notification.event_routing_config FOR EACH ROW EXECUTE FUNCTION notification.fn_update_updated_at_column();


--
-- Name: notifications trg_notifications_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_notifications_updated_at BEFORE UPDATE ON notification.notifications FOR EACH ROW EXECUTE FUNCTION notification.fn_update_updated_at_column();


--
-- Name: outbox_messages trg_outbox_messages_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_outbox_messages_updated_at BEFORE UPDATE ON notification.outbox_messages FOR EACH ROW EXECUTE FUNCTION notification.fn_update_updated_at_column();


--
-- Name: user_notification_preferences trg_user_notification_preferences_updated_at; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_user_notification_preferences_updated_at BEFORE UPDATE ON notification.user_notification_preferences FOR EACH ROW EXECUTE FUNCTION notification.fn_update_updated_at_column();


--
-- Name: notification_delivery_status notification_delivery_status_notification_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY notification.notification_delivery_status
    ADD CONSTRAINT notification_delivery_status_notification_id_fkey FOREIGN KEY (notification_id) REFERENCES notification.notifications(id) ON DELETE CASCADE;


--
-- PostgreSQL database dump complete
--

\unrestrict NDdEqmSnOcdkNgBjfi3VLxcL7HcAa5KjuhR35eEepImbcYtw8a581CIf1UFEsF9


