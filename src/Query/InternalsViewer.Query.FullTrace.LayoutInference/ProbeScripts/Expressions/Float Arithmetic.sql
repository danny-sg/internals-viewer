-- # Expressions: Float Arithmetic
-- # Variant: Add = {1} + {2}
-- # Variant: Subtract = {1} - {2}
-- # Variant: Multiply = {1} * {2}
-- # Variant: Divide = {1} / {2}
-- # Values: Float = FloatValue | 7.5E0
-- # Values: Real = RealValue | CAST(7.5 AS real)
SELECT {Variant}
FROM   dbo.ExpressionTable;
