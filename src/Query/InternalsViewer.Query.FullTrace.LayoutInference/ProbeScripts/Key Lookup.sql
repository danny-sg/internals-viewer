-- # Probe: Key Lookup
-- # Find: HoBt Id = {dbo.ClusteredTable HoBt Id} in CQScanRangeNew
SELECT Id
      ,TextField
      ,RowSpacer
FROM   dbo.ClusteredTable WITH (INDEX (ix_ClusteredTable_TextField))
WHERE  TextField BETWEEN 'Clustered table row 420' AND 'Clustered table row 429'
OPTION (MAXDOP 1);
