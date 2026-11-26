-- # Expressions: Date Add
-- # Variant: Year = year
-- # Variant: Quarter = quarter
-- # Variant: Month = month
-- # Variant: Day Of Year = dayofyear
-- # Variant: Day = day
-- # Variant: Week = week
-- # Variant: Weekday = weekday
-- # Variant: Hour = hour
-- # Variant: Minute = minute
-- # Variant: Second = second
-- # Variant: Millisecond = millisecond
-- # Variant: Microsecond = microsecond
-- # Variant: Nanosecond = nanosecond
-- # Values: DateTime2 = Datetime2Value
SELECT DATEADD({Variant}, 1, {1})
FROM   dbo.ExpressionTable;
