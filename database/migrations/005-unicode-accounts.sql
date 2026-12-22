-- Usernames, emails, plates, licenses, promo codes and websites as Unicode too. As VARCHAR, Arabic text
-- became question marks: registration failed and two different Arabic plates or codes looked the same.
-- Existing values are kept. The unique constraints are dropped, then recreated with readable names.
DECLARE @drop NVARCHAR(MAX) = N'';
SELECT @drop += N'ALTER TABLE dbo.' + QUOTENAME(OBJECT_NAME(kc.parent_object_id)) + N' DROP CONSTRAINT ' + QUOTENAME(kc.name) + N';'
FROM sys.key_constraints kc
JOIN sys.index_columns ic ON ic.object_id = kc.parent_object_id AND ic.index_id = kc.unique_index_id
JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
WHERE kc.type = 'UQ' AND (
    (kc.parent_object_id = OBJECT_ID('dbo.Users') AND c.name IN ('username', 'email')) OR
    (kc.parent_object_id = OBJECT_ID('dbo.Rider') AND c.name IN ('plate_no', 'license_no')) OR
    (kc.parent_object_id = OBJECT_ID('dbo.Voucher') AND c.name = 'promo_code'));
EXEC (@drop);

ALTER TABLE dbo.Users ALTER COLUMN username NVARCHAR(30) NOT NULL;
ALTER TABLE dbo.Users ALTER COLUMN email NVARCHAR(100) NOT NULL;
ALTER TABLE dbo.Rider ALTER COLUMN plate_no NVARCHAR(15) NOT NULL;
ALTER TABLE dbo.Rider ALTER COLUMN license_no NVARCHAR(20) NOT NULL;
ALTER TABLE dbo.Voucher ALTER COLUMN promo_code NVARCHAR(30) NOT NULL;
ALTER TABLE dbo.Business ALTER COLUMN link_website NVARCHAR(255) NULL;
GO
ALTER TABLE dbo.Users ADD CONSTRAINT UQ_Users_Username UNIQUE (username);
ALTER TABLE dbo.Users ADD CONSTRAINT UQ_Users_Email UNIQUE (email);
ALTER TABLE dbo.Rider ADD CONSTRAINT UQ_Rider_Plate UNIQUE (plate_no);
ALTER TABLE dbo.Rider ADD CONSTRAINT UQ_Rider_License UNIQUE (license_no);
ALTER TABLE dbo.Voucher ADD CONSTRAINT UQ_Voucher_Code UNIQUE (promo_code);
