namespace Tellurian.Trains.YardController.Model;

/// <summary>The sections of a station file, spelled in upper case since their names are case-insensitive.</summary>
internal static class StationSection
{
    /// <summary>The line naming the station, which is the first one and has no header.</summary>
    public const string Name = "<NAME>";
    /// <summary>Between the station name and the first header.</summary>
    public const string None = "";
    public const string Translations = "TRANSLATIONS";
    public const string Settings = "SETTINGS";
    public const string Tracks = "TRACKS";
    public const string Platforms = "PLATFORMS";
    public const string Points = "POINTS";
    public const string HiddenPoints = "HIDDENPOINTS";
    public const string Signals = "SIGNALS";
    public const string Labels = "LABELS";
    public const string Gaps = "GAPS";
    public const string OccupancySections = "OCCUPANCYSECTIONS";
    public const string Turntable = "TURNTABLE";
    public const string ShuntingAreas = "SHUNTINGAREAS";
    public const string Buttons = "BUTTONS";
    public const string Routes = "ROUTES";
}
