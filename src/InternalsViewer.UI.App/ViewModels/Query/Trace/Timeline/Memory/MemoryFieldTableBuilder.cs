using System.Collections.Generic;
using System.Linq;
using InternalsViewer.Internals.Providers.Metadata;
using InternalsViewer.Query.FullTrace.Memory.Layouts;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Fields.Enums;
using InternalsViewer.Query.FullTrace.Memory.Layouts.Tabs;
using InternalsViewer.Query.Results;
using InternalsViewer.UI.App.Helpers;
using InternalsViewer.UI.App.Models;
using InternalsViewer.UI.App.Models.Query.Trace.Timeline;
using Microsoft.UI;
using Colour = System.Drawing.Color;

namespace InternalsViewer.UI.App.ViewModels.Query.Trace.Timeline.Memory;

internal static class MemoryFieldTableBuilder
{
    public const int FieldWidth = 260;

    public const int OffsetWidth = 80;

    public const int ValueWidth = 320;

    public const int IndexWidth = 60;

    private const int RowFieldWidth = 140;

    private const string IndexHeader = "Index";

    private const int HueWheel = 256;

    private const double GoldenRatio = 0.6180339887;

    private const int FieldSaturation = 60;

    private const int FieldValue = 250;

    public static List<Colour> CreateColours(int count)
        => [.. Enumerable.Range(0, count).Select(i => ColourHelpers.HsvToColor((int)(i * GoldenRatio * HueWheel) % HueWheel,
                                                                               FieldSaturation,
                                                                               FieldValue))];

    public static Marker CreateMarker(string name, int offset, int length, Colour colour) => new()
    {
        Name = name,
        StartPosition = offset,
        EndPosition = offset + length - 1,
        BackColour = colour.ToWindowsColor(),
        MapColour = colour.ToWindowsColor(),
        ForeColour = Colors.Black
    };

    public static MemoryObjectTab CreateTab(string header,
                                            QueryResultSet table,
                                            string key,
                                            Action<ResultRow<long>?>? select = null,
                                            Action<ResultRow<long>, int>? configure = null)
        => new(header, [], select) { Table = table, ValueKey = key, Configure = configure };

    public static QueryResultSet CreateFieldTable(EngineLayout layout,
                                                  Func<ulong?, ulong, object> getPointerCell,
                                                  ulong address,
                                                  List<MemoryField> fields,
                                                  ulong?[] values,
                                                  List<Colour> colours,
                                                  Func<ulong, int, string>? getBytes = null,
                                                  Func<ulong, string?>? getFunction = null,
                                                  Func<ulong, object>? getTextCell = null,
                                                  Func<MemoryField, ulong, ulong?, object?>? getCell = null,
                                                  SchemaProvider? schema = null)
    {
        var columns = new List<ResultColumn>
        {
            new(0, "Field", typeof(string), false) { Width = FieldWidth },
            new(1, "Offset", typeof(string), false) { Width = OffsetWidth, Alignment = ResultAlignment.Right, IsOffset = true },
            new(2, "Value", typeof(string), true) { Width = ValueWidth, IsStar = true }
        };

        var rows = fields.Select((f, i) => new ResultRow<long>([new SwatchText(f.Name, colours[i]),
                                                                 $"0x{f.Offset:X}",
                                                                 getCell?.Invoke(f, address + (ulong)f.Offset, values[i])
                                                                 ?? GetValueCell(layout,
                                                                                 getPointerCell,
                                                                                 f,
                                                                                 address + (ulong)f.Offset,
                                                                                 values[i],
                                                                                 getBytes,
                                                                                 getFunction,
                                                                                 getTextCell,
                                                                                 schema)])
        {
            Id = i
        });

        return new QueryResultSet { Columns = columns, Rows = [.. rows] };
    }

    public static QueryResultSet CreateRowTable(EngineLayout layout,
                                                Func<ulong?, ulong, object> getPointerCell,
                                                LayoutObject item,
                                                List<Colour> colours,
                                                Func<ulong, int, string>? getBytes = null,
                                                Func<ulong, string?>? getFunction = null,
                                                Func<MemoryField, ulong, ulong?, object?>? getCell = null,
                                                Func<ulong, object>? getTextCell = null,
                                                SchemaProvider? schema = null)
    {
        var columns = new List<ResultColumn>
        {
            new(0, IndexHeader, typeof(string), false) { Width = IndexWidth, Alignment = ResultAlignment.Right }
        };

        columns.AddRange(item.Fields.Select((f, i) => new ResultColumn(i + 1, f.Name, typeof(string), true)
        {
            Width = f.Decoder == MemoryFieldDecoder.Operand ? null : RowFieldWidth,
            IsFitToRows = f.Decoder == MemoryFieldDecoder.Operand,
            MarkerColour = colours[i]
        }));

        var rows = item.Rows.Select((r, i) => new ResultRow<long>(
        [
            $"{i}",
            .. item.Fields.Select((f, j) => getCell?.Invoke(f, item.Address + (ulong)(i * item.Stride + f.Offset), r[j])
                                            ?? GetValueCell(layout,
                                                            getPointerCell,
                                                            f,
                                                            item.Address + (ulong)(i * item.Stride + f.Offset),
                                                            r[j],
                                                            getBytes,
                                                            getFunction,
                                                            getTextCell,
                                                            schema))
        ])
        {
            Id = i
        });

        return new QueryResultSet { Columns = columns, Rows = [.. rows] };
    }

    public static QueryResultSet InsertColumn(QueryResultSet table, int ordinal, string header, List<string> cells)
    {
        var position = Math.Clamp(ordinal, 0, table.Columns.Count);

        var columns = table.Columns.Select(c => c.Ordinal >= position ? c with { Ordinal = c.Ordinal + 1 } : c).ToList();

        columns.Insert(position, new ResultColumn(position, header, typeof(string), true)
        {
            Width = IndexWidth,
            Alignment = ResultAlignment.Right
        });

        var rows = table.Rows.Select((r, i) => new ResultRow<long>(InsertValue(r, position, i < cells.Count ? cells[i] : string.Empty))
        {
            Id = r.Id
        });

        return new QueryResultSet { Columns = columns, Rows = [.. rows], Source = table.Source };
    }

    public static object GetValueCell(EngineLayout layout,
                                      Func<ulong?, ulong, object> getPointerCell,
                                      MemoryField field,
                                      ulong? slot,
                                      ulong? value,
                                      Func<ulong, int, string>? getBytes = null,
                                      Func<ulong, string?>? getFunction = null,
                                      Func<ulong, object>? getTextCell = null,
                                      SchemaProvider? schema = null)
    {
        if (value is not { } found)
        {
            return string.Empty;
        }

        return MemoryValueText.GetValueType(field) switch
        {
            MemoryValueType.Bytes => getBytes?.Invoke(found, field.Length) ?? string.Empty,
            MemoryValueType.Bitmap => getPointerCell(slot, found),
            MemoryValueType.Structure => getPointerCell(null, found),
            MemoryValueType.Function => getFunction?.Invoke(found) ?? MemoryValueText.GetAddressText(found),
            MemoryValueType.Text when getTextCell is not null => getTextCell(found),
            MemoryValueType.Text or MemoryValueType.Pointer => getPointerCell(slot, found),
            _ => MemoryValueText.GetText(layout, field, found, schema)
        };
    }

    public static string GetStructure(List<MemoryObjectTab> tabs)
        => string.Join(";", tabs.Select(t => $"{t.Header}[{GetStructure(t.Tabs)}]"));

    public static void Update(List<MemoryObjectTab> current, List<MemoryObjectTab> next, bool isForced = false)
    {
        for (var index = 0; index < current.Count; index++)
        {
            if (isForced || current[index].ValueKey != next[index].ValueKey)
            {
                current[index].Table = next[index].Table;

                current[index].ValueKey = next[index].ValueKey;
            }

            Update(current[index].Tabs, next[index].Tabs, isForced);
        }
    }

    private static object?[] InsertValue(ResultRow<long> row, int ordinal, object value)
    {
        var values = new object?[row.FieldCount + 1];

        for (var index = 0; index < row.FieldCount; index++)
        {
            values[index < ordinal ? index : index + 1] = row[index];
        }

        values[ordinal] = value;

        return values;
    }
}
