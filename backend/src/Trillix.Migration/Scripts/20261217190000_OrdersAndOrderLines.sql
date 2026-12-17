-- Orders placed in a store, and their lines. Generated from the EF model (AppDbContext), so the two match.
-- An order line keeps a copy of the product's name, SKU and price at the time of the sale.
CREATE TABLE [Orders] (
    [Id] uniqueidentifier NOT NULL,
    [TenantId] uniqueidentifier NOT NULL,
    [Number] int NOT NULL,
    [Status] nvarchar(20) NOT NULL,
    [CustomerName] nvarchar(200) NOT NULL,
    [CustomerEmail] nvarchar(256) NOT NULL,
    [CustomerPhone] nvarchar(30) NULL,
    [ShippingAddress] nvarchar(500) NOT NULL,
    [Note] nvarchar(1000) NULL,
    [Total] decimal(18,2) NOT NULL,
    [RowVersion] rowversion NOT NULL,
    [IsDeleted] bit NOT NULL,
    [CreatedBy] uniqueidentifier NULL,
    [UpdatedBy] uniqueidentifier NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    CONSTRAINT [PK_Orders] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Orders_Number] CHECK ([Number] > 0),
    CONSTRAINT [CK_Orders_Status] CHECK ([Status] IN ('New', 'Confirmed', 'Shipped', 'Delivered', 'Cancelled')),
    CONSTRAINT [CK_Orders_Total] CHECK ([Total] >= 0),
    CONSTRAINT [FK_Orders_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
    CONSTRAINT [FK_Orders_Staff_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [Staff] ([Id]),
    CONSTRAINT [FK_Orders_Staff_UpdatedBy] FOREIGN KEY ([UpdatedBy]) REFERENCES [Staff] ([Id])
);

CREATE TABLE [OrderLines] (
    [Id] uniqueidentifier NOT NULL,
    [OrderId] uniqueidentifier NOT NULL,
    [ProductId] uniqueidentifier NOT NULL,
    [ProductName] nvarchar(200) NOT NULL,
    [Sku] nvarchar(50) NOT NULL,
    [UnitPrice] decimal(18,2) NOT NULL,
    [Quantity] int NOT NULL,
    [LineTotal] AS [UnitPrice] * [Quantity] PERSISTED,
    CONSTRAINT [PK_OrderLines] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_OrderLines_Quantity] CHECK ([Quantity] > 0),
    CONSTRAINT [CK_OrderLines_UnitPrice] CHECK ([UnitPrice] >= 0),
    CONSTRAINT [FK_OrderLines_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_OrderLines_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id])
);

CREATE UNIQUE INDEX [IX_Orders_TenantId_Number] ON [Orders] ([TenantId], [Number]);
CREATE INDEX [IX_Orders_TenantId_Status] ON [Orders] ([TenantId], [Status]);
CREATE INDEX [IX_Orders_CreatedBy] ON [Orders] ([CreatedBy]);
CREATE INDEX [IX_Orders_UpdatedBy] ON [Orders] ([UpdatedBy]);
CREATE UNIQUE INDEX [IX_OrderLines_OrderId_ProductId] ON [OrderLines] ([OrderId], [ProductId]);
CREATE INDEX [IX_OrderLines_ProductId] ON [OrderLines] ([ProductId]);
