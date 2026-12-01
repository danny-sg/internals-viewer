using System.Collections.Generic;
using System.Drawing;
using InternalsViewer.Query.FullTrace.Symbols.Categories;
using InternalsViewer.Query.FullTrace.Symbols.Categories.Enums;
using Microsoft.UI.Xaml.Media;

namespace InternalsViewer.UI.App.Helpers.Trace;

public static class ObjectBadgeBrush
{
    private const double MinimumLightness = 24;

    private const double MaximumLightness = 56;

    private const double HueStep = 5;

    private static Dictionary<(ObjectStage Stage, int Index), SolidColorBrush> Brushes { get; } = [];

    public static SolidColorBrush Get(ObjectStage stage, int index, int count)
    {
        if (!Brushes.TryGetValue((stage, index), out var brush))
        {
            brush = new SolidColorBrush(GetColour(stage, index, count));

            Brushes[(stage, index)] = brush;
        }

        return brush;
    }

    public static Windows.UI.Color GetColour(ObjectStage stage, int index, int count)
    {
        var colour = ColourHelpers.FromHex(stage.GetCategoryMetadata()?.ForegroundColor)?.ToColor() ?? Color.Gray;

        return ColourHelpers.GetShade(colour, index, count, MinimumLightness, MaximumLightness, HueStep).ToWindowsColor();
    }
}
