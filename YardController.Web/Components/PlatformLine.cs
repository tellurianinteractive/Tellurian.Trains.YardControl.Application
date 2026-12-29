using Tellurian.Trains.YardController.Model;

namespace YardController.Web.Components;

/// <summary>
/// Where a platform is drawn: a line running beside the track it serves, at the same distance
/// from it along its whole length, bends included.
/// </summary>
internal static class PlatformLine
{
    /// <param name="track">The track as it is drawn: the ends of the platform and every bend between them.</param>
    /// <param name="side">Which side of the track the platform lies on in the view that is not inverted.</param>
    /// <param name="isInverted">Whether the diagram is drawn turned half a turn, which turns the side with it.</param>
    /// <param name="distance">From the middle of the track to the middle of the platform.</param>
    /// <returns>The middle of the platform, or null where the track has no length.</returns>
    public static (double X, double Y)[]? Beside(
        IReadOnlyList<(double X, double Y)> track, PlatformSide side, bool isInverted, double distance)
    {
        var corners = track.Where((point, i) => i == 0 || point != track[i - 1]).ToArray();
        if (corners.Length < 2) return null;

        // The side is settled once, from the way the platform runs end to end. Settled stretch by
        // stretch, it could change over at a bend.
        var runsRight = isInverted ? corners[^1].X <= corners[0].X : corners[^1].X >= corners[0].X;
        var offset = runsRight == (side == PlatformSide.Under) ? distance : -distance;

        var normals = corners.Zip(corners.Skip(1), RightHandNormal).ToArray();
        return [.. corners.Select((corner, i) =>
        {
            var before = normals[Math.Max(i - 1, 0)];
            var after = normals[Math.Min(i, normals.Length - 1)];

            // Where the two offset lines meet. A track doubling back on itself has no such place.
            var spread = 1 + before.X * after.X + before.Y * after.Y;
            var (x, y) = spread < 0.001 ? before : ((before.X + after.X) / spread, (before.Y + after.Y) / spread);
            return (corner.X + x * offset, corner.Y + y * offset);
        })];
    }

    /// <summary>The unit vector to the right of the way from one point to the next, with Y downwards.</summary>
    private static (double X, double Y) RightHandNormal((double X, double Y) from, (double X, double Y) to)
    {
        var (dx, dy) = (to.X - from.X, to.Y - from.Y);
        var length = Math.Sqrt(dx * dx + dy * dy);
        return (-dy / length, dx / length);
    }
}
