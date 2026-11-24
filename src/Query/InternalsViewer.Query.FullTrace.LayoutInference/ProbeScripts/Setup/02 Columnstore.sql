CREATE TABLE dbo.ColumnstoreTable
(
    TradeId   BIGINT      NOT NULL
   ,TradeDate DATE        NOT NULL
   ,Quantity  INT         NOT NULL
   ,Symbol    VARCHAR(10) NOT NULL
);
GO

INSERT INTO dbo.ColumnstoreTable
        (TradeId, TradeDate, Quantity, Symbol)
SELECT  TOP (200000)
        rn
       ,DATEADD(DAY, rn / 4096, '2020-01-01')
       ,rn % 1000 + 1
       ,CONCAT('SYM', RIGHT(CONCAT('000', rn % 500), 3))
FROM    (SELECT ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS rn
         FROM   sys.all_columns AS c1
                CROSS JOIN sys.all_columns AS c2) AS n;
GO

CREATE CLUSTERED COLUMNSTORE INDEX cci_ColumnstoreTable
    ON dbo.ColumnstoreTable
    WITH (MAXDOP = 1);
GO
