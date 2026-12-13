-- Product categories offered by active businesses.
-- Apply to the marketplace database after loading the Dawra schema and seed.

CREATE OR ALTER VIEW h_ProductCategories
AS
SELECT DISTINCT p.category
FROM Product p
JOIN Business b ON b.business_id = p.business_id
WHERE p.is_available = 1 AND p.stock > 0 AND b.status = 'Active';
GO
