using InternalsViewer.Query.Server;
using Microsoft.Extensions.Logging.Abstractions;

namespace InternalsViewer.Query.Tests.Server;

[Trait("Category", "Unit")]
public class DatabaseRestartTests
{
    [Fact]
    public void GetOfflineSql_Rolls_Back_Other_Connections()
    {
        var sql = DatabaseRestart.GetOfflineSql("InternalsViewerDemo");

        Assert.Equal("ALTER DATABASE [InternalsViewerDemo] SET OFFLINE WITH ROLLBACK IMMEDIATE;", sql);
    }

    [Fact]
    public void GetOnlineSql_Sets_Database_Online()
    {
        var sql = DatabaseRestart.GetOnlineSql("InternalsViewerDemo");

        Assert.Equal("ALTER DATABASE [InternalsViewerDemo] SET ONLINE;", sql);
    }

    [Theory]
    [InlineData("Demo]Database", "[Demo]]Database]")]
    [InlineData("Demo Database", "[Demo Database]")]
    [InlineData("Demo[Database", "[Demo[Database]")]
    public void GetOfflineSql_And_GetOnlineSql_Quote_The_Database_Name(string database, string quoted)
    {
        Assert.Equal($"ALTER DATABASE {quoted} SET OFFLINE WITH ROLLBACK IMMEDIATE;", DatabaseRestart.GetOfflineSql(database));

        Assert.Equal($"ALTER DATABASE {quoted} SET ONLINE;", DatabaseRestart.GetOnlineSql(database));
    }

    [Fact]
    public async Task RestartAsync_Without_A_Database_Throws_Before_Connecting()
    {
        var connectionString = "Server=127.0.0.1,1;Integrated Security=true;Connect Timeout=1";

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => DatabaseRestart.RestartAsync(connectionString, NullLogger.Instance, CancellationToken.None));
    }

    [Theory]
    [InlineData("master")]
    [InlineData("model")]
    [InlineData("MSDB")]
    [InlineData("tempdb")]
    public async Task RestartAsync_Skips_System_Databases_Without_Connecting(string database)
    {
        var connectionString = $"Server=127.0.0.1,1;Database={database};Integrated Security=true;Connect Timeout=1";

        var isRestarted = await DatabaseRestart.RestartAsync(connectionString, NullLogger.Instance, CancellationToken.None);

        Assert.False(isRestarted);
    }
}
