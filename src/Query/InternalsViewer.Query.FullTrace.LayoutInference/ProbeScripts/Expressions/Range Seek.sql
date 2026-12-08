-- # Expressions: Range Seek
-- # Variant: Between = {1} BETWEEN {2} AND {3}
-- # Variant: Greater Than = {1} > {2}
-- # Variant: Greater Than Or Equal = {1} >= {2}
-- # Variant: Less Than = {1} < {3}
-- # Variant: Less Than Or Equal = {1} <= {3}
-- # Variant: Greater Than And Less Than = {1} > {2} AND {1} < {3}
-- # Variant: Equal = {1} = {2}
-- # Variant: Not Equal = {1} <> {2}
-- # Variant: In = {1} IN ({2}, {3})
-- # Values: Clustered Key = Id | 401 | 403
-- # Values: Index Key = TextField | 'Clustered table row 401' | 'Clustered table row 403'
SELECT TOP (5) Id
      ,TextField
FROM   dbo.ClusteredTable WITH (FORCESEEK)
WHERE  {Variant}
OPTION (RECOMPILE);
GO

-- # Expressions: Range Seek Direction
-- # Variant: Forward = ASC
-- # Variant: Backward = DESC
-- # Values: Clustered Key = Id | 401 | 410
-- # Values: Index Key = TextField | 'Clustered table row 401' | 'Clustered table row 410'
SELECT TOP (5) Id
      ,TextField
FROM   dbo.ClusteredTable WITH (FORCESEEK)
WHERE  {1} BETWEEN {2} AND {3}
ORDER  BY {1} {Variant}
OPTION (RECOMPILE);
