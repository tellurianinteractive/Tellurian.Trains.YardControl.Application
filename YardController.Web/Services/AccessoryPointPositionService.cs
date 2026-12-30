using System.Collections.Concurrent;
using Tellurian.Trains.Communications.Interfaces;
using Tellurian.Trains.Communications.Interfaces.Accessories;
using Tellurian.Trains.YardController.Model.Control;
using Tellurian.Trains.YardController.Model.Control.Extensions;

namespace YardController.Web.Services;

/// <summary>
/// Protocol-agnostic <see cref="IPointPositionService"/>. Subscribes to accessory-state notifications
/// from whichever command-station adapter is wired up (LocoNet or Z21) and maps hardware addresses
/// back to point numbers using the station configuration. A motor paired with a feedback address is
/// followed on that address alone, so the position changes when the point is reported to have moved
/// and not when it is commanded. A decoder may also report each
/// end position on an address of its own. Addresses are assumed unique across stations.
/// </summary>
public sealed partial class AccessoryPointPositionService : BackgroundService, IPointPositionService, IObserver<Notification>
{
    private readonly IObservable<Notification> _notifications;
    private readonly IYardDataService _yardDataService;
    private readonly ILogger<AccessoryPointPositionService> _logger;
    private readonly ConcurrentDictionary<(string StationName, int PointNumber), PointPosition> _positions = new();
    private readonly ConcurrentDictionary<(string StationName, int PointNumber, char SubPoint), PointPosition> _subPointPositions = new();
    private readonly ConcurrentDictionary<int, bool> _isAtEnd = new();
    private Dictionary<int, List<(string StationName, int PointNumber, PointPositionSource Source)>> _addressMap = new();
    private Dictionary<int, List<(string StationName, int PointNumber, PointPositionSource Source)>> _endPositionMap = new();
    private Dictionary<(string StationName, int PointNumber), char[]> _halves = new();
    private IDisposable? _subscription;

    public AccessoryPointPositionService(
        IObservable<Notification> notifications,
        IYardDataService yardDataService,
        ILogger<AccessoryPointPositionService> logger)
    {
        _notifications = notifications;
        _yardDataService = yardDataService;
        _logger = logger;
    }

    public event Action<PointPositionFeedback>? PositionChanged;

    /// <summary>
    /// Where the whole point stands. A paired point reports half by half, so it stands where its
    /// halves agree that it does, and is unknown while they differ or one has not reported.
    /// </summary>
    public PointPosition GetPosition(string stationName, int pointNumber)
    {
        if (!_halves.TryGetValue((stationName, pointNumber), out var halves))
            return _positions.GetValueOrDefault((stationName, pointNumber));

        var first = GetHalfPosition(stationName, pointNumber, halves[0]);
        return halves.All(half => GetHalfPosition(stationName, pointNumber, half) == first) ? first : PointPosition.Undefined;
    }

    public PointPosition GetPosition(string stationName, int pointNumber, char subPoint) =>
        _halves.TryGetValue((stationName, pointNumber), out var halves) && halves.Contains(subPoint)
            ? GetHalfPosition(stationName, pointNumber, subPoint)
            : GetPosition(stationName, pointNumber);

    public IReadOnlyDictionary<int, PointPosition> GetAllPositions(string stationName) =>
        _positions.Keys
            .Concat(_halves.Keys)
            .Where(key => key.StationName.Equals(stationName, StringComparison.OrdinalIgnoreCase))
            .Distinct()
            .Select(key => (key.PointNumber, Position: GetPosition(key.StationName, key.PointNumber)))
            .Where(point => point.Position != PointPosition.Undefined)
            .ToDictionary(point => point.PointNumber, point => point.Position);

    private PointPosition GetHalfPosition(string stationName, int pointNumber, char subPoint) =>
        _subPointPositions.GetValueOrDefault((stationName, pointNumber, subPoint));

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        BuildAddressMap();
        _yardDataService.DataChanged += OnDataChanged;
        _subscription = _notifications.Subscribe(this);
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _yardDataService.DataChanged -= OnDataChanged;
        _subscription?.Dispose();
        base.Dispose();
    }

    private void OnDataChanged(StationDataChange args)
    {
        BuildAddressMap();
    }

    private void BuildAddressMap()
    {
        var map = new Dictionary<int, List<(string StationName, int PointNumber, PointPositionSource Source)>>();
        var endPositions = new Dictionary<int, List<(string StationName, int PointNumber, PointPositionSource Source)>>();
        var halves = new Dictionary<(string StationName, int PointNumber), char[]>();

        foreach (var stationName in _yardDataService.AvailableStations)
        {
            var stationData = _yardDataService.GetStationData(stationName);
            if (stationData is null) continue;

            foreach (var point in stationData.Points.Where(p => !p.IsAddressOnly))
            {
                var sources = point.PositionSources;
                char[] letters = [.. sources.Select(source => source.SubPoint).OfType<char>().Distinct()];
                if (letters.Length > 0) halves[(stationName, point.Number)] = letters;

                foreach (var source in sources)
                {
                    Add(map, source.Address, (stationName, point.Number, source));
                    if (source.OtherEndAddress is not { } otherEnd) continue;
                    Add(endPositions, source.Address, (stationName, point.Number, source));
                    Add(endPositions, otherEnd, (stationName, point.Number, source));
                }
            }
        }

        _halves = halves;
        _addressMap = map;
        _endPositionMap = endPositions;
        LogAddressMapBuilt(map.Count, _yardDataService.AvailableStations.Count);

        static void Add(
            Dictionary<int, List<(string StationName, int PointNumber, PointPositionSource Source)>> map,
            int address,
            (string StationName, int PointNumber, PointPositionSource Source) mapping)
        {
            if (!map.TryGetValue(address, out var list))
            {
                list = [];
                map[address] = list;
            }
            list.Add(mapping);
        }
    }

    void IObserver<Notification>.OnNext(Notification value)
    {
        if (value is AccessoryNotification notification)
            OnPositionReported(notification.Address.Number, notification.Function == Position.ClosedOrGreen);
        else if (value is AccessoryInputNotification { IsSwitchInput: true } input)
            OnEndPositionReported(input.Address.Number, isAtEnd: !input.IsHigh);
    }

    void IObserver<Notification>.OnError(Exception error) => LogNotificationStreamError(error);

    void IObserver<Notification>.OnCompleted() => LogNotificationStreamCompleted();

    private void OnPositionReported(int hardwareAddress, bool isClosed)
    {
        if (!_addressMap.TryGetValue(hardwareAddress, out var mappings)) return;

        foreach (var (stationName, pointNumber, source) in mappings)
            SetPosition(stationName, pointNumber, source, source.PositionWhen(isClosed), hardwareAddress);
    }

    /// <summary>
    /// The contact of an end position pulls its input low while the point is there.
    /// </summary>
    private void OnEndPositionReported(int hardwareAddress, bool isAtEnd)
    {
        _isAtEnd[hardwareAddress] = isAtEnd;
        if (!_endPositionMap.TryGetValue(hardwareAddress, out var mappings)) return;

        foreach (var (stationName, pointNumber, source) in mappings)
        {
            if (source.OtherEndAddress is not { } otherEnd) continue;
            var position = source.PositionWhen(_isAtEnd.GetValueOrDefault(source.Address), _isAtEnd.GetValueOrDefault(otherEnd));
            SetPosition(stationName, pointNumber, source, position, hardwareAddress);
        }
    }

    private void SetPosition(string stationName, int pointNumber, PointPositionSource source, PointPosition position, int hardwareAddress)
    {
        if (source.SubPoint is { } subPoint)
        {
            _subPointPositions[(stationName, pointNumber, subPoint)] = position;
            LogSubPointPositionFeedback(pointNumber, subPoint, position, stationName, hardwareAddress, source.IsInverted);
        }
        else
        {
            _positions[(stationName, pointNumber)] = position;
            LogPointPositionFeedback(pointNumber, position, stationName, hardwareAddress, source.IsInverted);
        }

        PositionChanged?.Invoke(new PointPositionFeedback(stationName, pointNumber, position, source.SubPoint));
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Built accessory address map with {Count} entries across {StationCount} stations")]
    private partial void LogAddressMapBuilt(int count, int stationCount);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Point {Number} position feedback: {Position} (station {Station}, address {Address}, inverted: {Inverted})")]
    private partial void LogPointPositionFeedback(int number, PointPosition position, string station, int address, bool inverted);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Point {Number}{SubPoint} position feedback: {Position} (station {Station}, address {Address}, inverted: {Inverted})")]
    private partial void LogSubPointPositionFeedback(int number, char subPoint, PointPosition position, string station, int address, bool inverted);

    [LoggerMessage(Level = LogLevel.Error, Message = "Accessory notification stream error")]
    private partial void LogNotificationStreamError(Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Accessory notification stream completed")]
    private partial void LogNotificationStreamCompleted();
}
