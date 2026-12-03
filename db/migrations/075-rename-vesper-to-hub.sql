-- 075: The CMDS v5 app's handle changes from vesper to hub, and its services
-- follow the package names they now deploy.
--
-- The app's codename changed from Vesper to Hub on 2026-12-02. Releases built
-- before the rename still report as vesper, so vesper stays as an alias until
-- the last of them is gone. Problems and services point at the app by app_key,
-- so the version line and every report stay with it.
--
-- Two of the services moved to apps of their own before the rename: the
-- certificate verification site deploys the Verify package (app verify), and
-- the SAML broker deploys Sso.Api from daniel-miller/sso (app sso). The
-- documentation site has no package (GitHub Pages builds it), so it takes
-- <site>-www. A service keeps its current app where the target app does not
-- exist, as on a work database that never registered verify or sso.
--
-- Keyed by handle, so this does nothing on a fresh database, where
-- seed-canon.sql writes the new handles, nor on live, where the same renames
-- were made in the admin UI on 2026-12-03.

UPDATE app
   SET app_handle  = 'hub',
       app_aliases = array_append(array_remove(app_aliases, 'vesper'), 'vesper'),
       updated_at  = now()
 WHERE app_handle = 'vesper'
   AND NOT EXISTS (SELECT 1 FROM app WHERE app_handle = 'hub');

UPDATE service s
   SET service_handle = v.new_handle,
       app_key        = COALESCE((SELECT app_key FROM app WHERE app_handle = v.app_handle),
                                 s.app_key),
       updated_at     = now()
  FROM (VALUES ('vesper-api',    'hub-api',  'hub'),
               ('vesper-web',    'hub-web',  'hub'),
               ('vesper-docs',   'docs-www', 'hub'),
               ('vesper-verify', 'verify',   'verify'),
               ('vesper-saml',   'sso-api',  'sso'))
       AS v(old_handle, new_handle, app_handle)
 WHERE s.service_handle = v.old_handle
   AND NOT EXISTS (SELECT 1 FROM service WHERE service_handle = v.new_handle);
