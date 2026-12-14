using System.Collections.Generic;
using System.Linq;
using InternalsViewer.UI.App.Models.Query.Trace.SnapshotTree;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.SnapshotTree;

internal sealed class SnapshotTreeSessionFields
{
    private Dictionary<string, SnapshotTreeFieldSetting> Fields { get; } = [];

    private Dictionary<string, bool> CurrentCalls { get; } = [];

    public SnapshotTreeFieldSetting? GetSetting(Dictionary<string, SnapshotTreeFieldSetting> saved, string objectPath)
        => Fields.TryGetValue(objectPath, out var session)
            ? Merge(saved.GetValueOrDefault(objectPath), session)
            : saved.GetValueOrDefault(objectPath);

    public Dictionary<string, SnapshotTreeFieldSetting> GetSettings(Dictionary<string, SnapshotTreeFieldSetting> saved)
    {
        if (Fields.Count == 0)
        {
            return saved;
        }

        var merged = new Dictionary<string, SnapshotTreeFieldSetting>(saved);

        foreach (var (objectPath, session) in Fields)
        {
            merged[objectPath] = Merge(saved.GetValueOrDefault(objectPath), session);
        }

        return merged;
    }

    public Dictionary<string, bool> GetCurrentCalls(Dictionary<string, bool> saved)
    {
        var merged = new Dictionary<string, bool>(saved);

        foreach (var (objectPath, isVisible) in CurrentCalls)
        {
            merged[objectPath] = isVisible;
        }

        return merged;
    }

    public void SetField(string objectPath, string field, bool isVisible)
    {
        var setting = Fields.GetValueOrDefault(objectPath) ?? new SnapshotTreeFieldSetting();

        (isVisible ? setting.Hidden : setting.Shown).Remove(field);

        var changes = isVisible ? setting.Shown : setting.Hidden;

        if (!changes.Contains(field))
        {
            changes.Add(field);
        }

        Fields[objectPath] = setting;
    }

    public bool? RemoveField(string objectPath, string field)
    {
        if (!Fields.TryGetValue(objectPath, out var setting))
        {
            return null;
        }

        bool? removed = setting.Shown.Remove(field) ? true : setting.Hidden.Remove(field) ? false : null;

        if (setting.Shown.Count + setting.Hidden.Count == 0)
        {
            Fields.Remove(objectPath);
        }

        return removed;
    }

    public void SetCurrentCall(string objectPath, bool isVisible) => CurrentCalls[objectPath] = isVisible;

    public bool RemoveCurrentCall(string objectPath) => CurrentCalls.Remove(objectPath);

    public bool Remove(IEnumerable<string> objectPaths)
    {
        var isRemoved = false;

        foreach (var objectPath in objectPaths)
        {
            isRemoved |= Fields.Remove(objectPath);

            isRemoved |= CurrentCalls.Remove(objectPath);
        }

        return isRemoved;
    }

    public void Clear()
    {
        Fields.Clear();

        CurrentCalls.Clear();
    }

    private static SnapshotTreeFieldSetting Merge(SnapshotTreeFieldSetting? saved, SnapshotTreeFieldSetting session)
        => new()
        {
            Shown = [.. (saved?.Shown ?? []).Union(session.Shown).Except(session.Hidden)],
            Hidden = [.. (saved?.Hidden ?? []).Union(session.Hidden).Except(session.Shown)]
        };
}
