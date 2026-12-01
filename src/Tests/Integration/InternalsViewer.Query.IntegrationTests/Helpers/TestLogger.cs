using System.Text;
using Microsoft.Extensions.Logging;
using Xunit.Abstractions;

namespace InternalsViewer.Query.IntegrationTests.Helpers;

public class TestLogger
{
    public static ILogger<T> GetLogger<T>(ITestOutputHelper testOutput)
    {
        return new TestLogger<T>(testOutput);
    }

    public static ILogger<T> GetLogger<T>(ITestOutputHelper testOutput, LogLevel logLevel)
    {
        return new TestLogger<T>(testOutput) { LogLevel = logLevel };
    }
}

/// <summary>
///
/// </summary>
/// <remarks>Adapted from https://www.meziantou.net/how-to-get-asp-net-core-logs-in-the-output-of-xunit-tests.htm</remarks>
public class TestLogger<T>(ITestOutputHelper testOutput) : ILogger<T>
{
    public ITestOutputHelper TestOutput { get; } = testOutput;

    public LogLevel LogLevel { get; set; } = LogLevel.Trace;

    LoggerExternalScopeProvider ScopeProvider { get; } = new();

    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

    public IDisposable BeginScope<TState>(TState state) where TState : notnull
    {
        return ScopeProvider.Push(state);
    }

    public void Log<TState>(LogLevel logLevel,
                            EventId eventId,
                            TState state,
                            Exception? exception,
                            Func<TState, Exception?, string> formatter)
    {
        if (logLevel < LogLevel)
        {
            return;
        }

        var stringBuilder = new StringBuilder();

        stringBuilder.Append(GetLogLevelPrefix(logLevel));
        stringBuilder.Append(formatter(state, exception));

        if (exception != null)
        {
            stringBuilder.Append('\n').Append(exception);
        }

        ScopeProvider.ForEachScope((scope, s) =>
        {
            s.Append("\n => ");
            s.Append(scope);
        }, stringBuilder);

        TestOutput.WriteLine(stringBuilder.ToString());
    }

    private static string GetLogLevelPrefix(LogLevel logLevel) => logLevel.ToString().PadRight(10)[..10];
}