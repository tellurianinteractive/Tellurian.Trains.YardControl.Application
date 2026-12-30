using Microsoft.Extensions.Logging.Abstractions;
using Tellurian.Trains.Communications.Interfaces.Detectors;
using Tellurian.Trains.YardController.Model;
using YardController.Web.Services;
using YardController.Web.Services.Testing;

namespace YardController.Tests;

[TestClass]
public sealed class DetectorFeedbackTests
{
    private const string Station = "TestStation";

    public required TestContext TestContext { get; set; }

    [TestMethod]
    [DataRow("1150", true, DisplayName = "high is occupied")]
    [DataRow("-1150", false, DisplayName = "a minus sign makes low occupied")]
    public async Task StretchIsOccupiedAtTheLevelItsAddressSays(string address, bool levelWhenOccupied)
    {
        using var yardData = new TestYardDataService { AvailableStations = [Station] };
        foreach (var section in Parse(address).OccupancySections) yardData.AddOccupancySection(section);
        var notifications = new TestNotifications();
        using var service = new AccessoryOccupancySectionService(notifications, yardData, NullLogger<AccessoryOccupancySectionService>.Instance);
        await service.StartAsync(TestContext.CancellationToken);
        var observer = await notifications.Subscribed.WaitAsync(TestContext.CancellationToken);

        observer.OnNext(new OccupancyNotification(1150, levelWhenOccupied, DateTimeOffset.UnixEpoch));
        Assert.IsTrue(service.IsOccupied(Station, 1));

        observer.OnNext(new OccupancyNotification(1150, !levelWhenOccupied, DateTimeOffset.UnixEpoch));
        Assert.IsFalse(service.IsOccupied(Station, 1));

        await service.StopAsync(TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task StretchWithSeveralDetectorsIsOccupiedUntilAllReportItFree()
    {
        using var yardData = new TestYardDataService { AvailableStations = [Station] };
        foreach (var section in Parse("-1605,-1625").OccupancySections) yardData.AddOccupancySection(section);
        var notifications = new TestNotifications();
        using var service = new AccessoryOccupancySectionService(notifications, yardData, NullLogger<AccessoryOccupancySectionService>.Instance);
        await service.StartAsync(TestContext.CancellationToken);
        var observer = await notifications.Subscribed.WaitAsync(TestContext.CancellationToken);

        Report(1625, isHigh: false);
        Assert.IsTrue(service.IsOccupied(Station, 1), "the other detector has not reported");

        Report(1605, isHigh: false);
        Report(1625, isHigh: true);
        Assert.IsTrue(service.IsOccupied(Station, 1), "the train has moved on to the other detector");

        Report(1605, isHigh: true);
        Assert.IsFalse(service.IsOccupied(Station, 1));

        await service.StopAsync(TestContext.CancellationToken);

        void Report(ushort address, bool isHigh) => observer.OnNext(new OccupancyNotification(address, isHigh, DateTimeOffset.UnixEpoch));
    }

    [TestMethod]
    [DataRow("1150")]
    [DataRow("-1150")]
    [DataRow("-1605,-1625")]
    public void WrittenAddressReadsBackTheSame(string address) =>
        Assert.Contains($"1:2.0,2.5  @{address}", UnifiedStationWriter.Write(Parse(address)));

    [TestMethod]
    [DataRow("0")]
    [DataRow("-70000")]
    [DataRow("x")]
    public void InvalidAddressLeavesTheStretchWithoutDetector(string address) =>
        Assert.IsFalse(Parse(address).OccupancySections.Single().HasAddress);

    private static UnifiedStationData Parse(string address) => new UnifiedStationParser().Parse($"""
        {Station}

        [Tracks]
        2.0-2.5

        [OccupancySections]
        1:2.0,2.5  @{address}
        """);
}
