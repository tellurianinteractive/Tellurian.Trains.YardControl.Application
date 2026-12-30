using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Tellurian.Trains.YardController.Model;

/// <summary>
/// Changes to the text of one line. Each takes the line as written and leaves whatever it does not
/// concern exactly as it was. The section decides what a line's numbers mean: <c>21.31</c> is a
/// coordinate among the signals but two signals among the routes.
/// </summary>
internal static partial class StationLineEditing
{
    [GeneratedRegex(@"\[[^\]]*\]|(\d+\.\d+)")]
    private static partial Regex CoordinateOutsideBracketsPattern();

    [GeneratedRegex(@"(?<=\([<>]?)\d+(?=[A-Za-z]*[<>]?\))")]
    private static partial Regex PointLabelPattern();

    [GeneratedRegex(@"^\s*\d+")]
    private static partial Regex HiddenPointNumberPattern();

    [GeneratedRegex(@"(?<=[(|,]\s*)\d+(?=[+-])")]
    private static partial Regex CrossingPointPattern();

    [GeneratedRegex(@"(?<=[:,]\s*)\d+(?=[+-])")]
    private static partial Regex CoupledPointPattern();

    [GeneratedRegex(@"\d+")]
    private static partial Regex NumberPattern();

    [GeneratedRegex(@"(?<=^\s*\d+\.\d+:<?)[A-Za-z]?\d+")]
    private static partial Regex SignalNamePattern();

    [GeneratedRegex(@"\s&")]
    private static partial Regex CouplingStartPattern();

    public static bool HasCoordinates(string section) => section is
        StationSection.Tracks or StationSection.Platforms or StationSection.Points or StationSection.Signals or
        StationSection.Labels or StationSection.Gaps or StationSection.OccupancySections;

    public static IEnumerable<GridCoordinate> Coordinates(string section, string line)
    {
        if (!HasCoordinates(section)) return [];
        var (declaration, _) = SplitAtAddress(section, line);
        return CoordinateOutsideBracketsPattern().Matches(declaration)
            .Where(match => match.Groups[1].Success)
            .Select(match => GridCoordinate.Parse(match.Value));
    }

    public static string MapCoordinates(string section, string line, Func<GridCoordinate, GridCoordinate> map)
    {
        if (!HasCoordinates(section)) return line;
        var (declaration, address) = SplitAtAddress(section, line);
        return CoordinateOutsideBracketsPattern().Replace(declaration, match =>
        {
            if (!match.Groups[1].Success) return match.Value;
            var coordinate = GridCoordinate.Parse(match.Value);
            var mapped = map(coordinate);
            return mapped == coordinate ? match.Value : mapped.ToString();
        }) + address;
    }

    /// <summary>
    /// Moves one coordinate of a track line. Where the line runs along a row without spelling the
    /// coordinate or its neighbours out, they are written in, so the rest of the row stays put.
    /// </summary>
    public static string MoveTrackCoordinate(string line, GridCoordinate from, GridCoordinate to)
    {
        var stops = TrackLine.Parse(line).Stops;
        var text = new StringBuilder();
        var position = 0;
        TrackLine.Stop? previous = null;

        foreach (var stop in stops)
        {
            var separator = line[position..stop.Start];
            if (previous is not null)
            {
                var run = TrackLine.Run(previous.Coordinate, stop.Coordinate).ToList();
                var moved = run.IndexOf(from);
                var writtenIn = moved < 0 ? [] : Enumerable.Range(moved - 1, 3)
                    .Where(i => i > 0 && i < run.Count - 1)
                    .Select(i => run[i] == from ? to : run[i])
                    .ToList();
                if (writtenIn.Count > 0)
                {
                    var dash = Math.Max(separator.IndexOf('-', StringComparison.Ordinal), 0);
                    separator = $"{separator[..dash]}-{string.Join('-', writtenIn)}{separator[dash..]}";
                }
            }
            text.Append(separator);
            text.Append(stop.Coordinate == from ? $"{to}{(stop.IsForced ? "!" : "")}" : line.Substring(stop.Start, stop.Length));
            position = stop.Start + stop.Length;
            previous = stop;
        }
        return text.Append(line[position..]).ToString();
    }

    /// <summary>
    /// Maps the coordinates of a track line, dropping one that comes to coincide with the one
    /// before it. Null when no track is left of the line.
    /// </summary>
    public static string? MapTrackCoordinates(string line, Func<GridCoordinate, GridCoordinate> map)
    {
        var stops = TrackLine.Parse(line).Stops;
        var text = new StringBuilder();
        var position = 0;
        TrackLine.Stop? previous = null;

        foreach (var stop in stops)
        {
            var separator = line[position..stop.Start];
            position = stop.Start + stop.Length;
            var mapped = map(stop.Coordinate);
            var coincides = previous is not null
                && previous.Coordinate != stop.Coordinate
                && map(previous.Coordinate) == mapped;
            previous = stop;
            if (coincides && separator == "-" && !stop.IsForced) continue;

            text.Append(separator);
            text.Append(mapped == stop.Coordinate ? line.Substring(stop.Start, stop.Length) : $"{mapped}{(stop.IsForced ? "!" : "")}");
        }
        text.Append(line[position..]);

        return stops.Select(stop => map(stop.Coordinate)).Distinct().Count() < 2 && stops.Count > 1 ? null : text.ToString();
    }

    /// <summary>Writes a coordinate in between two neighbours, wherever the line runs straight from one to the other.</summary>
    public static string WithStopBetween(string line, GridCoordinate from, GridCoordinate to, GridCoordinate between)
    {
        var stops = TrackLine.Parse(line).Stops;
        for (var i = stops.Count - 1; i > 0; i--)
        {
            if (!IsLink(stops[i - 1].Coordinate, stops[i].Coordinate, from, to)) continue;
            var dash = DashBetween(line, stops[i - 1], stops[i]);
            line = $"{line[..dash]}-{between}{line[dash..]}";
        }
        return line;
    }

    /// <summary>
    /// Takes a link out of a track line, which leaves the track before it and the track after it,
    /// or only one of them, or nothing. Track in parentheses stays in parentheses.
    /// </summary>
    public static IReadOnlyList<string> WithoutLink(string line, GridCoordinate from, GridCoordinate to)
    {
        var stops = TrackLine.Parse(line).Stops;
        for (var i = 1; i < stops.Count; i++)
        {
            var (first, second) = (stops[i - 1], stops[i]);
            var run = TrackLine.Run(first.Coordinate, second.Coordinate);
            var at = run.Zip(run.Skip(1)).ToList().FindIndex(link => IsLink(link.First, link.Second, from, to));
            if (at < 0) continue;

            var isInParentheses = first.ParenthesisGroup > 0 && first.ParenthesisGroup == second.ParenthesisGroup;
            var dash = DashBetween(line, first, second);
            var ending = line.EndsWith('\r') ? "\r" : "";
            var before = $"{line[..dash]}{(at > 0 ? $"-{run[at]}" : "")}{(isInParentheses ? ")" : "")}{ending}";
            var after = $"{(isInParentheses ? "(" : "")}{(at + 1 < run.Count - 1 ? $"{run[at + 1]}-" : "")}{line[(dash + 1)..]}";
            // The part after may hold the link once more, where the line runs over it twice.
            return [.. WithTrack(before), .. WithTrack(after).SelectMany(part => WithoutLink(part, from, to))];
        }
        return [line];

        static IEnumerable<string> WithTrack(string part) => TrackLine.Parse(part).Links.Any() ? [part] : [];
    }

    private static bool IsLink(GridCoordinate first, GridCoordinate second, GridCoordinate from, GridCoordinate to) =>
        (first == from && second == to) || (first == to && second == from);

    private static int DashBetween(string line, TrackLine.Stop first, TrackLine.Stop second) =>
        line.IndexOf('-', first.Start + first.Length, second.Start - first.Start - first.Length);

    /// <summary>The numbers of the points a line declares.</summary>
    public static IEnumerable<int> DeclaredPoints(string section, string line)
    {
        var (declaration, _) = SplitAtAddress(section, line);
        return (section switch
        {
            StationSection.Points when !IsCrossing(declaration) => PointLabelPattern().Matches(declaration),
            StationSection.HiddenPoints => HiddenPointNumberPattern().Matches(declaration),
            _ => Enumerable.Empty<Match>()
        }).Select(match => ToNumber(match.Value));
    }

    public static string RenumberDeclaredPoint(string section, string line, int from, int to)
    {
        var (declaration, address) = SplitAtAddress(section, line);
        return section switch
        {
            StationSection.Points when !IsCrossing(declaration) => Renumber(PointLabelPattern(), declaration, from, to) + address,
            StationSection.HiddenPoints => Renumber(HiddenPointNumberPattern(), declaration, from, to) + address,
            _ => line
        };
    }

    /// <summary>
    /// Renumbers a point where a line refers to it: as coupled to another, as governing or
    /// guarding a crossing, in a shunting area, or in a route.
    /// </summary>
    public static string RenumberPointReference(string section, string line, int from, int to)
    {
        var (declaration, address) = SplitAtAddress(section, line);
        switch (section)
        {
            case StationSection.Points when IsCrossing(declaration):
                return Renumber(CrossingPointPattern(), declaration, from, to) + address;

            case StationSection.Points or StationSection.HiddenPoints:
                var (addresses, coupled) = SplitAtCoupling(address);
                return declaration + addresses + Renumber(CoupledPointPattern(), coupled, from, to);

            case StationSection.ShuntingAreas:
                var parts = line.Split(':', 3);
                return parts.Length < 3 ? line : $"{parts[0]}:{parts[1]}:{Renumber(NumberPattern(), parts[2], from, to)}";

            case StationSection.Routes:
                var (signals, payload) = SplitRoute(declaration);
                return IsComposite(payload) ? line : signals + Renumber(NumberPattern(), payload, from, to) + address;

            default:
                return line;
        }
    }

    public static string? DeclaredSignal(string section, string line) =>
        section == StationSection.Signals && SignalNamePattern().Match(line) is { Success: true } match ? match.Value : null;

    public static string RenameDeclaredSignal(string section, string line, string from, string to) =>
        section == StationSection.Signals ? Rename(SignalNamePattern(), line, from, to) : line;

    public static string RenameSignalReference(string section, string line, string from, string to)
    {
        if (section != StationSection.Routes) return line;
        var (declaration, address) = SplitAtAddress(section, line);
        var (signals, payload) = SplitRoute(declaration);
        return Rename(NumberPattern(), signals, from, to)
            + (IsComposite(payload) ? Rename(NumberPattern(), payload, from, to) : payload)
            + address;
    }

    /// <summary>
    /// Divides a line where its address begins, the <c>@</c> going with the address. In a section
    /// without addresses an <c>@</c> is a character like any other.
    /// </summary>
    public static (string Declaration, string Address) SplitAtAddress(string section, string line)
    {
        var at = section is StationSection.Labels or StationSection.ShuntingAreas ? -1 : line.IndexOf('@', StringComparison.Ordinal);
        return at < 0 ? (line, "") : (line[..at], line[at..]);
    }

    /// <summary>Divides an address where the coupled points begin, their leading whitespace going with them.</summary>
    public static (string Addresses, string Coupled) SplitAtCoupling(string address)
    {
        if (CouplingStartPattern().Match(address) is not { Success: true } match) return (address, "");
        var end = address[..match.Index].TrimEnd().Length;
        return (address[..end], address[end..]);
    }

    /// <summary>Whether a line of a route chains shorter routes together: <c>21-35:21.31.35</c>.</summary>
    public static bool IsCompositeRoute(string line) => IsComposite(SplitRoute(SplitAtAddress(StationSection.Routes, line).Declaration).Payload);

    /// <summary>What a route is made up of, as written: its points, or the signals of a chain.</summary>
    public static string RouteContent(string line) => SplitRoute(SplitAtAddress(StationSection.Routes, line).Declaration).Payload.TrimStart(':').Trim();

    public static string WithRouteContent(string line, string content)
    {
        var (declaration, address) = SplitAtAddress(StationSection.Routes, line);
        var signals = SplitRoute(declaration).Signals.Trim();
        var gap = address.Length > 0 ? "  " : "";
        return $"{signals}{(content.Length > 0 ? ":" : "")}{content}{gap}{address}";
    }

    /// <summary>Whether a line chains the route between two signals together with others.</summary>
    public static bool IsChainOver(string line, int fromSignal, int toSignal)
    {
        if (!IsCompositeRoute(line)) return false;
        var signals = RouteContent(line).Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(ToNumber).ToList();
        return signals.Zip(signals.Skip(1)).Contains((fromSignal, toSignal));
    }

    private static (string Signals, string Payload) SplitRoute(string declaration)
    {
        var colon = declaration.IndexOf(':', StringComparison.Ordinal);
        return colon < 0 ? (declaration, "") : (declaration[..colon], declaration[colon..]);
    }

    private static bool IsCrossing(string declaration) => declaration.Contains('|', StringComparison.Ordinal);

    private static bool IsComposite(string payload) => payload.Contains('.', StringComparison.Ordinal);

    private static string Renumber(Regex pattern, string text, int from, int to) =>
        pattern.Replace(text, match => ToNumber(match.Value) == from ? to.ToString(CultureInfo.InvariantCulture) : match.Value);

    private static string Rename(Regex pattern, string text, string from, string to) =>
        pattern.Replace(text, match => match.Value == from ? to : match.Value);

    private static int ToNumber(string digits) =>
        int.TryParse(digits, NumberStyles.AllowLeadingWhite, CultureInfo.InvariantCulture, out var number) ? number : 0;
}
