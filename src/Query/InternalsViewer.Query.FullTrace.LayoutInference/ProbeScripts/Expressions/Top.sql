-- # Expressions: Top
-- # Variant: Rows = TOP (2)
-- # Variant: Percent = TOP (2) PERCENT
-- # Variant: With Ties = TOP (2) WITH TIES
SELECT   {Variant} IntValue
FROM     dbo.ExpressionTable
ORDER BY IntValue;
