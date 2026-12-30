namespace YardController.Web.Services;

/// <summary>The station files on disk, for the design mode to read and replace.</summary>
public interface IStationFileStore
{
    /// <summary>Whether this installation lets stations be designed (<c>AllowDesign</c> in the settings).</summary>
    bool IsDesignAllowed { get; }

    /// <summary>
    /// The text of a station file, or null where there is none that can be edited: an unknown
    /// station, a missing file, or one not saved as UTF-8, which could not be given back unharmed.
    /// </summary>
    Task<string?> ReadAsync(string stationName, CancellationToken cancellationToken = default);

    /// <summary>What is going on at the station that a new file would pull the ground from under.</summary>
    IReadOnlyList<StationObstacle> ObstaclesAt(string stationName);

    /// <summary>
    /// Replaces a station file, keeping the previous one as a backup, and has the station reloaded.
    /// </summary>
    /// <param name="original">The text the changes were made from; if the file says something else by now, it is left alone.</param>
    /// <param name="overwrite">Replaces the file even if it has been changed since.</param>
    Task<StationApplyOutcome> ApplyAsync(string stationName, string original, string text, bool overwrite = false, CancellationToken cancellationToken = default);
}

public enum StationApplyOutcome
{
    Applied,
    /// <summary>Design mode is switched off.</summary>
    NotAllowed,
    /// <summary>See <see cref="IStationFileStore.ObstaclesAt"/>.</summary>
    YardInUse,
    /// <summary>The text has faults that would stop the station from loading.</summary>
    Faulty,
    ChangedOnDisk,
    /// <summary>The file or its backup could not be written; the file is as it was.</summary>
    NotWritten
}

public enum StationObstacleKind { RouteSet, RoutesQueued, ShuntingAreaReleased }

/// <param name="Subject">The route, the number of queued routes, or the shunting area.</param>
public sealed record StationObstacle(StationObstacleKind Kind, string Subject);
