-- # Probe: Sort
-- # Find: Row Count = 777 in RowsetSorted
SELECT Id, TextField, RowSpacer
FROM   dbo.ClusteredTable WITH (INDEX(pk_ClusteredTable))
WHERE  Id <= 777
ORDER BY TextField;
