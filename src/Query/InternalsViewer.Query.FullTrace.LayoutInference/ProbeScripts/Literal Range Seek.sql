-- # Probe: Literal Range Seek
-- # Find: Low Bound = 31415
-- # Find: High Bound = 42424
SELECT *
FROM   dbo.ClusteredTable
WHERE  Id BETWEEN 31415 AND 42424
OPTION (RECOMPILE);
