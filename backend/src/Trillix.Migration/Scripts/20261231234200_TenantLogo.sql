-- A store's logo: a file name in the photo storage. NULL = none, the apps show the first letter of the name.
ALTER TABLE [Tenants] ADD [Logo] nvarchar(100) NULL;
