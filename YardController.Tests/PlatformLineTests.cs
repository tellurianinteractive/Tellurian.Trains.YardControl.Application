using Tellurian.Trains.YardController.Model;
using YardController.Web.Components;

namespace YardController.Tests;

/// <summary>A platform keeps its distance to the track, and its side of it, round every bend.</summary>
[TestClass]
public class PlatformLineTests
{
    private const double Distance = 10;

    // Climbs at 45 degrees and then runs level, as the tracks at Öxnered do.
    private static readonly (double X, double Y)[] Bend = [(0, 40), (40, 0), (200, 0)];

    [TestMethod]
    [DataRow(PlatformSide.Under, 10)]
    [DataRow(PlatformSide.Over, -10)]
    public void ALevelPlatformLiesOnItsSideOfTheTrack(PlatformSide side, double expectedY) =>
        AssertLine([(0, expectedY), (100, expectedY)],
            PlatformLine.Beside([(0, 0), (100, 0)], side, isInverted: false, Distance));

    [TestMethod]
    [DataRow(PlatformSide.Under, 1)]
    [DataRow(PlatformSide.Over, -1)]
    public void ABendIsDrawnWhereBothStretchesKeepTheirDistance(PlatformSide side, int sign)
    {
        var slant = sign * Distance / Math.Sqrt(2);
        var corner = sign * Distance * Math.Tan(Math.PI / 8);

        AssertLine([(slant, 40 + slant), (40 + corner, sign * Distance), (200, sign * Distance)],
            PlatformLine.Beside(Bend, side, isInverted: false, Distance));
    }

    [TestMethod]
    public void TheOrderOfTheCoordinatesDoesNotChangeTheSide() =>
        AssertLine([.. PlatformLine.Beside(Bend, PlatformSide.Under, isInverted: false, Distance)!.Reverse()],
            PlatformLine.Beside([.. Bend.Reverse()], PlatformSide.Under, isInverted: false, Distance));

    [TestMethod]
    public void TheInvertedViewIsTheSamePlatformTurnedHalfATurn()
    {
        var upright = PlatformLine.Beside(Bend, PlatformSide.Under, isInverted: false, Distance)!;
        var inverted = PlatformLine.Beside([.. Bend.Select(p => (-p.X, -p.Y))], PlatformSide.Under, isInverted: true, Distance);

        AssertLine([.. upright.Select(p => (-p.X, -p.Y))], inverted);
    }

    [TestMethod]
    public void APlatformWithoutLengthIsNotDrawn() =>
        Assert.IsNull(PlatformLine.Beside([(5, 5), (5, 5)], PlatformSide.Under, isInverted: false, Distance));

    private static void AssertLine((double X, double Y)[] expected, (double X, double Y)[]? actual)
    {
        Assert.IsNotNull(actual);
        Assert.HasCount(expected.Length, actual);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.AreEqual(expected[i].X, actual[i].X, 0.001);
            Assert.AreEqual(expected[i].Y, actual[i].Y, 0.001);
        }
    }
}
