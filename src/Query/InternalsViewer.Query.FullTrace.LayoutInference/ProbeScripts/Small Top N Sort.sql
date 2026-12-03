-- # Probe: Small Top N Sort
-- # Find: Top Count = 87 in CQScanTopSortNew
-- # Find: Top Count = 87 in TOPNDES
-- # Find: Top Count = 87 in RowsetTopN
-- # Find: Input Row Count = 250 in TOPNDES
SELECT TOP (87) Id, TextField
FROM   dbo.HeapTable
ORDER BY TextField;
