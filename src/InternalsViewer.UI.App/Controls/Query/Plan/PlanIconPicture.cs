using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using SkiaSharp;

namespace InternalsViewer.UI.App.Controls.Query.Plan;

internal static partial class PlanIconPicture
{
    private const string None = "none";

    private const string PartAttribute = "data-part";

    private static readonly Dictionary<string, SKColor> NamedColours = new(StringComparer.OrdinalIgnoreCase)
    {
        ["white"] = SKColors.White,
        ["black"] = SKColors.Black
    };

    public static SKPicture? Load(string path, string? part = null)
    {
        try
        {
            if (XDocument.Load(path).Root is not { } root)
            {
                return null;
            }

            var box = GetViewBox(root);

            var bounds = new List<SKRect>();

            using var recorder = new SKPictureRecorder();

            var canvas = recorder.BeginRecording(new SKRect(0, 0, box.Width, box.Height));

            canvas.Translate(-box.Left, -box.Top);

            var style = new Style(SKColors.Black, null, 1, SKStrokeJoin.Miter, SKStrokeCap.Butt, null, 1);

            Draw(canvas, root, style, bounds, part, part is null);

            var full = recorder.EndRecording();

            if (bounds.Count == 0)
            {
                return full;
            }

            using (full)
            {
                var content = bounds.Aggregate(SKRect.Union);

                content.Intersect(new SKRect(0, 0, box.Width, box.Height));

                using var cropper = new SKPictureRecorder();

                cropper.BeginRecording(content).DrawPicture(full);

                return cropper.EndRecording();
            }
        }
        catch (Exception ex) when (ex is IOException or XmlException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static SKRect GetViewBox(XElement root)
    {
        var values = GetNumbers((string?)root.Attribute("viewBox"));

        return values.Length == 4
            ? SKRect.Create(values[0], values[1], values[2], values[3])
            : SKRect.Create(0, 0, GetNumber(root, "width", 32), GetNumber(root, "height", 32));
    }

    private static void Draw(SKCanvas canvas, XElement element, Style style, List<SKRect> bounds, string? part, bool isShown)
    {
        foreach (var child in element.Elements())
        {
            if ((string?)child.Attribute("display") == None)
            {
                continue;
            }

            var isChildShown = isShown || (string?)child.Attribute(PartAttribute) == part;

            var childStyle = GetStyle(child, style);

            canvas.Save();

            ApplyTransform(canvas, (string?)child.Attribute("transform"));

            if (child.Name.LocalName == "g")
            {
                Draw(canvas, child, childStyle, bounds, part, isChildShown);
            }
            else if (isChildShown && GetPath(child) is { } path)
            {
                using (path)
                {
                    var isFilled = child.Name.LocalName != "line";

                    if (isFilled && childStyle.Fill is not null || childStyle.Stroke is not null)
                    {
                        var drawn = canvas.TotalMatrix.MapRect(path.Bounds);

                        var half = childStyle.Stroke is null ? 0 : childStyle.StrokeWidth / 2;

                        drawn.Inflate(half, half);

                        bounds.Add(drawn);
                    }

                    DrawShape(canvas, path, childStyle, isFilled);
                }
            }

            canvas.Restore();
        }
    }

    private static SKPath? GetPath(XElement element)
    {
        switch (element.Name.LocalName)
        {
            case "path":
                return (string?)element.Attribute("d") is { } data ? SKPath.ParseSvgPathData(data) : null;

            case "rect":
            {
                var rect = SKRect.Create(GetNumber(element, "x"),
                                         GetNumber(element, "y"),
                                         GetNumber(element, "width"),
                                         GetNumber(element, "height"));

                using var builder = new SKPathBuilder();

                builder.AddRoundRect(rect, GetNumber(element, "rx"), GetNumber(element, "ry", GetNumber(element, "rx")));

                return builder.Detach();
            }

            case "circle":
            {
                using var builder = new SKPathBuilder();

                builder.AddCircle(GetNumber(element, "cx"), GetNumber(element, "cy"), GetNumber(element, "r"));

                return builder.Detach();
            }

            case "line":
            {
                using var builder = new SKPathBuilder();

                builder.MoveTo(GetNumber(element, "x1"), GetNumber(element, "y1"));

                builder.LineTo(GetNumber(element, "x2"), GetNumber(element, "y2"));

                return builder.Detach();
            }

            case "polygon" or "polyline":
            {
                var values = GetNumbers((string?)element.Attribute("points"));

                var points = Enumerable.Range(0, values.Length / 2).Select(i => new SKPoint(values[i * 2], values[i * 2 + 1])).ToArray();

                using var builder = new SKPathBuilder();

                builder.AddPoly(points, element.Name.LocalName == "polygon");

                return builder.Detach();
            }

            default:
                return null;
        }
    }

    private static void DrawShape(SKCanvas canvas, SKPath path, Style style, bool isFilled)
    {
        if (isFilled && style.Fill is { } fill)
        {
            using var paint = new SKPaint { Color = Fade(fill, style.Opacity), IsAntialias = true, Style = SKPaintStyle.Fill };

            canvas.DrawPath(path, paint);
        }

        if (style.Stroke is { } stroke)
        {
            using var dashes = style.Dashes is { Length: > 0 } intervals ? SKPathEffect.CreateDash(intervals, 0) : null;

            using var paint = new SKPaint
            {
                Color = Fade(stroke, style.Opacity),
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = style.StrokeWidth,
                StrokeJoin = style.Join,
                StrokeCap = style.Cap,
                PathEffect = dashes
            };

            canvas.DrawPath(path, paint);
        }
    }

    private static Style GetStyle(XElement element, Style parent)
    {
        var attributes = element.Attributes().ToDictionary(a => a.Name.LocalName, a => a.Value);

        foreach (var declaration in (attributes.GetValueOrDefault("style") ?? string.Empty).Split(';'))
        {
            if (declaration.Split(':', 2) is [var name, var text])
            {
                attributes[name.Trim()] = text.Trim();
            }
        }

        var style = parent;

        if (attributes.TryGetValue("fill", out var fill))
        {
            style = style with { Fill = GetColour(fill) };
        }

        if (attributes.TryGetValue("stroke", out var stroke))
        {
            style = style with { Stroke = GetColour(stroke) };
        }

        if (attributes.TryGetValue("stroke-width", out var width) && TryParse(width, out var strokeWidth))
        {
            style = style with { StrokeWidth = strokeWidth };
        }

        if (attributes.TryGetValue("stroke-linejoin", out var join))
        {
            style = style with { Join = join == "round" ? SKStrokeJoin.Round : join == "bevel" ? SKStrokeJoin.Bevel : SKStrokeJoin.Miter };
        }

        if (attributes.TryGetValue("stroke-linecap", out var cap))
        {
            style = style with { Cap = cap == "round" ? SKStrokeCap.Round : cap == "square" ? SKStrokeCap.Square : SKStrokeCap.Butt };
        }

        if (attributes.TryGetValue("stroke-dasharray", out var dashes))
        {
            style = style with { Dashes = dashes == None ? null : GetNumbers(dashes) };
        }

        if (attributes.TryGetValue("opacity", out var opacity) && TryParse(opacity, out var value))
        {
            style = style with { Opacity = parent.Opacity * value };
        }

        return style;
    }

    private static SKColor? GetColour(string text)
        => text == None
            ? null
            : NamedColours.TryGetValue(text, out var named)
                ? named
                : SKColor.TryParse(text, out var colour) ? colour : SKColors.Black;

    private static SKColor Fade(SKColor colour, float opacity) => colour.WithAlpha((byte)Math.Round(colour.Alpha * opacity));

    private static void ApplyTransform(SKCanvas canvas, string? transform)
    {
        if (string.IsNullOrEmpty(transform))
        {
            return;
        }

        foreach (Match match in TransformPattern().Matches(transform))
        {
            var values = GetNumbers(match.Groups[2].Value);

            switch (match.Groups[1].Value)
            {
                case "translate" when values.Length > 0:
                    canvas.Translate(values[0], values.Length > 1 ? values[1] : 0);
                    break;

                case "rotate" when values.Length == 3:
                    canvas.RotateDegrees(values[0], values[1], values[2]);
                    break;

                case "rotate" when values.Length > 0:
                    canvas.RotateDegrees(values[0]);
                    break;

                case "scale" when values.Length > 0:
                    canvas.Scale(values[0], values.Length > 1 ? values[1] : values[0]);
                    break;

                case "matrix" when values.Length == 6:
                    var matrix = new SKMatrix(values[0], values[2], values[4], values[1], values[3], values[5], 0, 0, 1);
                    canvas.SetMatrix(canvas.TotalMatrix.PreConcat(matrix));
                    break;
            }
        }
    }

    private static float GetNumber(XElement element, string name, float fallback = 0)
        => (string?)element.Attribute(name) is { } text && TryParse(text, out var value) ? value : fallback;

    private static float[] GetNumbers(string? text)
        => string.IsNullOrWhiteSpace(text)
            ? []
            : [.. text.Split([' ', ',', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                      .Select(t => TryParse(t, out var value) ? value : 0)];

    private static bool TryParse(string text, out float value)
        => float.TryParse(text.Trim().TrimEnd('p', 'x'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    [GeneratedRegex(@"(translate|rotate|scale|matrix)\s*\(([^)]*)\)")]
    private static partial Regex TransformPattern();

    private readonly record struct Style(SKColor? Fill,
                                         SKColor? Stroke,
                                         float StrokeWidth,
                                         SKStrokeJoin Join,
                                         SKStrokeCap Cap,
                                         float[]? Dashes,
                                         float Opacity);
}
