-- The admin activity log used to copy every value of a new admin's form, including the password hash,
-- email, phone and date of birth. Remove those from the rows already written; the app no longer logs them.
UPDATE dbo.AdminAudit
SET details = STUFF(details, CHARINDEX(', password_hash=', details),
                    CASE WHEN CHARINDEX(', role=', details) > CHARINDEX(', password_hash=', details)
                         THEN CHARINDEX(', role=', details) - CHARINDEX(', password_hash=', details)
                         ELSE LEN(details) END, '')
WHERE action = 'Create_Admin' AND CHARINDEX(', password_hash=', details) > 0;
