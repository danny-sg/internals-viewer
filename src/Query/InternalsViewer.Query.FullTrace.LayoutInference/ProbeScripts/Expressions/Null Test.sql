-- # Expressions: Null Test
-- # Variant: Is Null = IS NULL
-- # Variant: Is Not Null = IS NOT NULL
-- # Values: Int = IntValue
-- # Values: BigInt = BigIntValue
-- # Values: VarChar = VarcharValue
-- # Values: NVarChar = NVarcharValue
-- # Values: DateTime2 = Datetime2Value
SELECT IIF({1} {Variant}, 1, 0)
FROM   dbo.ExpressionTable;
