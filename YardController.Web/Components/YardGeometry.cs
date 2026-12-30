using System.Globalization;
using Tellurian.Trains.YardController.Model;

namespace YardController.Web.Components;

/// <summary>
/// Where the things of a yard are in the diagram, in the units of its view box. Shared by the view
/// the yard is worked from and the one it is designed in, so that they draw it alike.
/// </summary>
/// <param name="SpareColumns">Empty columns after the last one, to draw in.</param>
/// <param name="SpareRows">Empty rows below the last one, to draw in.</param>
public readonly record struct YardGeometry(YardTopology Topology, int CellSize, int TrackThickness, bool IsInverted = false, int SpareColumns = 0, int SpareRows = 0)
{
    public const int PointLabelFontSize = 12;

    // How tall a digit stands in proportion to its font size.
    private const double DigitHeight = 0.72;

    private const double PlatformGap = 4;

    public int LastColumn => Topology.MaxColumn + SpareColumns;
    public int LastRow => Topology.MaxRow + SpareRows;
    public int Width => LastColumn * CellSize;
    public int Height => (LastRow + 1) * CellSize;

    // A platform is drawn 150% of the track width, and stands off the rails by a gap so the eye
    // reads two objects rather than one thick line — mind the gap.
    public double PlatformWidth => TrackThickness * 1.5;
    private double PlatformDistance => TrackThickness / 2.0 + PlatformGap + PlatformWidth / 2.0;

    public static string F(double value) => value.ToString("F2", CultureInfo.InvariantCulture);

    public (int x, int y) ToPixel(GridCoordinate coord)
        => IsInverted
            ? ((Topology.MaxColumn - coord.Column) * CellSize, (Topology.MaxRow - coord.Row + 1) * CellSize)
            : (coord.Column * CellSize, coord.Row * CellSize);

    /// <summary>
    /// The angle in degrees of the track leading up to a coordinate, measured in the rendered
    /// frame from the coordinate toward its one neighbour, so that a buffer stop on a gradient
    /// turns with the track it closes. Only a track end has a single neighbour to turn to.
    /// </summary>
    public double TrackAngleAt(SignalDefinition definition)
    {
        if (!definition.Type.IsBufferStop) return SignalSlopeAt(definition);
        var link = Topology.Graph.GetLinksAt(definition.Coordinate).FirstOrDefault();
        if (link is null) return 0;

        var neighbour = link.FromNode.Coordinate == definition.Coordinate
            ? link.ToNode.Coordinate
            : link.FromNode.Coordinate;
        var (nodeX, nodeY) = ToPixel(definition.Coordinate);
        var (neighbourX, neighbourY) = ToPixel(neighbour);
        return Math.Atan2(neighbourY - nodeY, neighbourX - nodeX) * 180.0 / Math.PI;
    }

    /// <summary>
    /// The slope in degrees (-90 to 90, measured in the rendered frame) of the track a signal
    /// stands on, so a signal on a diagonal turns with it. Nothing is declared for it: the track
    /// on the approach side — lower column for a signal driving right, higher for one driving
    /// left — says which way the rails run, and only where nothing approaches (a signal at the
    /// layout edge) is the track leaving it asked. Level track on that side wins, so a signal
    /// standing where a level run meets a diagonal stays level.
    /// </summary>
    private double SignalSlopeAt(SignalDefinition definition)
    {
        var coordinate = definition.Coordinate;
        var neighbours = Topology.Graph.GetLinksAt(coordinate)
            .Select(link => link.FromNode.Coordinate == coordinate ? link.ToNode.Coordinate : link.FromNode.Coordinate)
            .ToList();
        var approach = neighbours
            .Where(n => definition.DrivesRight ? n.Column < coordinate.Column : n.Column > coordinate.Column)
            .ToList();
        var candidates = approach.Count > 0 ? approach : neighbours;

        var (x, y) = ToPixel(coordinate);
        var slopes = new List<double>();
        foreach (var neighbour in candidates)
        {
            var (neighbourX, neighbourY) = ToPixel(neighbour);
            var dx = neighbourX - x;
            var dy = neighbourY - y;
            if (Math.Abs(dx) < 0.5) continue;
            if (dx < 0) { dx = -dx; dy = -dy; }
            slopes.Add(Math.Atan2(dy, dx) * 180.0 / Math.PI);
        }
        if (slopes.Count == 0 || slopes.Any(s => Math.Abs(s) < 0.5)) return 0;
        return slopes[0];
    }

    /// <summary>
    /// The centre of a point's number. The geometry is <see cref="PointLabelPlacement"/>'s; this
    /// only finds the tracks around the point as they are drawn.
    /// </summary>
    public (double X, double Y) PointLabelCentre(PointDefinition point, GridCoordinate straightEnd, GridCoordinate divergingEnd)
    {
        var geometry = this;
        return PointLabelPlacement.Centre(
            ToPixel(point.SwitchPoint), ToPixel(straightEnd), ToPixel(divergingEnd),
            Topology.Graph.GetLinksAt(point.SwitchPoint)
                .Select(link => geometry.ToPixel(OtherEnd(link, point.SwitchPoint)))
                .Select(end => ((double)end.x, (double)end.y)),
            EstimatedTextWidth(point.Label, PointLabelFontSize), PointLabelFontSize * DigitHeight, TrackThickness);
    }

    /// <summary>
    /// The centre line of a platform, ready for a <c>polyline</c>. The geometry is
    /// <see cref="PlatformLine"/>'s; this only finds the track as it is drawn.
    /// </summary>
    public string? PlatformPoints(PlatformDefinition platform) =>
        PointsAttribute(PlatformLine.Beside(
            [.. platform.Coordinates.Select(ToPixel).Select(p => ((double)p.x, (double)p.y))],
            platform.Side, IsInverted, PlatformDistance));

    /// <summary>
    /// The width a run of text takes at a given font size. The diagram is built server-side, so
    /// nothing can measure the glyphs; these are the average advance widths of the sans-serif
    /// faces a browser picks, which is close enough for a patch that only has to clear the text.
    /// </summary>
    public static double EstimatedTextWidth(string text, double fontSize)
    {
        var widths = 0.0;
        foreach (var c in text)
        {
            widths += c switch
            {
                'i' or 'j' or 'l' or 'I' or 't' or 'f' or 'r' or ' ' or '.' or ',' or ':' or ';' or '\'' => 0.30,
                'm' or 'w' or 'M' or 'W' => 0.85,
                >= 'A' and <= 'Z' => 0.68,
                _ => 0.55
            };
        }
        return widths * fontSize;
    }

    public static string? PointsAttribute((double X, double Y)[]? corners) =>
        corners is null ? null : string.Join(' ', corners.Select(corner => $"{F(corner.X)},{F(corner.Y)}"));

    /// <summary>The end of the link that is not the coordinate given.</summary>
    public static GridCoordinate OtherEnd(TrackLink link, GridCoordinate coordinate) =>
        link.FromNode.Coordinate == coordinate ? link.ToNode.Coordinate : link.FromNode.Coordinate;
}
