using System.Collections;
using System.Globalization;
using System.Resources;
using Tellurian.Trains.YardController.Model;
using YardController.Web.Components.Design;
using YardController.Web.Resources;
using YardController.Web.Services;

namespace YardController.Tests;

/// <summary>What the design page asks for, and what it leaves in the station file.</summary>
[TestClass]
public class StationDesignSessionTests
{
    private const string Station = """
        Testby
        [Tracks]
        2.0-2.10
        3.0-3.10
        2.4-3.5
        [Points]
        2.4(1a>)-3.5(<1b)  @801a,802b  &+:2+
        2.8(2>)-3.9  @-803
        [Signals]
        2.2:21>:h  @21;22
        2.9:31>:u
        3.9:33>:h
        [Labels]
        2.5[Track 1]2.6
        [Platforms]
        2.5,2.7:o
        [OccupancySections]
        1:2.0,2.2
        2:2.2,2.9  @11
        [Routes]
        21-31:1+
        21-33:1-
        """;

    [TestMethod]
    public async Task ASignalIsChanged()
    {
        var (session, store) = await OpenAsync();

        Assert.IsNull(session.ChangeSignal("21", signal => signal with { Type = SignalType.InboundMain }));
        Assert.IsNull(session.Reverse(new SignalItem("21")));
        Assert.IsNull(session.ChangeSignalAddresses("21", "41", ""));
        Assert.IsNull(session.RenumberSignal("21", "23"));

        Assert.AreEqual(new SignalItem("23"), session.Selected);
        await AssertAppliedAsync(session, store,
            ("2.2:21>:h  @21;22", "2.2:<23:i  @41"), ("21-31:1+", "23-31:1+"), ("21-33:1-", "23-33:1-"));
    }

    [TestMethod]
    public async Task APointIsChanged()
    {
        var (session, store) = await OpenAsync();

        Assert.IsNull(session.ChangePointAddresses("1a", "14a;1000+1001-,15b"));
        Assert.IsNull(session.ChangeCoupledPoints("1a", "", "2-"));
        Assert.IsNull(session.RenumberPoint("1b", "7"));

        Assert.AreEqual(new PointItem("7b"), session.Selected);
        await AssertAppliedAsync(session, store,
            ("2.4(1a>)-3.5(<1b)  @801a,802b  &+:2+", "2.4(7a>)-3.5(<7b)  @14a;1000+1001-,15b  &-:2-"),
            ("21-31:1+", "21-31:7+"), ("21-33:1-", "21-33:7-"));
    }

    [TestMethod]
    public async Task OtherThingsAreChanged()
    {
        var (session, store) = await OpenAsync();

        Assert.IsNull(session.ChangeLabel(14, " Main line "));
        Assert.IsNull(session.ChangePlatform(16, PlatformSide.Under));
        Assert.IsNull(session.ChangeStretch(2, "-11, 12", true));

        await AssertAppliedAsync(session, store,
            ("2.5[Track 1]2.6", "2.5[Main line]2.6"), ("2.5,2.7:o", "2.5,2.7:u"), ("2:2.2,2.9  @11", "2!:2.2,2.9  @-11,12"));
    }

    [TestMethod]
    public async Task WhatCannotBeUnderstoodIsRefusedAndLeavesNoTrace()
    {
        var (session, _) = await OpenAsync();
        session.Select(new SignalItem("31"));

        Assert.AreEqual(StationEditRefusal.NotUnderstood, session.ChangePointAddresses("2", "abc"));
        Assert.AreEqual(StationEditRefusal.NotUnderstood, session.ChangePointAddresses("2", "803,abc"), "One good address does not excuse a bad one");
        Assert.AreEqual(StationEditRefusal.NotUnderstood, session.ChangePointAddresses("2", "(803"));
        Assert.AreEqual(StationEditRefusal.NotUnderstood, session.ChangePointAddresses("2", "803  &?:1+"));
        Assert.AreEqual(StationEditRefusal.AddressNeeded, session.ChangePointAddresses("1a", ""));
        Assert.AreEqual(StationEditRefusal.NotUnderstood, session.ChangeCoupledPoints("1a", "2", ""));
        Assert.AreEqual(StationEditRefusal.NotUnderstood, session.ChangeSignalAddresses("31", "x", ""));
        Assert.AreEqual(StationEditRefusal.AddressNeeded, session.ChangeSignalAddresses("31", "", "22"));
        Assert.AreEqual(StationEditRefusal.NumberTaken, session.RenumberSignal("31", "33"));
        Assert.AreEqual(StationEditRefusal.InvalidNumber, session.RenumberPoint("2", "two"));
        Assert.AreEqual(StationEditRefusal.NotUnderstood, session.ChangeLabel(14, "a]b"));
        Assert.AreEqual(StationEditRefusal.NotUnderstood, session.ChangeLabel(14, ""));
        Assert.AreEqual(StationEditRefusal.AddressNeeded, session.ChangeStretch(1, "", true));
        Assert.AreEqual(StationEditRefusal.NotUnderstood, session.ChangeSignal("31", signal => signal with { Label = "]" }));

        Assert.IsFalse(session.HasChanges);
        Assert.IsFalse(session.CanUndo);
        Assert.AreEqual(new SignalItem("31"), session.Selected);
    }

    [TestMethod]
    public async Task ASignalIsDeletedWithOrWithoutItsRoutes()
    {
        var (session, store) = await OpenAsync();
        var signal = new SignalItem("33");
        Assert.AreSequenceEqual(["21-33:1-"], session.ReferencesTo(signal).Select(line => line.Text).ToList());

        session.Delete(signal);
        Assert.IsNull(session.Selected);
        Assert.IsTrue(session.Problems.Any(problem => problem.Message.Contains("Route 21-33", StringComparison.Ordinal)), "The route left behind is a problem");

        session.Undo();
        session.Delete(signal, withRoutes: true);
        await AssertAppliedAsync(session, store, ("3.9:33>:h", null), ("21-33:1-", null));
    }

    [TestMethod]
    public async Task ARouteThatCannotBeSetIsAProblemAtItsLine()
    {
        var (session, _) = await OpenAsync(Station.Replace("21-31:1+", "31-21:1+", StringComparison.Ordinal));

        var problem = session.Problems.Single(problem => problem.Message.Contains("No valid path", StringComparison.Ordinal));

        Assert.AreEqual(21, problem.LineNumber);
        Assert.AreEqual(new GridCoordinate(2, 9), problem.Coordinate);
    }

    [TestMethod]
    public async Task SelectionFollowsUndo()
    {
        var (session, _) = await OpenAsync();
        session.RenumberSignal("21", "23");

        session.Undo();

        Assert.IsNull(session.Selected, "Signal 23 is no more");
        Assert.IsFalse(session.HasChanges);
    }

    [TestMethod]
    public async Task AppliedChangesAreNoLongerPendingButCanBeUndone()
    {
        var (session, store) = await OpenAsync();
        session.RenumberSignal("21", "23");
        await session.ApplyAsync();
        Assert.IsFalse(session.HasChanges);

        session.Undo();
        Assert.IsTrue(session.HasChanges);
        await session.ApplyAsync();
        Assert.AreEqual(Station, store.Text);
    }

    /// <summary>Every line of the real stations that declares something selectable leads back to it.</summary>
    [TestMethod]
    [DataRow("Munkeröd.txt")]
    [DataRow("Rotebro.txt")]
    [DataRow("Öxnered.txt")]
    public async Task EveryThingInARealStationCanBeSelected(string fileName)
    {
        var (session, _) = await OpenAsync(StationFiles.Read(fileName));
        var station = session.Station!;

        foreach (var signal in station.Topology.Signals) AssertSelectable(new SignalItem(signal.Name));
        foreach (var point in station.Topology.Points) AssertSelectable(new PointItem(point.Label));
        foreach (var stretch in station.OccupancySections) AssertSelectable(new StretchItem(stretch.Number));
        foreach (var label in station.Topology.Labels) AssertSelectable(new LabelItem(session.LineNumberOf(label)!.Value));
        foreach (var platform in station.Topology.Platforms) AssertSelectable(new PlatformItem(session.LineNumberOf(platform)!.Value));

        void AssertSelectable(DesignItem item)
        {
            session.Select(item);
            Assert.AreEqual(item, session.Selected);
            Assert.IsNotNull(session.ItemAtLine(session.LineOf(item)!.Value.Number), $"{item}");
        }
    }

    [TestMethod]
    public void AddressesAreExplained()
    {
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
        var point = new UnifiedStationParser().Parse("""
            Testby
            [Points]
            2.4(1a>)-3.5(<1b)  @(830a;930,-836b)+(830a;930,-836b,835;1000+1001-)-
            """).Points.Single();

        Assert.AreSequenceEqual(
            [
                "830 a: closed is straight; position reported on 930",
                "836 b: closed is diverging",
                "835: closed is straight; only sent for diverging; straight reported on 1000, diverging on 1001"
            ],
            PointAddressExplanation.Of(point).ToList());
    }

    /// <summary>A text missing in a language falls back to English in silence, and one missing altogether to its key.</summary>
    [TestMethod]
    [DataRow("sv")]
    [DataRow("da")]
    [DataRow("nb")]
    [DataRow("de")]
    public void EveryTextIsTranslated(string language)
    {
        var english = Texts(CultureInfo.InvariantCulture);
        var translated = Texts(CultureInfo.GetCultureInfo(language));

        Assert.IsEmpty(english.Keys.Except(translated.Keys));
        foreach (var (name, text) in english)
            Assert.AreEqual(text.Count(c => c == '{'), translated[name].Count(c => c == '{'), $"Placeholders of {name}");
        foreach (var type in Enum.GetValues<SignalType>()) Assert.Contains($"Type{type}", english.Keys);

        static Dictionary<string, string> Texts(CultureInfo culture) => DesignMessages.ResourceManager
            .GetResourceSet(culture, createIfNotExists: true, tryParents: false)!
            .Cast<DictionaryEntry>()
            .ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);
    }

    private static async Task<(StationDesignSession, TestStationFileStore)> OpenAsync(string text = Station)
    {
        var store = new TestStationFileStore { Text = text };
        var session = new StationDesignSession(store);
        await session.OpenAsync("Testby");
        return (session, store);
    }

    /// <summary>Asserts that these lines of the applied file differ from the original and no others.</summary>
    private static async Task AssertAppliedAsync(StationDesignSession session, TestStationFileStore store, params (string Before, string? After)[] changes)
    {
        Assert.AreEqual(StationApplyOutcome.Applied, await session.ApplyAsync());
        var expected = Station.Split('\n').Select(line => changes.Any(change => change.Before == line) ? changes.First(change => change.Before == line).After : line);
        Assert.AreEqual(string.Join('\n', expected.OfType<string>()), store.Text);
    }

    private sealed class TestStationFileStore : IStationFileStore
    {
        public string Text { get; set; } = "";

        public bool IsDesignAllowed => true;

        public Task<string?> ReadAsync(string stationName, CancellationToken cancellationToken = default) => Task.FromResult<string?>(Text);

        public IReadOnlyList<StationObstacle> ObstaclesAt(string stationName) => [];

        public Task<StationApplyOutcome> ApplyAsync(string stationName, string original, string text, bool overwrite = false, CancellationToken cancellationToken = default)
        {
            Assert.AreEqual(Text, original);
            Text = text;
            return Task.FromResult(StationApplyOutcome.Applied);
        }
    }
}
