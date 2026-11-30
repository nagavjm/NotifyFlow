IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Employees_Email' AND is_unique = 1 AND object_id = OBJECT_ID('dbo.Employees'))
BEGIN
    DROP INDEX [IX_Employees_Email] ON [dbo].[Employees];
    CREATE INDEX [IX_Employees_Email] ON [dbo].[Employees] ([Email]);
END
GO
