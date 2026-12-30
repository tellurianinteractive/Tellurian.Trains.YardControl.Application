using Tellurian.Trains.YardController.Model;
using Tellurian.Trains.YardController.Model.Control;
using Tellurian.Trains.YardController.Model.Control.Extensions;

namespace YardController.Tests;

/// <summary>Routes deduced between adjacent signals, and their place in the station file.</summary>
[TestClass]
public class AdjacentRouteTests
{
    private const string Loop = """
        Testby
        [Tracks]
        2.0-2.20
        2.5-3.6-3.14-2.15
        [Points]
        2.5(1>)-3.6  @801
        2.15(<2)-3.14  @802
        [Signals]
        2.2:21>:i
        2.7:31>:u
        3.7:33>:u
        2.12:<32:u
        2.18:<22:i
        """;

    [TestMethod]
    public void ARouteRunsToEachNextSignalFacingTheSameWay()
    {
        var routes = new UnifiedStationParser().Parse(Loop).Topology.DeriveAdjacentRoutes();

        Assert.AreSequenceEqual(["21-31:1+", "21-33:1-", "22-32:2+"], routes.Select(UnifiedStationWriter.FormatRoute).ToList());
    }

    [TestMethod]
    public void ABufferStopEndsRoutesButStartsNoneAndUncontrolledTrackHasNone()
    {
        const string station = """
            Testby
            [Tracks]
            2.0-2.10
            4.0-4.4-(4.4-4.8)-4.10
            [Signals]
            2.2:21>:d
            2.10:23>:s
            4.2:31>:d
            4.9:33>:d
            """;

        var routes = new UnifiedStationParser().Parse(station).Topology.DeriveAdjacentRoutes();

        Assert.AreEqual("21-23", UnifiedStationWriter.FormatRoute(routes.Single()));
    }

    /// <summary>
    /// Munkeröd was written by hand, so it says what is to come out: all it leaves out are 13
    /// routes its coupled points make impossible, as 89-93, where point 8 straight takes 10 with it.
    /// </summary>
    [TestMethod]
    public void MunkerodDeclaresAllThatCanBeSet()
    {
        var station = new UnifiedStationParser().Parse(StationFiles.Read("Munkeröd.txt"));
        var derived = station.Topology.DeriveAdjacentRoutes();
        var pairs = derived.Select(route => (route.FromSignal, route.ToSignal)).ToHashSet();

        Assert.HasCount(125, pairs);
        Assert.HasCount(13, pairs.Except(station.TrainRoutes.Select(route => (route.FromSignal, route.ToSignal))));
        Assert.Contains((89, 93), pairs);
        Assert.IsEmpty(new StationDocument(StationFiles.Read("Munkeröd.txt")).MissingShortRoutes());
        // The hidden signal 11 stands in the way of these two, which reach past it.
        Assert.AreSequenceEqual(
            ["99-87", "99-89"],
            station.TrainRoutes.Where(route => !route.IsComposite && !pairs.Contains((route.FromSignal, route.ToSignal))).Select(route => $"{route.FromSignal}-{route.ToSignal}").ToList());
    }

    /// <summary>Where the shortest way is ruled out by coupled points, as from 22 to 34, the route takes another.</summary>
    [TestMethod]
    public void TheShortRoutesOfMunkerodAreFoundAgain()
    {
        var text = StationFiles.Read("Munkeröd.txt");
        var station = new UnifiedStationParser().Parse(text);
        var document = new StationDocument(text[..text.IndexOf("[Routes]", StringComparison.Ordinal)]);

        var found = document.AddDerivedRoutes(document.MissingShortRoutes()).Reading.Data!;

        Assert.HasCount(112, found.TrainRoutes);
        // These two are written past another signal, 38-42 past 30 and 67-71 past 69, and are found on other track.
        foreach (var route in found.TrainRoutes.Where(route => (route.FromSignal, route.ToSignal) is not ((38, 42) or (67, 71))))
        {
            var written = station.TrainRoutes.First(other => other.FromSignal == route.FromSignal && other.ToSignal == route.ToSignal);
            Assert.IsFalse(route.IsInConflictWith(written), $"{route}, written as {written}");
        }
    }

    /// <summary>A point keeps a route off its other arm also where the route comes in over the point, as at Öxnered's 464.</summary>
    [TestMethod]
    public void ARouteDoesNotComeInOverAnArmItsPointIsSetAgainst()
    {
        var topology = new UnifiedStationParser().Parse("""
            Testby
            [Tracks]
            2.0-2.10
            2.2-3.3-3.4-2.5
            [Points]
            2.5(<2)-3.4  @802
            """).Topology;

        Assert.IsTrue(RunsOverTrackThree(PointPosition.Diverging));
        Assert.IsFalse(RunsOverTrackThree(PointPosition.Straight));

        bool RunsOverTrackThree(PointPosition position) => topology.Graph
            .FindRoutePath(new(2, 0), new(2, 10), true, topology.Points, [new PointCommand(2, position)])
            .Any(link => link.FromNode.Coordinate.Row == 3);
    }

    /// <summary>
    /// The points written must lead the diagram, which finds the track of a route from them, along
    /// the way the route was deduced: past no other signal facing the same way.
    /// </summary>
    [TestMethod]
    [DataRow("Munkeröd.txt")]
    [DataRow("Rotebro.txt")]
    [DataRow("Steinsnes.txt")]
    [DataRow("Öxnered.txt")]
    public void AddedRoutesAreSoundAndRunPastNoOtherSignal(string fileName)
    {
        var document = new StationDocument(StationFiles.Read(fileName));
        var missing = document.MissingShortRoutes();

        var added = document.AddShortRoutes(missing);

        Assert.HasCount(document.Reading.Diagnostics.Count, added.Reading.Diagnostics);
        Assert.IsEmpty(added.MissingShortRoutes());
        var station = added.Reading.Data!;
        var signals = station.Topology.Signals.ToDictionary(signal => signal.Name);
        foreach (var route in missing.Select(route => station.TrainRoutes.First(read => read.FromSignal == route.FromSignal && read.ToSignal == route.ToSignal)))
        {
            var from = signals[$"{route.FromSignal}"];
            var path = station.Topology.RouteLinksInOrder(route);
            Assert.IsNotEmpty(path, $"{route}");
            var passed = path.SkipLast(1).Select(link => from.DrivesRight ? link.ToNode.Coordinate : link.FromNode.Coordinate).ToHashSet();
            Assert.IsFalse(signals.Values.Any(signal => signal.DrivesRight == from.DrivesRight && passed.Contains(signal.Coordinate)), $"{route}");
        }
    }

    /// <summary>A long route can only name routes declared before it.</summary>
    [TestMethod]
    [DataRow("\n")]
    [DataRow("\r\n")]
    public void ShortRoutesAreAddedBeforeTheFirstLongOne(string lineEnding)
    {
        var text = $"{Loop}\n[Routes]\n21-31\n' Long\n21-41:21.31.41\n' End".ReplaceLineEndings(lineEnding);
        var document = new StationDocument(text);
        var route = new TrainRouteCommand(31, 41, TrainRouteState.Unset, [new PointCommand(2, PointPosition.Straight)]);

        Assert.AreEqual(text.Replace("' Long", $"31-41:2+{lineEnding}' Long", StringComparison.Ordinal), document.AddShortRoutes([route]).Text);
    }
}
