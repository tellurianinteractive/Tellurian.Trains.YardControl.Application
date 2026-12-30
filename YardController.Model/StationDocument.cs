using System.Globalization;
using System.Text.RegularExpressions;
using Tellurian.Trains.YardController.Model.Control;

namespace Tellurian.Trains.YardController.Model;

/// <summary>
/// The text of a station file, edited line by line: an edit changes the lines it concerns and
/// leaves every other as it was written, comments, blank lines and order included. The text is
/// all there is; what it means is always read from it by <see cref="UnifiedStationParser"/>.
/// <para>
/// Immutable: an edit gives a new document. An edit that may be impossible has a method that says
/// so beforehand, and throws if it is made all the same.
/// </para>
/// </summary>
public sealed partial class StationDocument
{
    private const int UnusedNumber = 0;

    private readonly IReadOnlyList<string> _lines;
    private readonly Lazy<StationReading> _reading;
    private readonly Lazy<IReadOnlyList<StationLine>> _content;
    private readonly Lazy<TrackGraph> _tracks;

    [GeneratedRegex(@"^[A-Za-z]?\d+$")]
    private static partial Regex SignalNumberPattern();

    public StationDocument(string text) : this(text.Split('\n')) { }

    private StationDocument(IReadOnlyList<string> lines)
    {
        _lines = lines;
        _reading = new(() => new UnifiedStationParser().Read(Text));
        _content = new(() => [.. StationLine.ReadAll(_lines)]);
        _tracks = new(BuildTracks);
    }

    /// <summary>The whole file, character by character as it was given except where edited.</summary>
    public string Text => string.Join('\n', _lines);

    public int LineCount => _lines.Count;

    /// <summary>The station the text describes. Read on first use, since it is the costly part.</summary>
    public StationReading Reading => _reading.Value;

    /// <summary>A line as written, counted from 1.</summary>
    public string LineAt(int lineNumber) => _lines[lineNumber - 1].TrimEnd('\r');

    /// <summary>
    /// Replaces the line of a signal. The signal may be moved to another coordinate on its own;
    /// to give it another number, use <see cref="RenumberSignal"/>, which reaches the routes too.
    /// </summary>
    public StationDocument Replace(SignalDefinition signal, SignalDefinition replacement, SignalHardware? hardware)
    {
        if (signal.Name != replacement.Name) throw new ArgumentException($"Signal {signal.Name} is given another number by {nameof(RenumberSignal)}.", nameof(replacement));
        return ReplaceLineOf(signal, UnifiedStationWriter.FormatSignal(replacement, hardware));
    }

    public StationDocument Replace(LabelDefinition label, LabelDefinition replacement) =>
        ReplaceLineOf(label, UnifiedStationWriter.FormatLabel(replacement));

    public StationDocument Replace(PlatformDefinition platform, PlatformDefinition replacement) =>
        ReplaceLineOf(platform, UnifiedStationWriter.FormatPlatform(replacement));

    public StationDocument Replace(OccupancySection section, OccupancySection replacement) =>
        ReplaceLineOf(section, UnifiedStationWriter.FormatOccupancySection(replacement));

    /// <summary>
    /// Replaces the geometry of a point, leaving its addresses as they are written. The other half
    /// of a crossover shares the line and is written back with it.
    /// </summary>
    public StationDocument Replace(PointDefinition point, PointDefinition replacement)
    {
        if (point.Label.PointNumber() != replacement.Label.PointNumber()) throw new ArgumentException($"Point {point.Label} is given another number by {nameof(RenumberPoint)}.", nameof(replacement));

        var lineNumber = LineNumberOf(point);
        var definitions = Station.Topology.Points
            .Where(definition => Reading.LineNumberOf(definition) == lineNumber)
            .Select(definition => ReferenceEquals(definition, point) ? replacement : definition with { ExplicitEndIsStraight = replacement.ExplicitEndIsStraight })
            .ToList();
        var (declaration, address) = StationLineEditing.SplitAtAddress(StationSection.Points, LineAt(lineNumber));
        return ReplaceLine(lineNumber, $"{UnifiedStationWriter.FormatPoints(definitions)}{declaration[declaration.TrimEnd().Length..]}{address}");
    }

    /// <summary>
    /// Gives a point other addresses, in the notation of the station file and without the
    /// <c>@</c>. Whether they make sense is for <see cref="Reading"/> to tell.
    /// </summary>
    public StationDocument ReplaceAddresses(PointDefinition point, string addresses)
    {
        var (declaration, coupled) = PartsAroundAddresses(point);
        if (addresses.Trim().Length > 0) return ReplaceLine(LineNumberOf(point), $"{declaration}  @{addresses.Trim()}{coupled}");
        return coupled.Length == 0
            ? ReplaceLine(LineNumberOf(point), declaration)
            : throw new ArgumentException($"Point {point.Label} has points coupled to it and cannot be without address.", nameof(addresses));
    }

    /// <summary>The addresses of a point as written, without the <c>@</c>; empty where it has none.</summary>
    public string AddressesOf(PointDefinition point) => AddressPartOf(point).Addresses.TrimStart('@').Trim();

    public StationDocument ReplaceCoupledPoints(PointDefinition point, IReadOnlyList<SlaveCommand> coupled)
    {
        var addresses = AddressPartOf(point).Addresses;
        if (addresses.Length == 0) throw new ArgumentException($"Point {point.Label} has no address, so no point can be coupled to it.", nameof(point));
        var (declaration, _) = StationLineEditing.SplitAtAddress(StationSection.Points, LineAt(LineNumberOf(point)));
        return ReplaceLine(LineNumberOf(point), $"{declaration}{addresses}{UnifiedStationWriter.FormatCoupledPoints(coupled)}");
    }

    /// <summary>
    /// Removes the line an object was read from. The two halves of a crossover are one line and go
    /// together. What refers to the object is not touched: see <see cref="LinesReferringToPoint"/>
    /// and <see cref="LinesReferringToSignal"/>.
    /// </summary>
    public StationDocument Remove(object item) => RemoveLines([LineNumberOf(item)]);

    public StationDocument RemoveLines(IReadOnlyCollection<int> lineNumbers) =>
        new([.. _lines.Where((_, index) => !lineNumbers.Contains(index + 1))]);

    /// <summary>The lines naming a point other than to declare it: couplings, crossings, shunting areas and routes.</summary>
    public IReadOnlyList<int> LinesReferringToPoint(int number) =>
        LinesChangedBy((section, line) => StationLineEditing.RenumberPointReference(section, line, number, UnusedNumber));

    /// <summary>The routes that begin at, end at or run by way of a signal.</summary>
    public IReadOnlyList<int> LinesReferringToSignal(string name) =>
        LinesChangedBy((section, line) => StationLineEditing.RenameSignalReference(section, line, name, ""));

    public StationEditRefusal? RefusalToRenumberPoint(int from, int to)
    {
        if (to <= 0) return StationEditRefusal.InvalidNumber;
        var declared = _content.Value.SelectMany(line => StationLineEditing.DeclaredPoints(line.Section, line.Text)).ToHashSet();
        if (!declared.Contains(from)) return StationEditRefusal.NotFound;
        return from != to && declared.Contains(to) ? StationEditRefusal.NumberTaken : null;
    }

    /// <summary>Renumbers a point, both halves of it, everywhere it is named. Its addresses stay.</summary>
    public StationDocument RenumberPoint(int from, int to)
    {
        ThrowIfRefused(RefusalToRenumberPoint(from, to));
        return Map((section, line) => StationLineEditing.RenumberPointReference(section,
            StationLineEditing.RenumberDeclaredPoint(section, line, from, to), from, to));
    }

    public StationEditRefusal? RefusalToRenumberSignal(string from, string to)
    {
        var declared = _content.Value.Select(line => StationLineEditing.DeclaredSignal(line.Section, line.Text)).OfType<string>().ToHashSet();
        if (!declared.Contains(from)) return StationEditRefusal.NotFound;
        if (from == to) return null;
        if (declared.Contains(to)) return StationEditRefusal.NumberTaken;
        if (!SignalNumberPattern().IsMatch(to)) return StationEditRefusal.InvalidNumber;
        return char.IsLetter(to[0]) && LinesReferringToSignal(from).Count > 0 ? StationEditRefusal.InvalidNumber : null;
    }

    /// <summary>Renumbers a signal and every route naming it.</summary>
    public StationDocument RenumberSignal(string from, string to)
    {
        ThrowIfRefused(RefusalToRenumberSignal(from, to));
        return Map((section, line) => StationLineEditing.RenameSignalReference(section,
            StationLineEditing.RenameDeclaredSignal(section, line, from, to), from, to));
    }

    public StationEditRefusal? RefusalToMove(GridCoordinate from, GridCoordinate to)
    {
        if (from == to) return null;
        var node = _tracks.Value.GetNode(from);
        if (node is null) return IsNamedOffTrack(coordinate => coordinate == from) ? null : StationEditRefusal.NotFound;
        if (_tracks.Value.GetNode(to) is not null) return StationEditRefusal.CoordinateOccupied;

        var before = node.IncomingLinks.Select(link => link.FromNode.Coordinate).ToList();
        var after = node.OutgoingLinks.Select(link => link.ToNode.Coordinate).ToList();
        if (before.Any(other => other.Column > to.Column) || after.Any(other => other.Column < to.Column)) return StationEditRefusal.RunsBackwards;

        var runsOverOther = before.Concat(after)
            .SelectMany(other => TrackLine.Run(other, to).Where(coordinate => coordinate != other && coordinate != to && coordinate != from))
            .Any(coordinate => _tracks.Value.GetNode(coordinate) is not null);
        return runsOverOther ? StationEditRefusal.RunsOverOtherTrack : null;
    }

    /// <summary>Moves a coordinate with everything at it: track, points, signals, labels and the rest.</summary>
    public StationDocument Move(GridCoordinate from, GridCoordinate to)
    {
        ThrowIfRefused(RefusalToMove(from, to));
        if (from == to) return this;
        return Map((section, line) => section == StationSection.Tracks
            ? StationLineEditing.MoveTrackCoordinate(line, from, to)
            : StationLineEditing.MapCoordinates(section, line, coordinate => coordinate == from ? to : coordinate));
    }

    /// <summary>Makes room for a column, moving the given one and all after it one step to the right.</summary>
    public StationDocument InsertColumn(int column) =>
        MapCoordinates(coordinate => coordinate.Column >= column ? coordinate with { Column = coordinate.Column + 1 } : coordinate);

    /// <summary>Makes room for a row, moving the given one and all below it one step down.</summary>
    public StationDocument InsertRow(int row) =>
        MapCoordinates(coordinate => coordinate.Row >= row ? coordinate with { Row = coordinate.Row + 1 } : coordinate);

    /// <summary>A column can be deleted where all there is in it is track running straight through along a row.</summary>
    public StationEditRefusal? RefusalToDeleteColumn(int column)
    {
        var isInUse = IsNamedOffTrack(coordinate => coordinate.Column == column)
            || _tracks.Value.Nodes.Values.Any(node => node.Coordinate.Column == column && !RunsStraightThrough(node));
        return isInUse ? StationEditRefusal.RowOrColumnInUse : null;

        static bool RunsStraightThrough(TrackNode node) =>
            node.IncomingLinks.Count == 1 && node.OutgoingLinks.Count == 1
            && node.IncomingLinks[0].FromNode.Coordinate.Row == node.Coordinate.Row
            && node.OutgoingLinks[0].ToNode.Coordinate.Row == node.Coordinate.Row;
    }

    public StationDocument DeleteColumn(int column)
    {
        ThrowIfRefused(RefusalToDeleteColumn(column));
        return MapCoordinates(coordinate => coordinate.Column > column ? coordinate with { Column = coordinate.Column - 1 } : coordinate);
    }

    /// <summary>A row can be deleted only where nothing is in it.</summary>
    public StationEditRefusal? RefusalToDeleteRow(int row) =>
        IsNamedOffTrack(coordinate => coordinate.Row == row) || _tracks.Value.Nodes.Keys.Any(coordinate => coordinate.Row == row)
            ? StationEditRefusal.RowOrColumnInUse
            : null;

    public StationDocument DeleteRow(int row)
    {
        ThrowIfRefused(RefusalToDeleteRow(row));
        return MapCoordinates(coordinate => coordinate.Row > row ? coordinate with { Row = coordinate.Row - 1 } : coordinate);
    }

    private UnifiedStationData Station => Reading.Data ?? throw new InvalidOperationException("The station cannot be read.");

    private int LineNumberOf(object item) => Reading.LineNumberOf(item)
        ?? throw new ArgumentException($"{item} was not read from this document.", nameof(item));

    private StationDocument ReplaceLineOf(object item, string text) => ReplaceLine(LineNumberOf(item), text);

    private StationDocument ReplaceLine(int lineNumber, string text) =>
        new([.. _lines.Select((line, index) => index == lineNumber - 1 ? WithSurroundingsOf(line, text) : line)]);

    /// <summary>Gives a new text the indentation and line ending of the line it replaces.</summary>
    private static string WithSurroundingsOf(string line, string text) =>
        $"{line[..^line.TrimStart().Length]}{text.Trim()}{(line.EndsWith('\r') ? "\r" : "")}";

    private (string Declaration, string Coupled) PartsAroundAddresses(PointDefinition point)
    {
        var (declaration, address) = StationLineEditing.SplitAtAddress(StationSection.Points, LineAt(LineNumberOf(point)));
        return (declaration.TrimEnd(), StationLineEditing.SplitAtCoupling(address).Coupled);
    }

    private (string Addresses, string Coupled) AddressPartOf(PointDefinition point) =>
        StationLineEditing.SplitAtCoupling(StationLineEditing.SplitAtAddress(StationSection.Points, LineAt(LineNumberOf(point))).Address);

    private StationDocument MapCoordinates(Func<GridCoordinate, GridCoordinate> map) =>
        Map((section, line) => section == StationSection.Tracks
            ? StationLineEditing.MapTrackCoordinates(line, map)
            : StationLineEditing.MapCoordinates(section, line, map));

    /// <summary>Edits every line that says something. A line edited to null is removed.</summary>
    private StationDocument Map(Func<string, string, string?> edit)
    {
        var lines = _lines.ToList<string?>();
        foreach (var (number, section, _) in _content.Value) lines[number - 1] = edit(section, _lines[number - 1]);
        return new([.. lines.OfType<string>()]);
    }

    private IReadOnlyList<int> LinesChangedBy(Func<string, string, string> edit) =>
        [.. _content.Value.Where(line => edit(line.Section, line.Text) != line.Text).Select(line => line.Number)];

    private bool IsNamedOffTrack(Func<GridCoordinate, bool> isSought) => _content.Value
        .Where(line => line.Section != StationSection.Tracks)
        .SelectMany(line => StationLineEditing.Coordinates(line.Section, line.Text))
        .Any(isSought);

    private TrackGraph BuildTracks()
    {
        var graph = new TrackGraph();
        foreach (var line in _content.Value.Where(line => line.Section == StationSection.Tracks))
            foreach (var (from, to, _) in TrackLine.Parse(line.Text).Links) graph.TryAddLink(from, to);
        return graph;
    }

    private static void ThrowIfRefused(StationEditRefusal? refusal)
    {
        if (refusal is not null) throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture, $"The edit cannot be made: {refusal}."));
    }
}
