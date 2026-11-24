-- # Probe: Top N Sort
-- # Find: Top Count = 43210
SELECT TOP (43210) Id, TextField
FROM   dbo.HeapTable
ORDER BY TextField;
