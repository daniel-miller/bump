-- 077: Handle widths, one misleading _id, and unique index names.
--
-- Three smaller breaks from the naming conventions, fixed together because
-- none of them changes what the database holds.
--
-- A handle is character varying(100) everywhere else. Bump's were 50 (app)
-- and 60 (owner, environment, server, service). Widening a varchar rewrites
-- no row. The API's own length checks are unchanged, so no longer handle can
-- arrive yet.
--
-- service.site_id holds the number IIS gives a site, an integer. The _id
-- suffix is kept for a uuid, and the column had no table prefix, so it
-- becomes service_iis_site_number.
--
-- A unique index starts ux_, a plain one ix_. 16 unique indexes were
-- created as ix_. OwnersController reads one of them by name to tell a taken
-- host from a taken handle, and changes with this file.
--
-- service_url stays at 2048, wider than the convention's 254, on purpose: a
-- probe URL with a query string can run well past 254.

ALTER TABLE app         ALTER COLUMN app_handle         TYPE character varying(100);
ALTER TABLE environment ALTER COLUMN environment_handle TYPE character varying(100);
ALTER TABLE owner       ALTER COLUMN owner_handle       TYPE character varying(100);
ALTER TABLE server      ALTER COLUMN server_handle      TYPE character varying(100);
ALTER TABLE service     ALTER COLUMN service_handle     TYPE character varying(100);

ALTER TABLE service RENAME COLUMN site_id TO service_iis_site_number;

ALTER INDEX IF EXISTS ix_account_email                RENAME TO ux_account_email;
ALTER INDEX IF EXISTS ix_account_password_change_hash RENAME TO ux_account_password_change_hash;
ALTER INDEX IF EXISTS ix_account_session_token        RENAME TO ux_account_session_token;
ALTER INDEX IF EXISTS ix_app_handle                   RENAME TO ux_app_handle;
ALTER INDEX IF EXISTS ix_environment_handle           RENAME TO ux_environment_handle;
ALTER INDEX IF EXISTS ix_environment_number           RENAME TO ux_environment_number;
ALTER INDEX IF EXISTS ix_idempotency_lookup           RENAME TO ux_idempotency_lookup;
ALTER INDEX IF EXISTS ix_owner_handle                 RENAME TO ux_owner_handle;
ALTER INDEX IF EXISTS ix_owner_host                   RENAME TO ux_owner_host;
ALTER INDEX IF EXISTS ix_owner_number                 RENAME TO ux_owner_number;
ALTER INDEX IF EXISTS ix_server_handle                RENAME TO ux_server_handle;
ALTER INDEX IF EXISTS ix_server_number                RENAME TO ux_server_number;
ALTER INDEX IF EXISTS ix_service_handle               RENAME TO ux_service_handle;
ALTER INDEX IF EXISTS ix_subscriber_confirm_tok       RENAME TO ux_subscriber_confirm_tok;
ALTER INDEX IF EXISTS ix_subscriber_owner_email       RENAME TO ux_subscriber_owner_email;
ALTER INDEX IF EXISTS ix_subscriber_unsub_tok         RENAME TO ux_subscriber_unsub_tok;
