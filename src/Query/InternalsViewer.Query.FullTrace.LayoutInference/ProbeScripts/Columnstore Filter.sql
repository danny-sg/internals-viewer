-- # Probe: Columnstore Filter
-- # Find: Filter Value = 176543
SELECT SUM(Quantity)
FROM   dbo.ColumnstoreTable
WHERE  TradeId > 176543;
