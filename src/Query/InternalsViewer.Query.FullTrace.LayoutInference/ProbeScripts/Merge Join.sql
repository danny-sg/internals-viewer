-- # Probe: Merge Join
SELECT h.Id
      ,c.TextField
FROM   dbo.HeapTable AS h
       INNER MERGE JOIN dbo.ClusteredTable AS c
         ON c.Id = h.Id
WHERE  h.Id BETWEEN 100 AND 1000
OPTION (MAXDOP 1);
