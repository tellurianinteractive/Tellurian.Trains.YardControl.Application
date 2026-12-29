namespace YardController.Web.Components;

/// <summary>
/// Where the number of a point is written. EBICOS puts it on the straight side: level text just
/// above or below the place where the diverging track starts, on the side that track does not
/// leave to. Two points facing each other across a crossover so get their numbers on the outside
/// of it rather than both between the tracks.
/// </summary>
internal static class PointLabelPlacement
{
    /// <summary>Air between the edge of the rails and the nearest part of the text.</summary>
    private const double Gap = 4;

    /// <summary>The centre of the text, in the same frame as the coordinates given.</summary>
    /// <param name="switchPoint">Where the diverging track starts.</param>
    /// <param name="straight">A position along the straight arm.</param>
    /// <param name="diverging">A position along the diverging arm.</param>
    /// <param name="neighbours">The other end of every track meeting at the switch point.</param>
    /// <param name="textWidth">Width of the text.</param>
    /// <param name="textHeight">Height of its digits.</param>
    /// <param name="trackThickness">How thick the rails are drawn.</param>
    public static (double X, double Y) Centre(
        (double X, double Y) switchPoint,
        (double X, double Y) straight,
        (double X, double Y) diverging,
        IEnumerable<(double X, double Y)> neighbours,
        double textWidth, double textHeight, double trackThickness)
    {
        var (sx, sy) = switchPoint;
        var (dx, dy) = (straight.X - sx, straight.Y - sy);
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length == 0) return switchPoint;
        var (alongX, alongY) = (dx / length, dy / length);

        // The normal of the straight arm, turned away from the diverging one.
        var (awayX, awayY) = (-alongY, alongX);
        if (Away(diverging) > 0) (awayX, awayY) = (-awayX, -awayY);

        // The text stays level whatever the track does, so how far it reaches back towards the
        // rails depends on which way they run.
        var distance = trackThickness / 2 + Gap
            + Math.Abs(awayX) * textWidth / 2 + Math.Abs(awayY) * textHeight / 2;

        // In a ladder of points another track runs up to the switch on this very side. It comes
        // from behind, so the text is moved along the straight arm until it starts at the switch.
        var isObstructed = neighbours.Any(neighbour => Away(neighbour) > 0.01);
        var shift = isObstructed ? Math.Abs(alongX) * textWidth / 2 + Math.Abs(alongY) * textHeight / 2 : 0;

        return (sx + awayX * distance + alongX * shift, sy + awayY * distance + alongY * shift);

        double Away((double X, double Y) position) => (position.X - sx) * awayX + (position.Y - sy) * awayY;
    }
}
