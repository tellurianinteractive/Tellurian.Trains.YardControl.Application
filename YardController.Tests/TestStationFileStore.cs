using YardController.Web.Services;

namespace YardController.Tests;

/// <summary>A station file in memory.</summary>
internal sealed class TestStationFileStore : IStationFileStore
{
    public string Text { get; set; } = "";

    /// <summary>What loading the station adds to its file, the first time.</summary>
    public string AddedWhenLoaded { get; set; } = "";

    public bool IsDesignAllowed => true;

    public Task<string?> ReadAsync(string stationName, CancellationToken cancellationToken = default) => Task.FromResult<string?>(Text);

    public IReadOnlyList<StationObstacle> ObstaclesAt(string stationName) => [];

    public Task<StationApplyOutcome> ApplyAsync(string stationName, string original, string text, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        Assert.AreEqual(Text, original);
        Text = $"{text}{AddedWhenLoaded}";
        AddedWhenLoaded = "";
        return Task.FromResult(StationApplyOutcome.Applied);
    }
}
