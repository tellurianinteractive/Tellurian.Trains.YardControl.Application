using Tellurian.Trains.YardController.Model.Control;

namespace Tellurian.Trains.YardController.Model;

/// <summary>The routes of a station: short ones naming their points, and long ones chaining those together.</summary>
public sealed partial class StationDocument
{
    private const string DerivedRoutesComment = "' Routes between adjacent signals facing the same way, deduced because this section was missing.";

    /// <summary>
    /// The routes between adjacent signals that are not declared, each by the shortest way that
    /// can be set: one that neither coupled points nor a crossing it runs over contradict.
    /// </summary>
    public IReadOnlyList<TrainRouteCommand> MissingShortRoutes()
    {
        var declared = Station.TrainRoutes.Select(Ends).ToHashSet();
        IReadOnlyList<TrainRouteCommand> ways = [.. Station.Topology.DeriveAdjacentRoutes().Where(route => !declared.Contains(Ends(route)))];
        if (ways.Count == 0) return [];

        // Couplings and crossings are applied when a station is read, so the ways are tried by reading them.
        var tried = AddShortRoutes(ways);
        var faultyLines = tried.Reading.Diagnostics.Select(diagnostic => diagnostic.LineNumber).ToHashSet();
        var impossible = tried.Station.TrainRoutes.Zip(tried.Station.RoutesAsOperated())
            .Where(route => route.Second.CouplingConflict is not null || faultyLines.Contains(tried.LineNumberOf(route.First)))
            .Select(route => tried.LineAt(tried.LineNumberOf(route.First)))
            .ToHashSet();
        return [.. ways.Where(way => !impossible.Contains(UnifiedStationWriter.FormatRoute(way))).DistinctBy(Ends)];

        static (int, int) Ends(TrainRouteCommand route) => (route.FromSignal, route.ToSignal);
    }

    /// <summary>
    /// Adds short routes ahead of the first long one, since a long route can only be made up of
    /// routes declared before it.
    /// </summary>
    public StationDocument AddShortRoutes(IReadOnlyList<TrainRouteCommand> routes)
    {
        IReadOnlyList<string> added = [.. routes.Select(UnifiedStationWriter.FormatRoute)];
        if (_content.Value.FirstOrDefault(line => line.Section == StationSection.Routes && StationLineEditing.IsCompositeRoute(line.Text)) is not { } firstLong)
            return AddLines(StationSection.Routes, added);

        var index = firstLong.Number - 1;
        while (_lines[index - 1].TrimStart().StartsWith('\'')) index--;
        var ending = _lines[index].EndsWith('\r') ? "\r" : "";
        return new([.. _lines.Take(index), .. added.Select(line => $"{line}{ending}"), .. _lines.Skip(index)]);
    }

    /// <summary>Gives a station that has no section for routes one, with the routes deduced for it.</summary>
    public StationDocument AddDerivedRoutes(IReadOnlyList<TrainRouteCommand> routes) =>
        AddLines(StationSection.Routes, [DerivedRoutesComment, .. routes.Select(UnifiedStationWriter.FormatRoute)]);

    /// <summary>Adds a route made up of the short ones from each signal to the next.</summary>
    public StationDocument AddLongRoute(IReadOnlyList<int> signals) =>
        AddLines(StationSection.Routes, [$"{signals[0]}-{signals[^1]}:{string.Join('.', signals)}"]);

    /// <summary>What a route is made up of, as written: points as <c>1+,x3-</c>, or signals as <c>21.31.35</c>.</summary>
    public string ContentOf(TrainRouteCommand route) => StationLineEditing.RouteContent(LineAt(LineNumberOf(route)));

    /// <summary>Changes what a route is made up of, leaving its address. Without content, its points are found from the tracks.</summary>
    public StationDocument ReplaceContent(TrainRouteCommand route, string content) =>
        ReplaceLineOf(route, StationLineEditing.WithRouteContent(LineAt(LineNumberOf(route)), content));

    /// <summary>The long routes that are partly made up of the route between two signals.</summary>
    public IReadOnlyList<int> LinesReferringToRoute(int fromSignal, int toSignal) =>
        [.. _content.Value.Where(line => line.Section == StationSection.Routes && StationLineEditing.IsChainOver(line.Text, fromSignal, toSignal)).Select(line => line.Number)];
}
