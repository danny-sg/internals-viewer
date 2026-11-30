namespace InternalsViewer.Query.FullTrace.Helpers;

public static class DefinitionFile
{
    public const string VersionKey = "Version";

    public const string AllVersions = "All";

    public const char Separator = '|';

    private const char CommentPrefix = '#';

    public const string Extension = ".definition.psv";

    public const string PreviewExtension = ".preview" + Extension;

    private const char ScopeSeparator = '_';

    private const string Folder = "Definitions";

    private static string Prefix { get; } = $"{typeof(DefinitionFile).Assembly.GetName().Name}.{Folder}.";

    public static string GetFileName(string fileType, string scope = AllVersions) => $"{fileType}{ScopeSeparator}{scope}{Extension}";

    public static string GetPreviewFileName(string name) => $"{name}{PreviewExtension}";

    public static string GetVersionLine(string scope) => $"{VersionKey}{Separator}{scope}";

    public static bool IsSkipped(string line)
    {
        var text = line.AsSpan().TrimStart();

        return text.IsEmpty || text[0] == CommentPrefix;
    }

    public static bool IsVersion(string line) => line.StartsWith($"{VersionKey}{Separator}", StringComparison.Ordinal);

    public static TextReader Open(string fileType)
    {
        var fileName = GetFileName(fileType);

        var text = ReadText(fileName);

        return GetScope(text) == AllVersions
            ? new StringReader(text)
            : throw new InvalidDataException($"{fileName} does not start with {GetVersionLine(AllVersions)}");
    }

    public static IEnumerable<(string Name, TextReader Reader)> OpenAll(string fileType)
    {
        var start = $"{fileType}{ScopeSeparator}";

        foreach (var fileName in GetFileNames().Where(n => n.StartsWith(start, StringComparison.Ordinal)))
        {
            yield return (fileName[..^Extension.Length], new StringReader(ReadText(fileName)));
        }
    }

    public static IEnumerable<string> GetFileNames() => GetResourceFileNames().Where(n => !IsPreview(n));

    public static IEnumerable<string> GetPreviewFileNames() => GetResourceFileNames().Where(IsPreview);

    public static string ReadText(string fileName)
        => TryReadText(fileName) ?? throw new InvalidDataException($"{fileName} is not an embedded definition");

    public static string? TryReadText(string fileName)
    {
        using var stream = typeof(DefinitionFile).Assembly.GetManifestResourceStream(Prefix + fileName);

        if (stream is null)
        {
            return null;
        }

        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }

    public static string? GetScope(string text)
    {
        using var reader = new StringReader(text);

        while (reader.ReadLine() is { } line)
        {
            if (!IsSkipped(line))
            {
                return IsVersion(line) ? line[(VersionKey.Length + 1)..].Trim() : null;
            }
        }

        return null;
    }

    private static bool IsPreview(string fileName) => fileName.EndsWith(PreviewExtension, StringComparison.Ordinal);

    private static IEnumerable<string> GetResourceFileNames()
        => typeof(DefinitionFile).Assembly
                                 .GetManifestResourceNames()
                                 .Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)
                                             && n.EndsWith(Extension, StringComparison.Ordinal))
                                 .Select(n => n[Prefix.Length..])
                                 .Order(StringComparer.Ordinal);
}
