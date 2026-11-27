-- # Expressions: Semi Join
-- # Variant: Exists = EXISTS (SELECT 1 FROM dbo.ExpressionTable AS b WHERE b.IntValue = a.IntValue)
-- # Variant: Not Exists = NOT EXISTS (SELECT 1 FROM dbo.ExpressionTable AS b WHERE b.IntValue = a.IntValue)
-- # Variant: In = a.IntValue IN (SELECT b.IntValue FROM dbo.ExpressionTable AS b)
-- # Values: Loop = LOOP JOIN
-- # Values: Hash = HASH JOIN
-- # Values: Merge = MERGE JOIN
SELECT a.IntValue
FROM   dbo.ExpressionTable AS a
WHERE  {Variant}
OPTION ({1});
