using Tellurian.Trains.YardController.Model.Control;
using Tellurian.Trains.YardController.Model.Control.Extensions;

namespace YardController.Tests;

[TestClass]
public sealed class PointPositionExtensionsTests
{
    [TestMethod]
    [DataRow(new[] { PointPosition.Straight }, PointPosition.Straight, PointPosition.Diverging)]
    [DataRow(new[] { PointPosition.Diverging, PointPosition.Diverging }, PointPosition.Diverging, PointPosition.Straight)]
    [DataRow(new[] { PointPosition.Undefined }, PointPosition.Undefined, PointPosition.Straight, DisplayName = "unknown goes straight the first time")]
    [DataRow(new[] { PointPosition.Undefined }, PointPosition.Straight, PointPosition.Diverging, DisplayName = "still unknown is not sent straight again")]
    [DataRow(new[] { PointPosition.Undefined }, PointPosition.Diverging, PointPosition.Straight)]
    [DataRow(new[] { PointPosition.Straight, PointPosition.Diverging }, PointPosition.Undefined, PointPosition.Straight, DisplayName = "split goes straight")]
    public void NextPositionIsNeverTheOneThePointStandsInOrWasLastAskedFor(PointPosition[] positions, PointPosition lastWanted, PointPosition expected) =>
        Assert.AreEqual(expected, positions.Next(lastWanted));
}
