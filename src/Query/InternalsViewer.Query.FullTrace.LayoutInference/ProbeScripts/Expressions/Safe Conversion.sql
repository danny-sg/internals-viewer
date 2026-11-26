-- # Expressions: Safe Conversion
-- # Variant: Cast = CAST({1} AS int)
-- # Variant: Try Cast = TRY_CAST({1} AS int)
-- # Variant: Convert = CONVERT(int, {1})
-- # Variant: Try Convert = TRY_CONVERT(int, {1})
-- # Values: VarChar = NumberTextValue
SELECT {Variant}
FROM   dbo.ExpressionTable;
