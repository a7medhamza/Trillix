-- Links sent by email: a staff member's activation link and a shopper's order tracking link.
-- Only SHA-256 hashes are stored. NULL = no link (existing staff and orders, or a link already used).
ALTER TABLE [Staff] ADD [ActivationTokenHash] nvarchar(64) NULL, [ActivationExpiresAt] datetime2 NULL;
ALTER TABLE [Orders] ADD [TrackingTokenHash] nvarchar(64) NULL;
GO

CREATE UNIQUE INDEX [IX_Staff_ActivationTokenHash] ON [Staff] ([ActivationTokenHash]) WHERE [ActivationTokenHash] IS NOT NULL;
CREATE UNIQUE INDEX [IX_Orders_TrackingTokenHash] ON [Orders] ([TrackingTokenHash]) WHERE [TrackingTokenHash] IS NOT NULL;
