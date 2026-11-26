-- # Expressions: Bitwise
-- # Variant: And = {1} & {2}
-- # Variant: Or = {1} | {2}
-- # Variant: Exclusive Or = {1} ^ {2}
-- # Variant: Not = ~{1}
-- # Values: Int = IntValue | 6
-- # Values: BigInt = BigIntValue | CAST(6 AS bigint)
-- # Values: TinyInt = TinyIntValue | CAST(6 AS tinyint)
-- # Values: Bit = BitValue | CAST(1 AS bit)
SELECT {Variant}
FROM   dbo.ExpressionTable;
