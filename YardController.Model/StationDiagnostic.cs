namespace Tellurian.Trains.YardController.Model;

public enum StationDiagnosticSeverity
{
    /// <summary>The station loads, but something in the file is not as it should be.</summary>
    Warning,
    /// <summary>The station cannot be loaded, or not operated, until this is corrected.</summary>
    Error
}

/// <summary>
/// One problem found when reading a station file.
/// </summary>
/// <param name="LineNumber">The line it regards, counted from 1; null where it regards no line in particular.</param>
/// <param name="Coordinate">Where in the diagram the problem is, if it has a place there.</param>
public sealed record StationDiagnostic(
    StationDiagnosticSeverity Severity,
    string Message,
    int? LineNumber = null,
    GridCoordinate? Coordinate = null);
