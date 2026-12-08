-- # Probe: Forwarded Heap Scan
-- # Find: HoBt Id = {dbo.ForwardedTable HoBt Id} in Heap*
SELECT Id
      ,TextField
FROM   dbo.ForwardedTable
OPTION (MAXDOP 1);
