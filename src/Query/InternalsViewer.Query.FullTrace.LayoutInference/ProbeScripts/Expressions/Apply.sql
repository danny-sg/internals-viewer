-- # Expressions: Apply
-- # Variant: Cross Join = CROSS JOIN dbo.ExpressionTable AS b
-- # Variant: Cross Apply = CROSS APPLY (SELECT TOP (1) c.BigIntValue FROM dbo.ExpressionTable AS c WHERE c.IntValue = a.IntValue) AS b
-- # Variant: Outer Apply = OUTER APPLY (SELECT TOP (1) c.BigIntValue FROM dbo.ExpressionTable AS c WHERE c.IntValue = a.IntValue) AS b
SELECT a.IntValue
      ,b.BigIntValue
FROM   dbo.ExpressionTable AS a
       {Variant};
