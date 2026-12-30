using System.Collections.Concurrent;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Tellurian.Trains.Communications.Interfaces.Accessories;
using Tellurian.Trains.YardController.Model;
using Tellurian.Trains.YardController.Model.Control;
using Tellurian.Trains.YardController.Model.Control.Extensions;
using YardController.Web.Components;
using YardController.Web.Services;
using YardController.Web.Services.Testing;

namespace YardController.Tests;

/// <summary>A route is set, and its signals show go, only when all its points are reported in position.</summary>
[TestClass]
public sealed class RouteAwaitsPointsTests
{
    private const string Station = "TestStation";
    private const string OtherStation = "OtherStation";

    public required TestContext TestContext { get; set; }

    [TestMethod]
    public async Task SignalShowsGoOnlyWhenTheLastPointIsReported()
    {
        await using var yard = await Yard.StartAsync(TestContext.CancellationToken);

        yard.Enter("2131#");
        await yard.Until(() => yard.Has(TrainRouteResultType.BeingSet));
        Assert.HasCount(2, yard.Controller.Commands, "the points are commanded at once");
        Assert.IsTrue(yard.Lockings.IsLocked(new PointCommand(1, PointPosition.Diverging)), "a point under way is held for the route");

        yard.Positions.Report(1, PointPosition.Straight);
        yard.Positions.Report(2, PointPosition.Straight);
        await yard.Settle();
        Assert.IsFalse(yard.Has(TrainRouteResultType.Set), "point 2 is reported in the wrong position");
        Assert.IsEmpty(yard.Controller.SignalCommands);

        yard.Positions.Report(2, PointPosition.Diverging);
        await yard.Until(() => yard.Has(TrainRouteResultType.Set));
        Assert.AreSequenceEqual([(21, SignalState.Go), (31, SignalState.Go)], yard.Controller.SignalCommands.Select(c => (c.SignalNumber, c.State)));
        Assert.IsEmpty(yard.Lockings.RoutesBeingSet);
    }

    [TestMethod]
    public async Task RouteIsSetAtOnceWhenItsPointsAlreadyStandRight()
    {
        await using var yard = await Yard.StartAsync(TestContext.CancellationToken);
        yard.Positions.Report(1, PointPosition.Straight);
        yard.Positions.Report(2, PointPosition.Diverging);

        yard.Enter("2131#");

        await yard.Until(() => yard.Has(TrainRouteResultType.Set));
    }

    [TestMethod]
    public async Task PointThatLeavesItsPositionBeforeTheLastArrivesIsWaitedForAgain()
    {
        await using var yard = await Yard.StartAsync(TestContext.CancellationToken);
        yard.Enter("2131#");
        await yard.Until(() => yard.Has(TrainRouteResultType.BeingSet));

        yard.Positions.Report(1, PointPosition.Straight);
        yard.Positions.Report(1, PointPosition.Undefined);
        yard.Positions.Report(2, PointPosition.Diverging);
        await yard.Settle();

        Assert.IsFalse(yard.Has(TrainRouteResultType.Set));
    }

    [TestMethod]
    [DataRow("31/")]
    [DataRow("21/")]
    [DataRow("//")]
    [DataRow("**")]
    public async Task WaitingRouteThatIsGivenUpIsNeverSet(string command)
    {
        await using var yard = await Yard.StartAsync(TestContext.CancellationToken);
        yard.Enter("2131#");
        await yard.Until(() => yard.Has(TrainRouteResultType.BeingSet));

        yard.Enter(command);
        await yard.Until(() => yard.Has(TrainRouteResultType.Cleared));
        Assert.IsEmpty(yard.Lockings.CurrentRoutes);
        Assert.IsFalse(yard.Lockings.IsLocked(new PointCommand(1, PointPosition.Diverging)));

        yard.Positions.Report(1, PointPosition.Straight);
        yard.Positions.Report(2, PointPosition.Diverging);
        await yard.Settle();
        Assert.IsFalse(yard.Has(TrainRouteResultType.Set));
        Assert.IsFalse(yard.Controller.SignalCommands.Any(c => c.State == SignalState.Go));
    }

    [TestMethod]
    public async Task RouteIsSetAlsoWhenAnotherStationIsBeingWorked()
    {
        await using var yard = await Yard.StartAsync(TestContext.CancellationToken);
        yard.Enter("2131#");
        await yard.Until(() => yard.Has(TrainRouteResultType.BeingSet));
        yard.Enter("1", OtherStation);
        await yard.Settle();

        yard.Positions.Report(1, PointPosition.Straight);
        yard.Positions.Report(2, PointPosition.Diverging);

        await yard.Until(() => yard.Has(TrainRouteResultType.Set));
        Assert.AreEqual(Station, yard.Results.Single(r => r.ResultType == TrainRouteResultType.Set).StationName);
        yard.Enter("+", OtherStation);
        await yard.Until(() => yard.Controller.Commands.Count == 3);
    }

    [TestMethod]
    public async Task DiagramNamesThePointsAWaitingRouteLacks()
    {
        await using var yard = await Yard.StartAsync(TestContext.CancellationToken);
        yard.Enter("2131#");
        await yard.Until(() => yard.Has(TrainRouteResultType.BeingSet));
        Assert.Contains("21.31 (1, 2)</tspan>", await yard.RenderAsync());

        yard.Positions.Report(1, PointPosition.Straight);
        Assert.Contains("21.31 (2)</tspan>", await yard.RenderAsync());

        yard.Positions.Report(2, PointPosition.Diverging);
        await yard.Until(() => yard.Has(TrainRouteResultType.Set));
        Assert.DoesNotContain("21.31", await yard.RenderAsync());
    }

    [TestMethod]
    public void PointWithoutAddressIsNotWaitedFor()
    {
        var points = new Dictionary<int, Point> { [1] = new(1, [801], [801], 0), [2] = new(2, [], [], 0) };
        var route = new TrainRouteCommand(21, 31, TrainRouteState.SetMain,
            [new(1, PointPosition.Straight), new(2, PointPosition.Straight), new(3, PointPosition.Straight, IsOnRoute: false)]);

        Assert.AreSequenceEqual([1], route.PointsAwaited(points, _ => PointPosition.Undefined));
    }

    /// <summary>
    /// A station file could make a route impossible to set, by having it command one address both ways.
    /// Here every motor and its feedback answer each command.
    /// </summary>
    [TestMethod]
    [DataRow("Munkeröd.txt")]
    [DataRow("Rotebro.txt")]
    [DataRow("Steinsnes.txt")]
    // Points 302 and 304 are given the same address in the file, and these routes need them to differ.
    [DataRow("Öxnered.txt", "305-327", "370-412")]
    public async Task EveryRouteOfAShippedStationCanBeReportedInPosition(string fileName, params string[] knownFaults)
    {
        var station = new UnifiedStationParser().Parse(StationFiles.Read(fileName));
        using var yardData = new TestYardDataService { AvailableStations = [Station] };
        foreach (var point in station.Points) yardData.AddPoint(point);
        var points = station.Points.ToDictionary(p => p.Number);
        var notifications = new TestNotifications();
        using var positions = new AccessoryPointPositionService(notifications, yardData, NullLogger<AccessoryPointPositionService>.Instance);
        await positions.StartAsync(TestContext.CancellationToken);
        var observer = await notifications.Subscribed.WaitAsync(TestContext.CancellationToken);

        List<string> faults = [];
        foreach (var route in station.TrainRoutes.Where(route => !knownFaults.Contains($"{route.FromSignal}-{route.ToSignal}")))
        {
            foreach (var command in route.PointCommands) Answer(command);
            var awaited = route.PointsAwaited(points, number => positions.GetPosition(Station, number));
            if (awaited.Count > 0) faults.Add($"{route.FromSignal}-{route.ToSignal} waits for {string.Join(", ", awaited)}");
        }

        await positions.StopAsync(TestContext.CancellationToken);
        Assert.IsEmpty(faults, string.Join(Environment.NewLine, faults));

        void Answer(PointCommand command)
        {
            foreach (var motor in points.AddressesFor(command.Number, command.Position))
            {
                Report(Math.Abs(motor), command.Position == PointPosition.Straight == motor > 0);
                foreach (var point in station.Points)
                {
                    if (point.FeedbackAddresses?.TryGetValue(Math.Abs(motor), out var feedback) == true)
                        Report(Math.Abs(feedback), command.Position == PointPosition.Straight == feedback > 0);
                }
            }
        }

        void Report(int address, bool isClosed) => observer.OnNext(new AccessoryNotification(
            Address.From((short)address), isClosed ? Position.ClosedOrGreen : Position.ThrownOrRed, DateTimeOffset.UnixEpoch));
    }

    /// <summary>A yard with route 21-31 over 1+ and 2-, where a point stands where the test reports it.</summary>
    private sealed class Yard : IAsyncDisposable
    {
        private readonly ServiceProvider _services;
        private readonly IHostedService _inputs;
        private readonly CancellationToken _cancellationToken;
        private readonly ConcurrentQueue<TrainRouteResult> _results = new();

        private Yard(CancellationToken cancellationToken)
        {
            _cancellationToken = cancellationToken;
            var services = new ServiceCollection().AddServices();
            services.Replace(ServiceDescriptor.Singleton<IPointPositionService>(Positions));
            _services = services.BuildServiceProvider();
            _inputs = _services.GetRequiredService<IHostedService>();
            _services.GetRequiredService<ITrainRouteNotificationService>().RouteChanged += _results.Enqueue;

            var yardData = _services.GetRequiredService<TestYardDataService>();
            yardData.CurrentStationName = Station;
            yardData.AddPoint(1, [801], 0);
            yardData.AddPoint(2, [802], 0);
            yardData.AddSignal(new Signal("21", 500) { Type = SignalType.InboundMain });
            yardData.AddSignal(new Signal("31", 501) { Type = SignalType.OutboundMain });
            yardData.AddTrainRoute(new TrainRouteCommand(21, 31, TrainRouteState.Unset,
                [new PointCommand(1, PointPosition.Straight), new PointCommand(2, PointPosition.Diverging, IsOnRoute: false)]));
        }

        public ReportedPositions Positions { get; } = new();
        public IReadOnlyCollection<TrainRouteResult> Results => _results;
        public TestYardController Controller => (TestYardController)_services.GetRequiredService<IYardController>();
        public TrainRouteLockings Lockings => _services.GetRequiredService<TrainRouteLockingsManager>().GetForStation(Station);

        public static async Task<Yard> StartAsync(CancellationToken cancellationToken)
        {
            var yard = new Yard(cancellationToken);
            await yard._inputs.StartAsync(cancellationToken);
            return yard;
        }

        public void Enter(string keys, string station = Station) =>
            _services.GetRequiredService<TestKeyReader>().AddKeys(keys, station);

        public async Task<string> RenderAsync()
        {
            await using var renderer = new HtmlRenderer(_services, NullLoggerFactory.Instance);
            return await renderer.Dispatcher.InvokeAsync(async () =>
            {
                var view = await renderer.RenderComponentAsync<YardView>(ParameterView.FromDictionary(new Dictionary<string, object?>
                {
                    [nameof(YardView.Topology)] = YardTopology.Empty,
                    [nameof(YardView.StationName)] = Station,
                }));
                return view.ToHtmlString();
            });
        }

        public bool Has(TrainRouteResultType type) => _results.Any(result => result.ResultType == type);

        public async Task Until(Func<bool> condition)
        {
            for (var i = 0; i < 500 && !condition(); i++) await Task.Delay(10, _cancellationToken);
            Assert.IsTrue(condition(), "it did not happen in time");
        }

        /// <summary>Long enough for the input loop to act on what it was told, which is what must not happen.</summary>
        public Task Settle() => Task.Delay(400, _cancellationToken);

        public async ValueTask DisposeAsync()
        {
            await _inputs.StopAsync(CancellationToken.None);
            await _services.DisposeAsync();
        }
    }

    private sealed class ReportedPositions : IPointPositionService
    {
        private readonly ConcurrentDictionary<int, PointPosition> _positions = new();

        public event Action<PointPositionFeedback>? PositionChanged;

        public void Report(int number, PointPosition position)
        {
            _positions[number] = position;
            PositionChanged?.Invoke(new PointPositionFeedback(Station, number, position));
        }

        public PointPosition GetPosition(string stationName, int pointNumber) => _positions.GetValueOrDefault(pointNumber);
        public PointPosition GetPosition(string stationName, int pointNumber, char subPoint) => GetPosition(stationName, pointNumber);
        public IReadOnlyDictionary<int, PointPosition> GetAllPositions(string stationName) => _positions;
    }
}
