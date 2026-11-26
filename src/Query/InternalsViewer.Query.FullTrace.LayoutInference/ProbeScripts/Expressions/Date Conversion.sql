-- # Expressions: Date Conversion
-- # Variant: Date = CAST({1} AS date)
-- # Variant: Time = CAST({1} AS time(7))
-- # Variant: DateTime = CAST({1} AS datetime)
-- # Variant: SmallDateTime = CAST({1} AS smalldatetime)
-- # Variant: DateTime2 = CAST({1} AS datetime2(3))
-- # Variant: DateTimeOffset = CAST({1} AS datetimeoffset(7))
-- # Variant: VarChar = CAST({1} AS varchar(100))
-- # Variant: NVarChar = CAST({1} AS nvarchar(100))
-- # Values: DateTime2 = Datetime2Value
-- # Values: DateTime = DatetimeValue
-- # Values: DateTimeOffset = DatetimeOffsetValue
SELECT {Variant}
FROM   dbo.ExpressionTable;
