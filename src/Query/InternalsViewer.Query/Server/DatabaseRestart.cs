using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace InternalsViewer.Query.Server;

internal static class DatabaseRestart
{
    private const string MasterDatabase = "master";

    private static HashSet<string> SystemDatabases { get; } = new(["master", "model", "msdb", "tempdb"], StringComparer.OrdinalIgnoreCase);

    public static string GetOfflineSql(string database) => $"ALTER DATABASE {Quote(database)} SET OFFLINE WITH ROLLBACK IMMEDIATE;";

    public static string GetOnlineSql(string database) => $"ALTER DATABASE {Quote(database)} SET ONLINE;";

    public static async Task<bool> RestartAsync(string connectionString, ILogger logger, CancellationToken cancellationToken)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);

        var database = builder.InitialCatalog;

        if (string.IsNullOrWhiteSpace(database))
        {
            throw new InvalidOperationException("The connection does not name a database to take offline and online");
        }

        if (SystemDatabases.Contains(database))
        {
            logger.LogInformation("System database {Database} cannot be taken offline", database);

            return false;
        }

        builder.InitialCatalog = MasterDatabase;

        var started = Stopwatch.GetTimestamp();

        await using (var connection = new SqlConnection(builder.ConnectionString))
        {
            await connection.OpenAsync(cancellationToken);

            await ExecuteAsync(connection, GetOfflineSql(database), logger);

            await ExecuteAsync(connection, GetOnlineSql(database), logger);
        }

        SqlConnection.ClearAllPools();

        logger.LogInformation("Database {Database} taken offline and online in {Duration}", database, Stopwatch.GetElapsedTime(started));

        return true;
    }

    private static async Task ExecuteAsync(SqlConnection connection, string sql, ILogger logger)
    {
        logger.LogDebug("Executing SQL: {Command}", sql);

        await using var command = new SqlCommand(sql, connection);

        command.CommandTimeout = 0;

        await command.ExecuteNonQueryAsync(CancellationToken.None);
    }

    private static string Quote(string name) => $"[{name.Replace("]", "]]", StringComparison.Ordinal)}]";
}
