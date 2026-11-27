-- # Expressions: Join
-- # Variant: Inner = INNER JOIN
-- # Variant: Left Outer = LEFT OUTER JOIN
-- # Variant: Right Outer = RIGHT OUTER JOIN
-- # Variant: Full Outer = FULL OUTER JOIN
-- # Values: Hash = HASH JOIN
-- # Values: Merge = MERGE JOIN
SELECT a.IntValue
      ,b.BigIntValue
FROM   dbo.ExpressionTable AS a
       {Variant} dbo.ExpressionTable AS b
         ON b.IntValue = a.IntValue
OPTION ({1});
