-- Photos that partners upload. The demo photos are files under wwwroot/images; these stay in the database, so a backup holds them too.
CREATE TABLE dbo.Photo (
    photo_id INT IDENTITY(1,1) PRIMARY KEY,
    business_id INT NOT NULL REFERENCES dbo.Business(business_id),
    content VARBINARY(MAX) NOT NULL,
    added_at DATETIME NOT NULL DEFAULT GETDATE()
);
