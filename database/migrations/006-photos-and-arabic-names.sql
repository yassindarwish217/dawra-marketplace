-- Every store and product keeps its own photo (a file under wwwroot/images) and, optionally, an Arabic name and description.
ALTER TABLE dbo.Business ADD image VARCHAR(100) NULL, name_ar NVARCHAR(100) NULL, description_ar NVARCHAR(255) NULL;
ALTER TABLE dbo.Product ADD image VARCHAR(100) NULL, name_ar NVARCHAR(100) NULL, description_ar NVARCHAR(255) NULL;
