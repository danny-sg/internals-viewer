CREATE TABLE dbo.ExpressionTable
(
    IntValue              INT               NULL
   ,BigIntValue           BIGINT            NULL
   ,SmallIntValue         SMALLINT          NULL
   ,TinyIntValue          TINYINT           NULL
   ,BitValue              BIT               NULL
   ,DecimalValue          DECIMAL(18, 4)    NULL
   ,MoneyValue            MONEY             NULL
   ,FloatValue            FLOAT             NULL
   ,RealValue             REAL              NULL
   ,VarcharValue          VARCHAR(100)      NULL
   ,CharValue             CHAR(20)          NULL
   ,NVarcharValue         NVARCHAR(100)     NULL
   ,NCharValue            NCHAR(20)         NULL
   ,VarbinaryValue        VARBINARY(100)    NULL
   ,NumberTextValue       VARCHAR(100)      NULL
   ,DateTextValue         VARCHAR(100)      NULL
   ,DateValue             DATE              NULL
   ,TimeValue             TIME(7)           NULL
   ,DatetimeValue         DATETIME          NULL
   ,SmallDatetimeValue    SMALLDATETIME     NULL
   ,Datetime2Value        DATETIME2(7)      NULL
   ,DatetimeOffsetValue   DATETIMEOFFSET(7) NULL
   ,UniqueIdentifierValue UNIQUEIDENTIFIER  NULL
);
GO

INSERT INTO dbo.ExpressionTable
VALUES (42
       ,42
       ,42
       ,42
       ,1
       ,42.4242
       ,42.42
       ,42.42E0
       ,42.42E0
       ,'Expression Text'
       ,'Fixed Text'
       ,N'Expression Text'
       ,N'Fixed Text'
       ,0x4242
       ,'42'
       ,'20261126 12:34:56'
       ,'20261126'
       ,'12:34:56.1234567'
       ,'20261126 12:34:56'
       ,'20261126 12:34'
       ,'20261126 12:34:56.1234567'
       ,'20261126 12:34:56.1234567 +01:00'
       ,'6F9619FF-8B86-D011-B42D-00C04FC964FF');
GO
