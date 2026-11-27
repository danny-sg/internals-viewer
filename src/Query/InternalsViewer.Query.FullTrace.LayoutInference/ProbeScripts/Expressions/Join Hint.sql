-- # Expressions: Join Hint
-- # Variant: Loop = LOOP
-- # Variant: Hash = HASH
-- # Variant: Merge = MERGE
SELECT a.IntValue
      ,b.BigIntValue
FROM   dbo.ExpressionTable AS a
       INNER {Variant} JOIN dbo.ExpressionTable AS b
         ON b.IntValue = a.IntValue;
