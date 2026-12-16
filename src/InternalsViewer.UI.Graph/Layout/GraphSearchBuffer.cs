using InternalsViewer.UI.Graph.Models;

namespace InternalsViewer.UI.Graph.Layout;

public sealed class GraphSearchBuffer
{
    internal Lock Gate { get; } = new();

    internal Dictionary<int, GraphSearchState> States { get; } = [];

    internal PriorityQueue<(int State, double Cost), double> Queue { get; } = new();

    internal List<double> Columns { get; } = [];

    internal List<double> Rows { get; } = [];

    internal bool[] HorizontalBlocked { get; set; } = [];

    internal bool[] VerticalBlocked { get; set; } = [];

    internal List<GraphArea> Obstacles { get; } = [];

    internal List<GraphRouter.Port> Starts { get; } = [];

    internal List<GraphRouter.Port> Ends { get; } = [];

    internal List<GraphRouter.RoutedLine> Joins { get; } = [];

    internal List<GraphRouter.RoutedLine> Merges { get; } = [];

    internal List<GraphRouter.RoutedLine> Branches { get; } = [];

    internal List<(double X, double Y)> Terminals { get; } = [];

    internal Dictionary<int, int> EndCells { get; } = [];

    internal List<(int Column, int Row)> Points { get; } = [];

    internal List<(double X, double Y)> RoutePoints { get; } = [];

    internal List<(double X, double Y)> StraightPoints { get; } = [];

    internal List<GraphLine> CostLines { get; } = [];

    internal (int Parallel, int Across)[] RowStarts { get; set; } = [];

    internal (int Parallel, int Across)[] ColumnStarts { get; set; } = [];

    internal List<(double Low, double High)>?[] RowTracks { get; set; } = [];

    internal List<(double Low, double High)>?[] ColumnTracks { get; set; } = [];

    internal Dictionary<int, int> CellPenalties { get; } = [];

    internal List<double> MovePenalties { get; } = [];
}
