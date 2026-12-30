using System.Globalization;
using Microsoft.Extensions.Logging;
using Tellurian.Trains.YardController.Model.Control;
using Tellurian.Trains.YardController.Model.Control.Extensions;

namespace Tellurian.Trains.YardController.Model.Validation;

/// <summary>
/// Whether the routes of a station agree with its points and tracks. Used when a station is loaded
/// and while one is being designed, so that both find the same faults.
/// </summary>
public sealed class RouteConsistency(YardTopology topology, IReadOnlyList<Point> points, ILogger<TrainRouteValidator> logger)
{
    private readonly HashSet<int> _pointNumbers = [.. points.Select(point => point.Number)];
    private readonly HashSet<int> _hiddenPointNumbers = [.. points.Where(point => point.IsHidden).Select(point => point.Number)];
    private readonly HashSet<int> _drawnPointNumbers = [.. topology.Points.Select(point => point.Label.PointNumber())];
    private readonly HashSet<string> _signalNames = [.. topology.Signals.Select(signal => signal.Name)];
    private readonly TrainRouteValidator _paths = new(topology, logger);

    /// <summary>What makes a route impossible to set; empty for a sound one.</summary>
    public IReadOnlyList<string> ErrorsIn(TrainRouteCommand route)
    {
        List<string> errors = [];
        if (!IsSignal(route.FromSignal)) errors.Add($"FromSignal {route.FromSignal} not in topology");
        if (!IsSignal(route.ToSignal)) errors.Add($"ToSignal {route.ToSignal} not in topology");
        errors.AddRange(route.PointCommands
            .Where(command => !_pointNumbers.Contains(command.Number))
            .Select(command => $"Point {command.Number} not in points configuration"));
        if (errors.Count == 0 && !_paths.ValidateRoute(route))
            errors.Add($"No valid path in topology for route {route.FromSignal}-{route.ToSignal}");
        return errors;
    }

    /// <summary>Points the route runs over that are nowhere in the diagram, and are not hidden on purpose.</summary>
    public IEnumerable<int> UndrawnPointsIn(TrainRouteCommand route) => route.OnRoutePoints
        .Select(command => command.Number)
        .Where(number => !_drawnPointNumbers.Contains(number) && !_hiddenPointNumbers.Contains(number));

    private bool IsSignal(int number) => _signalNames.Contains(number.ToString(CultureInfo.InvariantCulture));
}
