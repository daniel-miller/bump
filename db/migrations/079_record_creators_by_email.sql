-- 079: Outages, updates and announcements record who made them by email.
--
-- People now sign in through an identity provider and Bump keeps no accounts,
-- so there is no account row for creator_account_id to point at. The address
-- a person signed in with is recorded instead, and rows that already name an
-- account take that account's address.
--
-- The account tables and the creator_account_id columns stay for now. The
-- release before this one still reads them, and these files run when the API
-- starts, so dropping them here would leave nothing to roll back to. A later
-- migration drops them.

ALTER TABLE announcement  ADD COLUMN IF NOT EXISTS announcement_created_by  character varying(254);
ALTER TABLE outage        ADD COLUMN IF NOT EXISTS outage_created_by        character varying(254);
ALTER TABLE outage_update ADD COLUMN IF NOT EXISTS outage_update_created_by character varying(254);

UPDATE announcement
   SET announcement_created_by = account.account_email
  FROM account
 WHERE account.account_id = announcement.creator_account_id
   AND announcement.announcement_created_by IS NULL;

UPDATE outage
   SET outage_created_by = account.account_email
  FROM account
 WHERE account.account_id = outage.creator_account_id
   AND outage.outage_created_by IS NULL;

UPDATE outage_update
   SET outage_update_created_by = account.account_email
  FROM account
 WHERE account.account_id = outage_update.creator_account_id
   AND outage_update.outage_update_created_by IS NULL;
