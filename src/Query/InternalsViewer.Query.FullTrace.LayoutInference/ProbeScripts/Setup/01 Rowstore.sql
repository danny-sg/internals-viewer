CREATE TABLE dbo.HeapTable
(
    Id             INT          NOT NULL
   ,TextField      VARCHAR(100) NOT NULL
   ,FixedTextField CHAR(10)     NOT NULL
);
GO

CREATE INDEX ix_HeapTable_Id
    ON dbo.HeapTable (Id);
GO

CREATE TABLE dbo.ClusteredTable
(
    Id        INT IDENTITY(1,1) NOT NULL
   ,TextField VARCHAR(100)      NOT NULL
   ,RowSpacer CHAR(800)         NOT NULL DEFAULT ''
   ,CONSTRAINT pk_ClusteredTable PRIMARY KEY CLUSTERED (Id)
);
GO

CREATE INDEX ix_ClusteredTable_TextField
    ON dbo.ClusteredTable (TextField);
GO

CREATE TABLE dbo.DuplicateKeyTable
(
    Category  INT          NOT NULL
   ,TextField VARCHAR(100) NOT NULL
);
GO

CREATE CLUSTERED INDEX ix_DuplicateKeyTable_Category
    ON dbo.DuplicateKeyTable (Category);
GO

CREATE TABLE dbo.LobTable
(
    Id       INT          NOT NULL
   ,LobField VARCHAR(MAX) NOT NULL
);
GO

CREATE TABLE dbo.CompressedTable
(
    Id           BIGINT IDENTITY(1,1) NOT NULL
   ,NumberField1 INT                  NOT NULL
   ,NumberField2 BIGINT               NOT NULL
   ,TextField1   VARCHAR(50)          NOT NULL
   ,DateField1   DATE                 NOT NULL
    CONSTRAINT pk_CompressedTable
        PRIMARY KEY CLUSTERED (Id)
        WITH (DATA_COMPRESSION = PAGE)
);
GO

INSERT INTO dbo.ClusteredTable
        (TextField)
SELECT  TOP (1000)
        CONCAT('Clustered table row ', ROW_NUMBER() OVER (ORDER BY (SELECT NULL)))
FROM    sys.all_columns AS c1
        CROSS JOIN sys.all_columns AS c2;
GO

INSERT INTO dbo.HeapTable
        (Id, TextField, FixedTextField)
SELECT  Id
       ,CONCAT('Row Id: ', Id)
       ,LEFT(CONCAT('Row ', Id), 10)
FROM    dbo.ClusteredTable
WHERE   Id % 4 = 0;
GO

INSERT INTO dbo.DuplicateKeyTable
        (Category, TextField)
SELECT  Id % 10
       ,CONCAT('Category row ', Id)
FROM    dbo.ClusteredTable
WHERE   Id <= 300;
GO

INSERT INTO dbo.LobTable
VALUES (1, REPLICATE('A', 500));

INSERT INTO dbo.LobTable
VALUES (2, REPLICATE(CAST('B' AS VARCHAR(MAX)), 8020));

INSERT INTO dbo.LobTable
VALUES (3, REPLICATE(CAST('C' AS VARCHAR(MAX)), 40000));
GO

INSERT INTO dbo.CompressedTable
        (NumberField1, NumberField2, TextField1, DateField1)
SELECT  TOP (10000)
        rn % 100
       ,rn % 1000
       ,CONCAT('Value_', rn % 50)
       ,DATEADD(DAY, rn % 365, '2026-01-01')
FROM    (SELECT ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS rn
         FROM   sys.all_columns AS c1
                CROSS JOIN sys.all_columns AS c2) AS n;
GO
