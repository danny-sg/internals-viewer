-- # Probe: Forwarded RID Lookup
-- # Find: HoBt Id = {dbo.ForwardedTable HoBt Id} in Heap*
SELECT Id
      ,TextField
FROM   dbo.ForwardedTable WITH (INDEX (ix_ForwardedTable_Id))
WHERE  Id = 3
OPTION (MAXDOP 1);
