-- # Probe: Nested Loops
SELECT h.Id
      ,c.TextField
FROM   dbo.HeapTable AS h
       INNER LOOP JOIN dbo.ClusteredTable AS c
         ON c.Id = h.Id
WHERE  h.Id BETWEEN 100 AND 200
OPTION (MAXDOP 1);
