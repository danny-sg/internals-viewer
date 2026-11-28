using System.Globalization;

namespace InternalsViewer.Query.Events.Parsing.Xml;

/// <summary>
/// Event XML Parser
/// </summary>
/// <remarks>
/// Custom minimal Span/buffer based XML parser.
///
/// Reading thousands of events at a time can cause a huge amount of string allocations. The built-in parsers aren't great in the usage
/// scenario, you'll see a lot of GC churn which does materially slow the parsing down.
///
/// This parser works directly on string buffers and assumes a limited dictionary of known element and attribute names which are
/// string-interned.
///
/// This reads the XML and nothing else — turning the result into an <see cref="EngineEvent"/> is <see cref="EventParser"/>'s job.
/// </remarks>
internal sealed class XmlEventParser
{
    private readonly Dictionary<string, ValueRange> _data = new();

    private readonly Dictionary<string, ValueRange> _actions = new();

    private readonly Dictionary<string, ValueRange> _texts = new();

    private readonly EventResult _result;

    private readonly StringInternPool _names = new();

    public XmlEventParser()
    {
        _result = new EventResult { Name = string.Empty, Data = _data, Actions = _actions, Texts = _texts };
    }

    /// <summary>
    /// Reads one event field or null if the XML holds no event
    /// </summary>
    public EventResult? ParseEvent(char[] buffer, int length)
    {
        _result.Buffer = buffer;

        return PopulateResult(buffer.AsSpan(0, length)) ? _result : null;
    }

    private bool PopulateResult(ReadOnlySpan<char> xml)
    {
        _data.Clear();
        _actions.Clear();
        _texts.Clear();

        var eventStart = xml.IndexOf("<event".AsSpan(), StringComparison.Ordinal);

        if (eventStart < 0)
        {
            return false;
        }

        var eventTagEnd = XmlEventTagParser.FindTagEnd(xml, eventStart);

        if (eventTagEnd < 0)
        {
            return false;
        }

        var openTag = xml[eventStart..(eventTagEnd + 1)];

        var name = XmlEventAttributeParser.GetAttribute(openTag, "name");
        var timestamp = XmlEventAttributeParser.GetAttribute(openTag, "timestamp");

        if (name.IsEmpty || timestamp.IsEmpty)
        {
            return false;
        }

        _result.Name = _names.Intern(name);

        _result.Timestamp = DateTime.Parse(timestamp,
                                           CultureInfo.InvariantCulture,
                                           DateTimeStyles.RoundtripKind);

        // Self-closing <event .../> (no fields)
        if (xml[eventTagEnd - 1] == '/')
        {
            return true;
        }

        var i = eventTagEnd + 1;

        while (i < xml.Length)
        {
            var offset = xml[i..].IndexOf('<');

            if (offset < 0)
            {
                break;
            }

            i += offset;

            if (i + 1 < xml.Length && xml[i + 1] == '/')
            {
                // End tag: stop at </event>, otherwise skip it
                if (IsElementName(xml, i + 2, "event"))
                {
                    break;
                }

                var close = xml[i..].IndexOf('>');

                if (close < 0)
                {
                    break;
                }

                i += close + 1;
                continue;
            }

            var isData = IsElementName(xml, i + 1, "data");

            var isAction = !isData && IsElementName(xml, i + 1, "action");

            var tagEnd = XmlEventTagParser.FindTagEnd(xml, i);

            if (tagEnd < 0)
            {
                break;
            }

            if (!isData && !isAction)
            {
                i = tagEnd + 1;

                continue;
            }

            var fieldName = XmlEventAttributeParser.GetAttribute(xml[i..(tagEnd + 1)], "name");

            ValueRange range = default;
            ValueRange text = default;
            int next;

            if (xml[tagEnd - 1] == '/')
            {
                // Self-closing <data .../> - no value
                next = tagEnd + 1;
            }
            else
            {
                var endTag = isData ? "</data>" : "</action>";

                var relativeEndPosition = xml[(tagEnd + 1)..].IndexOf(endTag.AsSpan(), StringComparison.Ordinal);

                if (relativeEndPosition < 0)
                {
                    break;
                }

                var fullEndPosition = tagEnd + 1 + relativeEndPosition;

                var content = xml[(tagEnd + 1)..fullEndPosition];

                range = ReadValueRange(content, tagEnd + 1);

                if (isData)
                {
                    text = ReadTextRange(content, tagEnd + 1);
                }

                next = fullEndPosition + endTag.Length;
            }

            var internedName = _names.Intern(fieldName);

            (isData ? _data : _actions)[internedName] = range;

            if (text.Length > 0)
            {
                _texts[internedName] = text;
            }

            i = next;
        }

        return true;
    }

    private static ValueRange ReadValueRange(ReadOnlySpan<char> content, int contentStart)
    {
        var valueStart = content.IndexOf("<value".AsSpan(), StringComparison.Ordinal);

        if (valueStart < 0)
        {
            return default;
        }

        var tagEndPosition = content[valueStart..].IndexOf('>');

        if (tagEndPosition < 0)
        {
            return default;
        }

        tagEndPosition += valueStart;

        // Self-closing <value/>
        if (content[tagEndPosition - 1] == '/')
        {
            return default;
        }

        var inner = content[(tagEndPosition + 1)..];

        var endOffset = inner.IndexOf("</value>".AsSpan(), StringComparison.Ordinal);

        if (endOffset < 0)
        {
            return default;
        }

        return new ValueRange(contentStart + tagEndPosition + 1, endOffset);
    }

    /// <summary>
    /// Reads the name of a map value, <c>&lt;text&gt;</c> beside the <c>&lt;value&gt;</c> key
    /// </summary>
    /// <remarks>
    /// The file target wraps the text in CDATA, which is not part of the name.
    /// </remarks>
    private static ValueRange ReadTextRange(ReadOnlySpan<char> content, int contentStart)
    {
        const string open = "<text>";
        const string close = "</text>";
        const string cdataOpen = "<![CDATA[";
        const string cdataClose = "]]>";

        var textStart = content.IndexOf(open.AsSpan(), StringComparison.Ordinal);

        if (textStart < 0)
        {
            return default;
        }

        var start = textStart + open.Length;

        var length = content[start..].IndexOf(close.AsSpan(), StringComparison.Ordinal);

        if (length < 0)
        {
            return default;
        }

        var inner = content.Slice(start, length);

        if (inner.StartsWith(cdataOpen.AsSpan(), StringComparison.Ordinal)
            && inner.EndsWith(cdataClose.AsSpan(), StringComparison.Ordinal))
        {
            start += cdataOpen.Length;

            length -= cdataOpen.Length + cdataClose.Length;
        }

        return length > 0 ? new ValueRange(contentStart + start, length) : default;
    }

    private static bool IsElementName(ReadOnlySpan<char> xml, int nameStart, string element)
    {
        if (nameStart + element.Length > xml.Length)
        {
            return false;
        }

        if (!xml.Slice(nameStart, element.Length).SequenceEqual(element))
        {
            return false;
        }

        var after = xml[nameStart + element.Length];

        return after is ' ' or '\t' or '\r' or '\n' or '>' or '/';
    }
}