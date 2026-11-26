-- # Probe: RID Lookup
-- # Find: HoBt Id = {dbo.HeapTable HoBt Id} in CQScanRangeNew
SELECT Id
      ,TextField
FROM   dbo.HeapTable WITH (INDEX (ix_HeapTable_Id))
WHERE  Id BETWEEN 400 AND 440
OPTION (MAXDOP 1);
