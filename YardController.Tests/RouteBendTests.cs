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
    public void FindRoutePath_NeverTurnsMoreThan45Degrees(string from, string to, bool drivesRight, bool isFound)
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
