using System;
using System.IO;
using InternalsViewer.Query.FullTrace.Memory.Allocation;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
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
        }
        catch (IOException exception)
        {
            Logger.LogWarning(exception, "Could not read the user layout files in {Folder}", Folder);
        }
    }

    public string GetPath(EngineLayout layout) => UserLayoutFile.GetPath(Folder, layout);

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
}
