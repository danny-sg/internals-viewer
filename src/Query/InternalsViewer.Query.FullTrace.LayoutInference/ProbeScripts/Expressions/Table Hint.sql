-- # Expressions: Table Hint
-- # Variant: No Lock = NOLOCK
-- # Variant: Update Lock = UPDLOCK
-- # Variant: Hold Lock = HOLDLOCK
-- # Variant: Table Lock = TABLOCK
-- # Variant: Read Past = READPAST
-- # Variant: Row Lock = ROWLOCK
SELECT IntValue
FROM   dbo.ExpressionTable WITH ({Variant});
