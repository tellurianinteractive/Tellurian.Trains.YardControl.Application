using Tellurian.Trains.YardController.Model;
using Tellurian.Trains.YardController.Model.Control;
using Tellurian.Trains.YardController.Model.Validation;

namespace YardController.Web.Services;

/// <summary>
/// Interface for yard data service that provides access to all yard data
/// and notifies when data changes.
/// </summary>
public interface IYardDataService
{
    /// <summary>
    /// Raised when any data file changes and data is reloaded.
    /// </summary>
    event Action<StationDataChange>? DataChanged;

    YardTopology Topology { get; }
    IReadOnlyList<Point> Points { get; }
    IReadOnlyList<TurntableTrack> TurntableTracks { get; }
    IReadOnlyList<TrainRouteCommand> TrainRoutes { get; }
    IReadOnlyList<Signal> Signals { get; }
    IReadOnlyList<ShuntingArea> ShuntingAreas { get; }
    IReadOnlyList<OccupancySection> OccupancySections { get; }

    /// <summary>The command pad's two sets of buttons, from the station file's [Buttons] section.</summary>
    ButtonLayout Buttons { get; }
    int LockReleaseDelaySeconds { get; }
    LabelTranslator LabelTranslator { get; }
    ValidationResult? LastValidationResult { get; }
    bool HasValidationErrors { get; }

    /// <summary>
    /// Name of the currently loaded station.
    /// </summary>
    string CurrentStationName { get; }

    /// <summary>
    /// Names of all configured stations.
    /// </summary>
    IReadOnlyList<string> AvailableStations { get; }

    Task InitializeAsync();
    Task ReloadAllAsync();

    /// <summary>
    /// Switches the active hardware station by name (case-insensitive).
    /// Does not reload data — all stations are cached at startup.
    /// </summary>
    Task SwitchStationAsync(string stationName);

    /// <summary>
    /// Returns cached data for a specific station, or null if not loaded.
    /// </summary>
    StationData? GetStationData(string stationName);

    /// <summary>Where the file of a station is, or null for an unknown station.</summary>
    string? GetStationFilePath(string stationName);

    /// <summary>Loads one station again from its file.</summary>
    Task ReloadStationAsync(string stationName);
}
