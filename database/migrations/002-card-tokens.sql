-- Never keep full card numbers. Keep the brand, the last four digits, a keyed fingerprint
-- (to spot the same card saved twice) and a fake payment token.
CREATE TABLE dbo.AppSecret (name VARCHAR(50) PRIMARY KEY, value VARBINARY(64) NOT NULL);
INSERT INTO dbo.AppSecret (name, value) VALUES ('card_fingerprint_key', CRYPT_GEN_RANDOM(32));

ALTER TABLE dbo.Card ADD brand VARCHAR(20) NULL, last_four CHAR(4) NULL, fingerprint VARBINARY(32) NULL, payment_token VARCHAR(40) NULL;
GO
DECLARE @key VARBINARY(64) = (SELECT value FROM dbo.AppSecret WHERE name = 'card_fingerprint_key');
UPDATE dbo.Card SET
    brand = CASE LEFT(card_no, 1) WHEN '4' THEN 'Visa' WHEN '5' THEN 'Mastercard' WHEN '3' THEN 'Amex' ELSE 'Card' END,
    last_four = RIGHT(card_no, 4),
    fingerprint = HASHBYTES('SHA2_256', @key + CAST(card_no AS VARBINARY(16))),
    payment_token = 'tok_' + LOWER(REPLACE(CONVERT(VARCHAR(36), NEWID()), '-', ''));

DECLARE @unique sysname = (
    SELECT kc.name FROM sys.key_constraints kc
    JOIN sys.index_columns ic ON ic.object_id = kc.parent_object_id AND ic.index_id = kc.unique_index_id
    JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
    WHERE kc.parent_object_id = OBJECT_ID('dbo.Card') AND kc.type = 'UQ' AND c.name = 'card_no');
IF @unique IS NOT NULL EXEC('ALTER TABLE dbo.Card DROP CONSTRAINT ' + @unique);
GO
ALTER TABLE dbo.Card DROP COLUMN card_no;
ALTER TABLE dbo.Card ALTER COLUMN brand VARCHAR(20) NOT NULL;
ALTER TABLE dbo.Card ALTER COLUMN last_four CHAR(4) NOT NULL;
ALTER TABLE dbo.Card ALTER COLUMN fingerprint VARBINARY(32) NOT NULL;
ALTER TABLE dbo.Card ALTER COLUMN payment_token VARCHAR(40) NOT NULL;
GO
ALTER TABLE dbo.Card ADD CONSTRAINT UQ_Card_Fingerprint UNIQUE (customer_id, fingerprint);
