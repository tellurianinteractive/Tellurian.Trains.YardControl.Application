using System.Globalization;
using Tellurian.Trains.YardController.Model.Control;

namespace Tellurian.Trains.YardController.Model;

/// <summary>Deduction of the short routes, those a longer one can be made up of.</summary>
public static class AdjacentRouteExtensions
{
    extension(YardTopology topology)
    {
        /// <summary>
        /// The routes from every signal to each next one facing the same way, with the position of
        /// every point they run over. Signals facing the other way are passed. A buffer stop ends
        /// routes but starts none, and track outside the controlled area has no routes. Where
        /// there are several ways between two signals there is a route for each, the shortest
        /// first; whether the points allow it is for <see cref="StationDocument.MissingShortRoutes"/> to tell.
        /// </summary>
        public IReadOnlyList<TrainRouteCommand> DeriveAdjacentRoutes()
        {
            var switchPoints = topology.Points.Select(point => point.SwitchPoint).ToHashSet();
            var routes = new List<(TrainRouteCommand Route, double Length)>();
            foreach (var alike in topology.Signals.GroupBy(signal => signal.DrivesRight))
            {
                var numbersAt = alike.ToLookup(signal => signal.Coordinate, NumberOf);
                foreach (var signal in alike.Where(signal => !signal.Type.IsBufferStop))
                {
                    if (NumberOf(signal) is not { } from) continue;
                    foreach (var way in topology.WaysOnwards([signal.Coordinate], alike.Key, numbersAt.Contains, switchPoints))
                    {
                        List<TrackLink> links = [.. way.Zip(way.Skip(1)).Select(step => topology.Graph.GetLink(step.First, step.Second)!)];
                        var points = topology.Graph.DeriveRoutePoints(links, topology.Points);
                        var length = way.Zip(way.Skip(1)).Sum(step => double.Hypot(step.Second.Row - step.First.Row, step.Second.Column - step.First.Column));
                        routes.AddRange(numbersAt[way[^1]].OfType<int>().Select(to => (new TrainRouteCommand(from, to, TrainRouteState.Unset, points), length)));
                    }
                }
            }
            return [.. routes.OrderBy(route => route.Route.FromSignal).ThenBy(route => route.Route.ToSignal).ThenBy(route => route.Length).Select(route => route.Route)];
        }

        /// <summary>Every way on from where a train has come so far, up to the first coordinate that is an end.</summary>
        private IEnumerable<IReadOnlyList<GridCoordinate>> WaysOnwards(
            IReadOnlyList<GridCoordinate> way,
            bool drivesRight,
            Func<GridCoordinate, bool> isEnd,
            IReadOnlySet<GridCoordinate> switchPoints)
        {
            var current = way[^1];
            if (way.Count > 1 && isEnd(current)) return [way];
            return topology.Graph.GetDirectedAdjacentCoordinates(current, drivesRight)
                .Where(next => !way.Contains(next)
                    && topology.Graph.GetLink(current, next) is { IsUncontrolled: false }
                    && (way.Count == 1 || topology.Graph.CanRunOn(way[^2], current, next, switchPoints.Contains(current))))
                .SelectMany(next => topology.WaysOnwards([.. way, next], drivesRight, isEnd, switchPoints));
        }
    }

    private static int? NumberOf(SignalDefinition signal) =>
        int.TryParse(signal.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
}
