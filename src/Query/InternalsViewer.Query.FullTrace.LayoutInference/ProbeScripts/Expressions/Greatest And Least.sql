-- # Expressions: Greatest And Least
-- # Variant: Greatest = GREATEST({1}, {2})
-- # Variant: Least = LEAST({1}, {2})
-- # Values: Int = IntValue | 7
-- # Values: VarChar = VarcharValue | 'Probe Text'
-- # Values: DateTime2 = Datetime2Value | CAST('20260101' AS datetime2(7))
SELECT {Variant}
FROM   dbo.ExpressionTable;
