--
-- PostgreSQL database dump
--

\restrict zZ2pgcwpGHINo95b8aAah5s32tAbJ66lU4pZrRLWq2eNTSVXoJlZQtAHFdMfyPD

-- Dumped from database version 18.6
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
-- Name: bump_work; Type: DATABASE; Schema: -; Owner: -
--

CREATE DATABASE bump_work WITH TEMPLATE = template0 ENCODING = 'UTF8' LOCALE_PROVIDER = libc LOCALE = 'English_Canada.1252';


\unrestrict zZ2pgcwpGHINo95b8aAah5s32tAbJ66lU4pZrRLWq2eNTSVXoJlZQtAHFdMfyPD
\connect bump_work
\restrict zZ2pgcwpGHINo95b8aAah5s32tAbJ66lU4pZrRLWq2eNTSVXoJlZQtAHFdMfyPD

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
-- Name: pgcrypto; Type: EXTENSION; Schema: -; Owner: -
--

CREATE EXTENSION IF NOT EXISTS pgcrypto WITH SCHEMA public;


--
-- Name: EXTENSION pgcrypto; Type: COMMENT; Schema: -; Owner: -
--

COMMENT ON EXTENSION pgcrypto IS 'cryptographic functions';


SET default_table_access_method = heap;

--
-- Name: account; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.account (
    account_id uuid DEFAULT gen_random_uuid() NOT NULL,
    account_email character varying(254) NOT NULL,
    account_full_name character varying(200) NOT NULL,
    account_timezone character varying(64) DEFAULT 'UTC'::character varying NOT NULL,
    account_password_hash bytea NOT NULL,
    account_password_salt bytea NOT NULL,
    account_password_alg character varying(32) DEFAULT 'argon2id'::character varying NOT NULL,
    account_totp_secret bytea,
    account_has_totp boolean DEFAULT false NOT NULL,
    account_roles text[] DEFAULT ARRAY['admin'::text] NOT NULL,
    account_failed_login_count integer DEFAULT 0 NOT NULL,
    account_lock_expires_at timestamp with time zone,
    account_created_at timestamp with time zone DEFAULT now() NOT NULL,
    account_updated_at timestamp with time zone
);


--
-- Name: account_email_change; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.account_email_change (
    account_email_change_key bigint NOT NULL,
    account_id uuid NOT NULL,
    account_email_change_new_email character varying(254) NOT NULL,
    account_email_change_hash bytea NOT NULL,
    account_email_change_expires_at timestamp with time zone NOT NULL,
    account_email_change_used_at timestamp with time zone,
    account_email_change_created_at timestamp with time zone DEFAULT now() NOT NULL
);


--
-- Name: account_email_change_change_key_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.account_email_change_change_key_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: account_email_change_change_key_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.account_email_change_change_key_seq OWNED BY public.account_email_change.account_email_change_key;


--
-- Name: account_password_change; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.account_password_change (
    account_password_change_key bigint NOT NULL,
    account_password_change_hash bytea NOT NULL,
    account_id uuid NOT NULL,
    account_password_change_used_at timestamp with time zone,
    account_password_change_created_at timestamp with time zone DEFAULT now() CONSTRAINT account_password_change_account_password_change_create_not_null NOT NULL,
    account_password_change_expires_at timestamp with time zone CONSTRAINT account_password_change_account_password_change_expire_not_null NOT NULL
);


--
-- Name: account_password_change_change_key_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.account_password_change_change_key_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: account_password_change_change_key_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.account_password_change_change_key_seq OWNED BY public.account_password_change.account_password_change_key;


--
-- Name: account_recovery; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.account_recovery (
    account_recovery_key bigint NOT NULL,
    account_recovery_hash bytea NOT NULL,
    account_id uuid NOT NULL,
    account_recovery_created_at timestamp with time zone DEFAULT now() NOT NULL,
    account_recovery_used_at timestamp with time zone
);


--
-- Name: account_recovery_recovery_key_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.account_recovery_recovery_key_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: account_recovery_recovery_key_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.account_recovery_recovery_key_seq OWNED BY public.account_recovery.account_recovery_key;


--
-- Name: account_session; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.account_session (
    account_session_id uuid DEFAULT gen_random_uuid() NOT NULL,
    account_id uuid NOT NULL,
    account_session_user_agent character varying(500),
    account_session_user_ip inet,
    account_session_bearer_token_hash bytea NOT NULL,
    account_session_created_at timestamp with time zone DEFAULT now() NOT NULL,
    account_session_expires_at timestamp with time zone NOT NULL,
    account_session_revoked_at timestamp with time zone
);


--
-- Name: announcement; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.announcement (
    announcement_key integer NOT NULL,
    announcement_title character varying(200) NOT NULL,
    announcement_type character varying(16) DEFAULT 'info'::character varying NOT NULL,
    announcement_content text NOT NULL,
    owner_key integer,
    announcement_can_notify_subscribers boolean DEFAULT true NOT NULL,
    creator_account_id uuid,
    announcement_created_at timestamp with time zone DEFAULT now() NOT NULL,
    announcement_updated_at timestamp with time zone,
    announcement_publish_at timestamp with time zone NOT NULL,
    announcement_auto_hide_at timestamp with time zone,
    announcement_dispatched_at timestamp with time zone,
    announcement_created_by character varying(254),
    CONSTRAINT ck_announcement_type CHECK (((announcement_type)::text = ANY (ARRAY[('info'::character varying)::text, ('warning'::character varying)::text, ('maintenance'::character varying)::text])))
);


--
-- Name: announcement_announcement_key_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.announcement_announcement_key_seq
    AS integer
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: announcement_announcement_key_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.announcement_announcement_key_seq OWNED BY public.announcement.announcement_key;


--
-- Name: app; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.app (
    app_key integer NOT NULL,
    app_handle character varying(100) NOT NULL,
    app_name character varying(200) NOT NULL,
    app_description character varying(500),
    app_version_major integer DEFAULT 0 NOT NULL,
    app_version_minor integer DEFAULT 0 NOT NULL,
    app_version_patch integer DEFAULT 1 NOT NULL,
    app_created_at timestamp with time zone DEFAULT now() NOT NULL,
    app_updated_at timestamp with time zone,
    owner_key integer NOT NULL,
    app_aliases text[] DEFAULT ARRAY[]::text[] NOT NULL
);


--
-- Name: app_app_key_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.app_app_key_seq
    AS integer
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: app_app_key_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.app_app_key_seq OWNED BY public.app.app_key;


--
-- Name: environment; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.environment (
    environment_key integer NOT NULL,
    environment_number smallint,
    environment_handle character varying(100) NOT NULL,
    environment_name character varying(100) NOT NULL,
    environment_description character varying(500),
    environment_aliases text[] DEFAULT ARRAY[]::text[] NOT NULL,
    environment_is_special_purpose boolean DEFAULT false NOT NULL,
    environment_is_derived_from_live boolean DEFAULT false NOT NULL,
    environment_created_at timestamp with time zone DEFAULT now() NOT NULL,
    environment_updated_at timestamp with time zone
);


--
-- Name: environment_environment_key_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.environment_environment_key_seq
    AS integer
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: environment_environment_key_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.environment_environment_key_seq OWNED BY public.environment.environment_key;


--
-- Name: idempotency; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.idempotency (
    idempotency_key bigint NOT NULL,
    idempotency_code character varying(255) NOT NULL,
    idempotency_bearer_token_hash bytea NOT NULL,
    idempotency_request_fingerprint bytea NOT NULL,
    idempotency_response_status integer NOT NULL,
    idempotency_response_content_type character varying(100),
    idempotency_response_body bytea NOT NULL,
    idempotency_created_at timestamp with time zone DEFAULT now() NOT NULL,
    idempotency_expires_at timestamp with time zone NOT NULL
);


--
-- Name: idempotency_idempotency_key_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.idempotency_idempotency_key_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: idempotency_idempotency_key_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.idempotency_idempotency_key_seq OWNED BY public.idempotency.idempotency_key;


--
-- Name: migration; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.migration (
    filename text NOT NULL,
    applied_at timestamp with time zone DEFAULT now() NOT NULL
);


--
-- Name: outage; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.outage (
    outage_key integer NOT NULL,
    outage_title character varying(200) NOT NULL,
    outage_status character varying(16) DEFAULT 'investigating'::character varying NOT NULL,
    outage_region character varying(100),
    service_key integer,
    outage_root_cause text,
    outage_is_auto_created boolean DEFAULT false NOT NULL,
    creator_account_id uuid,
    outage_created_at timestamp with time zone DEFAULT now() NOT NULL,
    outage_started_at timestamp with time zone DEFAULT now() NOT NULL,
    outage_resolved_at timestamp with time zone,
    outage_updated_at timestamp with time zone,
    outage_created_by character varying(254),
    CONSTRAINT ck_outage_status CHECK (((outage_status)::text = ANY (ARRAY[('investigating'::character varying)::text, ('identified'::character varying)::text, ('monitoring'::character varying)::text, ('resolved'::character varying)::text])))
);


--
-- Name: outage_outage_key_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.outage_outage_key_seq
    AS integer
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: outage_outage_key_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.outage_outage_key_seq OWNED BY public.outage.outage_key;


--
-- Name: outage_update; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.outage_update (
    outage_update_key bigint NOT NULL,
    outage_update_message character varying(2000) NOT NULL,
    outage_key integer NOT NULL,
    outage_update_status character varying(16) NOT NULL,
    outage_update_is_published boolean DEFAULT true NOT NULL,
    creator_account_id uuid,
    outage_update_created_at timestamp with time zone DEFAULT now() NOT NULL,
    outage_update_created_by character varying(254),
    CONSTRAINT ck_outage_update_status CHECK (((outage_update_status)::text = ANY (ARRAY[('investigating'::character varying)::text, ('identified'::character varying)::text, ('monitoring'::character varying)::text, ('resolved'::character varying)::text])))
);


--
-- Name: outage_update_update_key_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.outage_update_update_key_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: outage_update_update_key_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.outage_update_update_key_seq OWNED BY public.outage_update.outage_update_key;


--
-- Name: owner; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.owner (
    owner_key integer NOT NULL,
    owner_number smallint,
    owner_handle character varying(100) NOT NULL,
    owner_name character varying(100) NOT NULL,
    owner_description character varying(500),
    owner_host character varying(255),
    owner_theme jsonb,
    owner_created_at timestamp with time zone DEFAULT now() NOT NULL,
    owner_updated_at timestamp with time zone
);


--
-- Name: owner_owner_key_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.owner_owner_key_seq
    AS integer
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: owner_owner_key_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.owner_owner_key_seq OWNED BY public.owner.owner_key;


--
-- Name: probe_event; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.probe_event (
    probe_event_key bigint NOT NULL,
    service_key integer NOT NULL,
    probe_event_checked_at timestamp with time zone DEFAULT now() NOT NULL,
    probe_event_is_operational boolean NOT NULL,
    probe_event_latency_ms integer NOT NULL,
    probe_event_status character varying(16) NOT NULL
);


--
-- Name: probe_event_probe_event_key_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.probe_event_probe_event_key_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: probe_event_probe_event_key_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.probe_event_probe_event_key_seq OWNED BY public.probe_event.probe_event_key;


--
-- Name: problem; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.problem (
    problem_key bigint NOT NULL,
    problem_fingerprint character varying(16) NOT NULL,
    problem_exception jsonb,
    problem_reported_at timestamp with time zone DEFAULT now() NOT NULL,
    problem_dispatched_at timestamp with time zone,
    problem_resolved_at timestamp with time zone,
    problem_type character varying(500) NOT NULL,
    problem_title character varying(500) NOT NULL,
    problem_status integer,
    problem_detail text,
    problem_instance character varying(2048),
    problem_extensions jsonb,
    app_key integer NOT NULL,
    environment_key integer NOT NULL,
    problem_account_id uuid,
    problem_account_email character varying(254),
    problem_app_version character varying(100)
);


--
-- Name: COLUMN problem.problem_app_version; Type: COMMENT; Schema: public; Owner: -
--

COMMENT ON COLUMN public.problem.problem_app_version IS 'Version the reporting process declared for itself, e.g. 1.3.174+db890ee. NULL when the reporter sent none; readers then show the app registry version, which is the last build cut rather than the build that threw.';


--
-- Name: problem_problem_key_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.problem_problem_key_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: problem_problem_key_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.problem_problem_key_seq OWNED BY public.problem.problem_key;


--
-- Name: server; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.server (
    server_key integer NOT NULL,
    server_number smallint,
    server_handle character varying(100) NOT NULL,
    server_name character varying(100) NOT NULL,
    server_description character varying(500),
    server_created_at timestamp with time zone DEFAULT now() NOT NULL,
    server_updated_at timestamp with time zone
);


--
-- Name: server_server_key_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.server_server_key_seq
    AS integer
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: server_server_key_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.server_server_key_seq OWNED BY public.server.server_key;


--
-- Name: service; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.service (
    service_key integer NOT NULL,
    service_handle character varying(100) NOT NULL,
    service_name character varying(100) NOT NULL,
    service_url character varying(2048) NOT NULL,
    service_is_paused boolean DEFAULT false NOT NULL,
    owner_key integer NOT NULL,
    environment_key integer NOT NULL,
    app_key integer NOT NULL,
    service_created_at timestamp with time zone DEFAULT now() NOT NULL,
    service_updated_at timestamp with time zone,
    service_iis_site_number integer
);


--
-- Name: service_daily; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.service_daily (
    service_key integer NOT NULL,
    service_daily_date date NOT NULL,
    service_daily_probe_count integer DEFAULT 0 NOT NULL,
    service_daily_operational_count integer DEFAULT 0 NOT NULL,
    service_daily_latency_sum_ms bigint DEFAULT 0 NOT NULL
);


--
-- Name: service_service_key_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.service_service_key_seq
    AS integer
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: service_service_key_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.service_service_key_seq OWNED BY public.service.service_key;


--
-- Name: service_state; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.service_state (
    service_key integer NOT NULL,
    service_state_history_json jsonb DEFAULT '[]'::jsonb NOT NULL,
    service_state_latency_ms integer DEFAULT 0 NOT NULL,
    service_state_last_status character varying(16) DEFAULT 'operational'::character varying NOT NULL,
    service_state_last_check_at timestamp with time zone,
    service_state_last_outage_at timestamp with time zone
);


--
-- Name: subscriber; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.subscriber (
    subscriber_key integer NOT NULL,
    subscriber_email character varying(254) NOT NULL,
    owner_key integer NOT NULL,
    subscriber_confirm_token bytea NOT NULL,
    subscriber_unsubscribe_token bytea NOT NULL,
    subscriber_created_at timestamp with time zone DEFAULT now() NOT NULL,
    subscriber_confirmed_at timestamp with time zone
);


--
-- Name: subscriber_subscriber_key_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.subscriber_subscriber_key_seq
    AS integer
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: subscriber_subscriber_key_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.subscriber_subscriber_key_seq OWNED BY public.subscriber.subscriber_key;


--
-- Name: account_email_change account_email_change_key; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.account_email_change ALTER COLUMN account_email_change_key SET DEFAULT nextval('public.account_email_change_change_key_seq'::regclass);


--
-- Name: account_password_change account_password_change_key; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.account_password_change ALTER COLUMN account_password_change_key SET DEFAULT nextval('public.account_password_change_change_key_seq'::regclass);


--
-- Name: account_recovery account_recovery_key; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.account_recovery ALTER COLUMN account_recovery_key SET DEFAULT nextval('public.account_recovery_recovery_key_seq'::regclass);


--
-- Name: announcement announcement_key; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.announcement ALTER COLUMN announcement_key SET DEFAULT nextval('public.announcement_announcement_key_seq'::regclass);


--
-- Name: app app_key; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.app ALTER COLUMN app_key SET DEFAULT nextval('public.app_app_key_seq'::regclass);


--
-- Name: environment environment_key; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.environment ALTER COLUMN environment_key SET DEFAULT nextval('public.environment_environment_key_seq'::regclass);


--
-- Name: idempotency idempotency_key; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.idempotency ALTER COLUMN idempotency_key SET DEFAULT nextval('public.idempotency_idempotency_key_seq'::regclass);


--
-- Name: outage outage_key; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.outage ALTER COLUMN outage_key SET DEFAULT nextval('public.outage_outage_key_seq'::regclass);


--
-- Name: outage_update outage_update_key; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.outage_update ALTER COLUMN outage_update_key SET DEFAULT nextval('public.outage_update_update_key_seq'::regclass);


--
-- Name: owner owner_key; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.owner ALTER COLUMN owner_key SET DEFAULT nextval('public.owner_owner_key_seq'::regclass);


--
-- Name: probe_event probe_event_key; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.probe_event ALTER COLUMN probe_event_key SET DEFAULT nextval('public.probe_event_probe_event_key_seq'::regclass);


--
-- Name: problem problem_key; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.problem ALTER COLUMN problem_key SET DEFAULT nextval('public.problem_problem_key_seq'::regclass);


--
-- Name: server server_key; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.server ALTER COLUMN server_key SET DEFAULT nextval('public.server_server_key_seq'::regclass);


--
-- Name: service service_key; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.service ALTER COLUMN service_key SET DEFAULT nextval('public.service_service_key_seq'::regclass);


--
-- Name: subscriber subscriber_key; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.subscriber ALTER COLUMN subscriber_key SET DEFAULT nextval('public.subscriber_subscriber_key_seq'::regclass);


--
-- Name: account pk_account; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.account
    ADD CONSTRAINT pk_account PRIMARY KEY (account_id);


--
-- Name: account_email_change pk_account_email_change; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.account_email_change
    ADD CONSTRAINT pk_account_email_change PRIMARY KEY (account_email_change_key);


--
-- Name: account_password_change pk_account_password_change; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.account_password_change
    ADD CONSTRAINT pk_account_password_change PRIMARY KEY (account_password_change_key);


--
-- Name: account_recovery pk_account_recovery; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.account_recovery
    ADD CONSTRAINT pk_account_recovery PRIMARY KEY (account_recovery_key);


--
-- Name: account_session pk_account_session; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.account_session
    ADD CONSTRAINT pk_account_session PRIMARY KEY (account_session_id);


--
-- Name: announcement pk_announcement; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.announcement
    ADD CONSTRAINT pk_announcement PRIMARY KEY (announcement_key);


--
-- Name: app pk_app; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.app
    ADD CONSTRAINT pk_app PRIMARY KEY (app_key);


--
-- Name: environment pk_environment; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.environment
    ADD CONSTRAINT pk_environment PRIMARY KEY (environment_key);


--
-- Name: idempotency pk_idempotency; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.idempotency
    ADD CONSTRAINT pk_idempotency PRIMARY KEY (idempotency_key);


--
-- Name: migration pk_migration; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.migration
    ADD CONSTRAINT pk_migration PRIMARY KEY (filename);


--
-- Name: outage pk_outage; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.outage
    ADD CONSTRAINT pk_outage PRIMARY KEY (outage_key);


--
-- Name: outage_update pk_outage_update; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.outage_update
    ADD CONSTRAINT pk_outage_update PRIMARY KEY (outage_update_key);


--
-- Name: owner pk_owner; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.owner
    ADD CONSTRAINT pk_owner PRIMARY KEY (owner_key);


--
-- Name: probe_event pk_probe_event; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.probe_event
    ADD CONSTRAINT pk_probe_event PRIMARY KEY (probe_event_key);


--
-- Name: problem pk_problem; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.problem
    ADD CONSTRAINT pk_problem PRIMARY KEY (problem_key);


--
-- Name: server pk_server; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.server
    ADD CONSTRAINT pk_server PRIMARY KEY (server_key);


--
-- Name: service pk_service; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.service
    ADD CONSTRAINT pk_service PRIMARY KEY (service_key);


--
-- Name: service_daily pk_service_daily; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.service_daily
    ADD CONSTRAINT pk_service_daily PRIMARY KEY (service_key, service_daily_date);


--
-- Name: service_state pk_service_state; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.service_state
    ADD CONSTRAINT pk_service_state PRIMARY KEY (service_key);


--
-- Name: subscriber pk_subscriber; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.subscriber
    ADD CONSTRAINT pk_subscriber PRIMARY KEY (subscriber_key);


--
-- Name: ix_account_email_change_account; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_account_email_change_account ON public.account_email_change USING btree (account_id);


--
-- Name: ix_account_email_change_hash; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_account_email_change_hash ON public.account_email_change USING btree (account_email_change_hash);


--
-- Name: ix_account_recovery_account; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_account_recovery_account ON public.account_recovery USING btree (account_id);


--
-- Name: ix_account_session_account; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_account_session_account ON public.account_session USING btree (account_id);


--
-- Name: ix_account_session_active; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_account_session_active ON public.account_session USING btree (account_session_expires_at) WHERE (account_session_revoked_at IS NULL);


--
-- Name: ix_announcement_owner; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_announcement_owner ON public.announcement USING btree (owner_key);


--
-- Name: ix_announcement_pending; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_announcement_pending ON public.announcement USING btree (announcement_publish_at) WHERE (announcement_dispatched_at IS NULL);


--
-- Name: ix_announcement_publish_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_announcement_publish_at ON public.announcement USING btree (announcement_publish_at);


--
-- Name: ix_app_owner; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_app_owner ON public.app USING btree (owner_key);


--
-- Name: ix_idempotency_expires; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_idempotency_expires ON public.idempotency USING btree (idempotency_expires_at);


--
-- Name: ix_outage_open_by_svc; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_outage_open_by_svc ON public.outage USING btree (service_key) WHERE ((outage_status)::text <> 'resolved'::text);


--
-- Name: ix_outage_service; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_outage_service ON public.outage USING btree (service_key);


--
-- Name: ix_outage_started; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_outage_started ON public.outage USING btree (outage_started_at DESC);


--
-- Name: ix_outage_status; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_outage_status ON public.outage USING btree (outage_status);


--
-- Name: ix_outage_update_outage; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_outage_update_outage ON public.outage_update USING btree (outage_key, outage_update_created_at);


--
-- Name: ix_probe_event_service_checked; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_probe_event_service_checked ON public.probe_event USING btree (service_key, probe_event_checked_at DESC);


--
-- Name: ix_problem_app; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_problem_app ON public.problem USING btree (app_key);


--
-- Name: ix_problem_dispatched; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_problem_dispatched ON public.problem USING btree (problem_fingerprint) WHERE (problem_dispatched_at IS NULL);


--
-- Name: ix_problem_environment; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_problem_environment ON public.problem USING btree (environment_key);


--
-- Name: ix_problem_fingerprint; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_problem_fingerprint ON public.problem USING btree (problem_fingerprint);


--
-- Name: ix_problem_reported_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_problem_reported_at ON public.problem USING btree (problem_reported_at DESC);


--
-- Name: ix_problem_unresolved; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_problem_unresolved ON public.problem USING btree (problem_reported_at DESC) WHERE (problem_resolved_at IS NULL);


--
-- Name: ix_service_active; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_service_active ON public.service USING btree (service_is_paused) WHERE (service_is_paused = false);


--
-- Name: ix_service_app; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_service_app ON public.service USING btree (app_key);


--
-- Name: ix_service_daily_day; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_service_daily_day ON public.service_daily USING btree (service_daily_date);


--
-- Name: ix_service_env; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_service_env ON public.service USING btree (environment_key);


--
-- Name: ix_service_owner; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_service_owner ON public.service USING btree (owner_key);


--
-- Name: ix_subscriber_confirmed; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_subscriber_confirmed ON public.subscriber USING btree (owner_key) WHERE (subscriber_confirmed_at IS NOT NULL);


--
-- Name: ux_account_email; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_account_email ON public.account USING btree (lower((account_email)::text));


--
-- Name: ux_account_password_change_hash; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_account_password_change_hash ON public.account_password_change USING btree (account_password_change_hash);


--
-- Name: ux_account_session_token; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_account_session_token ON public.account_session USING btree (account_session_bearer_token_hash);


--
-- Name: ux_app_handle; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_app_handle ON public.app USING btree (app_handle);


--
-- Name: ux_environment_handle; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_environment_handle ON public.environment USING btree (environment_handle);


--
-- Name: ux_environment_number; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_environment_number ON public.environment USING btree (environment_number);


--
-- Name: ux_idempotency_lookup; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_idempotency_lookup ON public.idempotency USING btree (idempotency_bearer_token_hash, idempotency_code);


--
-- Name: ux_owner_handle; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_owner_handle ON public.owner USING btree (owner_handle);


--
-- Name: ux_owner_host; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_owner_host ON public.owner USING btree (lower((owner_host)::text));


--
-- Name: ux_owner_number; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_owner_number ON public.owner USING btree (owner_number);


--
-- Name: ux_server_handle; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_server_handle ON public.server USING btree (server_handle);


--
-- Name: ux_server_number; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_server_number ON public.server USING btree (server_number);


--
-- Name: ux_service_handle; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_service_handle ON public.service USING btree (service_handle);


--
-- Name: ux_subscriber_confirm_tok; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_subscriber_confirm_tok ON public.subscriber USING btree (subscriber_confirm_token);


--
-- Name: ux_subscriber_owner_email; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_subscriber_owner_email ON public.subscriber USING btree (owner_key, lower((subscriber_email)::text));


--
-- Name: ux_subscriber_unsub_tok; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ux_subscriber_unsub_tok ON public.subscriber USING btree (subscriber_unsubscribe_token);


--
-- Name: account_email_change fk_account_email_change_account; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.account_email_change
    ADD CONSTRAINT fk_account_email_change_account FOREIGN KEY (account_id) REFERENCES public.account(account_id) ON DELETE CASCADE;


--
-- Name: account_password_change fk_account_password_change_account; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.account_password_change
    ADD CONSTRAINT fk_account_password_change_account FOREIGN KEY (account_id) REFERENCES public.account(account_id) ON DELETE CASCADE;


--
-- Name: account_recovery fk_account_recovery_account; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.account_recovery
    ADD CONSTRAINT fk_account_recovery_account FOREIGN KEY (account_id) REFERENCES public.account(account_id) ON DELETE CASCADE;


--
-- Name: account_session fk_account_session_account; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.account_session
    ADD CONSTRAINT fk_account_session_account FOREIGN KEY (account_id) REFERENCES public.account(account_id) ON DELETE CASCADE;


--
-- Name: announcement fk_announcement_account; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.announcement
    ADD CONSTRAINT fk_announcement_account FOREIGN KEY (creator_account_id) REFERENCES public.account(account_id) ON DELETE SET NULL;


--
-- Name: announcement fk_announcement_owner; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.announcement
    ADD CONSTRAINT fk_announcement_owner FOREIGN KEY (owner_key) REFERENCES public.owner(owner_key) ON DELETE CASCADE;


--
-- Name: app fk_app_owner; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.app
    ADD CONSTRAINT fk_app_owner FOREIGN KEY (owner_key) REFERENCES public.owner(owner_key) ON DELETE RESTRICT;


--
-- Name: outage fk_outage_account; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.outage
    ADD CONSTRAINT fk_outage_account FOREIGN KEY (creator_account_id) REFERENCES public.account(account_id) ON DELETE SET NULL;


--
-- Name: outage fk_outage_service; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.outage
    ADD CONSTRAINT fk_outage_service FOREIGN KEY (service_key) REFERENCES public.service(service_key) ON DELETE SET NULL;


--
-- Name: outage_update fk_outage_update_account; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.outage_update
    ADD CONSTRAINT fk_outage_update_account FOREIGN KEY (creator_account_id) REFERENCES public.account(account_id) ON DELETE SET NULL;


--
-- Name: outage_update fk_outage_update_outage; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.outage_update
    ADD CONSTRAINT fk_outage_update_outage FOREIGN KEY (outage_key) REFERENCES public.outage(outage_key) ON DELETE CASCADE;


--
-- Name: probe_event fk_probe_event_service; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.probe_event
    ADD CONSTRAINT fk_probe_event_service FOREIGN KEY (service_key) REFERENCES public.service(service_key) ON DELETE CASCADE;


--
-- Name: problem fk_problem_app; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.problem
    ADD CONSTRAINT fk_problem_app FOREIGN KEY (app_key) REFERENCES public.app(app_key) ON DELETE CASCADE;


--
-- Name: problem fk_problem_environment; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.problem
    ADD CONSTRAINT fk_problem_environment FOREIGN KEY (environment_key) REFERENCES public.environment(environment_key) ON DELETE CASCADE;


--
-- Name: service fk_service_app; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.service
    ADD CONSTRAINT fk_service_app FOREIGN KEY (app_key) REFERENCES public.app(app_key) ON DELETE RESTRICT;


--
-- Name: service_daily fk_service_daily_service; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.service_daily
    ADD CONSTRAINT fk_service_daily_service FOREIGN KEY (service_key) REFERENCES public.service(service_key) ON DELETE CASCADE;


--
-- Name: service fk_service_environment; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.service
    ADD CONSTRAINT fk_service_environment FOREIGN KEY (environment_key) REFERENCES public.environment(environment_key) ON DELETE CASCADE;


--
-- Name: service fk_service_owner; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.service
    ADD CONSTRAINT fk_service_owner FOREIGN KEY (owner_key) REFERENCES public.owner(owner_key) ON DELETE CASCADE;


--
-- Name: service_state fk_service_state_service; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.service_state
    ADD CONSTRAINT fk_service_state_service FOREIGN KEY (service_key) REFERENCES public.service(service_key) ON DELETE CASCADE;


--
-- Name: subscriber fk_subscriber_owner; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.subscriber
    ADD CONSTRAINT fk_subscriber_owner FOREIGN KEY (owner_key) REFERENCES public.owner(owner_key) ON DELETE CASCADE;


--
-- PostgreSQL database dump complete
--

\unrestrict zZ2pgcwpGHINo95b8aAah5s32tAbJ66lU4pZrRLWq2eNTSVXoJlZQtAHFdMfyPD

