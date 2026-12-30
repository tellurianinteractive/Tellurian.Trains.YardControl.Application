using System.Globalization;
using Tellurian.Trains.YardController.Model.Control;

namespace Tellurian.Trains.YardController.Model;

/// <summary>Adding to a station: track, points, signals and labels, each on a line of its own.</summary>
public sealed partial class StationDocument
{
    /// <summary>The order sections come in where one has to be added.</summary>
    private static readonly (string Section, string Header)[] SectionOrder =
    [
        (StationSection.Translations, "[Translations]"),
        (StationSection.Settings, "[Settings]"),
        (StationSection.Tracks, "[Tracks]"),
        (StationSection.Platforms, "[Platforms]"),
        (StationSection.Points, "[Points]"),
        (StationSection.Signals, "[Signals]"),
        (StationSection.ShuntingAreas, "[ShuntingAreas]"),
        (StationSection.Buttons, "[Buttons]"),
        (StationSection.Labels, "[Labels]"),
        (StationSection.Gaps, "[Gaps]"),
        (StationSection.OccupancySections, "[OccupancySections]"),
        (StationSection.Turntable, "[Turntable]"),
        (StationSection.Routes, "[Routes]"),
    ];

    /// <summary>The tracks as they are written, without the cost of reading the whole station.</summary>
    public TrackGraph Tracks => _tracks.Value;

    /// <summary>
    /// Whether track that runs out over the edge of the station here, at column 0 or the last one,
    /// ends inside it in the edited one. That is so where the edge has moved away from it.
    /// </summary>
    public bool LosesExitIn(StationDocument edited)
    {
        var (before, after) = (Exits, edited.Exits);
        return after.Count < before.Count
            || before.Any(exit => !after.Contains(exit) && edited.Tracks.GetNode(exit) is { Degree: 1 });
    }

    private HashSet<GridCoordinate> Exits => [.. Tracks.Nodes.Values
        .Where(node => node.Degree == 1 && (node.Coordinate.Column == 0 || node.Coordinate.Column == Tracks.MaxColumn))
        .Select(node => node.Coordinate)];

    /// <summary>
    /// Draws track from corner to corner, whichever way it is drawn. Links that are there already
    /// are passed over. A corner on other track is joined to it, if need be by writing it into the
    /// old line. Between corners a slanting track passes over whatever it meets, as on a bridge:
    /// that is what a long link means in the file.
    /// </summary>
    public StationDocument AddTrack(IReadOnlyList<GridCoordinate> corners)
    {
        var document = this;
        foreach (var corner in corners) document = document.Join(corner);

        List<string> lines = [];
        foreach (var (first, second) in corners.Zip(corners.Skip(1)))
        {
            // Left to right; straight up and down there is no such order, so it stays as drawn.
            var (from, to) = first.Column > second.Column ? (second, first) : (first, second);
            var run = TrackLine.Run(from, to);
            var added = run.Zip(run.Skip(1)).Where(link => link.First != link.Second && document.Tracks.GetLink(link.First, link.Second) is null).ToList();
            for (var start = 0; start < added.Count;)
            {
                var end = start;
                while (end + 1 < added.Count && added[end + 1].First == added[end].Second) end++;
                lines.Add($"{added[start].First}-{added[end].Second}");
                start = end + 1;
            }
        }
        return document.AddLines(StationSection.Tracks, Joined(lines));
    }

    /// <summary>Removes the link between two neighbouring coordinates, parting the line it is written in.</summary>
    public StationDocument RemoveTrack(IReadOnlyCollection<(GridCoordinate From, GridCoordinate To)> links)
    {
        var lines = _lines.Select(line => (IReadOnlyList<string>)[line]).ToList();
        foreach (var line in _content.Value.Where(line => line.Section == StationSection.Tracks))
        {
            var parts = lines[line.Number - 1];
            foreach (var (from, to) in links) parts = [.. parts.SelectMany(part => StationLineEditing.WithoutLink(part, from, to))];
            lines[line.Number - 1] = parts;
        }
        return new([.. lines.SelectMany(parts => parts)]);
    }

    public StationDocument Add(SignalDefinition signal) =>
        Join(signal.Coordinate).AddLines(StationSection.Signals, [UnifiedStationWriter.FormatSignal(signal, null)]);

    /// <summary>Adds a point, or the two halves of a crossover, which name each other's switch point.</summary>
    public StationDocument Add(IReadOnlyList<PointDefinition> halves) =>
        AddLines(StationSection.Points, [UnifiedStationWriter.FormatPoints(halves)]);

    public StationDocument Add(LabelDefinition label) =>
        AddLines(StationSection.Labels, [UnifiedStationWriter.FormatLabel(label)]);

    /// <summary>
    /// Makes a coordinate that a long link passes a coordinate of its own, by writing it into the
    /// line. The track is drawn the same, but something can now stand or branch off there.
    /// </summary>
    private StationDocument Join(GridCoordinate coordinate)
    {
        if (Tracks.GetNode(coordinate) is not null || Tracks.FindLinkContaining(coordinate) is not { } link) return this;
        var (from, to) = (link.FromNode.Coordinate, link.ToNode.Coordinate);
        return Map((section, line) => section == StationSection.Tracks ? StationLineEditing.WithStopBetween(line, from, to, coordinate) : line)
            .Join(coordinate);
    }

    /// <summary>
    /// Adds lines after the last one of their section. A station without the section gets it, in
    /// the place it usually has.
    /// </summary>
    private StationDocument AddLines(string section, IReadOnlyList<string> added)
    {
        if (added.Count == 0) return this;
        var ending = _lines.Count > 1 && _lines[0].EndsWith('\r') ? "\r" : "";
        var lines = _lines.ToList();
        var headers = lines.Select((line, index) => (Section: SectionOf(line), Index: index)).Where(header => header.Section is not null).ToList();

        var own = headers.FindLastIndex(header => header.Section == section);
        if (own >= 0)
        {
            var end = own + 1 < headers.Count ? headers[own + 1].Index : lines.Count;
            while (end > headers[own].Index + 1 && string.IsNullOrWhiteSpace(lines[end - 1])) end--;
            // Without this, a last line that has no line ending would run together with the new one.
            if (end == lines.Count) lines[end - 1] = $"{lines[end - 1].TrimEnd('\r')}{ending}";
            var isLast = end == lines.Count;
            lines.InsertRange(end, added.Select((line, i) => isLast && i == added.Count - 1 ? line : $"{line}{ending}"));
            return new(lines);
        }

        var place = Array.FindIndex(SectionOrder, known => known.Section == section);
        var next = headers.Where(header => Array.FindIndex(SectionOrder, known => known.Section == header.Section) > place).Select(header => (int?)header.Index).FirstOrDefault();
        IEnumerable<string> block = [$"{SectionOrder[place].Header}{ending}", .. added.Select(line => $"{line}{ending}")];
        if (next is { } index)
        {
            lines.InsertRange(index, [.. block, ending]);
            return new(lines);
        }

        while (lines.Count > 0 && string.IsNullOrWhiteSpace(lines[^1])) lines.RemoveAt(lines.Count - 1);
        if (lines.Count > 0) lines[^1] = $"{lines[^1].TrimEnd('\r')}{ending}";
        return new([.. lines, ending, .. block, ""]);

        static string? SectionOf(string line) =>
            line.Trim() is ['[', .. var name, ']'] && name.All(char.IsLetterOrDigit) ? name.ToUpperInvariant() : null;
    }

    /// <summary>Joins lines where one begins at the coordinate the one before it ends at.</summary>
    private static List<string> Joined(IReadOnlyList<string> lines)
    {
        List<string> joined = [];
        foreach (var line in lines)
        {
            var start = line[..line.IndexOf('-', StringComparison.Ordinal)];
            if (joined.Count > 0 && joined[^1].EndsWith($"-{start}", StringComparison.Ordinal)) joined[^1] += line[start.Length..];
            else joined.Add(line);
        }
        return joined;
    }
}
