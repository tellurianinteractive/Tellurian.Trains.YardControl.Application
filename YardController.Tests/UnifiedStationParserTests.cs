using Tellurian.Trains.YardController.Model;
using Tellurian.Trains.YardController.Model.Control;

namespace YardController.Tests;

[TestClass]
public class UnifiedStationParserTests
{
    private readonly UnifiedStationParser _parser = new();

    #region Track Auto-Fill Tests

    [TestMethod]
    public void ParseTracks_SameRow_AutoFillsIntermediateCoordinates()
    {
        var content = """
            TestStation

            [Tracks]
            2.5-2.10
            """;

        var data = _parser.Parse(content);
        var graph = data.Topology.Graph;

        // Should create 6 nodes: 2.5, 2.6, 2.7, 2.8, 2.9, 2.10
        for (int col = 5; col <= 10; col++)
        {
            Assert.IsNotNull(graph.GetNode(new GridCoordinate(2, col)),
                $"Node at 2.{col} should exist");
        }

        // Should create 5 links
        for (int col = 5; col < 10; col++)
        {
            var link = graph.GetLink(new GridCoordinate(2, col), new GridCoordinate(2, col + 1));
            Assert.IsNotNull(link, $"Link from 2.{col} to 2.{col + 1} should exist");
        }
    }

    [TestMethod]
    public void ParseTracks_Parenthesis_MarksOnlyEnclosedLinksUncontrolled()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.3-(2.3-2.5-1.6)
            """;

        var graph = _parser.Parse(content).Topology.Graph;

        Assert.IsFalse(graph.GetLink(new GridCoordinate(2, 2), new GridCoordinate(2, 3))!.IsUncontrolled);
        Assert.IsTrue(graph.GetLink(new GridCoordinate(2, 3), new GridCoordinate(2, 4))!.IsUncontrolled);
        Assert.IsTrue(graph.GetLink(new GridCoordinate(2, 4), new GridCoordinate(2, 5))!.IsUncontrolled);
        Assert.IsTrue(graph.GetLink(new GridCoordinate(2, 5), new GridCoordinate(1, 6))!.IsUncontrolled);
    }

    [TestMethod]
    public void ParseTracks_DifferentRows_CreatesSingleLink()
    {
        var content = """
            TestStation

            [Tracks]
            2.5-1.6
            """;

        var data = _parser.Parse(content);
        var graph = data.Topology.Graph;

        Assert.IsNotNull(graph.GetNode(new GridCoordinate(2, 5)));
        Assert.IsNotNull(graph.GetNode(new GridCoordinate(1, 6)));
        Assert.IsNotNull(graph.GetLink(new GridCoordinate(2, 5), new GridCoordinate(1, 6)));

        // Should NOT auto-fill intermediate coordinates
        Assert.IsNull(graph.GetNode(new GridCoordinate(2, 6)));
    }

    [TestMethod]
    public void ParseTracks_MixedRowsAndSameRow_HandledCorrectly()
    {
        var content = """
            TestStation

            [Tracks]
            2.5-1.6-1.10
            """;

        var data = _parser.Parse(content);
        var graph = data.Topology.Graph;

        // 2.5 to 1.6 = diagonal, single link
        Assert.IsNotNull(graph.GetLink(new GridCoordinate(2, 5), new GridCoordinate(1, 6)));

        // 1.6 to 1.10 = same row, auto-fill
        for (int col = 6; col <= 10; col++)
        {
            Assert.IsNotNull(graph.GetNode(new GridCoordinate(1, col)),
                $"Node at 1.{col} should exist");
        }
    }

    [TestMethod]
    public void ParseTracks_ForcedNecessaryCoordinate()
    {
        var content = """
            TestStation

            [Tracks]
            2.5-2.10!
            """;

        var data = _parser.Parse(content);
        Assert.Contains(new GridCoordinate(2, 10), data.Topology.ForcedNecessaryCoordinates);
    }

    #endregion

    #region Settings Tests

    [TestMethod]
    public void ParseSettings_LockOffsetAndReleaseDelay()
    {
        var content = """
            TestStation

            [Settings]
            LockOffset:1000
            LockReleaseDelay:30
            """;

        var data = _parser.Parse(content);
        Assert.AreEqual(1000, data.LockAddressOffset);
        Assert.AreEqual(30, data.LockReleaseDelaySeconds);
    }

    #endregion

    #region Point Tests

    [TestMethod]
    public void ParsePoints_SinglePointWithAddress()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.5
            3.0-3.5
            2.5-3.4

            [Points]
            2.5(<1)-3.4  @842
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.Topology.Points);
        var pointDef = data.Topology.Points[0];
        Assert.AreEqual("1", pointDef.Label);
        Assert.AreEqual(new GridCoordinate(2, 5), pointDef.SwitchPoint);

        Assert.HasCount(1, data.Points);
        var point = data.Points[0];
        Assert.AreEqual(1, point.Number);
        Assert.AreEqual(842, point.StraightAddresses[0]);
    }

    [TestMethod]
    public void ParsePoints_PairedPointsWithAddresses()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.5
            3.0-3.5
            2.5-3.4
            4.0-4.5
            3.4-4.3

            [Points]
            2.5(<1a)-3.4(1b>)  @840a,843b
            """;

        var data = _parser.Parse(content);

        // Should create 2 point definitions (paired crossover)
        Assert.HasCount(2, data.Topology.Points);
        Assert.AreEqual("1a", data.Topology.Points[0].Label);
        Assert.AreEqual("1b", data.Topology.Points[1].Label);

        // But only 1 Point (same number)
        Assert.HasCount(1, data.Points);
        Assert.AreEqual(1, data.Points[0].Number);
    }

    [TestMethod]
    public void ParsePoints_GroupedAddresses()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.10
            3.0-3.10
            2.5-3.4
            1.0-1.10
            2.5-1.6

            [Points]
            2.5(<9a)-1.6(9b>)  @(830a,-836b)+(830a,-836b,835,837)-
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.Points);
        var point = data.Points[0];
        Assert.AreEqual(9, point.Number);
        Assert.IsNotEmpty(point.StraightAddresses);
        Assert.IsNotEmpty(point.DivergingAddresses);
    }

    [TestMethod]
    public void ParsePoints_SingleSlaveClause()
    {
        var content = """
            TestStation

            [Tracks]
            7.9-9.11
            7.9-7.11

            [Points]
            7.9(10a>)-9.11(<10b)  @-813a,822b   &-:8-
            """;

        var data = _parser.Parse(content);
        var point = data.Points.Single(p => p.Number == 10);
        Assert.IsNotNull(point.Slaves);
        Assert.HasCount(1, point.Slaves);
        var slave = point.Slaves[0];
        Assert.AreEqual(PointPosition.Diverging, slave.WhenMaster);
        Assert.AreEqual(8, slave.Number);
        Assert.AreEqual(PointPosition.Diverging, slave.Position);
    }

    [TestMethod]
    public void ParsePoints_MultipleSlavesOneMasterPosition()
    {
        var content = """
            TestStation

            [Tracks]
            7.9-9.11

            [Points]
            7.9(10a>)-9.11(<10b)  @-813a,822b   &-:8-,5+
            """;

        var data = _parser.Parse(content);
        var point = data.Points.Single(p => p.Number == 10);
        Assert.HasCount(2, point.Slaves!);
        Assert.AreEqual((PointPosition.Diverging, 8, PointPosition.Diverging),
            (point.Slaves![0].WhenMaster, point.Slaves[0].Number, point.Slaves[0].Position));
        Assert.AreEqual((PointPosition.Diverging, 5, PointPosition.Straight),
            (point.Slaves[1].WhenMaster, point.Slaves[1].Number, point.Slaves[1].Position));
    }

    [TestMethod]
    public void ParsePoints_BothMasterPositions()
    {
        var content = """
            TestStation

            [Tracks]
            7.9-9.11

            [Points]
            7.9(10a>)-9.11(<10b)  @-813a,822b   &+:8+   &-:8-
            """;

        var data = _parser.Parse(content);
        var point = data.Points.Single(p => p.Number == 10);
        Assert.HasCount(2, point.Slaves!);
        var slaves = point.Slaves!;
        Assert.IsTrue(slaves.Any(s => s.WhenMaster == PointPosition.Straight && s.Number == 8 && s.Position == PointPosition.Straight));
        Assert.IsTrue(slaves.Any(s => s.WhenMaster == PointPosition.Diverging && s.Number == 8 && s.Position == PointPosition.Diverging));
    }

    [TestMethod]
    public void ParsePoints_SlaveWithGroupedAddresses()
    {
        // Legacy grouped-address syntax must coexist with slave clauses.
        var content = """
            TestStation

            [Tracks]
            2.5-1.6

            [Points]
            2.5(<9a)-1.6(9b>)  @(830a,-836b)+(830a,-836b,835,837)-   &-:8-
            """;

        var data = _parser.Parse(content);
        var point = data.Points.Single(p => p.Number == 9);
        Assert.IsNotEmpty(point.StraightAddresses);
        Assert.IsNotEmpty(point.DivergingAddresses);
        Assert.HasCount(1, point.Slaves!);
        Assert.AreEqual(8, point.Slaves![0].Number);
    }

    [TestMethod]
    public void ParsePoints_DuplicateMasterPositionRejected()
    {
        var content = """
            TestStation

            [Tracks]
            7.9-9.11

            [Points]
            7.9(10a>)-9.11(<10b)  @-813a,822b   &-:8-   &-:5+
            """;

        Assert.Throws<FormatException>(() => _parser.Parse(content));
    }

    [TestMethod]
    public void ParsePoints_ExactMunkerodConfig()
    {
        // Reproduces the exact lines from Munkeröd.txt for points 8 and 10
        var content = """
            TestStation

            [Tracks]
            4.7-7.10
            7.10-9.12

            [Points]
            4.7(8a>)-7.10(<8b)  @-809a,812b &+:10+
            7.10(10a>)-9.12(<10b)  @-813a,822b &-:8-
            """;

        var data = _parser.Parse(content);
        var p8 = data.Points.Single(p => p.Number == 8);
        var p10 = data.Points.Single(p => p.Number == 10);

        Assert.IsNotNull(p8.Slaves, "Point 8 should have slave clauses parsed");
        Assert.HasCount(1, p8.Slaves);
        Assert.AreEqual(PointPosition.Straight, p8.Slaves[0].WhenMaster);
        Assert.AreEqual(10, p8.Slaves[0].Number);
        Assert.AreEqual(PointPosition.Straight, p8.Slaves[0].Position);

        Assert.IsNotNull(p10.Slaves, "Point 10 should have slave clauses parsed");
        Assert.HasCount(1, p10.Slaves);
        Assert.AreEqual(PointPosition.Diverging, p10.Slaves[0].WhenMaster);
        Assert.AreEqual(8, p10.Slaves[0].Number);
        Assert.AreEqual(PointPosition.Diverging, p10.Slaves[0].Position);
    }

    [TestMethod]
    public void ParsePoints_SlaveRoundTripsThroughWriter()
    {
        var content = """
            TestStation

            [Tracks]
            7.9-9.11

            [Points]
            7.9(10a>)-9.11(<10b)  @-813a,822b   &-:8-
            """;

        var data = _parser.Parse(content);
        var written = UnifiedStationWriter.Write(data);

        // Re-parse the written output and verify slaves survive
        var roundTripped = _parser.Parse(written);
        var point = roundTripped.Points.Single(p => p.Number == 10);
        Assert.HasCount(1, point.Slaves!);
        Assert.AreEqual(PointPosition.Diverging, point.Slaves![0].WhenMaster);
        Assert.AreEqual(8, point.Slaves[0].Number);
        Assert.AreEqual(PointPosition.Diverging, point.Slaves[0].Position);
    }

    #endregion

    #region Signal Tests

    [TestMethod]
    public void ParseSignals_WithAndWithoutAddress()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.10

            [Signals]
            2.5:<21:i  @1050
            2.8:32>:h
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(2, data.Topology.Signals);

        var sig21 = data.Topology.Signals.First(s => s.Name == "21");
        Assert.IsFalse(sig21.DrivesRight);
        Assert.AreEqual(SignalType.InboundMain, sig21.Type);

        var sig32 = data.Topology.Signals.First(s => s.Name == "32");
        Assert.IsTrue(sig32.DrivesRight);
        Assert.AreEqual(SignalType.MainDwarf, sig32.Type);

        // Only signal 21 has an address
        Assert.HasCount(1, data.SignalAddresses);
        Assert.AreEqual("21", data.SignalAddresses[0].SignalName);
        Assert.AreEqual(1050, data.SignalAddresses[0].Address);
    }

    [TestMethod]
    public void ParseSignals_WithFeedbackAddress()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.20

            [Signals]
            2.15:32>:h  @1051;1060
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.SignalAddresses);
        Assert.AreEqual(1051, data.SignalAddresses[0].Address);
        Assert.AreEqual(1060, data.SignalAddresses[0].FeedbackAddress);
    }

    [TestMethod]
    public void ParseSignals_BufferStop()
    {
        var content = """
            TestStation

            [Tracks]
            7.1-7.10

            [Signals]
            7.1:<47s
            """;

        var data = _parser.Parse(content);

        var bufferStop = data.Topology.Signals.Single();
        Assert.AreEqual("47", bufferStop.Name);
        Assert.AreEqual(new GridCoordinate(7, 1), bufferStop.Coordinate);
        Assert.IsFalse(bufferStop.DrivesRight);
        Assert.AreEqual(SignalType.BufferStop, bufferStop.Type);
        Assert.IsTrue(bufferStop.Type.IsBufferStop);
        Assert.IsTrue(bufferStop.Type.IsShuntingOnly, "A buffer stop can only end a shunting movement.");
        Assert.IsFalse(bufferStop.Type.IsMainOnly);
    }

    [TestMethod]
    public void ParseSignals_Fictitious()
    {
        var content = """
            TestStation

            [Tracks]
            1.0-1.10

            [Signals]
            1.10:41>f
            """;

        var data = _parser.Parse(content);

        var informationPoint = data.Topology.Signals.Single();
        Assert.AreEqual("41", informationPoint.Name);
        Assert.AreEqual(SignalType.Fictitious, informationPoint.Type);
        Assert.IsTrue(informationPoint.Type.IsFictitious);
        Assert.IsFalse(informationPoint.IsHidden, "An information point is drawn, so it can be clicked.");
        Assert.IsFalse(informationPoint.Type.IsShuntingOnly, "An information point may start and end train routes too.");
        Assert.IsFalse(informationPoint.Type.IsMainOnly);
    }

    [TestMethod]
    public void ParseSignals_FictitiousShunting()
    {
        var content = """
            TestStation

            [Tracks]
            1.0-1.10

            [Signals]
            1.10:41>g
            """;

        var data = _parser.Parse(content);

        var informationPoint = data.Topology.Signals.Single();
        Assert.AreEqual(SignalType.FictitiousShunting, informationPoint.Type);
        Assert.IsTrue(informationPoint.Type.IsFictitious);
        Assert.IsTrue(informationPoint.Type.IsShuntingOnly, "A 'g' information point only serves shunting routes.");
    }

    [TestMethod]
    public void ParseSignals_BufferStop_AcceptsColonBeforeTypeMarker()
    {
        var content = """
            TestStation

            [Tracks]
            7.1-7.10

            [Signals]
            7.1:<47:s
            """;

        var data = _parser.Parse(content);

        Assert.AreEqual(SignalType.BufferStop, data.Topology.Signals.Single().Type);
    }

    [TestMethod]
    public void ParseSignals_WithoutTypeMarker_IsDefault()
    {
        var content = """
            TestStation

            [Tracks]
            7.1-7.10

            [Signals]
            7.5:<47
            """;

        var data = _parser.Parse(content);

        Assert.AreEqual(SignalType.Default, data.Topology.Signals.Single().Type);
    }

    [TestMethod]
    public void ParseSignals_HiddenSignal()
    {
        var content = """
            TestStation

            [Tracks]
            7.0-7.25

            [Signals]
            7.23:<11:x
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.Topology.Signals);
        Assert.IsTrue(data.Topology.Signals[0].IsHidden);
    }

    #endregion

    #region Label Tests

    [TestMethod]
    public void ParseLabels()
    {
        var content = """
            TestStation

            [Tracks]
            1.20-1.25

            [Labels]
            1.21[Spar 1a]1.22
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.Topology.Labels);
        Assert.AreEqual("Spar 1a", data.Topology.Labels[0].Text);
    }

    #endregion

    #region Gap Tests

    [TestMethod]
    public void ParseGaps()
    {
        var content = """
            TestStation

            [Tracks]
            1.5-1.10

            [Gaps]
            1.5|1.6
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.Topology.Gaps);
        Assert.AreEqual(new GridCoordinate(1, 5), data.Topology.Gaps[0].Coordinate);
        Assert.AreEqual(new GridCoordinate(1, 6), data.Topology.Gaps[0].LinkEnd);
    }

    #endregion

    #region Platform Tests

    [TestMethod]
    public void ParsePlatforms()
    {
        var content = """
            TestStation

            [Tracks]
            1.5-1.10
            2.5-2.10

            [Platforms]
            1.5,1.10:o
            2.5,2.10:u
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(2, data.Topology.Platforms);

        var over = data.Topology.Platforms[0];
        CollectionAssert.AreEqual(new GridCoordinate[] { new(1, 5), new(1, 10) }, over.Coordinates.ToArray());
        Assert.AreEqual(PlatformSide.Over, over.Side);

        var under = data.Topology.Platforms[1];
        CollectionAssert.AreEqual(new GridCoordinate[] { new(2, 5), new(2, 10) }, under.Coordinates.ToArray());
        Assert.AreEqual(PlatformSide.Under, under.Side);
    }

    [TestMethod]
    public void ParsePlatforms_SideLetterIsCaseInsensitive()
    {
        var content = """
            TestStation

            [Tracks]
            1.5-1.10

            [Platforms]
            1.5,1.10:O
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.Topology.Platforms);
        Assert.AreEqual(PlatformSide.Over, data.Topology.Platforms[0].Side);
    }

    [TestMethod]
    public void ParsePlatforms_MalformedLineIsSkipped()
    {
        var content = """
            TestStation

            [Tracks]
            1.5-1.10

            [Platforms]
            ' a platform must say which side of the track it is on
            1.5,1.10
            1.5,1.10:x
            1.5,1.10:u
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.Topology.Platforms);
        Assert.AreEqual(PlatformSide.Under, data.Topology.Platforms[0].Side);
    }

    [TestMethod]
    public void ParsePlatforms_MissingSectionGivesNoPlatforms()
    {
        var content = """
            TestStation

            [Tracks]
            1.5-1.10
            """;

        var data = _parser.Parse(content);

        Assert.IsEmpty(data.Topology.Platforms);
    }

    [TestMethod]
    public void WritePlatforms_RoundTrips()
    {
        var content = """
            TestStation

            [Tracks]
            1.5-1.10
            3.4-2.5-2.10

            [Platforms]
            1.5,1.10:o
            3.4,2.5,2.10:u
            """;

        var written = UnifiedStationWriter.Write(_parser.Parse(content));
        var data = _parser.Parse(written);

        Assert.HasCount(2, data.Topology.Platforms);
        CollectionAssert.AreEqual(new GridCoordinate[] { new(1, 5), new(1, 10) }, data.Topology.Platforms[0].Coordinates.ToArray());
        Assert.AreEqual(PlatformSide.Over, data.Topology.Platforms[0].Side);
        CollectionAssert.AreEqual(new GridCoordinate[] { new(3, 4), new(2, 5), new(2, 10) }, data.Topology.Platforms[1].Coordinates.ToArray());
        Assert.AreEqual(PlatformSide.Under, data.Topology.Platforms[1].Side);
    }

    [TestMethod]
    [DataRow("1.2", "1.6", true, DisplayName = "Level")]
    [DataRow("3.6", "1.8", true, DisplayName = "Slanting")]
    [DataRow("1.8", "3.6", true, DisplayName = "Right to left")]
    [DataRow("2.7", "1.8", true, DisplayName = "From partway along a link")]
    [DataRow("1.2", "1.9", false, DisplayName = "Past the end of the track")]
    [DataRow("1.2", "3.6", false, DisplayName = "Cuts the corner of a bend")]
    [DataRow("1.2", "3.2", false, DisplayName = "No track between")]
    public void RunsStraightBetween(string from, string to, bool expected)
    {
        var graph = _parser.Parse("""
            TestStation

            [Tracks]
            1.2-1.6-1.8
            3.2-3.6-1.8
            """).Topology.Graph;

        Assert.AreEqual(expected, graph.RunsStraightBetween(GridCoordinate.Parse(from), GridCoordinate.Parse(to)));
    }

    #endregion

    #region Translation Tests

    [TestMethod]
    public void ParseTranslations()
    {
        var content = """
            TestStation

            [Translations]
            en;sv
            Track;Spar

            [Tracks]
            1.0-1.5
            """;

        var data = _parser.Parse(content);

        Assert.IsNotNull(data.Translations);
        Assert.HasCount(2, data.Translations.Languages);
        Assert.AreEqual("en", data.Translations.Languages[0]);
        Assert.AreEqual("sv", data.Translations.Languages[1]);
        Assert.HasCount(1, data.Translations.Rows);
        Assert.AreEqual("Track", data.Translations.Rows[0][0]);
        Assert.AreEqual("Spar", data.Translations.Rows[0][1]);
    }

    #endregion

    #region Turntable Tests

    [TestMethod]
    public void ParseTurntable()
    {
        var content = """
            TestStation

            [Tracks]
            1.0-1.5

            [Turntable]
            Tracks:1-3
            Offset:196
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(3, data.TurntableTracks);
        Assert.AreEqual(1, data.TurntableTracks[0].Number);
        Assert.AreEqual(197, data.TurntableTracks[0].Address);
        Assert.AreEqual(2, data.TurntableTracks[1].Number);
        Assert.AreEqual(198, data.TurntableTracks[1].Address);
        Assert.AreEqual(3, data.TurntableTracks[2].Number);
        Assert.AreEqual(199, data.TurntableTracks[2].Address);
    }

    #endregion

    #region Shunting Area Tests

    [TestMethod]
    public void ParseShuntingAreas_SplitsShunterPointsFromFlankProtection()
    {
        var content = """
            TestStation

            [Tracks]
            1.0-1.5

            [ShuntingAreas]
            2:Hoger:15,17,20,22,24
            5:Rundgang 4a:4,27+,19
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(2, data.ShuntingAreas);

        var right = data.ShuntingAreas[0];
        Assert.AreEqual(2, right.Number);
        Assert.AreEqual("Hoger", right.Name);
        CollectionAssert.AreEqual(new[] { 15, 17, 20, 22, 24 }, right.ShunterPointNumbers.ToArray());
        Assert.IsEmpty(right.FlankProtection);

        var runaround = data.ShuntingAreas[1];
        Assert.AreEqual(5, runaround.Number);
        Assert.AreEqual("Rundgang 4a", runaround.Name);
        CollectionAssert.AreEqual(new[] { 4, 19 }, runaround.ShunterPointNumbers.ToArray());
        var flank = runaround.FlankProtection.Single();
        Assert.AreEqual(27, flank.Number);
        Assert.AreEqual(PointPosition.Straight, flank.Position);
        Assert.IsFalse(flank.IsOnRoute, "Flank protection is never an on-route point.");
    }

    [TestMethod]
    public void ParseShuntingAreas_IgnoresMalformedLines()
    {
        var content = """
            TestStation

            [Tracks]
            1.0-1.5

            [ShuntingAreas]
            1:MissingPoints
            0:ZeroNumber:10
            3:Good:10,x,12
            """;

        var data = _parser.Parse(content);

        var area = data.ShuntingAreas.Single();
        Assert.AreEqual(3, area.Number);
        CollectionAssert.AreEqual(new[] { 10, 12 }, area.ShunterPointNumbers.ToArray());
    }

    [TestMethod]
    public void ParseShuntingAreas_RoundTripsThroughWriter()
    {
        var content = """
            TestStation

            [Tracks]
            1.0-1.5

            [ShuntingAreas]
            5:Rundgang 4a:4,27+,19
            """;

        var written = UnifiedStationWriter.Write(_parser.Parse(content));
        var roundTripped = _parser.Parse(written);

        var area = roundTripped.ShuntingAreas.Single();
        Assert.AreEqual(5, area.Number);
        Assert.AreEqual("Rundgang 4a", area.Name);
        CollectionAssert.AreEqual(new[] { 4, 27, 19 }, area.Points.Select(p => p.Number).ToArray());
        Assert.AreEqual(PointPosition.Straight, area.FlankProtection.Single().Position);
    }

    #endregion

    #region Route Tests

    [TestMethod]
    public void ParseRoutes_ManualRoute()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.30
            3.0-3.30

            [Signals]
            2.5:<21:i
            2.20:<31:h

            [Routes]
            21-31:1+,3+,7+
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.TrainRoutes);
        var route = data.TrainRoutes[0];
        Assert.AreEqual(21, route.FromSignal);
        Assert.AreEqual(31, route.ToSignal);
        Assert.HasCount(3, route.PointCommands);
    }

    [TestMethod]
    public void ParseRoutes_ManualRouteWithFlankProtection()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.30

            [Signals]
            2.5:<35:h
            2.20:<41:u

            [Routes]
            35-41:x25+,27+,4+,2+
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.TrainRoutes);
        var route = data.TrainRoutes[0];
        Assert.HasCount(4, route.PointCommands);
        // x25+ should have IsOnRoute = false
        var flankPoint = route.PointCommands.First(p => p.Number == 25);
        Assert.IsFalse(flankPoint.IsOnRoute);
        // Others should have IsOnRoute = true
        Assert.IsTrue(route.PointCommands.First(p => p.Number == 27).IsOnRoute);
    }

    [TestMethod]
    public void ParseRoutes_CompositeRoute()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.30

            [Signals]
            2.5:<21:i
            2.15:<31:h
            2.25:<35:h

            [Routes]
            21-31:1+,3+
            31-35:16+,19+
            21-35:21.31.35
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(3, data.TrainRoutes);
        var composite = data.TrainRoutes[2];
        Assert.AreEqual(21, composite.FromSignal);
        Assert.AreEqual(35, composite.ToSignal);
        // Should have combined point commands from both sub-routes
        Assert.IsGreaterThanOrEqualTo(3, composite.PointCommands.Count());
        // Should have intermediate signal 31
        Assert.HasCount(1, composite.IntermediateSignals);
        Assert.AreEqual(31, composite.IntermediateSignals[0]);
    }

    [TestMethod]
    public void ParseRoutes_ManualRouteWithAddress()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.30
            3.0-3.30

            [Signals]
            2.5:<21:i
            2.20:<31:h

            [Routes]
            21-31:1+,3+,7+  @500
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.TrainRoutes);
        var route = data.TrainRoutes[0];
        Assert.AreEqual(21, route.FromSignal);
        Assert.AreEqual(31, route.ToSignal);
        Assert.IsTrue(route.HasAddress);
        Assert.AreEqual(500, route.Address);
        Assert.HasCount(3, route.PointCommands);
    }

    [TestMethod]
    public void ParseRoutes_CompositeRouteWithAddress()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.30

            [Signals]
            2.5:<21:i
            2.15:<31:h
            2.25:<35:h

            [Routes]
            21-31:1+,3+
            31-35:16+,19+
            21-35:21.31.35  @501
            """;

        var data = _parser.Parse(content);

        var composite = data.TrainRoutes[2];
        Assert.IsTrue(composite.HasAddress);
        Assert.AreEqual(501, composite.Address);
    }

    [TestMethod]
    public void ParseRoutes_RouteWithoutAddress_HasNoAddress()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.30

            [Signals]
            2.5:<21:i
            2.20:<31:h

            [Routes]
            21-31:1+,3+
            """;

        var data = _parser.Parse(content);

        var route = data.TrainRoutes[0];
        Assert.IsFalse(route.HasAddress);
        Assert.IsNull(route.Address);
    }

    #endregion

    #region Auto-Route Derivation Tests

    [TestMethod]
    public void ParseRoutes_AutoDerived_SimpleLinearPath()
    {
        // Build a simple topology: straight track with one point
        // Signal 21 drives left at 2.10, Signal 31 drives left at 2.0
        // Point 1 at 2.5 diverging to 3.4
        var content = """
            TestStation

            [Tracks]
            2.0-2.10
            3.0-3.5
            2.5-3.4

            [Points]
            2.5(<1)-3.4  @842

            [Signals]
            2.10:<21:h
            2.0:<31:h

            [Routes]
            21-31
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.TrainRoutes);
        var route = data.TrainRoutes[0];
        Assert.AreEqual(21, route.FromSignal);
        Assert.AreEqual(31, route.ToSignal);
        // The route from 2.10 to 2.0 goes straight through point 1
        Assert.IsTrue(route.PointCommands.Any());
        var pointCmd = route.PointCommands.First(p => p.Number == 1);
        Assert.AreEqual(PointPosition.Straight, pointCmd.Position);
    }

    [TestMethod]
    public void ParseRoutes_AutoDerivedWithManualFlank()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.10
            3.0-3.5
            2.5-3.4

            [Points]
            2.5(<1)-3.4  @842

            [Signals]
            2.10:<21:h
            2.0:<31:h

            [Routes]
            21-31:x5+
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.TrainRoutes);
        var route = data.TrainRoutes[0];
        // Should have auto-derived on-route point + manual flank point
        Assert.IsTrue(route.PointCommands.Any(p => p.IsOnRoute));
        Assert.IsTrue(route.PointCommands.Any(p => !p.IsOnRoute && p.Number == 5));
    }

    #endregion

    #region Comments and Station Name Tests

    [TestMethod]
    public void ParseStationName()
    {
        var content = """
            Munkerod

            [Tracks]
            1.0-1.5
            """;

        var data = _parser.Parse(content);
        Assert.AreEqual("Munkerod", data.Name);
        Assert.AreEqual("Munkerod", data.Topology.Name);
    }

    [TestMethod]
    public void ParseComments_Ignored()
    {
        var content = """
            TestStation

            [Tracks]
            ' This is a comment
            2.0-2.5

            [Settings]
            ' Another comment
            LockOffset:500
            """;

        var data = _parser.Parse(content);
        Assert.AreEqual(500, data.LockAddressOffset);
        Assert.IsNotNull(data.Topology.Graph.GetNode(new GridCoordinate(2, 0)));
    }

    #endregion

    #region Full Integration Test

    [TestMethod]
    public void ParseFullStation_AllSections()
    {
        var content = """
            Teststation

            [Translations]
            en;sv
            Track;Spar

            [Settings]
            LockOffset:1000
            LockReleaseDelay:30

            [Tracks]
            2.0-2.10
            3.0-3.10
            2.5-3.4

            [Points]
            2.5(<1)-3.4  @842

            [Signals]
            2.1:<21:i  @1050
            2.8:32>:h  @1051;1060

            [Labels]
            2.2[Spar 2]2.3

            [Gaps]
            2.3|2.4

            [Turntable]
            Tracks:1-3
            Offset:196

            [Routes]
            21-32:1+
            """;

        var data = _parser.Parse(content);

        Assert.AreEqual("Teststation", data.Name);
        Assert.AreEqual(1000, data.LockAddressOffset);
        Assert.AreEqual(30, data.LockReleaseDelaySeconds);
        Assert.IsNotNull(data.Translations);
        Assert.HasCount(1, data.Topology.Points);
        Assert.HasCount(1, data.Points);
        Assert.HasCount(2, data.Topology.Signals);
        Assert.HasCount(2, data.SignalAddresses);
        Assert.HasCount(1, data.Topology.Labels);
        Assert.HasCount(1, data.Topology.Gaps);
        Assert.HasCount(3, data.TurntableTracks);
        Assert.HasCount(1, data.TrainRoutes);
    }

    #endregion

    #region Hidden Points Tests

    [TestMethod]
    public void ParseHiddenPoints_BasicHiddenPoint()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.10

            [HiddenPoints]
            100  @567,598
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.Points);
        var point = data.Points[0];
        Assert.AreEqual(100, point.Number);
        Assert.IsTrue(point.IsHidden);
        Assert.AreEqual(567, point.StraightAddresses[0]);
        Assert.AreEqual(598, point.StraightAddresses[1]);
    }

    [TestMethod]
    public void ParseHiddenPoints_WithNotificationSuffix()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.10

            [HiddenPoints]
            100  @-567n,598cn
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.Points);
        var point = data.Points[0];
        Assert.AreEqual(100, point.Number);
        Assert.IsTrue(point.IsHidden);
        Assert.IsNotNull(point.MessageKinds);
        Assert.AreEqual(AccessoryMessageKind.Notification, point.MessageKinds[567]);
        Assert.AreEqual(AccessoryMessageKind.Both, point.MessageKinds[598]);
    }

    [TestMethod]
    public void ParseHiddenPoints_MultiplHiddenPoints()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.10

            [HiddenPoints]
            100  @567n
            101  @-400n
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(2, data.Points);
        Assert.IsTrue(data.Points.All(p => p.IsHidden));
        Assert.AreEqual(100, data.Points[0].Number);
        Assert.AreEqual(101, data.Points[1].Number);
    }

    [TestMethod]
    public void ParseHiddenPoints_WithLockOffset()
    {
        var content = """
            TestStation

            [Settings]
            LockOffset:1000

            [Tracks]
            2.0-2.10

            [HiddenPoints]
            100  @567n
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.Points);
        Assert.AreEqual(1000, data.Points[0].LockAddressOffset);
    }

    [TestMethod]
    public void ParseHiddenPoints_InRouteWithRegularPoints()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.30
            3.0-3.30

            [Points]
            2.5(<1)-3.4  @842

            [Signals]
            2.5:<21:i
            2.20:<31:h

            [HiddenPoints]
            100  @567n

            [Routes]
            21-31:1+,100+
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.TrainRoutes);
        var route = data.TrainRoutes[0];
        Assert.HasCount(2, route.PointCommands);
        Assert.IsTrue(route.PointCommands.Any(p => p.Number == 100));
    }

    #endregion

    #region Address MessageKind Suffix in Regular Points

    [TestMethod]
    public void ParsePoints_WithNotificationSuffix()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.5
            3.0-3.5
            2.5-3.4

            [Points]
            2.5(<1)-3.4  @842n
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.Points);
        var point = data.Points[0];
        Assert.IsFalse(point.IsHidden);
        Assert.IsNotNull(point.MessageKinds);
        Assert.AreEqual(AccessoryMessageKind.Notification, point.MessageKinds[842]);
    }

    [TestMethod]
    public void ParsePoints_WithoutSuffix_HasNoMessageKinds()
    {
        var content = """
            TestStation

            [Tracks]
            2.0-2.5
            3.0-3.5
            2.5-3.4

            [Points]
            2.5(<1)-3.4  @842
            """;

        var data = _parser.Parse(content);

        Assert.HasCount(1, data.Points);
        Assert.IsNull(data.Points[0].MessageKinds);
    }

    #endregion

    #region Route Path Diagnostics

    [TestMethod]
    public void Route92_82_ShouldNotGoVia5_7()
    {
        // Load the unified station file
        var stationPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "YardController.Web", "Data", "Munkeröd.txt"));
        var content = File.ReadAllText(stationPath);
        var data = _parser.Parse(content);
        var graph = data.Topology.Graph;
        var points = data.Topology.Points;
        var signals = data.Topology.Signals;

        // Dump point definitions at switch 7.5
        Console.WriteLine("=== Point definitions at switch 7.5 ===");
        foreach (var p in points.Where(p => p.SwitchPoint == new GridCoordinate(7, 5)))
        {
            var straight = graph.DeduceStraightArm(p);
            var diverging = graph.DeduceDivergingEnd(p);
            Console.WriteLine($"  Point {p.Label}: switch={p.SwitchPoint}, explicitEnd={p.ExplicitEnd}, " +
                $"dir={p.Direction}, explicitIsStraight={p.ExplicitEndIsStraight}");
            Console.WriteLine($"    DeduceStraightArm={straight}, DeduceDivergingEnd={diverging}");
        }

        // Dump point definitions at switch 7.9
        Console.WriteLine("\n=== Point definitions at switch 7.9 ===");
        foreach (var p in points.Where(p => p.SwitchPoint == new GridCoordinate(7, 9)))
        {
            var straight = graph.DeduceStraightArm(p);
            var diverging = graph.DeduceDivergingEnd(p);
            Console.WriteLine($"  Point {p.Label}: switch={p.SwitchPoint}, explicitEnd={p.ExplicitEnd}, " +
                $"dir={p.Direction}, explicitIsStraight={p.ExplicitEndIsStraight}");
            Console.WriteLine($"    DeduceStraightArm={straight}, DeduceDivergingEnd={diverging}");
        }

        // Dump neighbors at key nodes
        Console.WriteLine("\n=== Forward neighbors at key nodes ===");
        foreach (var coord in new[] { new GridCoordinate(7, 5), new GridCoordinate(7, 6), new GridCoordinate(7, 9) })
        {
            var fwd = graph.GetDirectedAdjacentCoordinates(coord, true).ToList();
            var bwd = graph.GetDirectedAdjacentCoordinates(coord, false).ToList();
            Console.WriteLine($"  {coord}: fwd=[{string.Join(", ", fwd)}], bwd=[{string.Join(", ", bwd)}]");
        }

        // Find the composite route 92-82
        var route = data.TrainRoutes.FirstOrDefault(r => r.FromSignal == 92 && r.ToSignal == 82);
        Assert.IsNotNull(route, "Route 92-82 should exist");

        Console.WriteLine($"\nRoute 92-82 points: {string.Join(", ", route.PointCommands.Select(p => $"{p.Number}{(p.Position == PointPosition.Straight ? "+" : "-")}{(p.IsOnRoute ? "" : "(flank)")}"))}");
        Console.WriteLine($"Intermediate signals: {string.Join(", ", route.IntermediateSignals)}");

        var fromSignalDef = signals.First(s => s.Name == "92");
        var toSignalDef = signals.First(s => s.Name == "82");
        var intermediateSignal10 = signals.First(s => s.Name == "10");

        Console.WriteLine($"\nSignal 92 at {fromSignalDef.Coordinate}, drivesRight={fromSignalDef.DrivesRight}");
        Console.WriteLine($"Signal 10 at {intermediateSignal10.Coordinate}, drivesRight={intermediateSignal10.DrivesRight}");
        Console.WriteLine($"Signal 82 at {toSignalDef.Coordinate}, drivesRight={toSignalDef.DrivesRight}");

        // Test segment 1 WITHOUT route points (should find shortest path)
        var segment1NoConstraints = graph.FindRoutePath(
            fromSignalDef.Coordinate, intermediateSignal10.Coordinate,
            fromSignalDef.DrivesRight, points);
        Console.WriteLine($"\nSegment 1 (92→10) WITHOUT routePoints ({segment1NoConstraints.Count} links):");
        foreach (var link in segment1NoConstraints)
            Console.WriteLine($"  {link.FromNode.Coordinate} → {link.ToNode.Coordinate}");

        // Segment 1 WITH route points
        var segment1 = graph.FindRoutePath(
            fromSignalDef.Coordinate, intermediateSignal10.Coordinate,
            fromSignalDef.DrivesRight, points, route.PointCommands.ToList());
        Console.WriteLine($"\nSegment 1 (92→10) WITH routePoints ({segment1.Count} links):");
        foreach (var link in segment1)
            Console.WriteLine($"  {link.FromNode.Coordinate} → {link.ToNode.Coordinate}");

        // Segment 2 WITH route points
        var segment2 = graph.FindRoutePath(
            intermediateSignal10.Coordinate, toSignalDef.Coordinate,
            intermediateSignal10.DrivesRight, points, route.PointCommands.ToList());
        Console.WriteLine($"\nSegment 2 (10→82) WITH routePoints ({segment2.Count} links):");
        foreach (var link in segment2)
            Console.WriteLine($"  {link.FromNode.Coordinate} → {link.ToNode.Coordinate}");

        // Segment 2 WITHOUT route points
        var segment2NoConstraints = graph.FindRoutePath(
            intermediateSignal10.Coordinate, toSignalDef.Coordinate,
            intermediateSignal10.DrivesRight, points);
        Console.WriteLine($"\nSegment 2 (10→82) WITHOUT routePoints ({segment2NoConstraints.Count} links):");
        foreach (var link in segment2NoConstraints)
            Console.WriteLine($"  {link.FromNode.Coordinate} → {link.ToNode.Coordinate}");

        // Test with ONLY the sub-route points for each segment
        var route92_10 = data.TrainRoutes.FirstOrDefault(r => r.FromSignal == 92 && r.ToSignal == 10);
        if (route92_10 != null)
        {
            var seg1Only = graph.FindRoutePath(
                fromSignalDef.Coordinate, intermediateSignal10.Coordinate,
                fromSignalDef.DrivesRight, points, route92_10.PointCommands.ToList());
            Console.WriteLine($"\nSegment 1 with ONLY 92-10 points ({seg1Only.Count} links):");
            foreach (var link in seg1Only)
                Console.WriteLine($"  {link.FromNode.Coordinate} → {link.ToNode.Coordinate}");
        }

        var route10_82 = data.TrainRoutes.FirstOrDefault(r => r.FromSignal == 10 && r.ToSignal == 82);
        if (route10_82 != null)
        {
            var seg2Only = graph.FindRoutePath(
                intermediateSignal10.Coordinate, toSignalDef.Coordinate,
                intermediateSignal10.DrivesRight, points, route10_82.PointCommands.ToList());
            Console.WriteLine($"\nSegment 2 with ONLY 10-82 points ({seg2Only.Count} links):");
            foreach (var link in seg2Only)
                Console.WriteLine($"  {link.FromNode.Coordinate} → {link.ToNode.Coordinate}");
        }

        // Isolate which route point causes the issue for segment 1
        Console.WriteLine("\n=== Isolating problematic route point for segment 1 ===");
        var basePoints = new List<PointCommand>(); // no route points -> correct
        foreach (var cmd in route92_10?.PointCommands ?? [])
        {
            basePoints.Add(cmd);
            var testPath = graph.FindRoutePath(
                fromSignalDef.Coordinate, intermediateSignal10.Coordinate,
                fromSignalDef.DrivesRight, points, basePoints);
            var coords = new HashSet<GridCoordinate>();
            foreach (var link in testPath)
            {
                coords.Add(link.FromNode.Coordinate);
                coords.Add(link.ToNode.Coordinate);
            }
            var via57 = coords.Contains(new GridCoordinate(5, 7));
            Console.WriteLine($"  After adding {cmd.Number}{(cmd.Position == PointPosition.Straight ? "+" : "-")}: " +
                $"links={testPath.Count}, via5.7={via57}");
        }

        // Isolate which route point breaks segment 2
        Console.WriteLine("\n=== Isolating problematic route point for segment 2 ===");
        var seg2Points = new List<PointCommand>(route10_82?.PointCommands ?? []);
        foreach (var cmd in route92_10?.PointCommands ?? [])
        {
            seg2Points.Add(cmd);
            var testPath = graph.FindRoutePath(
                intermediateSignal10.Coordinate, toSignalDef.Coordinate,
                intermediateSignal10.DrivesRight, points, seg2Points);
            Console.WriteLine($"  After adding {cmd.Number}{(cmd.Position == PointPosition.Straight ? "+" : "-")}: " +
                $"links={testPath.Count}");
        }

        // Verify segment 1 does NOT go through 5.7
        var segment1Coords = new HashSet<GridCoordinate>();
        foreach (var link in segment1)
        {
            segment1Coords.Add(link.FromNode.Coordinate);
            segment1Coords.Add(link.ToNode.Coordinate);
        }

        Assert.DoesNotContain(new GridCoordinate(5, 7), segment1Coords,
            "Segment 92→10 should NOT go through 5.7");
    }

    #endregion

    /// <summary>
    /// One track with a point at 1.8. Running right from 10 it passes 11, 12 and, on the straight
    /// leg, 13; 90 faces the other way, 91 is an information point and 14 stands on the other leg.
    /// </summary>
    private const string StationWithSignalsAlongRoutes = """
        Test
        [Tracks]
        1.0-1.2-1.4-1.5-1.6-1.8-1.10-1.12
        1.8-2.9-2.10-2.12
        [Points]
        1.8(1>)-2.9 @801
        [Signals]
        1.2:10>:h
        1.2:<80:h
        1.4:11>:d
        1.5:<90:d
        1.5:91>:g
        1.6:12>:h
        1.10:13>:h
        1.12:20>:u
        1.12:<70:h
        2.10:14>:d
        2.12:21>:u
        [Routes]
        10-20
        10-21:x5+
        70-80
        10-12
        12-20
        12-21:1-
        10-20:10.12.20
        """;

    [TestMethod]
    [DataRow(0, "11,12,13", DisplayName = "Signals facing the way of the route, in order")]
    [DataRow(1, "11,12,14", DisplayName = "Signals on the leg taken, with flank protection given")]
    [DataRow(2, "90", DisplayName = "A route running left passes the signals facing left")]
    [DataRow(5, "", DisplayName = "A route with its points spelled out finds none")]
    [DataRow(6, "11,12,13", DisplayName = "A composite route includes those its parts pass")]
    public void DerivedRoute_FindsTheSignalsItPasses(int routeIndex, string expected)
    {
        var routes = _parser.Parse(StationWithSignalsAlongRoutes).TrainRoutes;

        Assert.HasCount(7, routes);
        Assert.AreEqual(expected, string.Join(',', routes[routeIndex].IntermediateSignals));
    }

    [TestMethod]
    public void DerivedRoutes_SurviveBeingWrittenAndReadAgain()
    {
        var original = _parser.Parse(StationWithSignalsAlongRoutes);

        var reread = _parser.Parse(UnifiedStationWriter.Write(original));

        static string Describe(TrainRouteCommand route) => $"{route} via {string.Join('.', route.IntermediateSignals)}";
        CollectionAssert.AreEqual(original.TrainRoutes.Take(6).Select(Describe).ToArray(), reread.TrainRoutes.Take(6).Select(Describe).ToArray());
    }
}
