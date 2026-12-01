using System.Globalization;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;

namespace InternalsViewer.Query.FullTrace.LayoutInference.Output;

internal static class LayoutText
{
    public static string GetFieldType(MemoryField field) => field switch
    {
        { IsText: true } => "Text",
        { Structure: { } structure } => structure,
        { IsFunction: true } => "Function",
        { IsArray: true, Target: { } target } => $"**{target}[]",
        { Target: { } target } => $"*{target}",
        { IsNumber: true } => "Number",
        _ => field.IsPointer ? "Pointer" : "Number"
    };

    public static string Hex(int value) => $"0x{value.ToString("X2", CultureInfo.InvariantCulture)}";
}
