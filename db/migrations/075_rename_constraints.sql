-- 075: Constraint names start with their kind, then the table.
--
-- Every primary key, foreign key and check in Bump carried the name Postgres
-- gave it (app_pkey, service_owner_key_fkey), while the hand-made indexes
-- already said ix_ and ux_. The conventions Hub follows name a constraint
-- pk_<table>, fk_<table>_<referenced table> or ck_<table>_<what>, so an error
-- message or a diff says what kind of rule was hit before you look it up.
--
-- A rename changes no behaviour: no query, no code and no index definition
-- reads a constraint name, and a primary key's index is renamed with it. The
-- not-null constraints keep their generated names, as they do in Hub.
--
-- Each rename is skipped when the old name is absent, so a database whose
-- constraints were already renamed by hand does not fail the migration.

DO $$
DECLARE
    r record;
BEGIN
    FOR r IN
        SELECT * FROM (VALUES
        ('account',                 'account_pkey',                            'pk_account'),
        ('account_email_change',    'account_email_change_pkey',               'pk_account_email_change'),
        ('account_email_change',    'account_email_change_account_id_fkey',    'fk_account_email_change_account'),
        ('account_password_change', 'account_password_change_pkey',            'pk_account_password_change'),
        ('account_password_change', 'account_password_change_account_id_fkey', 'fk_account_password_change_account'),
        ('account_recovery',        'account_recovery_pkey',                   'pk_account_recovery'),
        ('account_recovery',        'account_recovery_account_id_fkey',        'fk_account_recovery_account'),
        ('account_session',         'account_session_pkey',                    'pk_account_session'),
        ('account_session',         'account_session_account_id_fkey',         'fk_account_session_account'),
        ('announcement',            'announcement_pkey',                       'pk_announcement'),
        ('announcement',            'announcement_created_by_fkey',            'fk_announcement_account'),
        ('announcement',            'announcement_owner_key_fkey',             'fk_announcement_owner'),
        ('announcement',            'announcement_announcement_type_check',    'ck_announcement_type'),
        ('app',                     'app_pkey',                                'pk_app'),
        ('app',                     'app_owner_key_fkey',                      'fk_app_owner'),
        ('environment',             'environment_pkey',                        'pk_environment'),
        ('idempotency',             'idempotency_pkey',                        'pk_idempotency'),
        ('outage',                  'outage_pkey',                             'pk_outage'),
        ('outage',                  'outage_created_by_fkey',                  'fk_outage_account'),
        ('outage',                  'outage_service_key_fkey',                 'fk_outage_service'),
        ('outage',                  'outage_outage_status_check',              'ck_outage_status'),
        ('outage_update',           'outage_update_pkey',                      'pk_outage_update'),
        ('outage_update',           'outage_update_created_by_fkey',           'fk_outage_update_account'),
        ('outage_update',           'outage_update_outage_key_fkey',           'fk_outage_update_outage'),
        ('outage_update',           'outage_update_update_status_check',       'ck_outage_update_status'),
        ('owner',                   'owner_pkey',                              'pk_owner'),
        ('probe_event',             'probe_event_pkey',                        'pk_probe_event'),
        ('probe_event',             'probe_event_service_key_fkey',            'fk_probe_event_service'),
        ('problem',                 'problem_pkey',                            'pk_problem'),
        ('problem',                 'problem_app_key_fkey',                    'fk_problem_app'),
        ('problem',                 'problem_environment_key_fkey',            'fk_problem_environment'),
        ('server',                  'server_pkey',                             'pk_server'),
        ('service',                 'service_pkey',                            'pk_service'),
        ('service',                 'service_app_key_fkey',                    'fk_service_app'),
        ('service',                 'service_environment_key_fkey',            'fk_service_environment'),
        ('service',                 'service_owner_key_fkey',                  'fk_service_owner'),
        ('service_daily',           'service_daily_pkey',                      'pk_service_daily'),
        ('service_daily',           'service_daily_service_key_fkey',          'fk_service_daily_service'),
        ('service_state',           'service_state_pkey',                      'pk_service_state'),
        ('service_state',           'service_state_service_key_fkey',          'fk_service_state_service'),
        ('subscriber',              'subscriber_pkey',                         'pk_subscriber'),
        ('subscriber',              'subscriber_owner_key_fkey',               'fk_subscriber_owner')
        ) AS v(table_name, old_name, new_name)
    LOOP
        IF EXISTS (
            SELECT 1
              FROM pg_constraint c
             WHERE c.conrelid = ('public.' || r.table_name)::regclass
               AND c.conname = r.old_name
        ) THEN
            EXECUTE format('ALTER TABLE public.%I RENAME CONSTRAINT %I TO %I',
                           r.table_name, r.old_name, r.new_name);
        END IF;
    END LOOP;
END
$$;
