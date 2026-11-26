-- # Expressions: Case
-- # Variant: Searched Case = CASE WHEN IntValue = 1 THEN 1 WHEN IntValue = 2 THEN 2 ELSE 0 END
-- # Variant: Simple Case = CASE IntValue WHEN 1 THEN 1 WHEN 2 THEN 2 ELSE 0 END
-- # Variant: Case Without Else = CASE WHEN IntValue = 1 THEN 1 END
-- # Variant: Immediate If = IIF(IntValue = 1, 1, 0)
-- # Variant: Choose = CHOOSE(IntValue, 1, 2, 3)
SELECT {Variant}
FROM   dbo.ExpressionTable;
