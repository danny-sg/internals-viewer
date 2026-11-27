-- # Expressions: Grouping
-- # Variant: Group By = IntValue
-- # Variant: Rollup = ROLLUP (IntValue)
-- # Variant: Cube = CUBE (IntValue)
-- # Variant: Grouping Sets = GROUPING SETS ((IntValue), ())
SELECT   IntValue
        ,COUNT(*)
FROM     dbo.ExpressionTable
GROUP BY {Variant};
