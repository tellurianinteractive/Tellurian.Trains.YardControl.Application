using System.Globalization;
using System.Text;
using Microsoft.Extensions.Options;
using Tellurian.Trains.YardController.Model;
using Tellurian.Trains.YardController.Model.Control;
using YardController.Web.Services.Data;

namespace YardController.Web.Services;

internal sealed partial class StationFileStore(
    IOptions<StationSettings> settings,
    IYardDataService yardDataService,
    TrainRouteLockingsManager lockingsManager,
    IShuntingAreaService shuntingAreaService,
    TimeProvider timeProvider,
    ILogger<StationFileStore> logger) : IStationFileStore, IDisposable
{
    private const string BackupFolder = "Backup";
    private const string BackupTimeFormat = "yyyyMMdd-HHmmssfff";
    private const int BackupsKept = 10;

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private readonly SemaphoreSlim _writing = new(1, 1);

    public bool IsDesignAllowed => settings.Value.AllowDesign;

    public async Task<string?> ReadAsync(string stationName, CancellationToken cancellationToken = default)
    {
        if (PathOf(stationName) is not { } path) return null;
        try
        {
            // A byte order mark is kept as the character it is, and so written back.
            return Utf8.GetString(await File.ReadAllBytesAsync(path, cancellationToken));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            LogNotReadable(ex, stationName, path);
            return null;
        }
    }

    public IReadOnlyList<StationObstacle> ObstaclesAt(string stationName)
    {
        var lockings = lockingsManager.GetForStation(stationName);
        return
        [
            .. lockings.CurrentRoutes.ToList().Select(route => new StationObstacle(StationObstacleKind.RouteSet, $"{route.FromSignal}-{route.ToSignal}")),
            .. lockings.QueuedRouteCount is > 0 and var count
                ? [new StationObstacle(StationObstacleKind.RoutesQueued, count.ToString(CultureInfo.InvariantCulture))]
                : Array.Empty<StationObstacle>(),
            .. shuntingAreaService.GetAllStates(stationName)
                .Where(area => area.Value == ShuntingAreaState.Released)
                .Select(area => new StationObstacle(StationObstacleKind.ShuntingAreaReleased, area.Key.ToString(CultureInfo.InvariantCulture)))
        ];
    }

    public async Task<StationApplyOutcome> ApplyAsync(string stationName, string original, string text, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        if (!IsDesignAllowed) return StationApplyOutcome.NotAllowed;
        if (PathOf(stationName) is not { } path) return StationApplyOutcome.NotWritten;

        var reading = new StationDocument(text).Reading;
        if (reading.Data is null || reading.Diagnostics.Any(d => d.Severity == StationDiagnosticSeverity.Error)) return StationApplyOutcome.Faulty;

        await _writing.WaitAsync(cancellationToken);
        try
        {
            var onDisk = await File.ReadAllBytesAsync(path, cancellationToken);
            if (!overwrite && !onDisk.AsSpan().SequenceEqual(Utf8.GetBytes(original))) return StationApplyOutcome.ChangedOnDisk;
            if (ObstaclesAt(stationName).Count > 0) return StationApplyOutcome.YardInUse;

            var backup = await WriteBackupAsync(path, onDisk, cancellationToken);

            // Written beside the file and moved over it, so that a failure halfway leaves the old one.
            var temporary = $"{path}.new";
            await File.WriteAllBytesAsync(temporary, Utf8.GetBytes(text), cancellationToken);
            File.Move(temporary, path, overwrite: true);
            LogApplied(stationName, path, backup);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogNotWritten(ex, stationName, path);
            return StationApplyOutcome.NotWritten;
        }
        finally
        {
            _writing.Release();
        }

        // The file watcher ignores a change that comes soon after another, so it is not relied upon.
        await yardDataService.ReloadStationAsync(stationName);
        return StationApplyOutcome.Applied;
    }

    public void Dispose() => _writing.Dispose();

    private string? PathOf(string stationName) => yardDataService.GetStationFilePath(stationName)?.AsSpelledOnDisk();

    private async Task<string> WriteBackupAsync(string path, byte[] content, CancellationToken cancellationToken)
    {
        var folder = Path.Combine(Path.GetDirectoryName(path)!, BackupFolder);
        Directory.CreateDirectory(folder);
        var name = Path.GetFileNameWithoutExtension(path);
        var time = timeProvider.GetLocalNow().ToString(BackupTimeFormat, CultureInfo.InvariantCulture);
        var backup = Path.Combine(folder, $"{name}.{time}{Path.GetExtension(path)}");
        await File.WriteAllBytesAsync(backup, content, cancellationToken);

        foreach (var outdated in BackupsOf(path, folder).OrderDescending(StringComparer.Ordinal).Skip(BackupsKept).ToList())
            File.Delete(outdated);
        return backup;
    }

    /// <summary>Only files named the way a backup is: whatever else someone keeps in the folder is theirs.</summary>
    private static IEnumerable<string> BackupsOf(string path, string folder)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        return Directory.EnumerateFiles(folder, $"*{Path.GetExtension(path)}").Where(file =>
        {
            var backupName = Path.GetFileNameWithoutExtension(file);
            var dot = backupName.LastIndexOf('.');
            return dot > 0
                && name.IsSameFileNameAs(backupName[..dot])
                && DateTime.TryParseExact(backupName[(dot + 1)..], BackupTimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
        });
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Station '{Station}' was changed in design mode and written to {Path}; the previous file is {Backup}")]
    private partial void LogApplied(string station, string path, string backup);

    [LoggerMessage(Level = LogLevel.Error, Message = "Station '{Station}' could not be written to {Path}")]
    private partial void LogNotWritten(Exception exception, string station, string path);

    [LoggerMessage(Level = LogLevel.Error, Message = "Station '{Station}' cannot be edited: {Path} is missing or not saved as UTF-8")]
    private partial void LogNotReadable(Exception exception, string station, string path);
}
