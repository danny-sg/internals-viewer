-- # Expressions: Like
-- # Variant: Contains = LIKE '%Text%'
-- # Variant: Starts With = LIKE 'Expr%'
-- # Variant: Ends With = LIKE '%Text'
-- # Variant: Single Character = LIKE 'E_pression%'
-- # Variant: Character Range = LIKE '[A-F]%'
-- # Variant: Not Like = NOT LIKE '%Text%'
-- # Variant: Escape = LIKE '%10!%%' ESCAPE '!'
-- # Values: VarChar = VarcharValue
-- # Values: NVarChar = NVarcharValue
SELECT IIF({1} {Variant}, 1, 0)
FROM   dbo.ExpressionTable;
