-- The tenant a session works in (tenant login or a SuperAdmin entering a tenant), kept when the refresh token rotates.
-- NULL = the platform console. Existing sessions are platform sessions.
ALTER TABLE [RefreshTokens] ADD [TenantId] uniqueidentifier NULL;
GO

CREATE INDEX [IX_RefreshTokens_TenantId] ON [RefreshTokens] ([TenantId]);

ALTER TABLE [RefreshTokens] ADD CONSTRAINT [FK_RefreshTokens_Tenants_TenantId]
    FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]);
