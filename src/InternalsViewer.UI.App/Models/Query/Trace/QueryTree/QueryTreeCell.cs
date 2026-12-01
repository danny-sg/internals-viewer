using System;

namespace InternalsViewer.UI.App.Models.Query.Trace.QueryTree;

public sealed record QueryTreeCell(string Text, bool IsAddress = false, Action? Open = null);
