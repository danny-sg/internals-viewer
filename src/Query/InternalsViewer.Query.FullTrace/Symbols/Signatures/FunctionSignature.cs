using System.Diagnostics;
using InternalsViewer.Query.Events.Parsing;
using InternalsViewer.Query.FullTrace.Symbols.Signatures.Enums;

namespace InternalsViewer.Query.FullTrace.Symbols.Signatures;

/// <summary>
/// Parsed C++ function signature giving the parameter types, function type and return type
/// </summary>
/// <remarks>
/// Parsing combines two sources from the PDB symbols:
///
///     - The undecorated signature text, e.g. name(type, type) - provides the parameter list, split on top level commas so template
///       arguments and nested parentheses are kept intact
/// 
///     - The MSVC decorated (mangled) name - provides information the signature text does not include.
///
/// Decorated/mangled names have additional information about the functions encoded in their name. The decorated name is parsed and used to
/// determine:
///
///     - Function type - the code after the @@ terminator identifies member, static member or free functions (function that is not a member
///       of any class)
/// 
///     - Return type - decoded from the mangled return type code (primitives, pointers/references to classes, enums)
///
///     - HasReturnBuffer - set when a class/struct/union is returned by value, meaning the caller passes a hidden
///       return buffer pointer as an argument
///
///     - Enum parameters - parameters whose type is an enum are prefixed with "enum " so later layout/locator logic can
///       treat them as integers rather than classes
///
/// If no function code is found in the decorated name the function type falls back to scoping in the signature text (Class::Method implies
/// member) and the return type is unknown (Class::Method implies a member, otherwise free).
///
/// Parsing is buffer/ReadOnlySpan based so scanning, filtering and the comparison helpers (CountParameters, HasSameParameters,
/// HashParameters) do not allocate. Strings are only allocated when a signature is successfully parsed into a result.
/// </remarks>
public sealed record FunctionSignature(IReadOnlyList<string> Parameters,
                                       FunctionType Type,
                                       string? ReturnType,
                                       bool HasReturnBuffer = false)
{
    internal const string EnumKeyword = "enum";

    internal const string EnumPrefix = EnumKeyword + " ";

    private const string EnumCode = "W4";

    private const string NameEnd = "@@";

    private const string ConstQualifier = " const";

    private const string ScopeSeparator = "::";

    private const string MemberAccessCodes = "ABEFIJMNQRUV";

    private const string StaticAccessCodes = "CDKLST";

    internal static FunctionType? GetFunctionType(ReadOnlySpan<char> decoratedName) => FindFunctionCode(decoratedName)?.Type;

    internal static int HashParameters(ReadOnlySpan<char> signature)
        => TryGetParameterList(signature, out var parameters) ? string.GetHashCode(parameters) : 0;

    internal static bool TryParse(ReadOnlySpan<char> signature,
                                  ReadOnlySpan<char> decoratedName,
                                  StringInternPool? strings,
                                  List<string> parameters,
                                  out FunctionType type,
                                  out string? returnType,
                                  out bool hasReturnBuffer)
    {
        type = FunctionType.Free;

        returnType = null;

        hasReturnBuffer = false;

        if (!TryGetParameterList(signature, out var parameterList))
        {
            return false;
        }

        var first = parameters.Count;

        SplitParameters(parameterList, strings, parameters);

        if (FindFunctionCode(decoratedName) is not { } code)
        {
            type = IsScoped(signature) ? FunctionType.Member : FunctionType.Free;

            return true;
        }

        var encodedReturn = decoratedName[code.End..];

        returnType = DecodeReturnType(encodedReturn, decoratedName[1..code.Start], strings);

        MarkEnums(parameters, first, decoratedName, strings);

        type = code.Type;

        hasReturnBuffer = IsClassReturnedByValue(encodedReturn);

        return true;
    }

    private static bool TryGetParameterList(ReadOnlySpan<char> signature, out ReadOnlySpan<char> parameters)
    {
        parameters = default;

        var open = FindParameterList(signature);

        if (open < 0)
        {
            return false;
        }

        var depth = 0;

        for (var i = open; i < signature.Length; i++)
        {
            var character = signature[i];

            if (character is '(' or '<' or '[')
            {
                depth++;
            }
            else if (character is ')' or '>' or ']')
            {
                depth--;

                if (depth == 0 && character == ')')
                {
                    var inner = signature[(open + 1)..i].Trim();

                    parameters = inner is "void" ? [] : inner;

                    return true;
                }
            }
        }

        return false;
    }

    private static (int Start, int End, FunctionType Type)? FindFunctionCode(ReadOnlySpan<char> decoratedName)
    {
        var offset = 0;

        while (decoratedName[offset..].IndexOf(NameEnd) is var found and >= 0)
        {
            var start = offset + found;

            offset = start + 1;

            var code = decoratedName[(start + NameEnd.Length)..];

            if (code is [var access, 'E', 'A' or 'B' or 'C' or 'D', 'A' or 'Q', ..] && MemberAccessCodes.Contains(access))
            {
                return (start, start + NameEnd.Length + 4, FunctionType.Member);
            }

            if (code is [var staticAccess, 'A' or 'Q', ..] && StaticAccessCodes.Contains(staticAccess))
            {
                return (start, start + NameEnd.Length + 2, FunctionType.Static);
            }

            if (code is ['Y' or 'Z', 'A' or 'Q', ..])
            {
                return (start, start + NameEnd.Length + 2, FunctionType.Free);
            }
        }

        return null;
    }

    private static void MarkEnums(List<string> parameters, int first, ReadOnlySpan<char> decoratedName, StringInternPool? strings)
    {
        if (!decoratedName.Contains(EnumCode, StringComparison.Ordinal))
        {
            return;
        }

        for (var index = first; index < parameters.Count; index++)
        {
            if (GetTargetName(parameters[index]) is { IsEmpty: false } target && IsEnum(decoratedName, target))
            {
                parameters[index] = MarkEnum(parameters[index], strings);
            }
        }
    }

    private static string MarkEnum(string parameter, StringInternPool? strings)
    {
        if (strings is null)
        {
            return $"{EnumPrefix}{parameter}";
        }

        Span<char> buffer = stackalloc char[EnumPrefix.Length + parameter.Length];

        EnumPrefix.CopyTo(buffer);

        parameter.CopyTo(buffer[EnumPrefix.Length..]);

        return strings.Intern(buffer);
    }

    private static bool IsEnum(ReadOnlySpan<char> decoratedName, ReadOnlySpan<char> target)
    {
        var position = decoratedName.IndexOf(EnumCode);

        while (position >= 0)
        {
            var name = ReadIdentifier(decoratedName[(position + EnumCode.Length)..]);

            var end = position + EnumCode.Length + name.Length;

            var found = !name.IsEmpty && end < decoratedName.Length && decoratedName[end] == '@';

            if (found && name.SequenceEqual(target))
            {
                return true;
            }

            var next = found ? end + 1 : position + 1;

            var offset = decoratedName[next..].IndexOf(EnumCode);

            position = offset < 0 ? -1 : next + offset;
        }

        return false;
    }

    private static ReadOnlySpan<char> GetTargetName(ReadOnlySpan<char> type)
    {
        var indirection = type.IndexOfAny('*', '&');

        ReadOnlySpan<char> target = default;

        foreach (var range in (indirection < 0 ? type : type[..indirection]).Split(' '))
        {
            var word = type[range];

            if (word.IsEmpty || TypeNameText.IsQualifier(word))
            {
                continue;
            }

            if (!target.IsEmpty)
            {
                return default;
            }

            target = word;
        }

        var separator = SymbolHelper.FindClassMethodSeparator(target);

        return separator < 0 ? target : target[(separator + 2)..];
    }

    private static bool IsScoped(ReadOnlySpan<char> signature)
    {
        var open = FindParameterList(signature);

        return SymbolHelper.FindClassMethodSeparator(open < 0 ? signature : signature[..open]) > 0;
    }

    private static bool IsClassReturnedByValue(ReadOnlySpan<char> encoded)
        => encoded is ['?', 'A' or 'B' or 'C' or 'D', 'U' or 'V' or 'T', ..];

    private static string? DecodeReturnType(ReadOnlySpan<char> encoded, ReadOnlySpan<char> functionNames, StringInternPool? strings)
    {
        if (encoded.IsEmpty)
        {
            return null;
        }

        return DecodeClass(encoded, strings)
               ?? DecodeEnum(encoded, functionNames, strings)
               ?? Intern(GetPrimitiveReturnType(encoded), strings);
    }

    private static string? GetPrimitiveReturnType(ReadOnlySpan<char> encoded)
    {
        if (encoded is ['_', var extended, ..])
        {
            return extended switch
            {
                'N' => "bool",
                'J' => "__int64",
                'K' => "unsigned __int64",
                'W' => "wchar_t",
                _ => null
            };
        }

        if (encoded.StartsWith(EnumCode))
        {
            return EnumKeyword;
        }

        return encoded[0] switch
        {
            'X' => "void",
            'C' => "signed char",
            'D' => "char",
            'E' => "unsigned char",
            'F' => "short",
            'G' => "unsigned short",
            'H' => "int",
            'I' => "unsigned int",
            'J' => "long",
            'K' => "unsigned long",
            'M' => "float",
            'N' => "double",
            'O' => "long double",
            'P' or 'Q' => "void *",
            _ => null
        };
    }

    private static string? DecodeClass(ReadOnlySpan<char> encoded, StringInternPool? strings)
    {
        var position = 2;

        char? indirection = null;

        var isConst = false;

        if (encoded is ['P' or 'Q' or 'A', 'E', ..])
        {
            while (position < encoded.Length && encoded[position] is 'F' or 'I')
            {
                position++;
            }

            if (position >= encoded.Length || encoded[position] is not ('A' or 'B' or 'C' or 'D'))
            {
                return null;
            }

            indirection = encoded[0];

            isConst = encoded[position] is 'B' or 'D';

            position++;
        }
        else if (encoded is not ['?', 'A' or 'B' or 'C' or 'D', ..])
        {
            return null;
        }

        if (position >= encoded.Length || encoded[position] is not ('U' or 'V' or 'T'))
        {
            return null;
        }

        var name = ReadIdentifier(encoded[(position + 1)..]);

        if (name.IsEmpty || !encoded[(position + 1 + name.Length)..].StartsWith(NameEnd))
        {
            return null;
        }

        if (indirection is not { } pointer)
        {
            return GetText(name, strings);
        }

        var qualifier = isConst ? ConstQualifier : string.Empty;

        var length = name.Length + qualifier.Length + 2;

        var buffer = length <= TypeNameText.MaximumStackType ? stackalloc char[length] : new char[length];

        name.CopyTo(buffer);

        qualifier.CopyTo(buffer[name.Length..]);

        buffer[^2] = ' ';

        buffer[^1] = pointer == 'A' ? '&' : '*';

        return GetText(buffer, strings);
    }

    private static string? DecodeEnum(ReadOnlySpan<char> encoded, ReadOnlySpan<char> functionNames, StringInternPool? strings)
    {
        var text = encoded is ['?', 'A' or 'B' or 'C' or 'D', ..] ? encoded[2..] : encoded;

        if (!text.StartsWith(EnumCode))
        {
            return null;
        }

        var name = ReadIdentifier(text[EnumCode.Length..]);

        var position = EnumCode.Length + name.Length;

        if (name.IsEmpty || position >= text.Length || text[position] != '@')
        {
            return null;
        }

        var scopes = text[(position + 1)..];

        var end = GetScopeEnd(scopes);

        if (end < 0)
        {
            return null;
        }

        scopes = scopes[..end];

        var length = EnumPrefix.Length + name.Length;

        for (var at = 0; at < scopes.Length; at = GetNextScope(scopes, at))
        {
            if (!TryGetScope(scopes, at, name, functionNames, out var scope))
            {
                return Intern(EnumKeyword, strings);
            }

            length += scope.Length + ScopeSeparator.Length;
        }

        var buffer = length <= TypeNameText.MaximumStackType ? stackalloc char[length] : new char[length];

        EnumPrefix.CopyTo(buffer);

        var offset = length - name.Length;

        name.CopyTo(buffer[offset..]);

        for (var at = 0; at < scopes.Length; at = GetNextScope(scopes, at))
        {
            var scope = GetScope(scopes, at, name, functionNames);

            offset -= ScopeSeparator.Length;

            ScopeSeparator.CopyTo(buffer[offset..]);

            offset -= scope.Length;

            scope.CopyTo(buffer[offset..]);
        }

        return GetText(buffer, strings);
    }

    private static int GetScopeEnd(ReadOnlySpan<char> scopes)
    {
        var position = 0;

        while (position < scopes.Length && scopes[position] != '@')
        {
            if (char.IsAsciiDigit(scopes[position]))
            {
                position++;

                continue;
            }

            var scope = ReadIdentifier(scopes[position..]);

            var end = position + scope.Length;

            if (scope.IsEmpty || end >= scopes.Length || scopes[end] != '@')
            {
                return -1;
            }

            position = end + 1;
        }

        return position < scopes.Length ? position : -1;
    }

    private static int GetNextScope(ReadOnlySpan<char> scopes, int at)
        => char.IsAsciiDigit(scopes[at]) ? at + 1 : at + ReadIdentifier(scopes[at..]).Length + 1;

    private static ReadOnlySpan<char> GetScope(ReadOnlySpan<char> scopes,
                                               int at,
                                               ReadOnlySpan<char> name,
                                               ReadOnlySpan<char> functionNames)
        => TryGetScope(scopes, at, name, functionNames, out var scope) ? scope : throw new UnreachableException();

    private static bool TryGetScope(ReadOnlySpan<char> scopes,
                                    int at,
                                    ReadOnlySpan<char> name,
                                    ReadOnlySpan<char> functionNames,
                                    out ReadOnlySpan<char> scope)
    {
        if (!char.IsAsciiDigit(scopes[at]))
        {
            scope = ReadIdentifier(scopes[at..]);

            return true;
        }

        var index = scopes[at] - '0';

        foreach (var range in functionNames.Split('@'))
        {
            if (index == 0)
            {
                scope = functionNames[range];

                return true;
            }

            index--;
        }

        if (index == 0)
        {
            scope = name;

            return true;
        }

        index--;

        for (var earlier = 0; earlier < at; earlier = GetNextScope(scopes, earlier))
        {
            if (char.IsAsciiDigit(scopes[earlier]))
            {
                continue;
            }

            if (index == 0)
            {
                scope = ReadIdentifier(scopes[earlier..]);

                return true;
            }

            index--;
        }

        scope = default;

        return false;
    }

    private static ReadOnlySpan<char> ReadIdentifier(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty || !(char.IsAsciiLetter(text[0]) || text[0] == '_'))
        {
            return [];
        }

        var length = 1;

        while (length < text.Length && (char.IsAsciiLetterOrDigit(text[length]) || text[length] == '_'))
        {
            length++;
        }

        return text[..length];
    }

    private static int FindParameterList(ReadOnlySpan<char> signature)
    {
        var depth = 0;

        for (var i = 0; i < signature.Length; i++)
        {
            var character = signature[i];

            if (character == '<')
            {
                depth++;
            }
            else if (character == '>')
            {
                depth--;
            }
            else if (character == '(' && depth == 0)
            {
                return i;
            }
        }

        return -1;
    }

    private static void SplitParameters(ReadOnlySpan<char> parameters, StringInternPool? strings, List<string> split)
    {
        if (parameters.IsEmpty)
        {
            return;
        }

        while (FindTopLevelComma(parameters) is var comma and >= 0)
        {
            split.Add(GetText(parameters[..comma].Trim(), strings));

            parameters = parameters[(comma + 1)..];
        }

        split.Add(GetText(parameters.Trim(), strings));
    }

    private static string GetText(ReadOnlySpan<char> text, StringInternPool? strings)
        => strings is null ? text.ToString() : strings.Intern(text);

    private static string? Intern(string? text, StringInternPool? strings)
        => text is null || strings is null ? text : strings.Intern(text);

    private static int FindTopLevelComma(ReadOnlySpan<char> parameters)
    {
        var depth = 0;

        for (var i = 0; i < parameters.Length; i++)
        {
            var character = parameters[i];

            if (character is '(' or '<' or '[')
            {
                depth++;
            }
            else if (character is ')' or '>' or ']')
            {
                depth--;
            }
            else if (character == ',' && depth == 0)
            {
                return i;
            }
        }

        return -1;
    }
}
