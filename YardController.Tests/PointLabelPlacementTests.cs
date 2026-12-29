using YardController.Web.Components;

namespace YardController.Tests;

/// <summary>
/// A point's number stands on the straight side: across the straight track from the diverging one,
/// at the place where that track starts. Y grows downwards, as on the diagram.
/// </summary>
[TestClass]
public class PointLabelPlacementTests
{
    private const double Width = 28;
    private const double Height = 9;
    private const double TrackThickness = 6;
    private const double LevelDistance = TrackThickness / 2 + 4 + Height / 2;

    private static (double X, double Y) Centre(
        (double X, double Y) straight, (double X, double Y) diverging, params (double X, double Y)[] others) =>
        PointLabelPlacement.Centre((0, 0), straight, diverging, [straight, diverging, .. others], Width, Height, TrackThickness);

    [TestMethod]
    [DataRow(40.0, 40.0, -1.0, DisplayName = "Diverging down right: above")]
    [DataRow(40.0, -40.0, 1.0, DisplayName = "Diverging up right: below")]
    [DataRow(-40.0, 40.0, -1.0, DisplayName = "Diverging down left: above")]
    [DataRow(-40.0, -40.0, 1.0, DisplayName = "Diverging up left: below")]
    public void NumberStandsAtTheSwitchAcrossFromTheDivergingTrack(double armX, double divergingY, double side)
    {
        var (x, y) = Centre((armX, 0), (armX, divergingY), (-armX, 0));

        Assert.AreEqual(0, x, 0.001);
        Assert.AreEqual(side * LevelDistance, y, 0.001);
    }

    [TestMethod]
    public void NumberInALadderStartsAtTheSwitchClearOfTheTrackComingUpToIt()
    {
        var (x, y) = Centre((40, 0), (40, -40), (-40, 40));

        Assert.AreEqual(Width / 2, x, 0.001);
        Assert.AreEqual(LevelDistance, y, 0.001);
    }

    [TestMethod]
    public void NumberBesideAVerticalTrackClearsItWithItsWholeWidth()
    {
        var (x, y) = Centre((0, -40), (40, -40), (0, 40));

        Assert.AreEqual(-(TrackThickness / 2 + 4 + Width / 2), x, 0.001);
        Assert.AreEqual(0, y, 0.001);
    }

    [TestMethod]
    public void NumberWithoutAStraightArmStandsAtTheSwitch() =>
        Assert.AreEqual((0.0, 0.0), Centre((0, 0), (40, 40)));
}
