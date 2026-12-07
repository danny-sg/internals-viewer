using InternalsViewer.Query.FullTrace.Compilation.Tree.Definitions;

namespace InternalsViewer.Query.FullTrace.Tests.Compilation.Tree.Definitions;

[Trait("Category", "Unit")]
[Collection(CollectionName)]
public sealed class UserTreeFileTests : IDisposable
{
    public const string CollectionName = "User Tree File";

    private const string ClassName = "UserTreeFileTestObject";

    private const string FieldName = "Test Key";

    private string Folder { get; } = Path.Combine(Path.GetTempPath(), $"UserTreeFileTests-{Guid.NewGuid():N}");

    public void Dispose()
    {
        UserTreeFile.Load(Path.Combine(Folder, "None"));

        if (Directory.Exists(Folder))
        {
            Directory.Delete(Folder, true);
        }
    }

    [Fact]
    public void An_Embedded_Field_Is_Written_In_The_Tree_File_Format()
    {
        var errors = UserTreeFile.Add(Folder, UserTreeFile.GetEmbedLine(ClassName, FieldName));

        Assert.Equal((0, "Version|All; Field|UserTreeFileTestObject|Test Key|Embed"), (errors.Count, ReadFile()));
    }

    [Fact]
    public void An_Embedded_Field_Applies_To_The_Tree_Until_It_Is_Cleared()
    {
        var line = UserTreeFile.GetEmbedLine(ClassName, FieldName);

        UserTreeFile.Add(Folder, line);

        var added = (UserTreeFile.Contains(line), TraceCompileDefinition.Default.IsEmbedded([ClassName], FieldName));

        UserTreeFile.Remove(Folder, line);

        var removed = (UserTreeFile.Contains(line), TraceCompileDefinition.Default.IsEmbedded([ClassName], FieldName));

        Assert.Equal(((true, true), (false, false), "Version|All"), (added, removed, ReadFile()));
    }

    [Fact]
    public void Embedding_Keeps_The_Lines_Already_In_The_File()
    {
        Directory.CreateDirectory(Folder);

        File.WriteAllLines(UserTreeFile.GetPath(Folder), ["Version|All", "# Mine", "Collapse|UserTreeFileTestObject"]);

        UserTreeFile.Add(Folder, UserTreeFile.GetEmbedLine(ClassName, FieldName));

        Assert.Equal("Version|All; # Mine; Collapse|UserTreeFileTestObject; Field|UserTreeFileTestObject|Test Key|Embed", ReadFile());
    }

    [Fact]
    public void Clearing_Every_Embedded_Field_Keeps_The_Other_Lines()
    {
        Directory.CreateDirectory(Folder);

        string[] kept = ["Version|All", "# Mine", "Collapse|UserTreeFileTestObject", "Field|UserTreeFileTestObject|Other Key|Own,Right"];

        File.WriteAllLines(UserTreeFile.GetPath(Folder), kept);

        UserTreeFile.Add(Folder, UserTreeFile.GetEmbedLine(ClassName, FieldName));

        var hasEmbeds = UserTreeFile.HasEmbeds;

        var errors = UserTreeFile.RemoveEmbeds(Folder);

        Assert.Equal((true, false, 0, string.Join("; ", kept)), (hasEmbeds, UserTreeFile.HasEmbeds, errors.Count, ReadFile()));
    }

    private string ReadFile() => string.Join("; ", File.ReadAllLines(UserTreeFile.GetPath(Folder)));
}
