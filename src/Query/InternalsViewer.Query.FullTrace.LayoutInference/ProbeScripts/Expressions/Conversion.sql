-- # Expressions: Conversion
-- # Variant: BigInt = CAST({1} AS bigint)
-- # Variant: Int = CAST({1} AS int)
-- # Variant: SmallInt = CAST({1} AS smallint)
-- # Variant: TinyInt = CAST({1} AS tinyint)
-- # Variant: Bit = CAST({1} AS bit)
-- # Variant: Decimal = CAST({1} AS decimal(18, 4))
-- # Variant: Money = CAST({1} AS money)
-- # Variant: Float = CAST({1} AS float)
-- # Variant: Real = CAST({1} AS real)
-- # Variant: VarChar = CAST({1} AS varchar(100))
-- # Variant: NVarChar = CAST({1} AS nvarchar(100))
-- # Variant: VarBinary = CAST({1} AS varbinary(100))
-- # Values: Int = IntValue
-- # Values: BigInt = BigIntValue
-- # Values: Decimal = DecimalValue
-- # Values: Float = FloatValue
SELECT {Variant}
FROM   dbo.ExpressionTable;
