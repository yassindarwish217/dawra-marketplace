-- Store names, addresses, products and reviews as Unicode so Arabic text is kept exactly.
-- Drop the index and unique constraint that cover converted columns, convert, then recreate them.
DROP INDEX IF EXISTS IX_Product_Catalog ON dbo.Product;

DECLARE @zone_unique sysname = (
    SELECT kc.name FROM sys.key_constraints kc
    JOIN sys.index_columns ic ON ic.object_id = kc.parent_object_id AND ic.index_id = kc.unique_index_id
    JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
    WHERE kc.parent_object_id = OBJECT_ID('dbo.Zone') AND kc.type = 'UQ' AND c.name = 'zone_name');
IF @zone_unique IS NOT NULL EXEC('ALTER TABLE dbo.Zone DROP CONSTRAINT ' + @zone_unique);

ALTER TABLE dbo.Zone ALTER COLUMN zone_name NVARCHAR(50) NOT NULL;
ALTER TABLE dbo.Users ALTER COLUMN first_name NVARCHAR(30) NOT NULL;
ALTER TABLE dbo.Users ALTER COLUMN middle_name NVARCHAR(30) NULL;
ALTER TABLE dbo.Users ALTER COLUMN last_name NVARCHAR(30) NOT NULL;
ALTER TABLE dbo.Rider ALTER COLUMN vehicle_type NVARCHAR(30) NOT NULL;
ALTER TABLE dbo.Address ALTER COLUMN description NVARCHAR(150) NOT NULL;
ALTER TABLE dbo.Card ALTER COLUMN card_holder_name NVARCHAR(100) NOT NULL;
ALTER TABLE dbo.Business ALTER COLUMN name NVARCHAR(100) NOT NULL;
ALTER TABLE dbo.Business ALTER COLUMN description NVARCHAR(255) NULL;
ALTER TABLE dbo.Business ALTER COLUMN suspension_reason NVARCHAR(255) NULL;
ALTER TABLE dbo.Restaurant ALTER COLUMN cuisine_type NVARCHAR(50) NOT NULL;
ALTER TABLE dbo.Restaurant ALTER COLUMN food_category NVARCHAR(50) NOT NULL;
ALTER TABLE dbo.Pharmacy ALTER COLUMN pharmacy_type NVARCHAR(50) NOT NULL;
ALTER TABLE dbo.Blacklist ALTER COLUMN reason NVARCHAR(255) NOT NULL;
ALTER TABLE dbo.Product ALTER COLUMN name NVARCHAR(100) NOT NULL;
ALTER TABLE dbo.Product ALTER COLUMN description NVARCHAR(255) NULL;
ALTER TABLE dbo.Product ALTER COLUMN category NVARCHAR(50) NOT NULL;
ALTER TABLE dbo.CartItem ALTER COLUMN notes NVARCHAR(255) NULL;
ALTER TABLE dbo.Feedback ALTER COLUMN headline NVARCHAR(100) NOT NULL;
ALTER TABLE dbo.Feedback ALTER COLUMN description NVARCHAR(500) NULL;
GO
ALTER TABLE dbo.Zone ADD CONSTRAINT UQ_Zone_Name UNIQUE (zone_name);
CREATE INDEX IX_Product_Catalog ON dbo.Product(business_id,is_available,category) INCLUDE (name,stock,price,discount_amount);
