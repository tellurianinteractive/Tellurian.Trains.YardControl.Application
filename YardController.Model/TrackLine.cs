using System.Text.RegularExpressions;

namespace Tellurian.Trains.YardController.Model;

/// <summary>
/// One line of [Tracks]: the coordinates as they are written, and the links they stand for.
/// </summary>
internal sealed partial record TrackLine(string Text, IReadOnlyList<TrackLine.Stop> Stops)
{
    /// <summary>A written coordinate.</summary>
    /// <param name="Start">Where in the line it is written.</param>
    /// <param name="Length">Its length there, the <c>!</c> included.</param>
    /// <param name="ParenthesisGroup">Which parenthesised run it is in, or 0 outside any.</param>
    internal sealed record Stop(GridCoordinate Coordinate, bool IsForced, int Start, int Length, int ParenthesisGroup);

    [GeneratedRegex(@"(\d+\.\d+)(!)?")]
    private static partial Regex StopPattern();

    public static TrackLine Parse(string text) => new(text,
        [.. StopPattern().Matches(text).Select(match => new Stop(
            GridCoordinate.Parse(match.Groups[1].Value), match.Groups[2].Success, match.Index, match.Length, ParenthesisGroupAt(text, match.Index)))]);

    /// <summary>
    /// The links in the order they are written. Along a row the coordinates in between are filled
    /// in. A link is uncontrolled when both its ends are inside the same pair of parentheses.
    /// </summary>
    public IEnumerable<(GridCoordinate From, GridCoordinate To, bool IsUncontrolled)> Links =>
        Stops.Zip(Stops.Skip(1)).SelectMany(pair =>
        {
            var isUncontrolled = pair.First.ParenthesisGroup > 0 && pair.First.ParenthesisGroup == pair.Second.ParenthesisGroup;
            var run = Run(pair.First.Coordinate, pair.Second.Coordinate);
            return run.Zip(run.Skip(1), (from, to) => (from, to, isUncontrolled));
        });

    /// <summary>Every coordinate from one to the other: all of them along a row, otherwise just the two.</summary>
    public static IReadOnlyList<GridCoordinate> Run(GridCoordinate from, GridCoordinate to)
    {
        if (from.Row != to.Row) return [from, to];
        var step = from.Column <= to.Column ? 1 : -1;
        return [.. Enumerable.Range(0, Math.Abs(to.Column - from.Column) + 1).Select(i => new GridCoordinate(from.Row, from.Column + i * step))];
    }

    private static int ParenthesisGroupAt(string line, int index)
    {
        var group = 0;
        var isOpen = false;
        foreach (var character in line.AsSpan(0, index))
        {
            if (character == '(') { group++; isOpen = true; }
            else if (character == ')') isOpen = false;
        }
        return isOpen ? group : 0;
    }
}
