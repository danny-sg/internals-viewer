-- # Expressions: Range Test
-- # Variant: Between = {1} BETWEEN 1 AND 50
-- # Variant: Not Between = {1} NOT BETWEEN 1 AND 50
-- # Variant: In = {1} IN (1, 2, 3)
-- # Variant: Not In = {1} NOT IN (1, 2, 3)
-- # Values: Int = IntValue
SELECT IIF({Variant}, 1, 0)
FROM   dbo.ExpressionTable;
