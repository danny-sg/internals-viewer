-- # Expressions: Aggregate Hint
-- # Variant: Hash = HASH GROUP
-- # Variant: Order = ORDER GROUP
SELECT   IntValue
        ,COUNT(*)
FROM     dbo.ExpressionTable
GROUP BY IntValue
OPTION ({Variant});
