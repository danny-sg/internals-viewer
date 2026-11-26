-- # Expressions: Hash
-- # Variant: Checksum = CHECKSUM({1})
-- # Variant: Binary Checksum = BINARY_CHECKSUM({1})
-- # Variant: MD5 = HASHBYTES('MD5', {1})
-- # Variant: SHA1 = HASHBYTES('SHA1', {1})
-- # Variant: SHA2 256 = HASHBYTES('SHA2_256', {1})
-- # Variant: SHA2 512 = HASHBYTES('SHA2_512', {1})
-- # Values: VarChar = VarcharValue
-- # Values: NVarChar = NVarcharValue
-- # Values: VarBinary = VarbinaryValue
SELECT {Variant}
FROM   dbo.ExpressionTable;
