using System.Globalization;
using Tellurian.Trains.YardController.Model;
using YardController.Web.Services;

namespace YardController.Tests;

/// <summary>Drawing with the tools of the design page, on a draft.</summary>
[TestClass]
public class StationDesignDrawingTests
{
    private const string Station = """
        Testby
        [Tracks]
        2.0-2.20
        2.5-3.6-3.14-2.15
        5.2-5.8
        [Points]
        2.5(1>)-3.6  @801
        [Signals]
        2.2:21>:u
        2.18:<32:u
        [Labels]
        2.9[1]2.11
        [OccupancySections]
        [Routes]
        21-32:1+
        """;

    /// <summary>
    /// The measure of the drawing tools: a whole station made with nothing but clicks on places
    /// comes out with the tracks, points, signals and labels it has when written by hand.
    /// </summary>
    [TestMethod]
    [DataRow("Steinsnes.txt")]
    [DataRow("Munkeröd.txt")]
    public async Task AWholeStationIsDrawnFromAnEmptyGrid(string fileName)
    {
        var original = new UnifiedStationParser().Parse(StationFiles.Read(fileName)).Topology;
        var session = await OpenAsync("Empty\n");

        foreach (var link in original.Graph.Links.Where(link => !link.IsUncontrolled))
            Assert.IsNull(session.DrawTrack([link.ToNode.Coordinate, link.FromNode.Coordinate]));
        foreach (var signal in original.Signals)
        {
            Assert.IsNull(session.PlaceSignal(signal.Coordinate), $"Signal {signal.Name}");
            var placed = ((SignalItem)session.Selected!).Name;
            Assert.IsNull(session.ChangeSignal(placed, definition => definition with { Type = signal.Type, DrivesRight = signal.DrivesRight }));
            Assert.IsNull(session.RenumberSignal(placed, $"{int.Parse(signal.Name, CultureInfo.InvariantCulture) + 1000}"));
        }
        foreach (var label in original.Labels)
        {
            Assert.IsNull(session.PlaceLabel(label.End, label.Start, "Text"));
            Assert.IsNull(session.ChangeLabel(((LabelItem)session.Selected!).LineNumber, label.Text));
        }
        // At a double slip four tracks meet, which is for a later stage.
        var junctions = original.Points.Where(point => original.Graph.GetNode(point.SwitchPoint)!.Degree == 3).ToList();
        foreach (var point in junctions)
            Assert.IsTrue(session.PlacePoint(point.SwitchPoint) is null or StationEditRefusal.CoordinateOccupied, $"Point {point.Label}");

        var drawn = session.Station!.Topology;
        Assert.IsTrue(Links(original).SetEquals(Links(drawn)));
        Assert.IsTrue(original.Signals.Select(s => ($"{int.Parse(s.Name, CultureInfo.InvariantCulture) + 1000}", s.Coordinate, s.DrivesRight, s.Type)).ToHashSet()
            .SetEquals(drawn.Signals.Select(s => (s.Name, s.Coordinate, s.DrivesRight, s.Type))));
        Assert.IsTrue(original.Labels.ToHashSet().SetEquals(drawn.Labels));
        Assert.IsTrue(junctions.Select(point => (point.SwitchPoint, point.Direction)).ToHashSet().SetEquals(drawn.Points.Select(point => (point.SwitchPoint, point.Direction))));

        static HashSet<(GridCoordinate, GridCoordinate)> Links(YardTopology topology) =>
            [.. topology.Graph.Links.Select(link => (link.FromNode.Coordinate, link.ToNode.Coordinate))];
    }

    [TestMethod]
    public async Task ASignalIsPlacedWithTheNextNumberOfItsSide()
    {
        var session = await OpenAsync(Station);

        Assert.IsNull(session.PlaceSignal(new(2, 7)));
        Assert.AreEqual(new SignalItem("33"), session.Selected, "Odd to the right, as signal 21");
        Assert.IsNull(session.PlaceSignal(new(2, 7)));
        Assert.AreEqual(new SignalItem("34"), session.Selected, "One faces right already, so this faces left");
        Assert.AreEqual(StationEditRefusal.CoordinateOccupied, session.PlaceSignal(new(2, 7)));
        Assert.AreEqual(StationEditRefusal.NoTrack, session.PlaceSignal(new(7, 7)));

        Assert.IsNull(session.PlaceSignal(new(5, 8)));
        Assert.AreEqual(new SignalDefinition("35", new(5, 8), true, SignalType.BufferStop), session.FindSignal("35"), "A track ends there");
        Assert.IsEmpty(session.Problems.Where(problem => problem.Message.Contains("Buffer stop", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task APointIsPlacedOnlyWhereTracksMeet()
    {
        var session = await OpenAsync(Station);

        Assert.IsNull(session.PlacePoint(new(2, 15)));
        Assert.AreEqual(new PointItem("2"), session.Selected);
        Assert.AreEqual(StationEditRefusal.CoordinateOccupied, session.PlacePoint(new(2, 15)));
        Assert.AreEqual(StationEditRefusal.NoJunction, session.PlacePoint(new(2, 10)));
    }

    [TestMethod]
    public async Task ASignalOrLabelIsMovedAlone()
    {
        var session = await OpenAsync(Station);

        Assert.IsNull(session.Move(new SignalItem("21"), new(2, 4)));
        Assert.AreEqual(StationEditRefusal.NoTrack, session.Move(new SignalItem("21"), new(8, 4)));
        Assert.IsNull(session.Move(new LabelItem(12), new(3, 9)));

        Assert.AreEqual(new GridCoordinate(2, 4), session.FindSignal("21")!.Coordinate);
        Assert.AreEqual(new LabelDefinition("1", new(3, 9), new(3, 11)), session.FindLabel(12));
    }

    [TestMethod]
    public async Task ATrackIsDeletedToTheNextJunctionOrSignal()
    {
        var session = await OpenAsync(Station);

        session.RemoveTrackRun(session.Station!.Topology.Graph.GetLink(new(3, 9), new(3, 10))!);
        Assert.IsNull(session.Station.Topology.Graph.GetNode(new(3, 6)), "All of the loop is gone");
        Assert.IsNotNull(session.Station.Topology.Graph.GetNode(new(2, 5)));

        session.Undo();
        session.RemoveTrackRun(session.Station.Topology.Graph.GetLink(new(2, 3), new(2, 4))!);
        Assert.IsNotNull(session.Station.Topology.Graph.GetLink(new(2, 1), new(2, 2)), "Signal 21 stands in between");
        Assert.IsNull(session.Station.Topology.Graph.GetLink(new(2, 2), new(2, 3)));
    }

    [TestMethod]
    public async Task TheDesignerIsToldWhenTrackNoLongerLeavesTheStation()
    {
        var session = await OpenAsync(Station);

        session.InsertColumn(9);
        Assert.IsFalse(session.HasLostExit, "The edge moves with the track");
        session.Undo();
        session.DrawTrack([new(5, 8), new(5, 22)]);
        Assert.IsTrue(session.HasLostExit, "Track 5 reaches the edge now, and track 2 ends short of it");
        session.Undo();
        Assert.IsFalse(session.HasLostExit);
        session.InsertColumn(0);
        Assert.IsTrue(session.HasLostExit, "Nothing is at column 0");
    }

    /// <summary>At Öxnered some derived routes find a shorter way when a column stretches a diagonal.</summary>
    [TestMethod]
    public async Task RoutesAffectedByARowOrColumnAreForetold()
    {
        var session = await OpenAsync(StationFiles.Read("Öxnered.txt"));
        var columns = Enumerable.Range(1, session.Station!.Topology.MaxColumn).ToList();

        var affecting = columns.Where(column => !session.EffectsOfInsertingColumn(column).IsNone).ToList();

        Assert.IsNotEmpty(affecting);
        Assert.IsLessThan(columns.Count, affecting.Count);
        Assert.IsFalse(session.HasChanges, "Asking changes nothing");

        var routes = session.EffectsOfInsertingColumn(affecting[0]);
        Assert.IsEmpty(routes.Lost.Intersect(routes.Rerouted));
    }

    /// <summary>Loading a station without detection stretches writes them into its file, which must not look like someone else's change.</summary>
    [TestMethod]
    public async Task WhatLoadingAddsToTheFileIsTakenIntoTheDraft()
    {
        var store = new TestStationFileStore { Text = "Testby\n[Tracks]\n2.0-2.10", AddedWhenLoaded = "\n[OccupancySections]\n1:2.0,2.10" };
        var session = new StationDesignSession(store);
        await session.OpenAsync("Testby");
        session.DrawTrack([new(4, 0), new(4, 10)]);

        Assert.AreEqual(StationApplyOutcome.Applied, await session.ApplyAsync());

        Assert.IsFalse(session.HasChanges);
        Assert.HasCount(1, session.Station!.OccupancySections);
        session.DrawTrack([new(6, 0), new(6, 10)]);
        Assert.AreEqual(StationApplyOutcome.Applied, await session.ApplyAsync());
    }

    private static async Task<StationDesignSession> OpenAsync(string text)
    {
        var session = new StationDesignSession(new TestStationFileStore { Text = text });
        await session.OpenAsync("Testby");
        return session;
    }
}
