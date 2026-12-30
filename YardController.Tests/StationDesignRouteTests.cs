using Tellurian.Trains.YardController.Model;
using YardController.Web.Services;

namespace YardController.Tests;

/// <summary>Routes put together on the design page, on a draft of Munkeröd.</summary>
[TestClass]
public class StationDesignRouteTests
{
    private const string Munkerod = "Munkeröd.txt";

    [TestMethod]
    public async Task ALongRouteIsMadeByClickingItsEnds()
    {
        var session = await OpenAsync(Without("21-41:"));

        var chain = Click(session, "21", "41");
        Assert.AreSequenceEqual([21, 31, 35, 41], chain.ToList());
        Assert.IsNotEmpty(session.LinksAlong(chain));
        Assert.IsNull(session.AddLongRoute(chain));

        Assert.AreEqual(new RouteItem(21, 41), session.Selected);
        Assert.AreEqual("21-41:21.31.35.41", session.LineOf(session.Selected!)!.Value.Text);
        Assert.IsNotEmpty(session.SelectedLinks);
        Assert.IsEmpty(session.Problems);
    }

    [TestMethod]
    public async Task ASignalOnTheWayDecidesWhichWayItRuns()
    {
        var session = await OpenAsync(Without("21-41:"));

        Assert.AreSequenceEqual([21, 33, 37, 41], Click(session, "21", "33", "37", "41").ToList());
    }

    [TestMethod]
    public async Task ARouteThatCannotBeIsRefused()
    {
        var session = await OpenAsync(StationFiles.Read(Munkerod));

        Assert.AreEqual(StationEditRefusal.NoRoute, session.Extend([], "45", out _), "A buffer stop starts no route");
        Assert.AreEqual(StationEditRefusal.NoRoute, session.Extend([21], "22", out var chain), "It faces the other way");
        Assert.AreSequenceEqual([21], chain.ToList());
        Assert.AreEqual(StationEditRefusal.RouteExists, session.AddLongRoute([21, 31, 35]));
        Assert.IsFalse(session.HasChanges);
    }

    [TestMethod]
    public async Task ShortRoutesThatNeedAPointInTwoPositionsAreNotChained()
    {
        var session = await OpenAsync("""
            Testby
            [Tracks]
            2.0-2.20
            2.5-3.6-3.10
            [Points]
            2.5(1>)-3.6  @801
            [Signals]
            2.2:21>:u
            2.8:31>:u
            2.18:41>:u
            [OccupancySections]
            [Routes]
            21-31:1+
            31-41:x1-
            """);

        Assert.AreEqual(StationEditRefusal.PointsContradict, session.Extend([21], "41", out _));
    }

    [TestMethod]
    public async Task TheMissingShortRoutesChosenAreAdded()
    {
        var session = await OpenAsync(Without("62-66:", "62-68:", "66-42:"));
        var chosen = session.MissingRoutes.Where(route => route.FromSignal == 62).ToList();

        Assert.IsNull(session.AddShortRoutes(chosen));

        Assert.AreSequenceEqual(["62-66:19+,16+", "62-68:19+,16-"], chosen.Select(UnifiedStationWriter.FormatRoute).ToList());
        Assert.AreEqual((66, 42), (session.MissingRoutes.Single().FromSignal, session.MissingRoutes.Single().ToSignal));
        Assert.AreSequenceEqual([62, 66, 72], Click(session, "62", "66", "72").ToList());
        session.Undo();
        Assert.HasCount(3, session.MissingRoutes);
    }

    [TestMethod]
    [DataRow("21-31", "1+, 3+, x9+", null, "21-31:1+,3+,x9+")]
    [DataRow("21-31", "", null, "21-31")]
    [DataRow("21-31", "1", StationEditRefusal.NotUnderstood, null)]
    [DataRow("21-31", "999+", StationEditRefusal.NotUnderstood, null)]
    [DataRow("21-35", "21.33.35", null, "21-35:21.33.35")]
    [DataRow("21-35", "21.33.37", StationEditRefusal.NotUnderstood, null)]
    [DataRow("21-35", "21.41.35", StationEditRefusal.NotUnderstood, null)]
    public async Task WhatARouteIsMadeUpOfIsChanged(string route, string content, StationEditRefusal? refusal, string? line)
    {
        var session = await OpenAsync(StationFiles.Read(Munkerod));
        var ends = route.Split('-').Select(int.Parse).ToList();
        var item = new RouteItem(ends[0], ends[1]);
        var before = session.LineOf(item)!.Value.Text;

        Assert.AreEqual(refusal, session.ChangeRoute(item, content));

        Assert.AreEqual(line ?? before, session.LineOf(item)!.Value.Text);
    }

    [TestMethod]
    public async Task TheAddressOfARouteIsKept()
    {
        var session = await OpenAsync(StationFiles.Read(Munkerod).Replace("21-31:1+,3+,7+", "21-31:1+,3+,7+  @500", StringComparison.Ordinal));

        Assert.IsNull(session.ChangeRoute(new RouteItem(21, 31), "1+,3+"));

        Assert.AreEqual(500, session.FindRoute(new RouteItem(21, 31))!.Address);
        Assert.AreEqual("21-31:1+,3+  @500", session.LineOf(new RouteItem(21, 31))!.Value.Text);
    }

    [TestMethod]
    public async Task DeletingAShortRouteTellsWhichLongOnesNeedIt()
    {
        var session = await OpenAsync(StationFiles.Read(Munkerod));
        var item = new RouteItem(38, 30);

        Assert.AreSequenceEqual(["22-30:22.32.38.30", "38-42:38.30.42", "92-30:92.32.38.30", "94-30:94.32.38.30"], session.ReferencesTo(item).Select(line => line.Text).ToList());
        Assert.IsTrue(session.HasRoutes(item));
        Assert.IsNull(session.Delete(item, withRoutes: true));

        Assert.IsEmpty(session.Problems);
        Assert.IsNull(session.FindRoute(new RouteItem(22, 30)));
        Assert.IsNotNull(session.FindRoute(new RouteItem(30, 42)));
    }

    private static string Without(params string[] routes) =>
        string.Join('\n', StationFiles.Read(Munkerod).Split('\n').Where(line => !routes.Any(route => line.StartsWith(route, StringComparison.Ordinal))));

    private static IReadOnlyList<int> Click(StationDesignSession session, params string[] signals)
    {
        IReadOnlyList<int> chain = [];
        foreach (var signal in signals) Assert.IsNull(session.Extend(chain, signal, out chain), signal);
        return chain;
    }

    private static async Task<StationDesignSession> OpenAsync(string text)
    {
        var session = new StationDesignSession(new TestStationFileStore { Text = text });
        await session.OpenAsync("Testby");
        return session;
    }
}
