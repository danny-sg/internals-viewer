-- # Expressions: Set Operation
-- # Variant: Union = UNION
-- # Variant: Union All = UNION ALL
-- # Variant: Intersect = INTERSECT
-- # Variant: Except = EXCEPT
SELECT a.IntValue
FROM   dbo.ExpressionTable AS a
{Variant}
SELECT b.BigIntValue
FROM   dbo.ExpressionTable AS b;
