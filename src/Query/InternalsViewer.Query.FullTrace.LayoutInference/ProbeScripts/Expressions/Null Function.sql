-- # Expressions: Null Function
-- # Variant: Is Null = ISNULL({1}, {2})
-- # Variant: Coalesce = COALESCE({1}, {2})
-- # Variant: Coalesce Of Three = COALESCE({1}, {2}, {2})
-- # Variant: Null If = NULLIF({1}, {2})
-- # Values: Int = IntValue | 7
-- # Values: VarChar = VarcharValue | 'Probe Text'
-- # Values: DateTime2 = Datetime2Value | CAST('20260101' AS datetime2(7))
SELECT {Variant}
FROM   dbo.ExpressionTable;
