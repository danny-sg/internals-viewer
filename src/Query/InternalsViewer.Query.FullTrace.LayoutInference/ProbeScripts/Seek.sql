-- # Probe: Seek
-- # Find: Seek Value = 13579
-- # Find: Seek Value = 24680
-- # Find: Seek Value = 35791
SELECT Id, TextField
FROM   dbo.ClusteredTable
WHERE  Id IN (13579, 24680, 35791);
