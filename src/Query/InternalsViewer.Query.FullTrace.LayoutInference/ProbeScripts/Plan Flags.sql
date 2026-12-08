-- # Probe: Backward Scan
SELECT TOP (10) Id, TextField
FROM   dbo.ClusteredTable
ORDER BY Id DESC;
GO

-- # Probe: Backward Range Seek
SELECT Id, TextField
FROM   dbo.ClusteredTable
WHERE  Id BETWEEN 100 AND 200
ORDER BY Id DESC;
GO

-- # Probe: Backward Index Seek
SELECT Id, TextField
FROM   dbo.ClusteredTable
WHERE  TextField LIKE 'Clustered table row 1%'
ORDER BY TextField DESC;
GO

-- # Probe: Force Seek
SELECT Id, TextField
FROM   dbo.ClusteredTable WITH (FORCESEEK)
WHERE  Id > 900;
GO

-- # Probe: Force Seek Index
SELECT Id, TextField
FROM   dbo.ClusteredTable WITH (FORCESEEK)
WHERE  TextField > 'Clustered table row 9';
GO

-- # Probe: Force Scan
SELECT Id, TextField
FROM   dbo.ClusteredTable WITH (FORCESCAN)
WHERE  Id < 50;
GO

-- # Probe: Force Scan Index
SELECT Id, TextField
FROM   dbo.ClusteredTable WITH (FORCESCAN)
WHERE  TextField LIKE 'Clustered table row 5%';
GO

-- # Probe: Forced Clustered Index
SELECT Id, TextField
FROM   dbo.ClusteredTable WITH (INDEX (pk_ClusteredTable))
WHERE  Id < 50;
GO

-- # Probe: Forced Index
SELECT Id, TextField
FROM   dbo.ClusteredTable WITH (INDEX (ix_ClusteredTable_TextField))
WHERE  TextField > 'Clustered table row 9';
GO

-- # Probe: Top With Ties
SELECT TOP (5) WITH TIES Category, TextField
FROM   dbo.DuplicateKeyTable
ORDER BY Category;
GO

-- # Probe: Top With Ties Seek
SELECT TOP (25) WITH TIES Category, TextField
FROM   dbo.DuplicateKeyTable
WHERE  Category > 3
ORDER BY Category;
GO

-- # Probe: Top With Ties Two Columns
SELECT TOP (5) WITH TIES TextField, Id
FROM   dbo.ClusteredTable
ORDER BY TextField, Id;
GO

-- # Probe: Top Percent
SELECT TOP (10) PERCENT Id, TextField
FROM   dbo.ClusteredTable;
GO

-- # Probe: Top Percent Ordered
SELECT TOP (5) PERCENT Category, TextField
FROM   dbo.DuplicateKeyTable
ORDER BY Category;
GO

-- # Probe: Unordered Index Scan
SELECT COUNT_BIG(*)
FROM   dbo.ClusteredTable;
GO

-- # Probe: Unordered Heap Index Scan
SELECT COUNT_BIG(*)
FROM   dbo.HeapTable;
