namespace InternalsViewer.UI.Graph.Models;

public readonly record struct GraphRow(bool IsRight = false, bool IsOutput = false, bool IsCopy = false, bool IsLeft = false);
