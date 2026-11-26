-- # Expressions: Logical
-- # Variant: And = IntValue > 1 AND BigIntValue > 1
-- # Variant: Or = IntValue > 1 OR BigIntValue > 1
-- # Variant: Not = NOT (VarcharValue LIKE 'E%')
-- # Variant: And Not = IntValue > 1 AND NOT (VarcharValue LIKE 'E%')
-- # Variant: Or Not = IntValue > 1 OR NOT (VarcharValue LIKE 'E%')
SELECT IIF({Variant}, 1, 0)
FROM   dbo.ExpressionTable;
