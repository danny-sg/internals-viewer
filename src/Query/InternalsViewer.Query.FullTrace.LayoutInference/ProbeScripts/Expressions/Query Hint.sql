-- # Expressions: Query Hint
-- # Variant: Force Order = FORCE ORDER
-- # Variant: Recompile = RECOMPILE
-- # Variant: Maximum Degree Of Parallelism = MAXDOP 1
-- # Variant: Keep Plan = KEEP PLAN
-- # Variant: Fast = FAST 1
SELECT a.IntValue
FROM   dbo.ExpressionTable AS a
       INNER JOIN dbo.ExpressionTable AS b
         ON b.IntValue = a.IntValue
OPTION ({Variant});
