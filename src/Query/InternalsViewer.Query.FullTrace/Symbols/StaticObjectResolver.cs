using InternalsViewer.Query.FullTrace.Symbols.Signatures;

namespace InternalsViewer.Query.FullTrace.Symbols;

internal static class StaticObjectResolver
{
    private const char CompilerNameMark = '`';

    private const char ScopeMark = ':';

    private const char TemplateStart = '<';

    private const char TemplateEnd = '>';

    internal static string? GetClassName(string name)
    {
        if (name.Contains(CompilerNameMark))
        {
            return null;
        }

        var depth = 0;

        for (var index = name.Length - 1; index > 0; index--)
        {
            switch (name[index])
            {
                case TemplateEnd:
                    depth++;
                    break;

                case TemplateStart:
                    depth--;
                    break;

                case ScopeMark when depth == 0 && name[index - 1] == ScopeMark:
                    return index > 1 ? TemplateArgumentTable.Default.Apply(name[..(index - 1)]) : null;
            }
        }

        return null;
    }
}
