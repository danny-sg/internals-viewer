using System.Collections.Generic;
using System.IO;
using InternalsViewer.Query.FullTrace.Memory.Allocation.Attribution;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Definitions;
using InternalsViewer.Query.FullTrace.Tree.Templates;
using InternalsViewer.UI.App.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace InternalsViewer.UI.App.Services.Query.Trace;

public sealed class UserLayoutStore(ILogger<UserLayoutStore> logger, IOptions<SettingsOptions> options)
{
    private const string FolderName = "Layouts";

    public string Folder { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                                 options.Value.ApplicationDataFolder,
                                                 FolderName);

    public string AllocationTypePath => Path.Combine(Folder, AllocationTypeTable.FileName);

    public string TreePath => UserTreeFile.GetPath(Folder);

    public string TemplatePath => TraceTreeTemplateFile.GetPath(Folder);

    public bool HasEmbeds => UserTreeFile.HasEmbeds;

    private ILogger<UserLayoutStore> Logger { get; } = logger;

    private bool IsLoaded { get; set; }

    public void Load()
    {
        if (IsLoaded)
        {
            return;
        }

        IsLoaded = true;

        try
        {
            foreach (var error in UserLayoutFile.Load(Folder))
            {
                Logger.LogWarning("Skipped a field in the user layout file: {Error}", error);
            }

            foreach (var error in AllocationTypeTable.Default.Load(AllocationTypePath))
            {
                Logger.LogWarning("Skipped a line in the user allocation type file: {Error}", error);
            }

            LogTreeErrors(UserTreeFile.Load(Folder));
        }
        catch (IOException exception)
        {
            Logger.LogWarning(exception, "Could not read the user layout files in {Folder}", Folder);
        }
    }

    public string GetPath(EngineLayout layout) => UserLayoutFile.GetPath(Folder, layout);

    public bool IsEmbedded(string className, string field) => UserTreeFile.Contains(UserTreeFile.GetEmbedLine(className, field));

    public bool Embed(string className, string field) => ChangeTree(UserTreeFile.GetEmbedLine(className, field), UserTreeFile.Add);

    public bool ClearEmbed(string className, string field)
        => ChangeTree(UserTreeFile.GetEmbedLine(className, field), UserTreeFile.Remove);

    public bool ClearEmbeds()
    {
        try
        {
            var errors = UserTreeFile.RemoveEmbeds(Folder);

            LogTreeErrors(errors);

            return errors.Count == 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Logger.LogError(exception, "Could not clear the embedded fields in the user tree file {Path}", TreePath);

            return false;
        }
    }

    public List<TraceTreeTemplate> ReadTemplates()
    {
        var templates = TraceTreeTemplateFile.ReadShipped();

        try
        {
            templates.AddRange(TraceTreeTemplateFile.ReadUser(Folder));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DefinitionFileException)
        {
            Logger.LogWarning(exception, "Skipped the user template file {Path}", TemplatePath);
        }

        return templates;
    }

    public TraceTreeTemplateLayer ReadAppliedTemplates(List<string> lines)
    {
        var rules = new List<TraceTreeTemplateRule>();

        foreach (var line in lines)
        {
            if (TraceTreeTemplateFile.ReadRule(line) is { } rule)
            {
                rules.Add(rule);
            }
            else
            {
                Logger.LogWarning("Skipped an applied template rule it cannot read: {Line}", line);
            }
        }

        return new TraceTreeTemplateLayer(rules);
    }

    public bool SaveTemplate(TraceTreeTemplate template)
    {
        try
        {
            TraceTreeTemplateFile.Save(Folder, template);

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DefinitionFileException)
        {
            Logger.LogError(exception, "Could not save the template {Name} to {Path}", template.Name, TemplatePath);

            return false;
        }
    }

    public bool SaveAllocationType(string function, string type)
    {
        try
        {
            AllocationTypeTable.Default.Save(AllocationTypePath, function, type);

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Logger.LogError(exception, "Could not save the type name for {Function} in {Path}", function, AllocationTypePath);

            return false;
        }
    }

    public bool Save(EngineLayout layout, UserLayoutField field)
    {
        try
        {
            UserLayoutFile.Save(Folder, layout, field);

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Logger.LogError(exception, "Could not save {Field} to the user layout file in {Folder}", field.Name, Folder);

            return false;
        }
    }

    private bool ChangeTree(string line, Func<string, string, List<string>> change)
    {
        try
        {
            var errors = change(Folder, line);

            LogTreeErrors(errors);

            return errors.Count == 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Logger.LogError(exception, "Could not change {Line} in the user tree file {Path}", line, TreePath);

            return false;
        }
    }

    private void LogTreeErrors(List<string> errors)
    {
        foreach (var error in errors)
        {
            Logger.LogWarning("Skipped the user tree file: {Error}", error);
        }
    }
}
