using Microsoft.Extensions.Logging.Abstractions;
using Tellurian.Trains.Communications.Interfaces;
using Tellurian.Trains.Communications.Interfaces.Accessories;
using Tellurian.Trains.YardController.Model;
using Tellurian.Trains.YardController.Model.Control;
using Tellurian.Trains.YardController.Model.Control.Extensions;
using YardController.Web.Hardware;
using YardController.Web.Services;
using YardController.Web.Services.Testing;

namespace YardController.Tests;

[TestClass]
public sealed class PointFeedbackTests
{
    private const string Station = "TestStation";

    private static string MunkerödPath => Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "YardController.Web", "Data", "Munkeröd.txt"));

    public required TestContext TestContext { get; set; }

    [TestMethod]
    public void FeedbackAddressIsPairedWithItsMotorAddress()
    {
        var point = ParsePoint("840a;940,-843b;-943");

        Assert.AreSequenceEqual([840, -843], point.StraightAddresses);
        Assert.AreSequenceEqual([840, -843], point.DivergingAddresses);
        Assert.AreEqual(940, point.FeedbackAddresses![840]);
        Assert.AreEqual(-943, point.FeedbackAddresses[843]);
    }

    [TestMethod]
    public void WithoutFeedbackAddressTheMotorAddressesAreListenedTo()
    {
        var point = ParsePoint("840a,-843b");

        Assert.IsNull(point.FeedbackAddresses);
        Assert.AreSequenceEqual(
            [new PointPositionSource(840, false, 'a'), new PointPositionSource(843, true, 'b')],
            point.PositionSources);
    }

    [TestMethod]
    public void OnlyTheHalfWithFeedbackStopsListeningToItsMotors()
    {
        var point = ParsePoint("840a;-940,841a,843b");

        Assert.AreSequenceEqual(
            [new PointPositionSource(940, true, 'a', 941), new PointPositionSource(843, false, 'b')],
            point.PositionSources);
    }

    [TestMethod]
    public void FeedbackSignInADivergingGroupIsItsOwn()
    {
        var point = ParsePoint("(830)+(830,835;935)-");

        Assert.AreSequenceEqual([830, 835], point.DivergingAddresses);
        Assert.AreSequenceEqual([new PointPositionSource(935, false, null, 936)], point.PositionSources);
    }

    [TestMethod]
    [DataRow("840;")]
    [DataRow("840;x")]
    [DataRow("840;0")]
    [DataRow("840;40000")]
    [DataRow("840;940;941")]
    [DataRow("840;1000+")]
    [DataRow("840;1000+1001")]
    [DataRow("840;1000+1001+")]
    [DataRow("840;1000+1000-")]
    [DataRow("840;1000+40000-")]
    public void InvalidFeedbackAddressFallsBackToTheMotorAddress(string addresses)
    {
        var point = ParsePoint(addresses);

        Assert.AreSequenceEqual([840], point.StraightAddresses);
        Assert.AreSequenceEqual([new PointPositionSource(840, false, null)], point.PositionSources);
    }

    [TestMethod]
    [DataRow("840a;940,-843b;-943")]
    [DataRow("840;940,843")]
    [DataRow("14;1000+1001-")]
    [DataRow("14;1000-1001+")]
    [DataRow("(830a;1000+1001-,-836b)+(830a;1000+1001-,-836b,835;1003-1002+)-")]
    [DataRow("(830a;930,-836b)+(830a;930,-836b,835;-935)-")]
    public void WrittenAddressesReadBackTheSame(string addresses)
    {
        var data = Parse(addresses);

        var written = UnifiedStationWriter.Write(data);

        Assert.Contains($"@{addresses}", written);
    }

    [TestMethod]
    public void CommandsAndLocksGoToTheMotorAddressOnly()
    {
        var point = ParsePoint("840;940");
        var command = PointCommand.Create(1, PointPosition.Straight, point.StraightAddresses, 1000);

        Assert.AreSequenceEqual([Address.From(840)], command.ToAccessoryCommands().Select(c => c.Address));
        Assert.AreSequenceEqual([Address.From(1840)], command.ToLockAccessoryCommands().Select(c => c.Address));
    }

    [TestMethod]
    public async Task PositionFollowsTheFeedbackAddressAndNotTheMotorAddress()
    {
        using var yardData = new TestYardDataService { AvailableStations = [Station] };
        yardData.AddPoint(ParsePoint("840;-940"));
        var notifications = new TestNotifications();
        using var service = new AccessoryPointPositionService(notifications, yardData, NullLogger<AccessoryPointPositionService>.Instance);
        var reported = new List<PointPositionFeedback>();
        service.PositionChanged += reported.Add;
        await service.StartAsync(TestContext.CancellationToken);
        var observer = await notifications.Subscribed.WaitAsync(TestContext.CancellationToken);

        observer.OnNext(Notify(840, Position.ClosedOrGreen));

        Assert.AreEqual(PointPosition.Undefined, service.GetPosition(Station, 1));
        Assert.IsEmpty(reported);

        observer.OnNext(Notify(940, Position.ClosedOrGreen));
        Assert.AreEqual(PointPosition.Diverging, service.GetPosition(Station, 1));

        observer.OnNext(Notify(940, Position.ThrownOrRed));
        Assert.AreEqual(PointPosition.Straight, service.GetPosition(Station, 1));
        Assert.HasCount(2, reported);

        await service.StopAsync(TestContext.CancellationToken);
    }

    [TestMethod]
    [DataRow("14;1000")]
    [DataRow("14;1000+1001-")]
    [DataRow("14;1001-1000+")]
    public async Task PointStandsWhereExactlyOneEndPositionReportsIt(string addresses)
    {
        using var yardData = new TestYardDataService { AvailableStations = [Station] };
        yardData.AddPoint(ParsePoint(addresses));
        var notifications = new TestNotifications();
        using var service = new AccessoryPointPositionService(notifications, yardData, NullLogger<AccessoryPointPositionService>.Instance);
        await service.StartAsync(TestContext.CancellationToken);
        var observer = await notifications.Subscribed.WaitAsync(TestContext.CancellationToken);

        observer.OnNext(Notify(14, Position.ClosedOrGreen));
        Assert.AreEqual(PointPosition.Undefined, service.GetPosition(Station, 1), "the motor address only tells what was commanded");

        observer.OnNext(Input(1001, isHigh: true));
        Assert.AreEqual(PointPosition.Undefined, service.GetPosition(Station, 1), "it has only left the diverging end");

        observer.OnNext(Input(1000, isHigh: false));
        Assert.AreEqual(PointPosition.Straight, service.GetPosition(Station, 1));

        observer.OnNext(Input(1000, isHigh: true));
        Assert.AreEqual(PointPosition.Undefined, service.GetPosition(Station, 1), "it is moving");

        observer.OnNext(Input(1001, isHigh: false));
        Assert.AreEqual(PointPosition.Diverging, service.GetPosition(Station, 1));

        observer.OnNext(Input(1000, isHigh: false));
        Assert.AreEqual(PointPosition.Undefined, service.GetPosition(Station, 1), "both ends report it");

        await service.StopAsync(TestContext.CancellationToken);
    }

    [TestMethod]
    [DataRow("14;-1000", 1000, PointPosition.Diverging, DisplayName = "a negative address swaps the ends")]
    [DataRow("14;-1000", 1001, PointPosition.Straight, DisplayName = "a negative address swaps the ends, second address")]
    [DataRow("14;1000-1001+", 1000, PointPosition.Diverging)]
    [DataRow("14;1000-1001+", 1001, PointPosition.Straight)]
    [DataRow("14;1000+1007-", 1007, PointPosition.Diverging, DisplayName = "the pair need not be consecutive")]
    [DataRow("14;1000+1007-", 1001, PointPosition.Undefined, DisplayName = "the next address is not listened to beside a pair")]
    [DataRow("14", 14, PointPosition.Undefined, DisplayName = "an input report on a motor address says nothing")]
    public async Task EndPositionIsReadFromTheFeedbackAddressAndItsSign(string addresses, int reporting, PointPosition expected)
    {
        using var yardData = new TestYardDataService { AvailableStations = [Station] };
        yardData.AddPoint(ParsePoint(addresses));
        var notifications = new TestNotifications();
        using var service = new AccessoryPointPositionService(notifications, yardData, NullLogger<AccessoryPointPositionService>.Instance);
        await service.StartAsync(TestContext.CancellationToken);
        var observer = await notifications.Subscribed.WaitAsync(TestContext.CancellationToken);

        observer.OnNext(Input((short)reporting, isHigh: false));

        Assert.AreEqual(expected, service.GetPosition(Station, 1));

        await service.StopAsync(TestContext.CancellationToken);
    }

    [TestMethod]
    [DataRow("(830)+(830,835)-")]
    [DataRow("(830)+(835)-")]
    [DataRow("(830a,-836b)+(830a,-836b,835)-")]
    [DataRow("809a,-812b")]
    public async Task ReportsOfItsOwnCommandsPutTheWholePointWhereItWasSet(string addresses)
    {
        using var yardData = new TestYardDataService { AvailableStations = [Station] };
        var point = ParsePoint(addresses);
        yardData.AddPoint(point);
        var notifications = new TestNotifications();
        using var service = new AccessoryPointPositionService(notifications, yardData, NullLogger<AccessoryPointPositionService>.Instance);
        await service.StartAsync(TestContext.CancellationToken);
        var observer = await notifications.Subscribed.WaitAsync(TestContext.CancellationToken);

        foreach (var position in new[] { PointPosition.Diverging, PointPosition.Straight, PointPosition.Diverging })
        {
            var motors = position == PointPosition.Straight ? point.StraightAddresses : point.DivergingAddresses;
            foreach (var (address, command) in PointCommand.Create(1, position, motors).ToAccessoryCommands())
                observer.OnNext(new AccessoryNotification(address, command.Function, DateTimeOffset.UnixEpoch));

            Assert.AreEqual(position, service.GetPosition(Station, 1));
            Assert.AreEqual(position, service.GetAllPositions(Station)[1]);
        }

        await service.StopAsync(TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task WholePointIsUnknownUntilItsHalvesAgree()
    {
        using var yardData = new TestYardDataService { AvailableStations = [Station] };
        yardData.AddPoint(ParsePoint("809a,812b"));
        var notifications = new TestNotifications();
        using var service = new AccessoryPointPositionService(notifications, yardData, NullLogger<AccessoryPointPositionService>.Instance);
        await service.StartAsync(TestContext.CancellationToken);
        var observer = await notifications.Subscribed.WaitAsync(TestContext.CancellationToken);

        observer.OnNext(Notify(809, Position.ClosedOrGreen));
        Assert.AreEqual(PointPosition.Undefined, service.GetPosition(Station, 1), "half b has not reported");
        Assert.AreEqual(PointPosition.Undefined, service.GetPosition(Station, 1, 'b'));

        observer.OnNext(Notify(812, Position.ThrownOrRed));
        Assert.AreEqual(PointPosition.Undefined, service.GetPosition(Station, 1), "the halves differ");
        Assert.IsEmpty(service.GetAllPositions(Station));

        observer.OnNext(Notify(812, Position.ClosedOrGreen));
        Assert.AreEqual(PointPosition.Straight, service.GetPosition(Station, 1));

        await service.StopAsync(TestContext.CancellationToken);
    }

    [TestMethod]
    [DataRow(8, 29)]
    [DataRow(29, 8)]
    public async Task MunkerödCrossingIsClearOnceTheOtherPointHasReportedStraight(int governing, int other)
    {
        var station = await new UnifiedStationParser().ParseFileAsync(MunkerödPath);
        using var yardData = new TestYardDataService { AvailableStations = [Station] };
        foreach (var point in station.Points) yardData.AddPoint(point);
        var notifications = new TestNotifications();
        using var service = new AccessoryPointPositionService(notifications, yardData, NullLogger<AccessoryPointPositionService>.Instance);
        await service.StartAsync(TestContext.CancellationToken);
        var observer = await notifications.Subscribed.WaitAsync(TestContext.CancellationToken);
        var layingAWay = new PointCommand(governing, PointPosition.Diverging);

        Assert.IsNotEmpty(station.Topology.CrossingConditionsInTheWay(layingAWay, n => service.GetPosition(Station, n)));

        var otherPoint = station.Points.Single(p => p.Number == other);
        foreach (var (address, command) in PointCommand.Create(other, PointPosition.Straight, otherPoint.StraightAddresses).ToAccessoryCommands())
            observer.OnNext(new AccessoryNotification(address, command.Function, DateTimeOffset.UnixEpoch));

        Assert.IsEmpty(station.Topology.CrossingConditionsInTheWay(layingAWay, n => service.GetPosition(Station, n)));

        await service.StopAsync(TestContext.CancellationToken);
    }

    [TestMethod]
    public void SimulationReadsADivergingOnlyAddressTheSameWay()
    {
        using var yardData = new TestYardDataService { AvailableStations = [Station] };
        yardData.AddPoint(ParsePoint("(830)+(835)-"));
        yardData.AddPoint(2, [835]);
        var points = new PointNotificationService();
        using var service = new LoggingPointPositionService(points, new TrainRouteNotificationService(), yardData);

        points.NotifyPointSet(Station, PointCommand.Create(2, PointPosition.Diverging, [835]), "");

        Assert.AreEqual(PointPosition.Diverging, service.GetPosition(Station, 1));
    }

    private static AccessoryNotification Notify(short address, Position position) =>
        new(Address.From(address), position, DateTimeOffset.UnixEpoch);

    private static AccessoryInputNotification Input(short address, bool isHigh) =>
        new(Address.From(address), isHigh, isSwitchInput: true, DateTimeOffset.UnixEpoch);

    private static Point ParsePoint(string addresses) => Parse(addresses).Points.Single();

    private static UnifiedStationData Parse(string addresses) => new UnifiedStationParser().Parse($"""
        {Station}

        [Tracks]
        2.0-2.5
        3.0-3.5
        2.5-3.4

        [Points]
        2.5(<1)-3.4  @{addresses}
        """);

    private sealed class TestNotifications : IObservable<Notification>
    {
        private readonly TaskCompletionSource<IObserver<Notification>> _subscribed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<IObserver<Notification>> Subscribed => _subscribed.Task;

        public IDisposable Subscribe(IObserver<Notification> observer)
        {
            _subscribed.SetResult(observer);
            return new Subscription();
        }

        private sealed class Subscription : IDisposable
        {
            public void Dispose()
            {
            }
        }
    }
}
