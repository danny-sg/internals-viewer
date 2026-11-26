-- # Expressions: Date Part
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
-- # Variant: Time Zone Offset = tzoffset
-- # Variant: Iso Week = iso_week
-- # Values: DateTime2 = Datetime2Value
-- # Values: DateTimeOffset = DatetimeOffsetValue
SELECT DATEPART({Variant}, {1})
FROM   dbo.ExpressionTable;
