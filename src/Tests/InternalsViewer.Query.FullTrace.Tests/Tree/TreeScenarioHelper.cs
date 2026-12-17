using System.Collections.Concurrent;
using InternalsViewer.Query.FullTrace.Definitions;
using InternalsViewer.Query.FullTrace.Memory.History;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Tree.Definitions;

namespace InternalsViewer.Query.FullTrace.Tests.Tree;

internal static class TreeScenarioHelper
{
    private const string LineBreak = "\n";

    private const string LayoutName = "Test";

    private const string DefinitionFileName = "test_tree.definition.psv";

    private const string LayoutFileName = "test_layout.definition.psv";

    private static string Folder { get; } = Path.Combine(AppContext.BaseDirectory, "Tree", "Test Data");

    private static string DefinitionText { get; } = File.ReadAllText(Path.Combine(Folder, DefinitionFileName));

    private static string LayoutText { get; } = ReadLayoutText();

    private static ConcurrentDictionary<string, TraceTreeDefinition> Definitions { get; } = new();

    private static ConcurrentDictionary<string, EngineLayout> Layouts { get; } = new();

    public static EngineLayout TestLayout => GetLayout();

    public static TraceTreeDefinition Rules(params string[] lines)
        => Definitions.GetOrAdd(string.Join(LineBreak, lines),
                                k => TraceTreeDefinition.Read(new StringReader($"{DefinitionText}{LineBreak}{k}{LineBreak}")));

    public static EngineLayout GetLayout(params string[] lines)
        => Layouts.GetOrAdd(string.Join(LineBreak, lines),
                            k => EngineLayoutReader.Read(LayoutName, new StringReader(PreviewLayoutFileHelper.Merge(LayoutText, k))));

    public static MemoryHistoryStore WithTestLayout(this MemoryHistoryStore store, params string[] lines)
        => store.WithLayout(GetLayout(lines));

    public static ulong GetOffset(string className, string field)
        => (ulong)(field.Contains('.') ? TestLayout.FindPath(className, field)! : TestLayout.GetStructure(className).Get(field)).Offset;

    private static string ReadLayoutText()
    {
        var name = EngineLayout.Latest.Name;

        var shipped = PreviewLayoutFileHelper.Merge(DefinitionFile.ReadText($"{name}{DefinitionFile.Extension}"),
                                                    DefinitionFile.TryReadText(DefinitionFile.GetPreviewFileName(name)) ?? string.Empty);

        return PreviewLayoutFileHelper.Merge(shipped, File.ReadAllText(Path.Combine(Folder, LayoutFileName)));
    }
}
