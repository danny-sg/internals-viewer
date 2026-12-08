using InternalsViewer.Internals.Engine.Loading;
using InternalsViewer.Query.Events;
using InternalsViewer.Query.Export;
using InternalsViewer.Query.FullTrace.Export;
using InternalsViewer.Query.FullTrace.Recording;
using InternalsViewer.Query.FullTrace.Symbols;
using InternalsViewer.Query.Parsing.Statements;
using InternalsViewer.TransactionLog;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Probes;

internal sealed class ProbeRecorder(string winDbgPath, string symbolsPath)
{
    private const string PartialExtension = ".partial";

    private const string BatchSeparator = "\r\nGO\r\n";

    private const string RestartSql = "SELECT 1;";

    private TimeTravelRecorder Recorder { get; } = new(new WinDbgSettings(winDbgPath), NullLogger<TimeTravelRecorder>.Instance);

    private QueryRunner Runner => field ??= new QueryRunner(NullLogger<QueryRunner>.Instance,
                                                            new EventReader(NullLogger<EventReader>.Instance),
                                                            new LogRecordReader(NullLogger<LogRecordReader>.Instance),
                                                            timeTravelRecorder: Recorder);

    private TraceLoader Loader => field ??= new TraceLoader(NullLogger<TraceLoader>.Instance,
                                                            Options.Create(new SymbolOptions()),
                                                            Recorder);

    private StatementParser Parser { get; } = new();

    public void Check()
    {
        if (!Recorder.IsInstalled)
        {
            throw new ProbeException("WinDbg with Time Travel Debugging was not found. Install WinDbg or pass --windbg <WinDbg Path>");
        }

        if (!Recorder.IsLicenceAccepted)
        {
            throw new ProbeException("The TTD licence has not been accepted. Accept it once in Internals Viewer by turning on "
                                     + "Record Full Trace");
        }
    }

    public async Task<TraceResult> RecordAsync(Probe probe,
                                               ProbeDatabase database,
                                               string tracePath,
                                               IProgress<ProgressDetail> progress,
                                               CancellationToken cancellationToken)
    {
        var statementType = GetStatementType(probe);

        var queryOptions = new QueryOptions { ClearBufferPool = probe.IsClearBufferPool };

        var eventOptions = new EventOptions { RecordTimeTravel = true, CropToQuery = false };

        var payload = new ExecuteSqlPayload(probe.SqlText, queryOptions, statementType, null);

        var result = await Runner.TraceQuery(payload, database.Source, eventOptions, symbolsPath, progress, cancellationToken);

        return await LoadAsync(result, probe.SqlText, queryOptions, eventOptions, database, tracePath, progress, cancellationToken);
    }

    public async Task RestartServerAsync(ProbeDatabase database, IProgress<ProgressDetail> progress, CancellationToken cancellationToken)
    {
        var eventOptions = new EventOptions { RecordTimeTravel = true, CropToQuery = false };

        var payload = new ExecuteSqlPayload(RestartSql, new QueryOptions(), Parser.GetStatementType(RestartSql), null);

        var result = await Runner.TraceQuery(payload, database.Source, eventOptions, symbolsPath, progress, cancellationToken);

        if (!result.IsSuccess || result.TraceRequest is null)
        {
            throw new ProbeException($"{database.ServerName} could not be restarted: {result.Message ?? "no Full Trace was recorded"}");
        }

        await Recorder.WaitForDetachAsync(cancellationToken);
    }

    public async Task<TraceResult> RecordBatchAsync(IReadOnlyList<Probe> probes,
                                                    ProbeDatabase database,
                                                    string tracePath,
                                                    IProgress<ProgressDetail> progress,
                                                    CancellationToken cancellationToken)
    {
        foreach (var probe in probes)
        {
            if (GetStatementType(probe) == StatementType.Modification)
            {
                throw new ProbeException($"Probe {probe.Name} changes data, so it cannot share a trace with other probes");
            }
        }

        var queryOptions = new QueryOptions();

        var eventOptions = new EventOptions { RecordTimeTravel = true, CropToQuery = false };

        List<string> batches = [.. probes.Select(p => p.SqlText)];

        var result = await Runner.TraceBatches(batches,
                                               database.Source,
                                               queryOptions,
                                               eventOptions,
                                               symbolsPath,
                                               progress,
                                               cancellationToken);

        var sqlText = string.Join(BatchSeparator, batches);

        return await LoadAsync(result, sqlText, queryOptions, eventOptions, database, tracePath, progress, cancellationToken);
    }

    private StatementType GetStatementType(Probe probe)
    {
        var statementType = Parser.GetStatementType(probe.SqlText);

        return statementType is StatementType.Invalid or StatementType.Unknown
            ? throw new ProbeException($"Probe {probe.Name} is not a statement that can be traced")
            : statementType;
    }

    private async Task<TraceResult> LoadAsync(QueryResult result,
                                              string sqlText,
                                              QueryOptions queryOptions,
                                              EventOptions eventOptions,
                                              ProbeDatabase database,
                                              string tracePath,
                                              IProgress<ProgressDetail> progress,
                                              CancellationToken cancellationToken)
    {
        if (!result.IsSuccess)
        {
            throw new ProbeException(result.Message ?? "The query failed");
        }

        if (result.TraceRequest is not { } request)
        {
            throw new ProbeException("The query ran but no Full Trace was recorded");
        }

        var loading = Loader.LoadAsync(request, progress, cancellationToken);

        await Recorder.WaitForDetachAsync(CancellationToken.None);

        var trace = await loading ?? throw new ProbeException("The Full Trace recording could not be loaded");

        var content = new QueryExportContent
        {
            ServerName = database.ServerName,
            DatabaseName = database.Name,
            SqlText = sqlText,
            QueryOptions = queryOptions,
            EventOptions = eventOptions,
            Result = result,
            Extras = [trace],
            ExportedAt = DateTimeOffset.Now
        };

        var partial = tracePath + PartialExtension;

        try
        {
            await using (var stream = File.Create(partial))
            {
                await new QueryExport([new TraceExportSection()]).WriteAsync(stream, content, cancellationToken);
            }

            File.Move(partial, tracePath, overwrite: true);
        }
        finally
        {
            File.Delete(partial);
        }

        return trace;
    }
}
