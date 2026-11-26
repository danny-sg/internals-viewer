using System.Globalization;
using InternalsViewer.Internals.Connections.Server;
using InternalsViewer.Internals.Engine.Database;
using InternalsViewer.Internals.Engine.Database.Enums;
using InternalsViewer.Internals.Readers.Pages;
using InternalsViewer.Query.FullTrace.LayoutInference.Known;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Probes;

internal sealed class ProbeDatabase(string serverConnectionString, string name)
{
    private const string NamePrefix = "IVLayoutProbe_";

    private const string NameFormat = "yyyyMMdd_HHmmss";

    private const string MasterDatabase = "master";

    private const string HeapName = "Heap";

    private const string ObjectIdName = "Object Id";

    private const string IndexIdName = "Index Id";

    private const string HobtIdName = "HoBt Id";

    private const string PartitionIdName = "Partition Id";

    private const string AllocationUnitIdName = "Allocation Unit Id";

    private const string FirstPageName = "First Page";

    private const string RootPageName = "Root Page";

    private const string FirstIamPageName = "First IAM Page";

    private const string DatabaseIdName = "Database Id";

    private const string DatabaseIdSql = "SELECT DB_ID();";

    private const string OnlineSql = "SELECT CAST(DATABASEPROPERTYEX(DB_NAME(), 'Status') AS nvarchar(60));";

    private const string OnlineStatus = "ONLINE";

    private const string ServiceSql = "SELECT TOP (1) servicename FROM sys.dm_server_services WHERE filename LIKE N'%sqlservr.exe%';";

    private const string MetadataSql = """
        SELECT CONCAT(s.name, N'.', o.name) AS ObjectName,
               i.name                       AS IndexName,
               i.index_id                   AS IndexId,
               o.object_id                  AS ObjectId,
               p.partition_id               AS PartitionId,
               p.hobt_id                    AS HobtId,
               au.allocation_unit_id        AS AllocationUnitId,
               au.type                      AS AllocationUnitType,
               au.first_page                AS FirstPage,
               au.root_page                 AS RootPage,
               au.first_iam_page            AS FirstIamPage
        FROM   sys.objects AS o
               INNER JOIN sys.schemas AS s ON s.schema_id = o.schema_id
               INNER JOIN sys.indexes AS i ON i.object_id = o.object_id
               INNER JOIN sys.partitions AS p ON p.object_id = i.object_id AND p.index_id = i.index_id
               INNER JOIN sys.system_internals_allocation_units AS au ON au.container_id = p.partition_id
        WHERE  o.is_ms_shipped = 0
        ORDER BY ObjectName, IndexId, p.partition_number, AllocationUnitType;
        """;

    public string Name { get; } = name;

    public string ConnectionString => GetConnectionString(Name);

    public DatabaseSource Source => field ??= CreateSource();

    public string ServerName => Server.DataSource;

    private SqlConnectionStringBuilder Server { get; } = new(serverConnectionString);

    public static string GetName(DateTime time) => NamePrefix + time.ToString(NameFormat, CultureInfo.InvariantCulture);

    public Task CreateAsync(CancellationToken cancellationToken)
        => ExecuteAsync(GetConnectionString(MasterDatabase), $"CREATE DATABASE {Quote(Name)};", cancellationToken);

    public async Task RunScriptAsync(string path, CancellationToken cancellationToken)
    {
        foreach (var batch in ProbeReader.SplitBatches(await File.ReadAllTextAsync(path, cancellationToken)))
        {
            await ExecuteAsync(ConnectionString, batch, cancellationToken);
        }
    }

    public async Task<ProbeMetadata> ReadMetadataAsync(CancellationToken cancellationToken)
    {
        var metadata = new ProbeMetadata();

        await using var connection = new SqlConnection(ConnectionString);

        await connection.OpenAsync(cancellationToken);

        await using (var command = new SqlCommand(DatabaseIdSql, connection))
        {
            var databaseId = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);

            metadata.AddReference(DatabaseIdName, databaseId.ToString(CultureInfo.InvariantCulture));
        }

        await using (var command = new SqlCommand(MetadataSql, connection))
        {
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            var baseIndexes = new Dictionary<string, int>(StringComparer.Ordinal);

            while (await reader.ReadAsync(cancellationToken))
            {
                var objectName = reader.GetString(0);

                var indexName = reader.IsDBNull(1) ? HeapName : reader.GetString(1);

                var indexId = reader.GetInt32(2);

                var isBase = baseIndexes.TryAdd(objectName, indexId) || baseIndexes[objectName] == indexId;

                var type = (AllocationUnitType)reader.GetByte(7);

                var row = new MetadataRow(objectName,
                                          indexName,
                                          indexId,
                                          reader.GetInt32(3),
                                          reader.GetInt64(4),
                                          reader.GetInt64(5),
                                          reader.GetInt64(6),
                                          type,
                                          GetPage(reader, 8),
                                          GetPage(reader, 9),
                                          GetPage(reader, 10));

                Add(metadata, row, isBase);
            }
        }

        return metadata;
    }

    public async Task<string?> ReadServiceNameAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = new SqlConnection(ConnectionString);

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(ServiceSql, connection);

            return await command.ExecuteScalarAsync(cancellationToken) as string;
        }
        catch (SqlException)
        {
            return null;
        }
    }

    public async Task<bool> IsOnlineAsync(CancellationToken cancellationToken)
    {
        SqlConnection.ClearAllPools();

        try
        {
            await using var connection = new SqlConnection(ConnectionString);

            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(OnlineSql, connection);

            return await command.ExecuteScalarAsync(cancellationToken) is OnlineStatus;
        }
        catch (SqlException)
        {
            return false;
        }
    }

    public async Task DropAsync()
    {
        SqlConnection.ClearAllPools();

        var name = Quote(Name);

        var sql = $"IF DB_ID(N'{Name}') IS NOT NULL BEGIN ALTER DATABASE {name} SET SINGLE_USER WITH ROLLBACK IMMEDIATE; "
                  + $"DROP DATABASE {name}; END;";

        await ExecuteAsync(GetConnectionString(MasterDatabase), sql, CancellationToken.None);
    }

    private static void Add(ProbeMetadata metadata, MetadataRow row, bool isBase)
    {
        var index = $"{row.ObjectName}.{row.IndexName}";

        var partition = $"{row.ObjectName} {row.IndexName}";

        var unit = $"{partition} {InferenceDefinition.GetWords(row.Type.ToString())}";

        var prefixes = isBase ? new[] { index, row.ObjectName } : [index];

        var objectId = row.ObjectId.ToString(CultureInfo.InvariantCulture);

        var hobtId = row.HobtId.ToString(CultureInfo.InvariantCulture);

        metadata.AddValue(ObjectIdName, objectId, row.ObjectName);

        metadata.AddValue(HobtIdName, hobtId, partition);

        if (row.PartitionId != row.HobtId)
        {
            metadata.AddValue(PartitionIdName, row.PartitionId.ToString(CultureInfo.InvariantCulture), partition);
        }

        metadata.AddValue(AllocationUnitIdName, row.AllocationUnitId.ToString(CultureInfo.InvariantCulture), unit);

        (string Name, string? Page)[] pages =
        [
            (FirstPageName, row.FirstPage),
            (RootPageName, row.RootPage),
            (FirstIamPageName, row.FirstIamPage)
        ];

        foreach (var (pageName, page) in pages.Where(p => p.Page is not null))
        {
            metadata.AddValue(pageName, page!, unit);
        }

        foreach (var prefix in prefixes)
        {
            metadata.AddReference($"{prefix} {ObjectIdName}", objectId);

            metadata.AddReference($"{prefix} {IndexIdName}", row.IndexId.ToString(CultureInfo.InvariantCulture));

            metadata.AddReference($"{prefix} {HobtIdName}", hobtId);

            metadata.AddReference($"{prefix} {PartitionIdName}", row.PartitionId.ToString(CultureInfo.InvariantCulture));

            if (row.Type != AllocationUnitType.InRowData)
            {
                continue;
            }

            metadata.AddReference($"{prefix} {AllocationUnitIdName}", row.AllocationUnitId.ToString(CultureInfo.InvariantCulture));

            foreach (var (pageName, page) in pages.Where(p => p.Page is not null))
            {
                metadata.AddReference($"{prefix} {pageName}", page!);
            }
        }
    }

    private static string? GetPage(SqlDataReader reader, int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return null;
        }

        var bytes = (byte[])reader.GetValue(ordinal);

        var pageId = BitConverter.ToUInt32(bytes, 0);

        var fileId = BitConverter.ToUInt16(bytes, sizeof(uint));

        return pageId == 0 ? null : KnownValue.GetPageText(KnownValue.GetPage(fileId, pageId));
    }

    private static string Quote(string name) => $"[{name.Replace("]", "]]", StringComparison.Ordinal)}]";

    private static async Task ExecuteAsync(string connectionString, string sql, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);

        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(sql, connection);

        command.CommandTimeout = 0;

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private string GetConnectionString(string database)
        => new SqlConnectionStringBuilder(Server.ConnectionString) { InitialCatalog = database }.ConnectionString;

    private DatabaseSource CreateSource()
    {
        var connection = new ServerConnectionFactory(NullLogger<QueryPageReader>.Instance).Create(c =>
        {
            c.ConnectionString = ConnectionString;

            c.Name = Server.DataSource;
        });

        return new DatabaseSource(connection) { Name = Name };
    }

    private sealed record MetadataRow(string ObjectName,
                                      string IndexName,
                                      int IndexId,
                                      int ObjectId,
                                      long PartitionId,
                                      long HobtId,
                                      long AllocationUnitId,
                                      AllocationUnitType Type,
                                      string? FirstPage,
                                      string? RootPage,
                                      string? FirstIamPage);
}
