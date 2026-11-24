-- # Probe: Text Compare
-- # Find: Compared Text = 'Probe Sentinel Text'
SELECT Id
FROM   dbo.ClusteredTable
WHERE  TextField = N'Probe Sentinel Text';
