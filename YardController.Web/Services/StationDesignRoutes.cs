using System.Globalization;
using Tellurian.Trains.YardController.Model;
using Tellurian.Trains.YardController.Model.Control;
using Tellurian.Trains.YardController.Model.Control.Extensions;

namespace YardController.Web.Services;

/// <summary>Routes in the draft: short ones between adjacent signals, and long ones chaining those together.</summary>
public sealed partial class StationDesignSession
{
    private StationDocument? _documentOfMissingRoutes;
    private IReadOnlyList<TrainRouteCommand> _missingRoutes = [];

    /// <summary>Routes between adjacent signals that the station could have and does not declare.</summary>
    public IReadOnlyList<TrainRouteCommand> MissingRoutes
    {
        get
        {
            if (Station is null) return [];
            if (!ReferenceEquals(_documentOfMissingRoutes, Document))
            {
                _missingRoutes = Document.MissingShortRoutes();
                _documentOfMissingRoutes = Document;
            }
            return _missingRoutes;
        }
    }

    public TrainRouteCommand? FindRoute(RouteItem item) => Find(item) as TrainRouteCommand;

    /// <summary>What a route is made up of, in the notation of the station file.</summary>
    public string ContentOf(TrainRouteCommand route) => Document.ContentOf(route);

    public IReadOnlyList<RouteItem> RoutesFrom(string signalName) => Station is not { } station ? [] :
        [.. station.TrainRoutes.Where(route => NameOf(route.FromSignal) == signalName).Select(route => new RouteItem(route.FromSignal, route.ToSignal)).Distinct()];

    /// <summary>The track of the route selected, or of the detection stretch.</summary>
    public IReadOnlyList<TrackLink> SelectedLinks => Selected switch
    {
        StretchItem stretch when StretchTracks.TryGetValue(stretch.Number, out var track) => track.Links,
        RouteItem route when FindRoute(route) is { } found => Station!.Topology.RouteLinksInOrder(found),
        _ => []
    };

    /// <summary>The track of the short routes from each signal to the next.</summary>
    public IReadOnlyList<TrackLink> LinksAlong(IReadOnlyList<int> signals) => Station is not { } station ? [] :
        [.. PartsOf(signals).SelectMany(station.Topology.RouteLinksInOrder)];

    public StationEditRefusal? AddShortRoutes(IReadOnlyList<TrainRouteCommand> routes) =>
        ChangeDrawing(document => document.AddShortRoutes(routes));

    /// <summary>
    /// Carries a chain of signals on to another one, by way of the fewest short routes there and,
    /// among those, the fewest diverging points. To go another way, a signal on that way is given
    /// first. The first signal of a chain needs only to have a route from it.
    /// </summary>
    public StationEditRefusal? Extend(IReadOnlyList<int> chain, string signalName, out IReadOnlyList<int> extended)
    {
        extended = chain;
        if (Station is null || !int.TryParse(signalName, NumberStyles.None, CultureInfo.InvariantCulture, out var signal)) return StationEditRefusal.NoRoute;
        if (chain.Count == 0)
        {
            if (!ShortRoutes.Any(route => route.FromSignal == signal)) return StationEditRefusal.NoRoute;
            extended = [signal];
            return null;
        }

        var onwards = ChainBetween(chain[^1], signal);
        if (onwards.Count == 0) return StationEditRefusal.NoRoute;
        IReadOnlyList<int> longer = [.. chain, .. onwards];
        if (HasContradictingPoints(PartsOf(longer))) return StationEditRefusal.PointsContradict;
        extended = longer;
        return null;
    }

    /// <summary>Adds the long route that a chain of signals makes.</summary>
    public StationEditRefusal? AddLongRoute(IReadOnlyList<int> signals)
    {
        if (signals.Count < 2) return StationEditRefusal.NoRoute;
        var item = new RouteItem(signals[0], signals[^1]);
        if (FindRoute(item) is not null) return StationEditRefusal.RouteExists;
        return Change(item, document => document.AddLongRoute(signals), reading => IsWithoutFaults(reading, item));
    }

    /// <summary>
    /// Changes the points of a route, written <c>1+,x3-</c>, or the signals it runs by way of,
    /// written <c>21.31.35</c>. Without either, the points are found from the tracks.
    /// </summary>
    public StationEditRefusal? ChangeRoute(RouteItem item, string content)
    {
        if (FindRoute(item) is not { } route) return StationEditRefusal.NotFound;
        content = string.Concat(content.Where(character => !char.IsWhiteSpace(character)));
        if (content.Contains('.', StringComparison.Ordinal))
        {
            if (!IsChainOf(item, content)) return StationEditRefusal.NotUnderstood;
        }
        else if (content.Length > 0 && !content.Split(',').All(IsPointOfRoute))
        {
            return StationEditRefusal.NotUnderstood;
        }
        return Change(item, document => document.ReplaceContent(route, content), reading => IsWithoutFaults(reading, item));
    }

    private IEnumerable<TrainRouteCommand> ShortRoutes => Station?.TrainRoutes.Where(route => !route.IsComposite) ?? [];

    private IEnumerable<TrainRouteCommand> PartsOf(IReadOnlyList<int> signals) => signals.Zip(signals.Skip(1))
        .Select(ends => ShortRoutes.FirstOrDefault(route => route.FromSignal == ends.First && route.ToSignal == ends.Second))
        .OfType<TrainRouteCommand>();

    private IReadOnlyList<int> ChainBetween(int from, int to)
    {
        var routesFrom = ShortRoutes.ToLookup(route => route.FromSignal);
        var reached = new HashSet<int>();
        var queue = new PriorityQueue<IReadOnlyList<int>, (int Parts, int Diverging)>();
        queue.Enqueue([from], (0, 0));
        while (queue.TryDequeue(out var chain, out var cost))
        {
            if (!reached.Add(chain[^1])) continue;
            if (chain[^1] == to) return [.. chain.Skip(1)];
            foreach (var route in routesFrom[chain[^1]])
                queue.Enqueue([.. chain, route.ToSignal], (cost.Parts + 1, cost.Diverging + route.OnRoutePoints.Count(point => point.Position == PointPosition.Diverging)));
        }
        return [];
    }

    private static bool HasContradictingPoints(IEnumerable<TrainRouteCommand> parts) =>
        parts.SelectMany(route => route.PointCommands).GroupBy(point => point.Number).Any(point => point.Select(command => command.Position).Distinct().Count() > 1);

    private bool IsPointOfRoute(string text) =>
        text.ToPointCommand() is { Position: not PointPosition.Undefined } command && Station!.Points.Any(point => point.Number == command.Number);

    private static bool IsChainOf(RouteItem item, string content)
    {
        var signals = content.Split('.');
        return signals.All(signal => int.TryParse(signal, NumberStyles.None, CultureInfo.InvariantCulture, out _))
            && signals[0] == NameOf(item.FromSignal) && signals[^1] == NameOf(item.ToSignal);
    }

    /// <summary>The parser warns on the line of a route when a part of it is missing or no track leads there.</summary>
    private static bool IsWithoutFaults(StationReading reading, RouteItem item) =>
        Find(item, reading) is { } route && reading.LineNumberOf(route) is var line && !reading.Diagnostics.Any(diagnostic => diagnostic.LineNumber == line);

    private static string NameOf(int signal) => signal.ToString(CultureInfo.InvariantCulture);
}
