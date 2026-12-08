namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed record QueryTreeWatch(bool IsBreakpoint, bool IsChanged, Action ToggleBreakpoint);
