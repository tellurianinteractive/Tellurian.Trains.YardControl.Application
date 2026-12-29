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
            [new PointPositionSource(940, true, 'a'), new PointPositionSource(843, false, 'b')],
            point.PositionSources);
    }

    [TestMethod]
    public void FeedbackSignInADivergingGroupIsItsOwn()
    {
        var point = ParsePoint("(830)+(830,835;935)-");

        Assert.AreSequenceEqual([830, 835], point.DivergingAddresses);
        Assert.AreSequenceEqual([new PointPositionSource(935, false, null)], point.PositionSources);
    }

    [TestMethod]
    [DataRow("840;")]
    [DataRow("840;x")]
    [DataRow("840;0")]
    [DataRow("840;40000")]
    [DataRow("840;940;941")]
    public void InvalidFeedbackAddressFallsBackToTheMotorAddress(string addresses)
    {
        var point = ParsePoint(addresses);

        Assert.AreSequenceEqual([840], point.StraightAddresses);
        Assert.AreSequenceEqual([new PointPositionSource(840, false, null)], point.PositionSources);
    }

    [TestMethod]
    [DataRow("840a;940,-843b;-943")]
    [DataRow("840;940,843")]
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

    private static AccessoryNotification Notify(short address, Position position) =>
        new(Address.From(address), position, DateTimeOffset.UnixEpoch);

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
