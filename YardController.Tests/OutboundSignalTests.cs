using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tellurian.Trains.YardController.Model;
using Tellurian.Trains.YardController.Model.Control;
using YardController.Web.Services;
using YardController.Web.Services.Testing;

namespace YardController.Tests;

/// <summary>A train route to an outbound signal gives it go while the stretch beyond it is free.</summary>
[TestClass]
public sealed class OutboundSignalTests
{
    private const string Station = "TestStation";
    private const int Outbound = 81;
    private const int StretchBeyond = 3;
    private const string ThroughStation = """
        TestStation

        [Tracks]
        1.0-1.5-1.10-1.15

        [Signals]
        1.5:21>:i
        1.10:81>:u

        [OccupancySections]
        1:1.0,1.5
        2:1.5,1.10
        3:1.10,1.15

        [Routes]
        21-81
        """;

    public required TestContext TestContext { get; set; }

    [TestMethod]
    public async Task ShowsGoWhenTheStretchBeyondIsFree()
    {
        await using var yard = await Yard.StartAsync(TestContext.CancellationToken);
        yard.Enter("2181#");
        await yard.UntilOutboundIs(SignalState.Go);
    }

    [TestMethod]
    public async Task WaitsForTheStretchBeyondToBecomeFree()
    {
        await using var yard = await Yard.StartAsync(TestContext.CancellationToken);
        yard.Occupancy.SetOccupied(Station, StretchBeyond, true);
        yard.Enter("2181#");
        await yard.UntilIs(21, SignalState.Go);
        await yard.Settle();
        Assert.IsNull(yard.StateOf(Outbound));

        yard.Occupancy.SetOccupied(Station, StretchBeyond, false);
        await yard.UntilOutboundIs(SignalState.Go);
    }

    [TestMethod]
    public async Task WaitsForTheTrainNumberBeyondToGo()
    {
        await using var yard = await Yard.StartAsync(TestContext.CancellationToken);
        yard.TrainNumbers.AssignTrainNumber(Station, StretchBeyond, "1234");
        yard.Enter("2181#");
        await yard.UntilIs(21, SignalState.Go);
        await yard.Settle();
        Assert.IsNull(yard.StateOf(Outbound));

        yard.TrainNumbers.RemoveTrainNumber(Station, StretchBeyond);
        await yard.UntilOutboundIs(SignalState.Go);
    }

    [TestMethod]
    public async Task GoesToStopBehindTheTrainAndStaysThere()
    {
        await using var yard = await Yard.StartAsync(TestContext.CancellationToken);
        yard.Enter("2181#");
        await yard.UntilOutboundIs(SignalState.Go);

        yard.Occupancy.SetOccupied(Station, StretchBeyond, true);
        await yard.UntilOutboundIs(SignalState.Stop);

        yard.Occupancy.SetOccupied(Station, StretchBeyond, false);
        await yard.Settle();
        Assert.AreEqual(SignalState.Stop, yard.StateOf(Outbound), "the train the route was set for has left");
    }

    [TestMethod]
    [DataRow("81/", 0)]
    [DataRow("81/", 30)]
    [DataRow("//", 0)]
    [DataRow("//", 30)]
    public async Task GoesToStopWithTheRoute(string command, int lockReleaseDelay)
    {
        await using var yard = await Yard.StartAsync(TestContext.CancellationToken, lockReleaseDelay);
        yard.Enter("2181#");
        await yard.UntilOutboundIs(SignalState.Go);
        yard.Enter(command);
        await yard.UntilOutboundIs(SignalState.Stop);
    }

    [TestMethod]
    [DataRow("81/")]
    [DataRow("//")]
    [DataRow("**")]
    [DataRow("S81-")]
    public async Task IsNotGivenGoAfterTheDispatcherHasStoppedIt(string command)
    {
        // With the delay, a route being released still stands when the stretch becomes free.
        await using var yard = await Yard.StartAsync(TestContext.CancellationToken, lockReleaseDelay: 30);
        yard.Occupancy.SetOccupied(Station, StretchBeyond, true);
        yard.Enter("2181#");
        await yard.UntilIs(21, SignalState.Go);
        yard.Enter(command);
        await yard.Settle();

        yard.Occupancy.SetOccupied(Station, StretchBeyond, false);
        await yard.Settle();
        Assert.AreNotEqual(SignalState.Go, yard.StateOf(Outbound));
    }

    [TestMethod]
    public async Task StaysAtStopForAShuntingRoute()
    {
        await using var yard = await Yard.StartAsync(TestContext.CancellationToken);
        yard.Enter("2181*");
        await yard.Until(() => yard.Lockings.StandingRoutes.Any());
        await yard.Settle();
        Assert.IsNull(yard.StateOf(Outbound));
    }

    [TestMethod]
    public async Task ShowsGoWithoutAStretchBeyond()
    {
        await using var yard = await Yard.StartAsync(TestContext.CancellationToken, file: ThroughStation.Replace("3:1.10,1.15", "", StringComparison.Ordinal));
        yard.Enter("2181#");
        await yard.UntilOutboundIs(SignalState.Go);
    }

    [TestMethod]
    public async Task WaitsForAStretchBeyondThatEndsBeforeTheEdge()
    {
        await using var yard = await Yard.StartAsync(TestContext.CancellationToken,
            file: ThroughStation.Replace("1.10-1.15", "1.10-1.12-1.15", StringComparison.Ordinal).Replace("3:1.10,1.15", "3:1.10,1.12", StringComparison.Ordinal));
        yard.Occupancy.SetOccupied(Station, StretchBeyond, true);
        yard.Enter("2181#");
        await yard.UntilIs(21, SignalState.Go);
        await yard.Settle();
        Assert.IsNull(yard.StateOf(Outbound));

        yard.Occupancy.SetOccupied(Station, StretchBeyond, false);
        await yard.UntilOutboundIs(SignalState.Go);
    }

    [TestMethod]
    public async Task StaysAtStopWhereRoutesContinueFromIt()
    {
        await using var yard = await Yard.StartAsync(TestContext.CancellationToken,
            file: ThroughStation.Replace("1.10:81>:u", "1.10:81>:u\n1.12:91>:f", StringComparison.Ordinal)
                .Replace("1.10-1.15", "1.10-1.12-1.15", StringComparison.Ordinal) + "\n81-91");
        Assert.HasCount(2, yard.Routes);
        yard.Enter("2181#");
        await yard.UntilIs(21, SignalState.Go);
        await yard.Settle();
        Assert.IsNull(yard.StateOf(Outbound));
    }

    private sealed class Yard : IAsyncDisposable
    {
        private readonly ServiceProvider _services = ServiceProvider.InstanceForTesting;
        private readonly IHostedService _inputs;
        private readonly CancellationToken _cancellationToken;

        private Yard(string file, int lockReleaseDelay, CancellationToken cancellationToken)
        {
            _cancellationToken = cancellationToken;
            var station = new UnifiedStationParser().Parse(file);
            var data = _services.GetRequiredService<TestYardDataService>();
            data.CurrentStationName = Station;
            data.LockReleaseDelaySeconds = lockReleaseDelay;
            data.SetTopology(station.Topology);
            foreach (var section in station.OccupancySections) data.AddOccupancySection(section);
            foreach (var route in station.TrainRoutes) data.AddTrainRoute(route);
            data.AddSignal(new Signal("21", 500) { Type = SignalType.InboundMain });
            data.AddSignal(new Signal("81", 501) { Type = SignalType.OutboundMain });
            _inputs = _services.GetRequiredService<IHostedService>();
        }

        public IReadOnlyList<TrainRouteCommand> Routes => _services.GetRequiredService<TestYardDataService>().TrainRoutes;
        public IOccupancySectionService Occupancy => _services.GetRequiredService<IOccupancySectionService>();
        public ITrainNumberService TrainNumbers => _services.GetRequiredService<ITrainNumberService>();
        public TrainRouteLockings Lockings => _services.GetRequiredService<TrainRouteLockingsManager>().GetForStation(Station);

        public static async Task<Yard> StartAsync(CancellationToken cancellationToken, int lockReleaseDelay = 0, string file = ThroughStation)
        {
            var yard = new Yard(file, lockReleaseDelay, cancellationToken);
            await yard._inputs.StartAsync(cancellationToken);
            return yard;
        }

        public void Enter(string keys) => _services.GetRequiredService<TestKeyReader>().AddKeys(keys, Station);

        /// <summary>What the signal was last told to show, or null if it was told nothing.</summary>
        public SignalState? StateOf(int signalNumber) =>
            ((TestYardController)_services.GetRequiredService<IYardController>()).SignalCommands
                .ToArray().LastOrDefault(command => command.SignalNumber == signalNumber)?.State;

        public Task UntilOutboundIs(SignalState state) => UntilIs(Outbound, state);

        public Task UntilIs(int signalNumber, SignalState state) => Until(() => StateOf(signalNumber) == state);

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
}
