namespace Tellurian.Trains.YardController.Model;

/// <summary>
/// What came out of reading a station file: the station, everything found wrong with it, and
/// which line each object was read from.
/// </summary>
public sealed class StationReading
{
    private readonly IReadOnlyDictionary<object, int> _lineNumbers;

    internal StationReading(UnifiedStationData? data, IReadOnlyList<StationDiagnostic> diagnostics, IReadOnlyDictionary<object, int> lineNumbers)
    {
        Data = data;
        Diagnostics = diagnostics;
        _lineNumbers = lineNumbers;
    }

    /// <summary>Null when the file could not be read; the last diagnostic then says why.</summary>
    public UnifiedStationData? Data { get; }

    public IReadOnlyList<StationDiagnostic> Diagnostics { get; }

    /// <summary>
    /// The line an object of <see cref="Data"/> was read from, counted from 1. Objects are told
    /// apart by reference, since a file may well declare the same thing twice.
    /// </summary>
    public int? LineNumberOf(object item) => _lineNumbers.TryGetValue(item, out var number) ? number : null;
}
