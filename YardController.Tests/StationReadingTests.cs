using Tellurian.Trains.YardController.Model;

namespace YardController.Tests;

/// <summary>What a station file is reported to have wrong with it, and where.</summary>
[TestClass]
public class StationReadingTests
{
    private const string Faulty = """
        Testby

        ' A comment, which still counts as a line.
        [Tracks]
        2.0-2.10
        2.4-3.5

        [Points]
        2.4(1>)-3.5  @801
        2.4(1-3.5

        [Signals]
        2.2:21>:h
        2.2:x
        2.6:22>:h  @abc

        [Labels]
        2.1 Track 1

        [Gaps]
        2.5

        [OccupancySections]
        1:2.0,2.2
        2:2.2,9.9
        3:2.2,2.6

        [Routes]
        21-22:1+
        21-22-23
        21-24:21.22.24
        """;

    [TestMethod]
    [DataRow(10, "Malformed point line")]
    [DataRow(14, "Malformed signal line")]
    [DataRow(15, "Invalid address 'abc' for signal '22'")]
    [DataRow(18, "Malformed label line")]
    [DataRow(21, "Malformed gap line")]
    [DataRow(25, "Occupancy section 2 ends at 9.9")]
    [DataRow(30, "Malformed route line")]
    [DataRow(31, "made up of route 22-24, which is not declared")]
    public void AProblemIsReportedWithItsLine(int lineNumber, string message)
    {
        var diagnostics = new UnifiedStationParser().Read(Faulty).Diagnostics;

        var diagnostic = diagnostics.Single(d => d.Message.Contains(message, StringComparison.Ordinal));
        Assert.AreEqual(lineNumber, diagnostic.LineNumber);
        Assert.AreEqual(StationDiagnosticSeverity.Warning, diagnostic.Severity);
    }

    [TestMethod]
    public void AProblemWithAPlaceInTheDiagramSaysWhere()
    {
        var diagnostics = new UnifiedStationParser().Read(Faulty).Diagnostics;

        Assert.AreEqual(new GridCoordinate(9, 9), diagnostics.Single(d => d.LineNumber == 25).Coordinate);
    }

    [TestMethod]
    public void AFileThatCannotBeReadSaysWhichLineStoppedIt()
    {
        var reading = new UnifiedStationParser().Read("""
            Testby
            [Points]
            2.4(1>)-3.5  @801  &?:2+
            """);

        Assert.IsNull(reading.Data);
        Assert.AreEqual(3, reading.Diagnostics[^1].LineNumber);
        Assert.AreEqual(StationDiagnosticSeverity.Error, reading.Diagnostics[^1].Severity);
    }

    [TestMethod]
    public void ANumberUsedTwiceIsAnErrorSinceTheStationWillNotLoad()
    {
        var reading = new UnifiedStationParser().Read("""
            Testby
            [Tracks]
            2.0-2.10
            2.4-3.5
            2.6-3.7
            [Points]
            2.4(1>)-3.5  @801
            2.6(1>)-3.7  @802
            [Signals]
            2.2:21>:h
            2.8:21>:h
            """);

        var errors = reading.Diagnostics.Where(d => d.Severity == StationDiagnosticSeverity.Error).Select(d => d.LineNumber).ToList();
        Assert.AreSequenceEqual<int?>([8, 11], errors);
    }

    /// <summary>A route that crosses at a plain crossing is rebuilt after it was read, and must not lose its line.</summary>
    [TestMethod]
    [DataRow("Munkeröd.txt")]
    [DataRow("Rotebro.txt")]
    [DataRow("Steinsnes.txt")]
    [DataRow("Öxnered.txt")]
    public void EveryObjectOfAStationIsFoundOnItsLine(string fileName)
    {
        var text = StationFiles.Read(fileName);
        var lines = text.Split('\n');
        var reading = new UnifiedStationParser().Read(text);
        var data = reading.Data!;

        foreach (var route in data.TrainRoutes)
            Assert.StartsWith($"{route.FromSignal}-{route.ToSignal}", lines[reading.LineNumberOf(route)!.Value - 1]);
        foreach (var signal in data.Topology.Signals)
            Assert.StartsWith($"{signal.Coordinate}:", lines[reading.LineNumberOf(signal)!.Value - 1]);
        foreach (var point in data.Topology.Points)
            Assert.Contains($"{point.SwitchPoint}(", lines[reading.LineNumberOf(point)!.Value - 1]);
        foreach (var section in data.OccupancySections)
            Assert.StartsWith($"{section.Number}", lines[reading.LineNumberOf(section)!.Value - 1]);
    }
}
