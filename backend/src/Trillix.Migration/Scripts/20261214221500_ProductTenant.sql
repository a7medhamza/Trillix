-- Products belong to a tenant. SKU and slug become unique per tenant instead of across the platform.
ALTER TABLE [Products] ADD [TenantId] uniqueidentifier NULL;
GO

-- Products created before tenants existed go to the oldest tenant. With products but no tenant there is no safe
-- owner: stop, so nothing is lost. Create a tenant first, then run the migration again.
IF EXISTS (SELECT 1 FROM [Products]) AND NOT EXISTS (SELECT 1 FROM [Tenants])
    THROW 50001, 'Products exist but no tenant does: create a tenant, then run the migration again.', 1;

UPDATE [Products]
SET [TenantId] = (SELECT TOP 1 [Id] FROM [Tenants] ORDER BY [CreatedAt], [Id])
WHERE [TenantId] IS NULL;

ALTER TABLE [Products] ALTER COLUMN [TenantId] uniqueidentifier NOT NULL;
GO

DROP INDEX [IX_Products_Sku] ON [Products];
DROP INDEX [IX_Products_Slug] ON [Products];
CREATE UNIQUE INDEX [IX_Products_TenantId_Sku] ON [Products] ([TenantId], [Sku]);
CREATE UNIQUE INDEX [IX_Products_TenantId_Slug] ON [Products] ([TenantId], [Slug]);

ALTER TABLE [Products] ADD CONSTRAINT [FK_Products_Tenants_TenantId]
    FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]);
