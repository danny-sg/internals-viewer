using InternalsViewer.Internals.Interfaces.Connections;
using InternalsViewer.Internals.Readers.Pages;
using Microsoft.Data.SqlClient;

namespace InternalsViewer.Internals.Connections.Server;

public sealed class ServerConnectionFactory(ILogger<QueryPageReader> logger) 
    : IConnectionTypeFactory<ServerConnectionConfig>
{
    public const string ServerIdentifier = "Server";

    public string Identifier => ServerIdentifier;

    public IConnectionType Create(Action<ServerConnectionConfig> configDelegate)
    {
        var c = new ServerConnectionConfig();
        
        configDelegate.Invoke(c);
        
        var connectionStringBuilder = new SqlConnectionStringBuilder(c.ConnectionString);
        
        var name = connectionStringBuilder.InitialCatalog ?? c.Name;

        return new ServerConnectionType(new QueryPageReader(logger, c.ConnectionString), name, c.ConnectionString);
    }
}