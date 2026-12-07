CREATE TABLE dbo.ForwardedTable
(
    Id        INT           NOT NULL
   ,RowSpacer CHAR(950)     NOT NULL
   ,TextField VARCHAR(2000) NOT NULL
);
GO

CREATE INDEX ix_ForwardedTable_Id
    ON dbo.ForwardedTable (Id);
GO

INSERT INTO dbo.ForwardedTable
        (Id, RowSpacer, TextField)
SELECT  TOP (16)
        ROW_NUMBER() OVER (ORDER BY (SELECT NULL))
       ,''
       ,'Row'
FROM    sys.all_columns;
GO

UPDATE dbo.ForwardedTable
SET    TextField = REPLICATE('F', 2000)
WHERE  Id IN (3, 10);
GO
