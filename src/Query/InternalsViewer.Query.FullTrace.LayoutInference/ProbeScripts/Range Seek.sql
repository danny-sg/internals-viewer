-- # Probe: Range Seek
-- # Find: Low Bound = 11111
-- # Find: High Bound = 22222
SELECT Id, TextField
FROM   dbo.ClusteredTable
WHERE  Id BETWEEN 11111 AND 22222;
