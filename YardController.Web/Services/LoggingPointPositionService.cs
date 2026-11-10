using System.Collections.Concurrent;
using Tellurian.Trains.YardController.Model.Control;

namespace YardController.Web.Services;

/// <summary>
/// Development-mode implementation of <see cref="IPointPositionService"/>.
/// Tracks point positions by listening to point and train route notification events,
/// simulating LocoNet feedback when no hardware is connected.
/// When a point is commanded, also updates other points that share the same LocoNet addresses.
/// Builds address map from ALL stations since addresses are unique across stations.
/// </summary>
public sealed class LoggingPointPositionService : IPointPositionService, IDisposable
{
    private readonly IPointNotificationService _pointNotifications;
    private readonly ITrainRouteNotificationService _routeNotifications;
    private readonly IYardDataService _yardDataService;
    private readonly ConcurrentDictionary<(string StationName, int PointNumber), PointPosition> _positions = new();
    private readonly ConcurrentDictionary<(string StationName, int PointNumber, char SubPoint), PointPosition> _subPointPositions = new();
    private Dictionary<int, List<(string StationName, int PointNumber, bool Inverted, char? SubPoint)>> _addressMap = new();

    public LoggingPointPositionService(
        IPointNotificationService pointNotifications,
        ITrainRouteNotificationService routeNotifications,
        IYardDataService yardDataService)
    {
        _pointNotifications = pointNotifications;
        _routeNotifications = routeNotifications;
        _yardDataService = yardDataService;
        _pointNotifications.PointChanged += OnPointChanged;
        _routeNotifications.RouteChanged += OnRouteChanged;
        _yardDataService.DataChanged += OnDataChanged;
        BuildAddressMap();
    }

    public event Action<PointPositionFeedback>? PositionChanged;

    public PointPosition GetPosition(string stationName, int pointNumber) =>
        _positions.TryGetValue((stationName, pointNumber), out var position) ? position : PointPosition.Undefined;

    public PointPosition GetPosition(string stationName, int pointNumber, char subPoint) =>
        _subPointPositions.TryGetValue((stationName, pointNumber, subPoint), out var pos)
            ? pos : GetPosition(stationName, pointNumber);

    public IReadOnlyDictionary<int, PointPosition> GetAllPositions(string stationName) =>
        _positions
            .Where(kvp => kvp.Key.StationName.Equals(stationName, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(kvp => kvp.Key.PointNumber, kvp => kvp.Value);

    private void OnDataChanged(StationDataChange args)
    {
        BuildAddressMap();
    }

    private void BuildAddressMap()
    {
        var map = new Dictionary<int, List<(string StationName, int PointNumber, bool Inverted, char? SubPoint)>>();

        foreach (var stationName in _yardDataService.AvailableStations)
        {
            var stationData = _yardDataService.GetStationData(stationName);
            if (stationData is null) continue;

            foreach (var point in stationData.Points.Where(p => !p.IsAddressOnly))
            {
                var straightAbsAddresses = new HashSet<int>(point.StraightAddresses.Select(Math.Abs));

                foreach (var address in point.StraightAddresses)
                {
                    var absAddress = Math.Abs(address);
                    var inverted = address < 0;
                    char? subPoint = point.SubPointMap is not null && point.SubPointMap.TryGetValue(absAddress, out var sp) ? sp : null;
                    if (!map.TryGetValue(absAddress, out var list))
                    {
                        list = [];
                        map[absAddress] = list;
                    }
                    list.Add((stationName, point.Number, inverted, subPoint));
                }

                // Add diverging-only addresses with opposite inverted convention
                foreach (var address in point.DivergingAddresses)
                {
                    var absAddress = Math.Abs(address);
                    if (straightAbsAddresses.Contains(absAddress)) continue;
                    var inverted = address > 0; // opposite of straight convention
                    char? subPoint = point.SubPointMap is not null && point.SubPointMap.TryGetValue(absAddress, out var sp) ? sp : null;
                    if (!map.TryGetValue(absAddress, out var list))
                    {
                        list = [];
                        map[absAddress] = list;
                    }
                    list.Add((stationName, point.Number, inverted, subPoint));
                }
            }
        }

        _addressMap = map;
    }

    private void OnPointChanged(PointResult result)
    {
        if (result.ActionResult == PointActionResult.Set && result.Point is { } point)
        {
            UpdatePosition(result.StationName, point.Number, point.Position);
            UpdateAffectedPoints(result.StationName, point);
        }
    }

    private void OnRouteChanged(TrainRouteResult result)
    {
        if (result.ResultType == TrainRouteResultType.Set)
        {
            foreach (var point in result.Route.PointCommands)
            {
                UpdatePosition(result.StationName, point.Number, point.Position);
                UpdateAffectedPoints(result.StationName, point);
            }
        }
    }

    /// <summary>
    /// Simulates LocoNet address-level feedback: for each address in the command,
    /// finds other points sharing that address and updates their position.
    /// Since addresses are unique across stations, this correctly updates points
    /// in the originating station only.
    /// </summary>
    private void UpdateAffectedPoints(string stationName, PointCommand command)
    {
        foreach (var address in command.Addresses)
        {
            var absAddress = Math.Abs(address);
            // Determine if this address is being set to closed (green) or thrown (red).
            // Straight + positive address → closed; Straight + negative → thrown
            // Diverging + positive address → thrown; Diverging + negative → closed
            var isClosed = (command.Position == PointPosition.Straight) == (address > 0);

            if (_addressMap.TryGetValue(absAddress, out var mappings))
            {
                foreach (var mapping in mappings)
                {
                    // Skip same point unless it has a sub-point (sub-points of the same number get updated through address propagation)
                    if (mapping.StationName.Equals(stationName, StringComparison.OrdinalIgnoreCase)
                        && mapping.PointNumber == command.Number && !mapping.SubPoint.HasValue) continue;

                    var position = isClosed
                        ? (mapping.Inverted ? PointPosition.Diverging : PointPosition.Straight)
                        : (mapping.Inverted ? PointPosition.Straight : PointPosition.Diverging);

                    if (mapping.SubPoint.HasValue)
                    {
                        _subPointPositions[(mapping.StationName, mapping.PointNumber, mapping.SubPoint.Value)] = position;
                        PositionChanged?.Invoke(new PointPositionFeedback(mapping.StationName, mapping.PointNumber, position, mapping.SubPoint));
                    }
                    else
                    {
                        UpdatePosition(mapping.StationName, mapping.PointNumber, position);
                    }
                }
            }
        }
    }

    private void UpdatePosition(string stationName, int pointNumber, PointPosition position)
    {
        _positions[(stationName, pointNumber)] = position;
        PositionChanged?.Invoke(new PointPositionFeedback(stationName, pointNumber, position));
    }

    public void Dispose()
    {
        _pointNotifications.PointChanged -= OnPointChanged;
        _routeNotifications.RouteChanged -= OnRouteChanged;
        _yardDataService.DataChanged -= OnDataChanged;
    }
}
