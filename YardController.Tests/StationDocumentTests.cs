using System.Text;
using Tellurian.Trains.YardController.Model;
using Tellurian.Trains.YardController.Model.Control;

namespace YardController.Tests;

/// <summary>
/// Editing a station file must change the lines the edit concerns and no other. So each test here
/// states every line that differs afterwards, and the ones on real stations compare what the
/// parser makes of the file before and after.
/// </summary>
[TestClass]
public class StationDocumentTests
{
    private const string Station = """
        Testby

        ' Drawn from the old plan, sheet 2.5
        [Tracks]
        2.0-2.10
        2.4-3.5-3.7-2.8
        3.5-4.6-(4.6-4.9)

        [Platforms]
        2.5,2.7:o

        [Points]
        2.4(1>)-3.5  @801;901   &+:2+,11-
        2.8(<2)-3.7  @-802
        3.5(11>)-4.6  @811
        9.1(1-|2+)(11-|2-)

        [Signals]
        2.2:21[A 2.4]>:h   @21;22
          3.6:<11 d
        2.9:31>:u

        [Labels]
        2.5[2.5 @ track 1]2.6

        [Gaps]
        2.5|2.6

        [OccupancySections]
        1:2.0,2.2  @2;1
        2!:2.2,2.9  @11

        [ShuntingAreas]
        1:Area 1:1,2+,11

        [Routes]
        21-31:1+,x2+,x11-  @211
        21-11:1-
        11-31
        21-31:21.11.31
        """;

    [TestMethod]
    [DataRow("Munkeröd.txt")]
    [DataRow("Rotebro.txt")]
    [DataRow("Steinsnes.txt")]
    [DataRow("Öxnered.txt")]
    public void AnUneditedStationIsGivenBackByteForByte(string fileName)
    {
        var document = new StationDocument(StationFiles.Read(fileName));

        Assert.AreSequenceEqual(StationFiles.ReadBytes(fileName), Encoding.UTF8.GetBytes(document.Text));
    }

    [TestMethod]
    public void ASignalIsReplacedOnItsLine()
    {
        var document = new StationDocument(Station);
        var signal = Signal(document, "11");

        AssertChanged(document, document.Replace(signal, signal with { Type = SignalType.MainDwarf, DrivesRight = true }, new SignalHardware("11", 41)),
            ("  3.6:<11 d", "  3.6:11>:h  @41"));
    }

    [TestMethod]
    public void APointIsReplacedWithItsAddressesLeftAsWritten()
    {
        var document = new StationDocument(Station);
        var point = Point(document, "1");

        AssertChanged(document, document.Replace(point, point with { ExplicitEndIsStraight = true }),
            ("2.4(1>)-3.5  @801;901   &+:2+,11-", "2.4(1>)-3.5+  @801;901   &+:2+,11-"));
    }

    [TestMethod]
    public void OneHalfOfACrossoverIsReplacedWithoutLosingTheOther()
    {
        var document = new StationDocument("""
            Testby
            [Tracks]
            2.0-2.10
            3.0-3.10
            2.4-3.5
            [Points]
            2.4(1a>)-3.5(<1b)  @801a,802b
            """);
        var point = Point(document, "1b");

        AssertChanged(document, document.Replace(point, point with { Label = "1c" }),
            ("2.4(1a>)-3.5(<1b)  @801a,802b", "2.4(1a>)-3.5(<1c)  @801a,802b"));
    }

    [TestMethod]
    public void AddressesAreReplacedWithCoupledPointsLeftAsWritten()
    {
        var document = new StationDocument(Station);
        var point = Point(document, "1");

        Assert.AreEqual("801;901", document.AddressesOf(point));
        AssertChanged(document, document.ReplaceAddresses(point, "14;1000+1001-"),
            ("2.4(1>)-3.5  @801;901   &+:2+,11-", "2.4(1>)-3.5  @14;1000+1001-   &+:2+,11-"));
        Assert.Throws<ArgumentException>(() => document.ReplaceAddresses(point, ""));
    }

    [TestMethod]
    public void CoupledPointsAreReplacedWithAddressesLeftAsWritten()
    {
        var document = new StationDocument(Station);

        AssertChanged(document, document.ReplaceCoupledPoints(Point(document, "2"), [new(PointPosition.Diverging, 1, PointPosition.Straight)]),
            ("2.8(<2)-3.7  @-802", "2.8(<2)-3.7  @-802  &-:1+"));
        AssertChanged(document, document.ReplaceCoupledPoints(Point(document, "1"), []),
            ("2.4(1>)-3.5  @801;901   &+:2+,11-", "2.4(1>)-3.5  @801;901"));
    }

    [TestMethod]
    public void ARemovedObjectTakesOnlyItsLine()
    {
        var document = new StationDocument(Station);

        AssertChanged(document, document.Remove(Signal(document, "11")), ("  3.6:<11 d", null));
    }

    [TestMethod]
    public void WindowsLineEndingsAreKept()
    {
        var document = new StationDocument(Station.ReplaceLineEndings("\r\n"));
        var signal = Signal(document, "31");

        var edited = document.Replace(signal, signal with { Type = SignalType.InboundMain }, null).Move(new(2, 9), new(1, 9));

        Assert.AreEqual(edited.Text.ReplaceLineEndings("\r\n"), edited.Text);
        Assert.Contains("1.9:31>:i\r\n", edited.Text);
    }

    /// <summary>Signal 11, address 811 and coordinates with an 11 in them must not be taken for point 11.</summary>
    [TestMethod]
    public void APointIsRenumberedEverywhereItIsNamed()
    {
        var document = new StationDocument(Station);

        AssertChanged(document, document.RenumberPoint(11, 12),
            ("2.4(1>)-3.5  @801;901   &+:2+,11-", "2.4(1>)-3.5  @801;901   &+:2+,12-"),
            ("3.5(11>)-4.6  @811", "3.5(12>)-4.6  @811"),
            ("9.1(1-|2+)(11-|2-)", "9.1(1-|2+)(12-|2-)"),
            ("1:Area 1:1,2+,11", "1:Area 1:1,2+,12"),
            ("21-31:1+,x2+,x11-  @211", "21-31:1+,x2+,x12-  @211"));
    }

    [TestMethod]
    public void ASignalIsRenumberedEverywhereItIsNamed()
    {
        var document = new StationDocument(Station);

        AssertChanged(document, document.RenumberSignal("11", "13"),
            ("  3.6:<11 d", "  3.6:<13 d"),
            ("21-11:1-", "21-13:1-"),
            ("11-31", "13-31"),
            ("21-31:21.11.31", "21-31:21.13.31"));
    }

    [TestMethod]
    public void ANumberInUseIsRefused()
    {
        var document = new StationDocument(Station);

        Assert.AreEqual(StationEditRefusal.NumberTaken, document.RefusalToRenumberPoint(1, 2));
        Assert.AreEqual(StationEditRefusal.NotFound, document.RefusalToRenumberPoint(7, 8));
        Assert.AreEqual(StationEditRefusal.InvalidNumber, document.RefusalToRenumberPoint(1, 0));
        Assert.AreEqual(StationEditRefusal.NumberTaken, document.RefusalToRenumberSignal("21", "31"));
        Assert.AreEqual(StationEditRefusal.InvalidNumber, document.RefusalToRenumberSignal("21", "M21"), "A route can only name a number");
        Assert.Throws<InvalidOperationException>(() => document.RenumberPoint(1, 2));
    }

    [TestMethod]
    public void WhatRefersToAnObjectIsListed()
    {
        var document = new StationDocument(Station);

        Assert.AreSequenceEqual(
            ["2.4(1>)-3.5  @801;901   &+:2+,11-", "9.1(1-|2+)(11-|2-)", "1:Area 1:1,2+,11", "21-31:1+,x2+,x11-  @211"],
            document.LinesReferringToPoint(11).Select(document.LineAt).ToList());
        Assert.AreSequenceEqual(
            ["21-11:1-", "11-31", "21-31:21.11.31"],
            document.LinesReferringToSignal("11").Select(document.LineAt).ToList());
    }

    /// <summary>Renumbering may change nothing but the number, whatever a real station has in it.</summary>
    [TestMethod]
    [DataRow("Munkeröd.txt")]
    [DataRow("Rotebro.txt")]
    [DataRow("Steinsnes.txt")]
    [DataRow("Öxnered.txt")]
    public void RenumberingBackAndForthGivesTheSameStation(string fileName)
    {
        var document = new StationDocument(StationFiles.Read(fileName));
        var station = document.Reading.Data!;

        foreach (var number in station.Points.Where(point => !point.IsAddressOnly).Select(point => point.Number))
        {
            var renumbered = document.RenumberPoint(number, 9999);
            Assert.IsEmpty(renumbered.LinesReferringToPoint(number));
            Assert.AreEqual(document.Text, renumbered.RenumberPoint(9999, number).Text, $"Point {number}");
        }
        foreach (var name in station.Topology.Signals.Select(signal => signal.Name))
        {
            var renumbered = document.RenumberSignal(name, "9999");
            Assert.IsEmpty(renumbered.LinesReferringToSignal(name));
            Assert.AreEqual(document.Text, renumbered.RenumberSignal("9999", name).Text, $"Signal {name}");
        }
    }

    [TestMethod]
    public void ACoordinateIsMovedWithEverythingAtIt()
    {
        var document = new StationDocument(Station);

        AssertChanged(document, document.Move(new(3, 5), new(4, 5)),
            ("2.4-3.5-3.7-2.8", "2.4-4.5-3.6-3.7-2.8"),
            ("3.5-4.6-(4.6-4.9)", "4.5-4.6-(4.6-4.9)"),
            ("2.4(1>)-3.5  @801;901   &+:2+,11-", "2.4(1>)-4.5  @801;901   &+:2+,11-"),
            ("3.5(11>)-4.6  @811", "4.5(11>)-4.6  @811"));
    }

    /// <summary>The track line says 2.0-2.10 and never mentions 2.5, nor the neighbours that must stay.</summary>
    [TestMethod]
    public void ACoordinateTheTrackLineOnlyImpliesIsWrittenIn()
    {
        var document = new StationDocument(Station);

        AssertChanged(document, document.Move(new(2, 5), new(1, 5)),
            ("2.0-2.10", "2.0-2.4-1.5-2.6-2.10"),
            ("2.5,2.7:o", "1.5,2.7:o"),
            ("2.5[2.5 @ track 1]2.6", "1.5[2.5 @ track 1]2.6"),
            ("2.5|2.6", "1.5|2.6"));
    }

    [TestMethod]
    public void AMoveKeepsWhatIsOutsideTheControlledArea()
    {
        var document = new StationDocument(Station);

        AssertChanged(document, document.Move(new(4, 6), new(5, 6)),
            ("3.5-4.6-(4.6-4.9)", "3.5-5.6-(5.6-4.7-4.9)"),
            ("3.5(11>)-4.6  @811", "3.5(11>)-5.6  @811"));
    }

    [TestMethod]
    [DataRow("2.5", "3.6", StationEditRefusal.CoordinateOccupied)]
    [DataRow("2.4", "1.6", StationEditRefusal.RunsBackwards)]
    [DataRow("4.9", "3.9", null)]
    [DataRow("8.1", "8.2", StationEditRefusal.NotFound)]
    [DataRow("4.6", "3.8", StationEditRefusal.RunsBackwards)]
    [DataRow("2.10", "3.10", null)]
    public void AMoveThatWouldSpoilTheTrackIsRefused(string from, string to, StationEditRefusal? expected) =>
        Assert.AreEqual(expected, new StationDocument(Station).RefusalToMove(GridCoordinate.Parse(from), GridCoordinate.Parse(to)));

    [TestMethod]
    public void AMoveOntoARowOfOtherTrackIsRefused()
    {
        var document = new StationDocument("""
            Testby
            [Tracks]
            2.0-2.3
            1.4-3.5
            2.3-1.4
            2.5-2.6
            2.0-3.9
            """);

        Assert.AreEqual(StationEditRefusal.RunsOverOtherTrack, document.RefusalToMove(new(3, 9), new(2, 9)));
    }

    /// <summary>
    /// Every coordinate of the real stations, moved to a free row: the links must be the same as
    /// before but for that one coordinate, uncontrolled track included.
    /// </summary>
    [TestMethod]
    [DataRow("Munkeröd.txt")]
    [DataRow("Rotebro.txt")]
    [DataRow("Steinsnes.txt")]
    [DataRow("Öxnered.txt")]
    public void MovingACoordinateLeavesEveryOtherLinkAsItWas(string fileName)
    {
        var document = new StationDocument(StationFiles.Read(fileName));
        var links = Links(document.Text);

        foreach (var from in links.SelectMany(link => new[] { link.From, link.To }).Distinct().ToList())
        {
            var to = new GridCoordinate(99, from.Column);
            Assert.IsNull(document.RefusalToMove(from, to), $"{from}");

            var expected = links.Select(link => (link.From == from ? to : link.From, link.To == from ? to : link.To, link.IsUncontrolled));
            Assert.IsTrue(expected.ToHashSet().SetEquals(Links(document.Move(from, to).Text)), $"{from}");
        }
    }

    [TestMethod]
    public void AnInsertedColumnMovesWhatIsAfterIt()
    {
        var document = new StationDocument(Station);

        AssertChanged(document, document.InsertColumn(9),
            ("2.0-2.10", "2.0-2.11"),
            ("3.5-4.6-(4.6-4.9)", "3.5-4.6-(4.6-4.10)"),
            ("2.9:31>:u", "2.10:31>:u"),
            ("2!:2.2,2.9  @11", "2!:2.2,2.10  @11"));
    }

    [TestMethod]
    [DataRow("Munkeröd.txt")]
    [DataRow("Rotebro.txt")]
    [DataRow("Steinsnes.txt")]
    [DataRow("Öxnered.txt")]
    public void AnInsertedColumnOrRowCanBeDeletedAgain(string fileName)
    {
        var document = new StationDocument(StationFiles.Read(fileName));
        var topology = document.Reading.Data!.Topology;
        var links = Links(document.Text);

        for (var column = 1; column <= topology.MaxColumn; column++)
        {
            var inserted = document.InsertColumn(column);
            Assert.IsNull(inserted.RefusalToDeleteColumn(column), $"Column {column}");
            Assert.IsTrue(links.SetEquals(Links(inserted.DeleteColumn(column).Text)), $"Column {column}");
        }
        for (var row = 1; row <= topology.MaxRow; row++)
            Assert.AreEqual(document.Text, document.InsertRow(row).DeleteRow(row).Text, $"Row {row}");
    }

    [TestMethod]
    public void AColumnOfPlainTrackIsDeleted()
    {
        var document = new StationDocument("""
            Testby
            [Tracks]
            2.0-2.3-2.4-2.8
            3.0-3.3
            3.3-3.4
            3.4-3.8
            [Signals]
            2.5:21>:h
            """);

        AssertChanged(document, document.DeleteColumn(3),
            ("2.0-2.3-2.4-2.8", "2.0-2.3-2.7"),
            ("3.3-3.4", null),
            ("3.4-3.8", "3.3-3.7"),
            ("2.5:21>:h", "2.4:21>:h"));
        Assert.AreEqual(StationEditRefusal.RowOrColumnInUse, document.RefusalToDeleteColumn(5), "A signal stands there");
        Assert.AreEqual(StationEditRefusal.RowOrColumnInUse, document.RefusalToDeleteColumn(8), "Track ends there");
        Assert.AreEqual(StationEditRefusal.RowOrColumnInUse, document.RefusalToDeleteRow(2));
    }

    [TestMethod]
    public void StepsAreUndoneAndRedone()
    {
        var history = new StationDocumentHistory(new StationDocument(Station));
        history.Change(history.Current.InsertColumn(9));
        history.Change(history.Current.RenumberPoint(11, 12));
        var edited = history.Current.Text;

        history.Undo();
        history.Undo();
        Assert.AreEqual(Station, history.Current.Text);
        Assert.IsFalse(history.CanUndo);
        Assert.IsFalse(history.HasChanges);

        history.Redo();
        history.Redo();
        Assert.AreEqual(edited, history.Current.Text);
        Assert.IsFalse(history.CanRedo);
    }

    [TestMethod]
    public void AChangeAfterUndoLeavesNothingToRedoAndNoChangeIsNoStep()
    {
        var history = new StationDocumentHistory(new StationDocument(Station));
        history.Change(new StationDocument(Station));
        Assert.IsFalse(history.CanUndo);

        history.Change(history.Current.InsertColumn(9));
        history.Undo();
        history.Change(history.Current.InsertRow(2));
        Assert.IsFalse(history.CanRedo);
    }

    private static SignalDefinition Signal(StationDocument document, string name) =>
        document.Reading.Data!.Topology.Signals.Single(signal => signal.Name == name);

    private static PointDefinition Point(StationDocument document, string label) =>
        document.Reading.Data!.Topology.Points.Single(point => point.Label == label);

    private static HashSet<(GridCoordinate From, GridCoordinate To, bool IsUncontrolled)> Links(string text)
    {
        // Only the tracks, since deriving every route each time would take most of a minute.
        var start = text.IndexOf("[Tracks]", StringComparison.Ordinal);
        var end = text.IndexOf("\n[", start, StringComparison.Ordinal);
        return [.. new UnifiedStationParser().Parse($"Testby\n{text[start..end]}").Topology.Graph.Links
            .Select(link => (link.FromNode.Coordinate, link.ToNode.Coordinate, link.IsUncontrolled))];
    }

    /// <summary>Asserts that these lines differ and no others; a null line is one that is gone.</summary>
    private static void AssertChanged(StationDocument before, StationDocument after, params (string Before, string? After)[] changes)
    {
        var expected = before.Text.Split('\n').ToList();
        foreach (var (line, replacement) in changes)
        {
            var index = expected.IndexOf(line);
            Assert.IsGreaterThanOrEqualTo(0, index, $"'{line}' is in the station");
            if (replacement is null) expected.RemoveAt(index);
            else expected[index] = replacement;
        }
        Assert.AreEqual(string.Join('\n', expected), after.Text);
    }
}
