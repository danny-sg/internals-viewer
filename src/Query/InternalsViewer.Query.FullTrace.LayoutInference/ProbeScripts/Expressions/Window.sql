-- # Expressions: Window
-- # Variant: Row Number = ROW_NUMBER()
-- # Variant: Rank = RANK()
-- # Variant: Dense Rank = DENSE_RANK()
-- # Variant: Tile = NTILE(2)
-- # Variant: Lag = LAG(IntValue)
-- # Variant: Lead = LEAD(IntValue)
SELECT {Variant} OVER (ORDER BY IntValue)
FROM   dbo.ExpressionTable;
