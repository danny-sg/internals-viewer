using System.Collections.Generic;
using System.IO;
using System.Linq;
using InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;
using InternalsViewer.UI.App.Helpers;
using Microsoft.Extensions.Logging;
using Windows.Storage;

namespace InternalsViewer.UI.App.Services.Query.Trace;

public sealed class TreeDefinitionStore(string folder, ILogger<TreeDefinitionStore>? logger = null)
{
    private const string LocalCacheFolderName = "Local";

    public event EventHandler? Changed;

    public string Folder { get; } = folder;

    public string FilePath => LocalTreeFile.GetPath(Folder);

    public string? Error { get; private set; }

    public string? ChangeError { get; private set; }

    public List<string> Lines => LocalTreeFile.Lines;

    public TraceCompileRuleTable Rules { get; private set; } = TraceCompileRuleTable.Create([]);

    private ILogger<TreeDefinitionStore>? Logger { get; } = logger;

    public void Load()
    {
        ChangeError = null;

        try
        {
            SetError(LocalTreeFile.Load(Folder).FirstOrDefault());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Logger?.LogWarning(exception, "Could not read the local tree definition file {Path}", FilePath);

            SetError(exception.Message);
        }

        Rules = TraceCompileRuleTable.Create(Lines);

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool Change(Func<TraceCompileRuleTable, List<string>> change)
    {
        var lines = change(Rules);

        ChangeError = LocalTreeFile.GetError(lines);

        if (ChangeError is not null)
        {
            Logger?.LogWarning("Refused a change to the local tree definition file: {Error}", ChangeError);

            Changed?.Invoke(this, EventArgs.Empty);

            return false;
        }

        return Write(() => LocalTreeFile.Save(Folder, lines));
    }

    public bool RemoveLine(string line) => Change(r => r.RemoveLocalLine(line));

    public bool Clear()
    {
        ChangeError = null;

        return Write(() => LocalTreeFile.Clear(Folder));
    }

    public string GetPhysicalPath()
    {
        var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        if (!RuntimeHelper.IsMsix || !FilePath.StartsWith(localData, StringComparison.OrdinalIgnoreCase))
        {
            return FilePath;
        }

        var packaged = Path.Combine(ApplicationData.Current.LocalCacheFolder.Path,
                                    LocalCacheFolderName,
                                    Path.GetRelativePath(localData, FilePath));

        return File.Exists(packaged) ? packaged : FilePath;
    }

    private bool Write(Func<List<string>> write)
    {
        try
        {
            SetError(write().FirstOrDefault());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Logger?.LogError(exception, "Could not save the local tree definition file {Path}", FilePath);

            SetError(exception.Message);

            Changed?.Invoke(this, EventArgs.Empty);

            return false;
        }

        Rules = Rules.With(Lines);

        Changed?.Invoke(this, EventArgs.Empty);

        return Error is null;
    }

    private void SetError(string? error)
    {
        Error = error;

        if (error is not null)
        {
            Logger?.LogWarning("Skipped the local tree definition file: {Error}", error);
        }
    }
}
