-- # Expressions: Conversion From Text
-- # Variant: Int = CAST({1} AS int)
-- # Variant: BigInt = CAST({1} AS bigint)
-- # Variant: Decimal = CAST({1} AS decimal(18, 4))
-- # Variant: Float = CAST({1} AS float)
-- # Variant: Money = CAST({1} AS money)
-- # Variant: VarChar = CAST({1} AS varchar(100))
-- # Variant: NVarChar = CAST({1} AS nvarchar(100))
-- # Variant: VarBinary = CAST({1} AS varbinary(100))
-- # Values: VarChar = NumberTextValue
-- # Values: NVarChar = CAST(NumberTextValue AS nvarchar(100))
SELECT {Variant}
FROM   dbo.ExpressionTable;
