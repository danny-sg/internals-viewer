-- # Expressions: Arithmetic
-- # Variant: Add = {1} + {2}
-- # Variant: Subtract = {1} - {2}
-- # Variant: Multiply = {1} * {2}
-- # Variant: Divide = {1} / {2}
-- # Variant: Modulo = {1} % {2}
-- # Variant: Negate = -{1}
-- # Values: Int = IntValue | 7
-- # Values: BigInt = BigIntValue | CAST(7 AS bigint)
-- # Values: Int With BigInt = IntValue | BigIntValue
-- # Values: Decimal = DecimalValue | 7.5
-- # Values: Money = MoneyValue | $7.50
SELECT {Variant}
FROM   dbo.ExpressionTable;
