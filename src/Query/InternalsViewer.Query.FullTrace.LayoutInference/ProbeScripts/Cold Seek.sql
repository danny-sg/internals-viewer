-- # Probe: Cold Seek
-- # Clear Buffer Pool
SELECT Id, TextField
FROM   dbo.ClusteredTable
WHERE  Id = 777;
