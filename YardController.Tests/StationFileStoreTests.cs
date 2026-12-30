using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Tellurian.Trains.YardController.Model.Control;
using YardController.Web.Services;
using YardController.Web.Services.Data;

namespace YardController.Tests;

/// <summary>Station files replaced on disk, and the station loaded again from them.</summary>
[TestClass]
public sealed class StationFileStoreTests
{
    private const string Station = "Testby";
    private const string Original = """
        Testby
        ' Kept as it is
        [Tracks]
        2.0-2.10
        [Signals]
        2.2:21>:u
        2.8:31>:u
        [OccupancySections]
        [Routes]
        21-31
        """;

    private static readonly string Edited = Original.Replace("2.8:31>:u", "2.8:33>:u", StringComparison.Ordinal).Replace("21-31", "21-33", StringComparison.Ordinal);

    [TestMethod]
    public async Task AnAppliedStationIsWrittenBackedUpAndLoaded()
    {
        using var yard = await TestYard.CreateAsync(Original);

        Assert.AreEqual(StationApplyOutcome.Applied, await yard.Store.ApplyAsync(Station, Original, Edited));

        Assert.AreEqual(Edited, yard.FileText);
        Assert.AreEqual(Original, await File.ReadAllTextAsync(yard.Backups.Single()));
        Assert.AreEqual("33", yard.Data.GetStationData(Station)!.Topology.Signals[1].Name);
    }

    [TestMethod]
    public async Task AByteOrderMarkIsKept()
    {
        using var yard = await TestYard.CreateAsync($"\uFEFF{Original}");
        var text = await yard.Store.ReadAsync(Station);

        await yard.Store.ApplyAsync(Station, text!, text!.Replace("31", "33", StringComparison.Ordinal));

        Assert.AreSequenceEqual(Encoding.UTF8.GetBytes($"\uFEFF{Edited}"), await File.ReadAllBytesAsync(yard.FilePath));
    }

    [TestMethod]
    public async Task AFileInAnotherEncodingIsNotOpened()
    {
        using var yard = await TestYard.CreateAsync(Original);
        await File.WriteAllBytesAsync(yard.FilePath, Encoding.Latin1.GetBytes("Öxnered\n[Tracks]\n2.0-2.10"));

        Assert.IsNull(await yard.Store.ReadAsync(Station));
        Assert.IsNull(await yard.Store.ReadAsync("Elsewhere"));
    }

    [TestMethod]
    public async Task NothingIsWrittenUnlessDesignIsAllowed()
    {
        using var yard = await TestYard.CreateAsync(Original, allowDesign: false);

        Assert.AreEqual(StationApplyOutcome.NotAllowed, await yard.Store.ApplyAsync(Station, Original, Edited, overwrite: true));
        AssertUntouched(yard);
    }

    [TestMethod]
    public async Task ARouteThatIsSetStandsInTheWay()
    {
        using var yard = await TestYard.CreateAsync(Original);
        yard.Lockings.GetForStation(Station).ReserveLocks(new TrainRouteCommand(21, 31, TrainRouteState.SetMain, []));

        Assert.AreEqual(StationApplyOutcome.YardInUse, await yard.Store.ApplyAsync(Station, Original, Edited, overwrite: true));
        Assert.AreEqual(new StationObstacle(StationObstacleKind.RouteSet, "21-31"), yard.Store.ObstaclesAt(Station).Single());
        AssertUntouched(yard);
    }

    [TestMethod]
    public async Task AQueuedRouteAndAReleasedAreaStandInTheWay()
    {
        using var yard = await TestYard.CreateAsync(Original);
        yard.Lockings.GetForStation(Station).QueuedRouteCount = 2;
        yard.Areas.SetState(Station, 4, ShuntingAreaState.Released);

        Assert.AreEqual(StationApplyOutcome.YardInUse, await yard.Store.ApplyAsync(Station, Original, Edited));
        Assert.AreSequenceEqual(
            [new StationObstacle(StationObstacleKind.RoutesQueued, "2"), new StationObstacle(StationObstacleKind.ShuntingAreaReleased, "4")],
            yard.Store.ObstaclesAt(Station).ToList());
        Assert.IsEmpty(yard.Store.ObstaclesAt("Elsewhere"), "Another station is not concerned");
    }

    [TestMethod]
    public async Task AFileChangedMeanwhileIsOnlyOverwrittenOnRequest()
    {
        using var yard = await TestYard.CreateAsync(Original);
        var changed = $"{Original}\n' Changed by hand";
        await File.WriteAllTextAsync(yard.FilePath, changed);

        Assert.AreEqual(StationApplyOutcome.ChangedOnDisk, await yard.Store.ApplyAsync(Station, Original, Edited));
        Assert.AreEqual(changed, yard.FileText);

        Assert.AreEqual(StationApplyOutcome.Applied, await yard.Store.ApplyAsync(Station, Original, Edited, overwrite: true));
        Assert.AreEqual(Edited, yard.FileText);
        Assert.AreEqual(changed, await File.ReadAllTextAsync(yard.Backups.Single()), "The other version is in the backup");
    }

    [TestMethod]
    [DataRow("2.8:21>:u")]
    [DataRow("2.8:31>:u\n[Points]\n2.4(1>)-3.5  @801  &?:2+")]
    public async Task AStationThatWouldNotLoadIsNotWritten(string signals)
    {
        using var yard = await TestYard.CreateAsync(Original);

        Assert.AreEqual(StationApplyOutcome.Faulty, await yard.Store.ApplyAsync(Station, Original, Original.Replace("2.8:31>:u", signals, StringComparison.Ordinal)));
        AssertUntouched(yard);
    }

    [TestMethod]
    public async Task TheTenLatestBackupsAreKeptAndOtherFilesLeftAlone()
    {
        using var yard = await TestYard.CreateAsync(Original);
        var folder = Directory.CreateDirectory(Path.Combine(yard.Folder, "Backup")).FullName;
        string[] others = ["Testby.before the meeting.txt", "Testby.txt", "Testby 2.20260101-000000000.txt"];
        foreach (var name in others) await File.WriteAllTextAsync(Path.Combine(folder, name), "Mine");

        var text = Original;
        for (var i = 1; i <= 12; i++)
        {
            var next = $"{Original}\n' Version {i}";
            Assert.AreEqual(StationApplyOutcome.Applied, await yard.Store.ApplyAsync(Station, text, next));
            text = next;
            yard.Time.Advance(TimeSpan.FromSeconds(1));
        }

        var backups = yard.Backups.Where(path => !others.Contains(Path.GetFileName(path))).Order(StringComparer.Ordinal).ToList();
        Assert.HasCount(10, backups);
        Assert.EndsWith("' Version 2", await File.ReadAllTextAsync(backups[0]));
        Assert.HasCount(13, yard.Backups);
    }

    [TestMethod]
    [DataRow("", true)]
    [DataRow("\n[Routes]", false)]
    public async Task AStationWithoutASectionForRoutesGetsThem(string section, bool isDeduced)
    {
        var text = $"Testby\n[Tracks]\n2.0-2.10\n[Signals]\n2.2:21>:u\n2.8:31>:u\n[OccupancySections]{section}";
        using var yard = await TestYard.CreateAsync(text);

        var routes = yard.Data.GetStationData(Station)!.TrainRoutes;

        Assert.HasCount(isDeduced ? 1 : 0, routes);
        if (isDeduced)
        {
            Assert.StartsWith(text, yard.FileText);
            Assert.EndsWith("\n21-31\n", yard.FileText);
        }
        else
        {
            Assert.AreEqual(text, yard.FileText);
        }
    }

    private static void AssertUntouched(TestYard yard)
    {
        Assert.AreEqual(Original, yard.FileText);
        Assert.IsEmpty(yard.Backups);
    }

    private sealed class TestYard : IDisposable
    {
        private readonly StationFileStore _store;

        private TestYard(string folder, bool allowDesign)
        {
            Folder = folder;
            var settings = Options.Create(new StationSettings { AllowDesign = allowDesign, Stations = [new StationConfig { Name = Station, DataFolder = FilePath }] });
            Data = new YardDataService(settings, NullLogger<YardDataService>.Instance, NullLoggerFactory.Instance);
            _store = new StationFileStore(settings, Data, Lockings, Areas, Time, NullLogger<StationFileStore>.Instance);
        }

        public string Folder { get; }
        public string FilePath => Path.Combine(Folder, $"{Station}.txt");
        public string FileText => File.ReadAllText(FilePath);
        public IReadOnlyList<string> Backups => Directory.Exists(Path.Combine(Folder, "Backup")) ? Directory.GetFiles(Path.Combine(Folder, "Backup")) : [];
        public YardDataService Data { get; }
        public IStationFileStore Store => _store;
        public TrainRouteLockingsManager Lockings { get; } = new(NullLoggerFactory.Instance);
        public ShuntingAreaService Areas { get; } = new();
        public SteppedTime Time { get; } = new();

        public static async Task<TestYard> CreateAsync(string text, bool allowDesign = true)
        {
            var yard = new TestYard(Directory.CreateTempSubdirectory("station").FullName, allowDesign);
            await File.WriteAllTextAsync(yard.FilePath, text, new UTF8Encoding(false));
            await yard.Data.InitializeAsync();
            return yard;
        }

        public void Dispose()
        {
            _store.Dispose();
            Data.Dispose();
            Directory.Delete(Folder, recursive: true);
        }
    }

    private sealed class SteppedTime : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan step) => _now += step;
    }
}
