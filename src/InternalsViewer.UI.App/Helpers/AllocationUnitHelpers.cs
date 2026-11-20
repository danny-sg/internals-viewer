using InternalsViewer.Internals.Engine.Database;
using InternalsViewer.Internals.Extensions;
using IndexType = InternalsViewer.Internals.Engine.Database.Enums.IndexType;

namespace InternalsViewer.UI.App.Helpers;

internal static class AllocationUnitHelpers
{
    public static string DisplayName(this AllocationUnit unit)
        => string.IsNullOrEmpty(unit.IndexName) ? unit.TableName ?? string.Empty : unit.IndexName;

    public static string IndexTypeName(this AllocationUnit unit) => unit.IndexType.GetDescription();
}