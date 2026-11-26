-- # Expressions: Date Truncate
-- # Variant: Year = year
-- # Variant: Quarter = quarter
-- # Variant: Month = month
-- # Variant: Day Of Year = dayofyear
-- # Variant: Day = day
-- # Variant: Week = week
-- # Variant: Iso Week = iso_week
-- # Variant: Hour = hour
-- # Variant: Minute = minute
-- # Variant: Second = second
-- # Variant: Millisecond = millisecond
-- # Variant: Microsecond = microsecond
-- # Values: DateTime2 = Datetime2Value
SELECT DATETRUNC({Variant}, {1})
FROM   dbo.ExpressionTable;
