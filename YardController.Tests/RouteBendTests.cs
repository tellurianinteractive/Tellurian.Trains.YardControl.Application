using Tellurian.Trains.YardController.Model;

namespace YardController.Tests;

[TestClass]
public class RouteBendTests
{
    private const string Crossing = """
        Crossing

        [Tracks]
        3.0-3.2-3.4
        5.1-4.2-3.2-2.2-1.3

        """;

    [TestMethod]
    [DataRow("3.0", "3.4", true, true, DisplayName = "Straight over the crossing, rightwards")]
    [DataRow("3.4", "3.0", false, true, DisplayName = "Straight over the crossing, leftwards")]
    [DataRow("5.1", "1.3", true, true, DisplayName = "Up the vertical track, with 45 degree bends")]
    [DataRow("1.3", "5.1", false, true, DisplayName = "Down the vertical track, with 45 degree bends")]
    [DataRow("3.0", "1.3", true, false, DisplayName = "From the level track to the vertical one")]
    [DataRow("5.1", "3.4", true, false, DisplayName = "From the vertical track to the level one")]
    [DataRow("1.3", "3.0", false, false, DisplayName = "From the vertical track to the level one, leftwards")]
    public void FindRoutePath_NeverTurns90DegreesOrMore(string from, string to, bool drivesRight, bool isFound)
    {
        var topology = new UnifiedStationParser().Parse(Crossing).Topology;

        var path = topology.Graph.FindRoutePath(GridCoordinate.Parse(from), GridCoordinate.Parse(to), drivesRight, topology.Points);

        Assert.AreEqual(isFound, path.Count > 0);
    }

    [TestMethod]
    [DataRow("", "3.4", true, DisplayName = "Plain crossing: straight through")]
    [DataRow("", "2.3", false, DisplayName = "Plain crossing: no change of track, not even by 45 degrees")]
    [DataRow("3.2(1>)-2.3", "3.4", true, DisplayName = "Slip: straight through")]
    [DataRow("3.2(1>)-2.3", "2.3", true, DisplayName = "Slip: change of track over the point")]
    public void FindRoutePath_ChangesTrackAtACrossingOnlyOverAPoint(string point, string to, bool isFound)
    {
        var topology = new UnifiedStationParser().Parse($"""
            Slip

            [Tracks]
            3.0-3.2-3.4
            4.1-3.2-2.3

            [Points]
            {point}

            """).Topology;

        var path = topology.Graph.FindRoutePath(GridCoordinate.Parse("3.0"), GridCoordinate.Parse(to), true, topology.Points);

        Assert.AreEqual(isFound, path.Count > 0);
    }

    [TestMethod]
    [DataRow("3.0-3.1-1.2-1.3", "3.0", "1.3", true, true, DisplayName = "Steeper than 45 degrees")]
    [DataRow("3.0-3.1-1.2-1.3", "1.3", "3.0", false, true, DisplayName = "Steeper than 45 degrees, leftwards")]
    [DataRow("3.0-3.1-2.1", "3.0", "2.1", true, false, DisplayName = "Exactly 90 degrees")]
    public void FindRoutePath_MayTurnLessThan90Degrees(string track, string from, string to, bool drivesRight, bool isFound)
    {
        var topology = new UnifiedStationParser().Parse($"""
            Bend

            [Tracks]
            {track}

            """).Topology;

        var path = topology.Graph.FindRoutePath(GridCoordinate.Parse(from), GridCoordinate.Parse(to), drivesRight, topology.Points);

        Assert.AreEqual(isFound, path.Count > 0);
    }

    [TestMethod]
    [DataRow("1.0", "4.3", true, DisplayName = "Down over the crossing, with a bend")]
    [DataRow("3.0", "1.3", true, DisplayName = "Up over the crossing, with a bend")]
    [DataRow("1.0", "1.3", false, DisplayName = "From the upper track back to the upper one")]
    [DataRow("3.0", "4.3", false, DisplayName = "From the lower track back to the lower one")]
    public void ACrossingWithABend_LeadsOnlyToTheOppositeTrack(string from, string to, bool isFound)
    {
        var topology = new UnifiedStationParser().Parse("""
            Bent crossing

            [Tracks]
            1.0-2.1-4.3
            3.0-2.1-1.3

            """).Topology;
        var (start, end) = (GridCoordinate.Parse(from), GridCoordinate.Parse(to));

        var path = topology.Graph.FindRoutePath(start, end, true, topology.Points);
        var stretches = topology.DeriveOccupancySections();

        Assert.AreEqual(isFound, path.Count > 0);
        Assert.AreEqual(isFound, stretches.Any(stretch => stretch.From == start && stretch.To == end));
    }

    [TestMethod]
    [DataRow("Munkeröd.txt")]
    [DataRow("Rotebro.txt")]
    [DataRow("Steinsnes.txt")]
    [DataRow("Öxnered.txt")]
    public void AnInsertedRowOrColumn_LeavesEveryRouteAPathAndEveryStretch(string fileName)
    {
        var document = new StationDocument(StationFiles.Read(fileName));
        var topology = document.Reading.Data!.Topology;
        var stretches = topology.DeriveOccupancySections().Count();

        for (var row = 1; row <= topology.MaxRow; row++) AssertUnbroken(document.InsertRow(row), $"Row {row}");
        for (var column = 1; column <= topology.MaxColumn; column++) AssertUnbroken(document.InsertColumn(column), $"Column {column}");

        void AssertUnbroken(StationDocument changed, string insertion)
        {
            var station = changed.Reading.Data!;
            var signals = station.Topology.Signals.ToLookup(signal => signal.Name);
            var withoutPath = station.TrainRoutes
                .Where(route =>
                {
                    var from = signals[$"{route.FromSignal}"].First();
                    var to = signals[$"{route.ToSignal}"].First();
                    return station.Topology.Graph.FindRoutePath(from.Coordinate, to.Coordinate, from.DrivesRight, station.Topology.Points).Count == 0;
                })
                .Select(route => $"{route.FromSignal}-{route.ToSignal}");
            Assert.AreEqual("", string.Join(" ", withoutPath), insertion);
            Assert.AreEqual(stretches, station.Topology.DeriveOccupancySections().Count(), insertion);
        }
    }

    [TestMethod]
    [DataRow("333-155", false, DisplayName = "Turning at a crossing")]
    [DataRow("333-353", true, DisplayName = "Along the vertical track")]
    [DataRow("354-178", true, DisplayName = "Leaving the vertical track over point 362")]
    [DataRow("154-174", true, DisplayName = "Along the level track, over both vertical ones")]
    public void ÖxneredRoute_IsFoundOnlyWhereATrainCanRun(string signals, bool isFound)
    {
        var path = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "YardController.Web", "Data", "Öxnered.txt"));
        var topology = new UnifiedStationParser().Parse(File.ReadAllText(path)).Topology;
        var ends = signals.Split('-').Select(name => topology.Signals.Single(signal => signal.Name == name)).ToList();

        var route = topology.Graph.FindRoutePath(ends[0].Coordinate, ends[1].Coordinate, ends[0].DrivesRight, topology.Points);

        Assert.AreEqual(isFound, route.Count > 0);
    }
}
