-- # Expressions: Conversion From Date Text
-- # Variant: Date = CAST({1} AS date)
-- # Variant: Time = CAST({1} AS time(7))
-- # Variant: DateTime = CAST({1} AS datetime)
-- # Variant: SmallDateTime = CAST({1} AS smalldatetime)
-- # Variant: DateTime2 = CAST({1} AS datetime2(7))
-- # Variant: DateTimeOffset = CAST({1} AS datetimeoffset(7))
-- # Values: VarChar = DateTextValue
SELECT {Variant}
FROM   dbo.ExpressionTable;
