-- # Expressions: Date Difference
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
-- # Values: DateTime2 = Datetime2Value | CAST('20261126 12:34:56' AS datetime2(7))
SELECT DATEDIFF({Variant}, {2}, {1})
FROM   dbo.ExpressionTable;
