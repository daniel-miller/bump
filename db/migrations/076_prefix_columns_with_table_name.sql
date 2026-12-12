-- 076: Every column starts with the name of its table.
--
-- Bump's columns were named for what they hold and nothing more: created_at
-- on 13 tables, expires_at on four, latency_ms on two. The convention Hub and
-- Clip follow puts the table's name in front of every column except a foreign
-- key, so a name means the same thing in every query and result set, no two
-- tables share a column name by accident, and a search for
-- service_created_at finds every place that value is read or written.
--
-- 97 columns are renamed. Most only gain the prefix. The rest:
--
--   * Booleans say is_, has_ or can_: service_is_paused, account_has_totp,
--     outage_is_auto_created, outage_update_is_published,
--     announcement_can_notify_subscribers.
--   * The three created_by columns point at account.account_id, so they take
--     the referenced key's name with a role in front: creator_account_id.
--   * Keys that shortened their table's name spell it out:
--     account_email_change_key, account_password_change_key,
--     account_recovery_key, account_session_id, outage_update_key.
--   * account.locked_until is a timestamp, so it ends in _at:
--     account_lock_expires_at.
--   * service_daily.day is a date, so it ends in _date, and its probes column
--     is a count: service_daily_date, service_daily_probe_count.
--
-- The integer _key primary keys stay as they are, on purpose. Problem numbers
-- are quoted by people and appear in URLs, and app keys are in the API that
-- build scripts call. The _id suffix is kept for a uuid.
--
-- A rename carries its indexes, constraints and defaults with it, so nothing
-- is rebuilt and no row is rewritten. The release that ships this file ships
-- the matching SQL in Bump.Api and Bump.Worker; a worker from the release
-- before fails its queries until it is replaced.

ALTER TABLE account RENAME COLUMN password_hash TO account_password_hash;
ALTER TABLE account RENAME COLUMN password_salt TO account_password_salt;
ALTER TABLE account RENAME COLUMN password_alg TO account_password_alg;
ALTER TABLE account RENAME COLUMN totp_secret TO account_totp_secret;
ALTER TABLE account RENAME COLUMN failed_login_count TO account_failed_login_count;
ALTER TABLE account RENAME COLUMN created_at TO account_created_at;
ALTER TABLE account RENAME COLUMN updated_at TO account_updated_at;
ALTER TABLE account RENAME COLUMN totp_enabled TO account_has_totp;
ALTER TABLE account RENAME COLUMN locked_until TO account_lock_expires_at;

ALTER TABLE account_email_change RENAME COLUMN new_email TO account_email_change_new_email;
ALTER TABLE account_email_change RENAME COLUMN expires_at TO account_email_change_expires_at;
ALTER TABLE account_email_change RENAME COLUMN used_at TO account_email_change_used_at;
ALTER TABLE account_email_change RENAME COLUMN created_at TO account_email_change_created_at;
ALTER TABLE account_email_change RENAME COLUMN change_key TO account_email_change_key;
ALTER TABLE account_email_change RENAME COLUMN change_hash TO account_email_change_hash;

ALTER TABLE account_password_change RENAME COLUMN expires_at TO account_password_change_expires_at;
ALTER TABLE account_password_change RENAME COLUMN used_at TO account_password_change_used_at;
ALTER TABLE account_password_change RENAME COLUMN created_at TO account_password_change_created_at;
ALTER TABLE account_password_change RENAME COLUMN change_key TO account_password_change_key;
ALTER TABLE account_password_change RENAME COLUMN change_hash TO account_password_change_hash;

ALTER TABLE account_recovery RENAME COLUMN created_at TO account_recovery_created_at;
ALTER TABLE account_recovery RENAME COLUMN used_at TO account_recovery_used_at;
ALTER TABLE account_recovery RENAME COLUMN recovery_key TO account_recovery_key;
ALTER TABLE account_recovery RENAME COLUMN recovery_hash TO account_recovery_hash;

ALTER TABLE account_session RENAME COLUMN user_agent TO account_session_user_agent;
ALTER TABLE account_session RENAME COLUMN user_ip TO account_session_user_ip;
ALTER TABLE account_session RENAME COLUMN bearer_token_hash TO account_session_bearer_token_hash;
ALTER TABLE account_session RENAME COLUMN created_at TO account_session_created_at;
ALTER TABLE account_session RENAME COLUMN expires_at TO account_session_expires_at;
ALTER TABLE account_session RENAME COLUMN revoked_at TO account_session_revoked_at;
ALTER TABLE account_session RENAME COLUMN session_id TO account_session_id;

ALTER TABLE announcement RENAME COLUMN created_at TO announcement_created_at;
ALTER TABLE announcement RENAME COLUMN updated_at TO announcement_updated_at;
ALTER TABLE announcement RENAME COLUMN publish_at TO announcement_publish_at;
ALTER TABLE announcement RENAME COLUMN auto_hide_at TO announcement_auto_hide_at;
ALTER TABLE announcement RENAME COLUMN dispatched_at TO announcement_dispatched_at;
ALTER TABLE announcement RENAME COLUMN notify_subscribers TO announcement_can_notify_subscribers;
ALTER TABLE announcement RENAME COLUMN created_by TO creator_account_id;

ALTER TABLE app RENAME COLUMN version_major TO app_version_major;
ALTER TABLE app RENAME COLUMN version_minor TO app_version_minor;
ALTER TABLE app RENAME COLUMN version_patch TO app_version_patch;
ALTER TABLE app RENAME COLUMN created_at TO app_created_at;
ALTER TABLE app RENAME COLUMN updated_at TO app_updated_at;

ALTER TABLE environment RENAME COLUMN is_special_purpose TO environment_is_special_purpose;
ALTER TABLE environment RENAME COLUMN is_derived_from_live TO environment_is_derived_from_live;
ALTER TABLE environment RENAME COLUMN created_at TO environment_created_at;
ALTER TABLE environment RENAME COLUMN updated_at TO environment_updated_at;

ALTER TABLE idempotency RENAME COLUMN bearer_token_hash TO idempotency_bearer_token_hash;
ALTER TABLE idempotency RENAME COLUMN request_fingerprint TO idempotency_request_fingerprint;
ALTER TABLE idempotency RENAME COLUMN response_status TO idempotency_response_status;
ALTER TABLE idempotency RENAME COLUMN response_content_type TO idempotency_response_content_type;
ALTER TABLE idempotency RENAME COLUMN response_body TO idempotency_response_body;
ALTER TABLE idempotency RENAME COLUMN created_at TO idempotency_created_at;
ALTER TABLE idempotency RENAME COLUMN expires_at TO idempotency_expires_at;

ALTER TABLE outage RENAME COLUMN root_cause TO outage_root_cause;
ALTER TABLE outage RENAME COLUMN created_at TO outage_created_at;
ALTER TABLE outage RENAME COLUMN started_at TO outage_started_at;
ALTER TABLE outage RENAME COLUMN resolved_at TO outage_resolved_at;
ALTER TABLE outage RENAME COLUMN updated_at TO outage_updated_at;
ALTER TABLE outage RENAME COLUMN auto_created TO outage_is_auto_created;
ALTER TABLE outage RENAME COLUMN created_by TO creator_account_id;

ALTER TABLE outage_update RENAME COLUMN update_key TO outage_update_key;
ALTER TABLE outage_update RENAME COLUMN update_message TO outage_update_message;
ALTER TABLE outage_update RENAME COLUMN update_status TO outage_update_status;
ALTER TABLE outage_update RENAME COLUMN published TO outage_update_is_published;
ALTER TABLE outage_update RENAME COLUMN created_by TO creator_account_id;
ALTER TABLE outage_update RENAME COLUMN created_at TO outage_update_created_at;

ALTER TABLE owner RENAME COLUMN created_at TO owner_created_at;
ALTER TABLE owner RENAME COLUMN updated_at TO owner_updated_at;

ALTER TABLE server RENAME COLUMN created_at TO server_created_at;
ALTER TABLE server RENAME COLUMN updated_at TO server_updated_at;

ALTER TABLE probe_event RENAME COLUMN checked_at TO probe_event_checked_at;
ALTER TABLE probe_event RENAME COLUMN is_operational TO probe_event_is_operational;
ALTER TABLE probe_event RENAME COLUMN latency_ms TO probe_event_latency_ms;
ALTER TABLE probe_event RENAME COLUMN probe_status TO probe_event_status;

ALTER TABLE problem RENAME COLUMN reported_at TO problem_reported_at;
ALTER TABLE problem RENAME COLUMN dispatched_at TO problem_dispatched_at;
ALTER TABLE problem RENAME COLUMN resolved_at TO problem_resolved_at;
ALTER TABLE problem RENAME COLUMN account_id TO problem_account_id;
ALTER TABLE problem RENAME COLUMN account_email TO problem_account_email;
ALTER TABLE problem RENAME COLUMN app_version TO problem_app_version;

ALTER TABLE service RENAME COLUMN created_at TO service_created_at;
ALTER TABLE service RENAME COLUMN updated_at TO service_updated_at;
ALTER TABLE service RENAME COLUMN service_paused TO service_is_paused;

ALTER TABLE service_daily RENAME COLUMN day TO service_daily_date;
ALTER TABLE service_daily RENAME COLUMN probes TO service_daily_probe_count;
ALTER TABLE service_daily RENAME COLUMN operational_count TO service_daily_operational_count;
ALTER TABLE service_daily RENAME COLUMN latency_sum_ms TO service_daily_latency_sum_ms;

ALTER TABLE service_state RENAME COLUMN history_json TO service_state_history_json;
ALTER TABLE service_state RENAME COLUMN latency_ms TO service_state_latency_ms;
ALTER TABLE service_state RENAME COLUMN last_status TO service_state_last_status;
ALTER TABLE service_state RENAME COLUMN last_check_at TO service_state_last_check_at;
ALTER TABLE service_state RENAME COLUMN last_outage_at TO service_state_last_outage_at;

ALTER TABLE subscriber RENAME COLUMN confirm_token TO subscriber_confirm_token;
ALTER TABLE subscriber RENAME COLUMN unsubscribe_token TO subscriber_unsubscribe_token;
ALTER TABLE subscriber RENAME COLUMN created_at TO subscriber_created_at;
ALTER TABLE subscriber RENAME COLUMN confirmed_at TO subscriber_confirmed_at;

-- PostgreSQL 18 names each not-null constraint after its column, and a column
-- rename leaves the old name behind. Give those constraints the name they
-- would have had, so a schema export does not spell every one out. A name
-- over 63 characters is shortened the way Postgres does it, a character at a
-- time from the longer of the table and column parts. Earlier versions keep
-- no such constraints and the loop finds nothing.
DO $$
DECLARE
    r record;
    t text;
    c text;
BEGIN
    FOR r IN
        SELECT k.conrelid::regclass AS table_ref,
               k.conname            AS old_name,
               rel.relname          AS table_name,
               a.attname            AS column_name
          FROM pg_constraint k
          JOIN pg_class rel   ON rel.oid = k.conrelid
          JOIN pg_attribute a ON a.attrelid = k.conrelid AND a.attnum = k.conkey[1]
         WHERE k.contype = 'n'
           AND k.connamespace = 'public'::regnamespace
    LOOP
        t := r.table_name;
        c := r.column_name;
        WHILE length(t) + length(c) + length('__not_null') > 63 LOOP
            IF length(t) > length(c) THEN
                t := left(t, length(t) - 1);
            ELSE
                c := left(c, length(c) - 1);
            END IF;
        END LOOP;
        IF r.old_name <> t || '_' || c || '_not_null' THEN
            EXECUTE format('ALTER TABLE %s RENAME CONSTRAINT %I TO %I',
                           r.table_ref, r.old_name, t || '_' || c || '_not_null');
        END IF;
    END LOOP;
END
$$;
