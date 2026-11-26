-- # Expressions: Date Name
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
-- # Values: DateTime2 = Datetime2Value
SELECT DATENAME({Variant}, {1})
FROM   dbo.ExpressionTable;
