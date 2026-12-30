using System.Globalization;
using Tellurian.Trains.YardController.Model;
using Tellurian.Trains.YardController.Model.Control;

namespace YardController.Web.Services;

/// <summary>Drawing in the draft: what is placed gets a number, a type and a direction to begin with.</summary>
public sealed partial class StationDesignSession
{
    private SignalType _placedType = SignalType.MainDwarf;
    private bool _placedDrivesRight = true;

    /// <summary>Whether the latest change moved the edge of the station away from track that ran out over it.</summary>
    public bool HasLostExit { get; private set; }

    public StationEditRefusal? DrawTrack(IReadOnlyList<GridCoordinate> corners) => Change(null, document => document.AddTrack(corners));

    /// <summary>Places a point where three tracks meet, or both halves of a crossover, as the tracks suggest.</summary>
    public StationEditRefusal? PlacePoint(GridCoordinate coordinate)
    {
        if (Station is not { } station) return StationEditRefusal.NotFound;
        if (station.Topology.Points.Any(point => point.SwitchPoint == coordinate)) return StationEditRefusal.CoordinateOccupied;

        var number = station.Topology.Points.Select(point => NumberOf(point.Label)).Concat(station.Points.Select(point => point.Number)).DefaultIfEmpty().Max() + 1;
        var halves = station.Topology.SuggestPointAt(coordinate, number);
        return halves.Count == 0
            ? StationEditRefusal.NoJunction
            : Change(new PointItem(halves[0].Label), document => document.Add(halves));
    }

    /// <summary>
    /// Places a signal like the one placed or changed last. At the end of a track it is a buffer
    /// stop, and where a signal faces that way already it is turned to face the other.
    /// </summary>
    public StationEditRefusal? PlaceSignal(GridCoordinate coordinate)
    {
        if (Station is not { } station) return StationEditRefusal.NotFound;
        var graph = station.Topology.Graph;
        var node = graph.GetNode(coordinate);
        if (node is null && graph.FindLinkContaining(coordinate) is null) return StationEditRefusal.NoTrack;

        var isTrackEnd = node?.Degree == 1 && coordinate.Column != 0 && coordinate.Column != graph.MaxColumn;
        var type = isTrackEnd ? SignalType.BufferStop : _placedType;
        var drivesRight = isTrackEnd ? node!.IncomingLinks.Count == 1 : _placedDrivesRight;
        var there = station.Topology.Signals.Where(signal => signal.Coordinate == coordinate).ToList();
        if (there.Any(signal => signal.DrivesRight == drivesRight))
        {
            if (isTrackEnd || there.Any(signal => signal.DrivesRight != drivesRight)) return StationEditRefusal.CoordinateOccupied;
            drivesRight = !drivesRight;
        }

        var name = NextSignalNumber(station.Topology.Signals, drivesRight).ToString(CultureInfo.InvariantCulture);
        return Change(new SignalItem(name), document => document.Add(new SignalDefinition(name, coordinate, drivesRight, type)));
    }

    public StationEditRefusal? PlaceLabel(GridCoordinate start, GridCoordinate end, string text)
    {
        if (start.Column > end.Column) (start, end) = (end, start);
        var label = new LabelDefinition(text, start, end);
        return ChangeAndFind(reading => reading.Data!.Topology.Labels.LastOrDefault(found => found == label) is { } found && reading.LineNumberOf(found) is { } line ? new LabelItem(line) : null,
            document => document.Add(label));
    }

    public StationEditRefusal? RefusalToMove(GridCoordinate from, GridCoordinate to) => Document.RefusalToMove(from, to);

    /// <summary>Whether there is anything at a coordinate that can be moved.</summary>
    public bool IsAnythingAt(GridCoordinate coordinate) => Document.RefusalToMove(coordinate, coordinate with { Row = int.MaxValue }) != StationEditRefusal.NotFound;

    /// <summary>Moves a place in the drawing with everything there.</summary>
    public StationEditRefusal? Move(GridCoordinate from, GridCoordinate to) =>
        Document.RefusalToMove(from, to) ?? ChangeDrawing(document => document.Move(from, to));

    /// <summary>Moves a signal along the track, or a label anywhere, and nothing else.</summary>
    public StationEditRefusal? Move(DesignItem item, GridCoordinate to)
    {
        switch (item)
        {
            case SignalItem signal when Station is { } station:
                var graph = station.Topology.Graph;
                return graph.GetNode(to) is null && graph.FindLinkContaining(to) is null
                    ? StationEditRefusal.NoTrack
                    : ChangeSignal(signal.Name, definition => definition with { Coordinate = to });
            case LabelItem label when FindLabel(label.LineNumber) is { } definition:
                var end = new GridCoordinate(to.Row + definition.End.Row - definition.Start.Row, to.Column + definition.End.Column - definition.Start.Column);
                var moved = definition with { Start = to, End = end };
                return end.Row < 0 || end.Column < 0
                    ? StationEditRefusal.NotFound
                    : Change(item, document => document.Replace(definition, moved), ReadsAs(item, moved));
            default:
                return StationEditRefusal.NotFound;
        }
    }

    public StationEditRefusal? RemoveTrack(TrackLink link) => RemoveTrack([link]);

    /// <summary>Removes a track from one junction, signal or end to the next.</summary>
    public StationEditRefusal? RemoveTrackRun(TrackLink link)
    {
        List<TrackLink> run = [link];
        Follow(link, link.FromNode);
        Follow(link, link.ToNode);
        return RemoveTrack(run);

        void Follow(TrackLink from, TrackNode node)
        {
            while (node.Degree == 2 && ItemsAt(node.Coordinate).Count == 0)
            {
                var next = node.IncomingLinks.Concat(node.OutgoingLinks).Single(other => other != from);
                if (run.Contains(next)) return;
                run.Add(next);
                node = next.FromNode == node ? next.ToNode : next.FromNode;
                from = next;
            }
        }
    }

    private StationEditRefusal? RemoveTrack(IReadOnlyList<TrackLink> links)
    {
        var refusal = ChangeDrawing(document => document.RemoveTrack([.. links.Select(Ends)]));
        // Track that is taken away on purpose needs no warning that it no longer leaves the station.
        HasLostExit = false;
        return refusal;
    }

    public RouteEffects EffectsOfInsertingColumn(int column) => EffectsOf(Document.InsertColumn(column));

    public RouteEffects EffectsOfInsertingRow(int row) => EffectsOf(Document.InsertRow(row));

    public StationEditRefusal? InsertColumn(int column) => ChangeDrawing(document => document.InsertColumn(column));

    public StationEditRefusal? InsertRow(int row) => ChangeDrawing(document => document.InsertRow(row));

    public StationEditRefusal? RefusalToDeleteColumn(int column) => Document.RefusalToDeleteColumn(column);

    public StationEditRefusal? RefusalToDeleteRow(int row) => Document.RefusalToDeleteRow(row);

    public StationEditRefusal? DeleteColumn(int column) => Document.RefusalToDeleteColumn(column) ?? ChangeDrawing(document => document.DeleteColumn(column));

    public StationEditRefusal? DeleteRow(int row) => Document.RefusalToDeleteRow(row) ?? ChangeDrawing(document => document.DeleteRow(row));

    /// <summary>Makes a change to the drawing that is about no item in particular, and keeps what is selected.</summary>
    private StationEditRefusal? ChangeDrawing(Func<StationDocument, StationDocument> edit)
    {
        var selected = Selected;
        var refusal = Change(null, edit);
        if (refusal is null && selected is not (LabelItem or PlatformItem)) Select(selected);
        return refusal;
    }

    private RouteEffects EffectsOf(StationDocument edited)
    {
        var before = SettableRoutes(Document.Reading);
        var after = SettableRoutes(edited.Reading);
        return new RouteEffects(
            [.. before.Keys.Where(route => !after.ContainsKey(route))],
            [.. before.Where(route => after.TryGetValue(route.Key, out var points) && points != route.Value).Select(route => route.Key)]);
    }

    /// <summary>The routes that can be set, with the points each of them sets.</summary>
    private static Dictionary<string, string> SettableRoutes(StationReading reading)
    {
        var faulty = RouteProblems(reading).Select(problem => problem.LineNumber).ToHashSet();
        return (reading.Data?.TrainRoutes ?? [])
            .Where(route => !faulty.Contains(reading.LineNumberOf(route)))
            .GroupBy(route => $"{route.FromSignal}-{route.ToSignal}")
            .ToDictionary(routes => routes.Key, routes => string.Join(',', routes.First().PointCommands.Select(point => $"{point.Number}{point.Position}").Order(StringComparer.Ordinal)));
    }

    /// <summary>
    /// The number after the highest of those facing the same way. Whether they are odd or even is
    /// for each station to have decided; a new one gets even numbers to the right.
    /// </summary>
    private static int NextSignalNumber(IReadOnlyList<SignalDefinition> signals, bool drivesRight)
    {
        var numbers = signals.Where(signal => signal.Name.All(char.IsDigit)).Select(signal => (Number: int.Parse(signal.Name, CultureInfo.InvariantCulture), signal.DrivesRight)).ToList();
        var alike = numbers.Where(signal => signal.DrivesRight == drivesRight).Select(signal => signal.Number).ToList();
        var opposite = numbers.Where(signal => signal.DrivesRight != drivesRight).Select(signal => signal.Number).ToList();
        var odd = alike.Count > 0 ? MostlyOdd(alike) : opposite.Count > 0 ? !MostlyOdd(opposite) : !drivesRight;

        var number = alike.Concat(opposite).DefaultIfEmpty(20).Max() + 1;
        return number % 2 == (odd ? 1 : 0) ? number : number + 1;

        static bool MostlyOdd(List<int> numbers) => numbers.Count(number => number % 2 == 1) * 2 > numbers.Count;
    }

    private static (GridCoordinate From, GridCoordinate To) Ends(TrackLink link) => (link.FromNode.Coordinate, link.ToNode.Coordinate);
}
