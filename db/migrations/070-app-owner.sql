-- 070: Every app belongs to an owner, and every service belongs to an app.
--
-- 020 left service.app_key nullable because not every probed site had an
-- application reporting to Bump. In practice the gap only grew: the admin
-- create-service form had no app field, so every service added through it
-- arrived unlinked, with no route to its problem reports. Sites that report
-- nothing now belong to the app that serves them, so the link can be
-- required. Deleting an app that still has services is refused rather than
-- detaching them.
--
-- owner_key places each app on one owner's roster, the tier services already
-- carry. Deleting an owner that still has apps is refused for the same reason.
--
-- app_aliases holds former handles still accepted from reporters, so a rename
-- does not have to land in the same hour as every repo that reports under the
-- old handle. Unlike environment_aliases it does not repeat the canonical
-- handle: each entry is a handle the app used to have. Aliases are for
-- reading (problem reports, version reads and bumps), never for writing.
--
-- A database that already holds apps or services needs each one assigned
-- before this runs. A row left unassigned makes SET NOT NULL fail, the
-- migration roll back, and the API refuse to start: loud on purpose.

ALTER TABLE app ADD COLUMN IF NOT EXISTS owner_key   int    REFERENCES owner(owner_key) ON DELETE RESTRICT;
ALTER TABLE app ADD COLUMN IF NOT EXISTS app_aliases text[] NOT NULL DEFAULT ARRAY[]::text[];

CREATE INDEX IF NOT EXISTS ix_app_owner ON app (owner_key);

ALTER TABLE app     ALTER COLUMN owner_key SET NOT NULL;
ALTER TABLE service ALTER COLUMN app_key   SET NOT NULL;

ALTER TABLE service DROP CONSTRAINT IF EXISTS service_app_key_fkey;
ALTER TABLE service ADD  CONSTRAINT service_app_key_fkey
    FOREIGN KEY (app_key) REFERENCES app(app_key) ON DELETE RESTRICT;
