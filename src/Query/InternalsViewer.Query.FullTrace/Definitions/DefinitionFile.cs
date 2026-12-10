using System.Text.Json;

namespace InternalsViewer.Query.FullTrace.Definitions;

public static class DefinitionFile
{
    public const string VersionKey = "Version";

    public const string AllVersions = "All";

    public const char Separator = '|';

    private const char CommentPrefix = '#';

    public const string Extension = ".definition.psv";

    public const string PreviewExtension = ".preview" + Extension;

    public const string LocalExtension = ".local" + Extension;

    private const char ScopeSeparator = '_';

    private const string FolderName = "definitions";

    public static string Folder { get; } = Path.Combine(AppContext.BaseDirectory, FolderName);

    private static Lazy<Dictionary<string, string>> FilePaths { get; } = new(GetFilePaths);

    public static string GetFileName(string fileType, string scope = AllVersions)
        => $"{GetPrefix(fileType)}{scope.ToLowerInvariant()}{Extension}";

    public static string GetPreviewFileName(string name) => $"{name}{PreviewExtension}";

    public static string GetLocalFileName(string name) => $"{name}{LocalExtension}";

    public static string GetVersionLine(string scope) => $"{VersionKey}{Separator}{scope}";

    public static bool IsSkipped(string line)
    {
        var text = line.AsSpan().TrimStart();

        return text.IsEmpty || text[0] == CommentPrefix;
    }

    public static bool IsVersion(string line) => line.StartsWith($"{VersionKey}{Separator}", StringComparison.Ordinal);

    public static DefinitionReader Open(string fileType)
    {
        var reader = OpenFile(GetFileName(fileType));

        if (GetScope(reader.Lines) != AllVersions)
        {
            reader.Dispose();

            throw new DefinitionFileException(reader.Path, $"The file does not start with {GetVersionLine(AllVersions)}");
        }

        return reader;
    }

    public static IEnumerable<(string Name, DefinitionReader Reader)> OpenAll(string fileType)
    {
        var prefix = GetPrefix(fileType);

        foreach (var fileName in GetFileNames().Where(n => n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
        {
            yield return (fileName[..^Extension.Length], OpenFile(fileName));
        }
    }

    public static T Read<T>(string fileType, Func<TextReader, T> read)
    {
        using var reader = Open(fileType);

        // ReSharper disable once AccessToDisposedClosure
        return Read(() => read(reader), reader);
    }

    public static T Read<T>(Func<T> read, params DefinitionReader[] readers)
    {
        try
        {
            return read();
        }
        catch (Exception exception) when (exception is not DefinitionFileException
                                          && readers.MaxBy(r => r.ReadOrder) is { } reader)
        {
            throw reader.GetException(exception);
        }
    }

    public static IEnumerable<string> GetFileNames() => GetAllFileNames().Where(n => !IsPreview(n));

    public static IEnumerable<string> GetPreviewFileNames() => GetAllFileNames().Where(IsPreview);

    public static string ReadText(string fileName) => TryReadText(fileName) ?? throw GetMissingException(fileName);

    public static string? TryReadText(string fileName)
        => FilePaths.Value.TryGetValue(fileName, out var path) ? File.ReadAllText(path) : null;

    public static string? GetScope(string text) => GetScope(DefinitionReader.GetLines(string.Empty, text));

    internal static DefinitionReader? TryOpenFile(string fileName)
        => FilePaths.Value.TryGetValue(fileName, out var path) ? new DefinitionReader(path, File.ReadAllText(path)) : null;

    private static DefinitionReader OpenFile(string fileName) => TryOpenFile(fileName) ?? throw GetMissingException(fileName);

    private static DefinitionFileException GetMissingException(string fileName)
        => new(Folder, $"{fileName} is missing");

    private static string? GetScope(List<DefinitionLine> lines)
    {
        foreach (var line in lines)
        {
            if (!IsSkipped(line.Text))
            {
                return IsVersion(line.Text) ? line.Text[(VersionKey.Length + 1)..].Trim() : null;
            }
        }

        return null;
    }

    private static string GetPrefix(string fileType) => $"{JsonNamingPolicy.SnakeCaseLower.ConvertName(fileType)}{ScopeSeparator}";

    private static bool IsPreview(string fileName) => fileName.EndsWith(PreviewExtension, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> GetAllFileNames() => FilePaths.Value.Keys.Order(StringComparer.Ordinal);

    private static Dictionary<string, string> GetFilePaths()
    {
        if (!Directory.Exists(Folder))
        {
            throw new DefinitionFileException(Folder, "The folder is missing");
        }

        var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var path in Directory.EnumerateFiles(Folder, $"*{Extension}", SearchOption.AllDirectories))
        {
            var fileName = Path.GetFileName(path);

            if (!fileName.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!paths.TryAdd(fileName, path))
            {
                throw new DefinitionFileException(path, $"The file has the same name as {paths[fileName]}");
            }
        }

        return paths;
    }
}
