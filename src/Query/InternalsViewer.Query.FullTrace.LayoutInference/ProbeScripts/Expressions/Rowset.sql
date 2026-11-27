-- # Expressions: Rowset
-- # Variant: Read Committed = READCOMMITTED
-- # Variant: Read Uncommitted = READUNCOMMITTED
-- # Variant: Repeatable Read = REPEATABLEREAD
-- # Variant: Serializable = SERIALIZABLE
-- # Variant: Update Lock = UPDLOCK
-- # Variant: Exclusive Lock = XLOCK
-- # Variant: Table Lock = TABLOCK
-- # Variant: Page Lock = PAGLOCK
-- # Variant: Row Lock = ROWLOCK
-- # Variant: Read Past = READPAST
-- # Values: Heap Scan = dbo.HeapTable | INDEX(0) | Id > 0
-- # Values: Clustered Seek = dbo.ClusteredTable | FORCESEEK | Id = 13579
SELECT Id
FROM   {1} WITH ({2}, {Variant})
WHERE  {3};
GO

-- # Expressions: Rowset Direction
-- # Variant: Forward = ASC
-- # Variant: Backward = DESC
SELECT TOP (10) Id
FROM   dbo.ClusteredTable
ORDER  BY Id {Variant};
