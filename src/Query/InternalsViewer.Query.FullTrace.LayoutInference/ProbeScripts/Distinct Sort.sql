-- # Probe: Distinct Sort
-- # Find: Row Count = 250 in RowsetSorted
SELECT DISTINCT Id % 37 AS Remainder
FROM   dbo.HeapTable
ORDER BY Remainder
OPTION (ORDER GROUP);
