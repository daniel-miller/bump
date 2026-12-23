-- 080: Drop the account tables.
--
-- People sign in through an identity provider, so Bump keeps no passwords,
-- sessions or two-factor secrets. Migration 079 copied each creator's address
-- onto the outages, updates and announcements that named an account.
--
-- There is no CASCADE, so anything unexpected that still depends on these
-- tables stops the migration instead of being dropped with them.

ALTER TABLE announcement  DROP COLUMN IF EXISTS creator_account_id;
ALTER TABLE outage        DROP COLUMN IF EXISTS creator_account_id;
ALTER TABLE outage_update DROP COLUMN IF EXISTS creator_account_id;

DROP TABLE IF EXISTS account_email_change;
DROP TABLE IF EXISTS account_password_change;
DROP TABLE IF EXISTS account_recovery;
DROP TABLE IF EXISTS account_session;
DROP TABLE IF EXISTS account;
