using Tellurian.Trains.YardController.Model;

namespace YardController.Tests;

/// <summary>Drawing a station: what is written, and that everything already there is left alone.</summary>
[TestClass]
public class StationDrawingTests
{
    private const string Station = """
        Testby

        [Tracks]
        2.0-2.10
        2.4-5.7

        [Signals]
        2.2:21>:h
        """;

    [TestMethod]
    [DataRow("2.10 2.14", "2.10-2.14", DisplayName = "Along a row")]
    [DataRow("3.9 3.3", "3.3-3.9", DisplayName = "Drawn from right to left")]
    [DataRow("6.0 6.4 7.5 7.9", "6.0-6.4-7.5-7.9", DisplayName = "Round bends in one line")]
    [DataRow("2.8 2.13", "2.10-2.13", DisplayName = "Partly over old track")]
    [DataRow("2.3 2.6", null, DisplayName = "Only over old track")]
    [DataRow("3.9 3.9", null, DisplayName = "Nowhere")]
    public void TrackIsAddedOnALineOfItsOwn(string corners, string? line)
    {
        var expected = line is null ? Station : Station.Replace("2.4-5.7\n", $"2.4-5.7\n{line}\n", StringComparison.Ordinal);

        Assert.AreEqual(expected, new StationDocument(Station).AddTrack(Coordinates(corners)).Text);
    }

    /// <summary>The link 2.4-5.7 passes 3.5 without naming it, so new track from there would not be joined to it.</summary>
    [TestMethod]
    public void TrackFromTheMiddleOfALongLinkIsJoinedToIt()
    {
        var document = new StationDocument(Station).AddTrack(Coordinates("3.5 3.9"));

        Assert.AreEqual(Station.Replace("2.4-5.7\n", "2.4-3.5-5.7\n3.5-3.9\n", StringComparison.Ordinal), document.Text);
        Assert.AreEqual(3, document.Tracks.GetNode(new(3, 5))!.Degree);
    }

    [TestMethod]
    public void TrackIsJoinedToWhatItCrossesOnlyAtACorner()
    {
        var over = new StationDocument(Station).AddTrack(Coordinates("5.4 1.8"));
        Assert.AreEqual(Station.Replace("2.4-5.7\n", "2.4-5.7\n5.4-1.8\n", StringComparison.Ordinal), over.Text);
        Assert.AreEqual(2, over.Tracks.GetNode(new(2, 7))!.Degree, "A bridge");

        var across = new StationDocument(Station).AddTrack(Coordinates("5.4 2.7 1.8"));
        Assert.AreEqual(Station.Replace("2.4-5.7\n", "2.4-5.7\n5.4-2.7-1.8\n", StringComparison.Ordinal), across.Text);
        Assert.AreEqual(4, across.Tracks.GetNode(new(2, 7))!.Degree, "A crossing");
    }

    [TestMethod]
    [DataRow("2.0-2.10", "2.4", "2.5", "2.0-2.4|2.5-2.10")]
    [DataRow("2.0-2.10", "2.0", "2.1", "2.1-2.10")]
    [DataRow("2.0-2.10", "2.10", "2.9", "2.0-2.9")]
    [DataRow("2.4-3.5-4.6", "3.5", "4.6", "2.4-3.5")]
    [DataRow("2.4-3.5", "2.4", "3.5", "")]
    [DataRow("2.0-(2.2-2.8)-2.10", "2.4", "2.5", "2.0-(2.2-2.4)|(2.5-2.8)-2.10")]
    [DataRow("2.0-(2.2-2.8)-2.10", "2.0", "2.1", "2.1-(2.2-2.8)-2.10")]
    [DataRow("2.0-2.3!-3.4", "2.3", "3.4", "2.0-2.3!")]
    public void ALinkIsTakenOutOfItsLine(string line, string from, string to, string parts)
    {
        var before = $"Testby\n[Tracks]\n{line}\n7.0-7.9";
        var links = Links(before);

        var after = new StationDocument(before).RemoveTrack([(GridCoordinate.Parse(from), GridCoordinate.Parse(to))]).Text;

        Assert.AreEqual($"Testby\n[Tracks]\n{(parts.Length > 0 ? $"{parts.Replace('|', '\n')}\n" : "")}7.0-7.9", after);
        Assert.HasCount(links.Count - 1, Links(after));
        Assert.IsTrue(links.IsSupersetOf(Links(after)), "Every other link is as it was, uncontrolled track included");
    }

    [TestMethod]
    [DataRow("Munkeröd.txt")]
    [DataRow("Rotebro.txt")]
    [DataRow("Öxnered.txt")]
    public void AnyLinkOfARealStationCanBeTakenOutAndDrawnAgain(string fileName)
    {
        var document = new StationDocument(StationFiles.Read(fileName));
        var links = Pairs(document);

        foreach (var (from, to) in links)
        {
            var without = document.RemoveTrack([(from, to)]);
            Assert.IsTrue(links.Where(link => link != (from, to)).ToHashSet().SetEquals(Pairs(without)), $"{from}-{to}");
            Assert.IsTrue(links.SetEquals(Pairs(without.AddTrack([from, to]))), $"{from}-{to} again");
        }

        static HashSet<(GridCoordinate, GridCoordinate)> Pairs(StationDocument document) =>
            [.. document.Tracks.Links.Select(link => (link.FromNode.Coordinate, link.ToNode.Coordinate))];
    }

    /// <summary>
    /// The points of the real stations were declared by hand. Taken away and suggested again from
    /// the tracks alone, they must come out facing the same way with the same tracks straight.
    /// Which track is straight on a slope differs between the stations, but not within one.
    /// </summary>
    [TestMethod]
    [DataRow("Munkeröd.txt")]
    [DataRow("Rotebro.txt")]
    [DataRow("Steinsnes.txt")]
    [DataRow("Öxnered.txt")]
    public void PointsAreSuggestedAsTheyWereDeclared(string fileName)
    {
        var topology = new UnifiedStationParser().Parse(StationFiles.Read(fileName)).Topology;
        var single = topology.Points.Where(point => topology.Graph.GetNode(point.SwitchPoint) is { Degree: 3 }).ToList();
        Assert.IsNotEmpty(single);

        List<string> different = [];
        foreach (var point in single)
        {
            var others = topology with { Points = [.. topology.Points.Where(other => other.Label.TrimEnd('a', 'b') != point.Label.TrimEnd('a', 'b'))] };
            var suggested = others.SuggestPointAt(point.SwitchPoint, 1).ElementAtOrDefault(0);
            var isAlike = suggested is not null && suggested.Direction == point.Direction
                && Heading(suggested) == Heading(point);
            if (!isAlike) different.Add($"{point.Label} at {point.SwitchPoint}: declared {point.Direction} to {topology.Graph.DeduceDivergingEnd(point)}, suggested {suggested?.Direction} to {suggested?.ExplicitEnd}");
        }
        Assert.IsEmpty(different, string.Join("\n", different));

        // The far end may be declared several cells away, so it is the direction it lies in that counts.
        double Heading(PointDefinition point)
        {
            var end = topology.Graph.DeduceDivergingEnd(point);
            return Math.Round(Math.Atan2(end.Row - point.SwitchPoint.Row, end.Column - point.SwitchPoint.Column), 6);
        }
    }

    [TestMethod]
    public void ACrossoverIsSuggestedFromEitherEnd()
    {
        var tracks = new UnifiedStationParser().Parse("Testby\n[Tracks]\n2.0-2.10\n4.0-4.10\n2.4-3.5-4.6").Topology;

        var points = tracks.SuggestPointAt(new(2, 4), 7);

        Assert.AreSequenceEqual(
            [new PointDefinition("7a", new(2, 4), new(4, 6), DivergeDirection.Forward), new PointDefinition("7b", new(4, 6), new(2, 4), DivergeDirection.Backward)],
            points.ToList());
        Assert.HasCount(1, (tracks with { Points = [points[0] with { Label = "3" }] }).SuggestPointAt(new(4, 6), 7), "The other end has its point already");
        Assert.IsEmpty(tracks.SuggestPointAt(new(2, 5), 7), "Plain track");
    }

    [TestMethod]
    public void AStationIsDrawnFromNothing()
    {
        var document = new StationDocument("Nyby")
            .AddTrack(Coordinates("2.0 2.20"))
            .AddTrack(Coordinates("2.5 3.6 3.14 2.15"));
        document = document.Add(document.Reading.Data!.Topology.SuggestPointAt(new(2, 5), 1));
        document = document.Add(document.Reading.Data!.Topology.SuggestPointAt(new(2, 15), 2))
            .Add(new LabelDefinition("1", new(2, 9), new(2, 11)))
            .Add(new SignalDefinition("21", new(2, 2), true, SignalType.InboundMain))
            .Add(new SignalDefinition("31", new(2, 13), true, SignalType.MainDwarf));

        Assert.AreEqual("""
            Nyby

            [Tracks]
            2.0-2.20
            2.5-3.6-3.14-2.15

            [Points]
            2.5(1>)-3.6
            2.15(<2)-3.14

            [Signals]
            2.2:21>:i
            2.13:31>:h

            [Labels]
            2.9[1]2.11

            """, document.Text);
        Assert.IsEmpty(document.Reading.Diagnostics);
    }

    [TestMethod]
    public void WindowsLineEndingsAreKeptWhenDrawing()
    {
        var text = "Nyby\r\n[Tracks]\r\n2.0-2.10\r\n\r\n[Routes]\r\n21-31";

        var drawn = new StationDocument(text).AddTrack(Coordinates("3.0 3.4")).Add(new SignalDefinition("21", new(2, 2), true)).Text;

        Assert.AreEqual(drawn.ReplaceLineEndings("\r\n"), drawn);
    }

    [TestMethod]
    public void WhatHasLostItsTrackIsAProblem()
    {
        var document = new StationDocument("Testby\n[Tracks]\n2.0-2.10\n4.0-4.4\n[Points]\n6.4(1>)-7.5\n2.4(2>)-3.5\n[Signals]\n9.2:21>:h");

        Assert.AreSequenceEqual<int?>([6, 7, 9], document.Reading.Diagnostics.Select(d => d.LineNumber).Order().ToList());
    }

    private static List<GridCoordinate> Coordinates(string text) => [.. text.Split(' ').Select(GridCoordinate.Parse)];

    private static HashSet<(GridCoordinate, GridCoordinate, bool)> Links(string text) =>
        [.. new UnifiedStationParser().Parse(text).Topology.Graph.Links.Select(link => (link.FromNode.Coordinate, link.ToNode.Coordinate, link.IsUncontrolled))];
}
