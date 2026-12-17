-- seed-canon.sql: example rosters, so a fresh clone starts with something to look at.
-- tools/reset-database.ps1 applies this after the migrations. Acme and Globex are made up.
--
-- A real installation keeps its own seed-canon.sql outside this repo, because it names the
-- owners Bump serves and the addresses it probes. Pass its folder as -SeedFolder.
--
-- Owner and environment numbers are roster positions: records of numbers already assigned,
-- never reordered; new entries append at the bottom.

INSERT INTO owner (owner_number, owner_handle, owner_name, owner_description, owner_host)
VALUES (1, 'share',  'Share',       'Global owner for data shareable across owners', NULL),
       (2, 'acme',   'Acme Corp',   'An owner whose board has its own hostname and theme', 'status.acme.example'),
       (3, 'globex', 'Globex',      'An owner whose board has the default look', NULL);

INSERT INTO environment (environment_number, environment_handle, environment_name, environment_description, environment_aliases, environment_is_special_purpose, environment_is_derived_from_live)
VALUES
    (1, 'live',  'Live',  'Production environment with real users and real data', ARRAY ['live','prod','production']::text[], false, false),
    (2, 'stage', 'Stage', 'Pre-production gate with near-parity to production, optional and rarely needed', ARRAY ['sandbox','stage','staging']::text[], false, false),
    (3, 'test',  'Test',  'Testing environment for: automated tests, unit tests, integration tests (test); manual quality assurance tests by internal teams (qa); manual user acceptance tests by external teams for customer/user signoff (uat)', ARRAY ['dev','development','qa','test','uat']::text[], false, false),
    (4, 'work',  'Work',  'Local development work environment (internal and private) for rapid iteration and debugging', ARRAY ['local','work']::text[], false, false),

    (5, 'cold',  'Cold',  'Copy of live data that is not kept current: archival, data warehousing, and offline analysis. Cold means stale, not slow - it may be queried freely; it simply is not tracking live', ARRAY ['cold']::text[], true, true),
    (6, 'echo',  'Echo',  'Hot, continuously refreshed duplicate of live, for disaster recovery and for operator reporting without loading the live database', ARRAY ['echo']::text[], true, true),

    (7, 'demo',  'Demo',  'Demonstration environment shown to prospects and customers, and the working environment for sales, marketing, and customer support: prospect demos, customer onboarding, and training on how to use the platform. Curated data chosen to look good rather than to match production', ARRAY ['demo','preview','promo']::text[], true, false);

INSERT INTO server (server_number, server_handle, server_name)
VALUES ( 1, 'a', 'Alpha'),
       ( 2, 'b', 'Bravo'),
       ( 3, 'c', 'Charlie'),
       ( 4, 'd', 'Delta'),
       ( 5, 'e', 'Echo'),
       ( 6, 'f', 'Foxtrot'),
       ( 7, 'g', 'Golf'),
       ( 8, 'h', 'Hotel'),
       ( 9, 'i', 'India'),
       (10, 'j', 'Juliet'),
       (11, 'k', 'Kilo'),
       (12, 'l', 'Lima'),
       (13, 'm', 'Mike'),
       (14, 'n', 'November'),
       (15, 'o', 'Oscar'),
       (16, 'p', 'Papa'),
       (17, 'q', 'Quebec'),
       (18, 'r', 'Romeo'),
       (19, 's', 'Sierra'),
       (20, 't', 'Tango'),
       (21, 'u', 'Uniform'),
       (22, 'v', 'Victor'),
       (23, 'w', 'Whiskey'),
       (24, 'x', 'X-ray'),
       (25, 'y', 'Yankee'),
       (26, 'z', 'Zulu');

-- App tokens follow the naming convention: short single-word codenames.
-- Every app belongs to an owner (070). Deployed apps report problems and bump
-- versions under these handles; an unknown handle is refused rather than
-- registered, so a new app is added here or through POST /api/apps first.
-- app_aliases carries former handles that a reporting repo still sends until it
-- switches.
INSERT INTO app (app_handle, app_name, app_description, owner_key, app_aliases, app_version_major, app_version_minor, app_version_patch)
SELECT v.app_handle, v.app_name, v.app_description, o.owner_key, v.app_aliases, v.major, v.minor, v.patch
  FROM (VALUES
               ('bump',    'Bump',    'Status, versions, and problem reports (this application)', 'share',  ARRAY []::text[],           0, 0, 1),
               ('anvil',   'Anvil',   'Acme''s customer portal',                                  'acme',   ARRAY ['mallet']::text[],   2, 1, 0),
               ('reactor', 'Reactor', NULL,                                                       'globex', ARRAY []::text[],           1, 0, 0))

      AS v(app_handle, app_name, app_description, owner_handle, app_aliases, major, minor, patch)
           JOIN owner o
           ON o.owner_handle = v.owner_handle;

-- Monitoring roster: the services bump probes. Every service belongs to an
-- app. A handle is the deployed package's name, lowercased with dots as
-- hyphens (Anvil.Api is anvil-api); a site with no package keeps <site>-www.
-- These are paused, because nothing answers at a .example address and the
-- prober would open an outage for each.
INSERT INTO service (service_handle, service_name, service_url, service_is_paused, owner_key, environment_key, app_key)
SELECT s.service_handle, s.service_name, s.service_url, true, o.owner_key, e.environment_key, a.app_key
  FROM (VALUES
               ('anvil-api',      'Anvil API',        'https://anvil.acme.example/api/health',      'acme',   'live', 'anvil'),
               ('anvil-web',      'Anvil web app',    'https://anvil.acme.example',                 'acme',   'live', 'anvil'),
               ('anvil-api-test', 'Anvil API (test)', 'https://test-anvil.acme.example/api/health', 'acme',   'test', 'anvil'),

               ('reactor-web',    'Reactor web app',  'https://reactor.globex.example',             'globex', 'live', 'reactor'))

      AS s(service_handle, service_name, service_url, owner_handle, environment_handle, app_handle)
           JOIN owner o
           ON o.owner_handle = s.owner_handle
           JOIN environment e
           ON e.environment_handle = s.environment_handle
           JOIN app a
           ON a.app_handle = s.app_handle
ORDER BY o.owner_number, s.service_handle;
