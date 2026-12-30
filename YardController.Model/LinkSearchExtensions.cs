namespace Tellurian.Trains.YardController.Model;

public static class LinkSearchExtensions
{
    extension(TrackGraph graph)
    {
        /// <summary>
        /// Finds a link that would contain the specified coordinate (between its endpoints).
        /// For example, coordinate 2.1 would be found on link 2.0-2.2.
        /// </summary>
        public TrackLink? FindLinkContaining(GridCoordinate coord)
        {
            foreach (var link in graph.Links)
            {
                var from = link.FromNode.Coordinate;
                var to = link.ToNode.Coordinate;

                // Check if coord is on the line between from and to
                // Same row, column between from and to
                if (from.Row == to.Row && coord.Row == from.Row)
                {
                    var minCol = Math.Min(from.Column, to.Column);
                    var maxCol = Math.Max(from.Column, to.Column);
                    if (coord.Column > minCol && coord.Column < maxCol)
                        return link;
                }
                // Same column, row between from and to
                else if (from.Column == to.Column && coord.Column == from.Column)
                {
                    var minRow = Math.Min(from.Row, to.Row);
                    var maxRow = Math.Max(from.Row, to.Row);
                    if (coord.Row > minRow && coord.Row < maxRow)
                        return link;
                }
                // Diagonal - check if point is on line segment
                else
                {
                    var dx = to.Column - from.Column;
                    var dy = to.Row - from.Row;
                    var px = coord.Column - from.Column;
                    var py = coord.Row - from.Row;

                    // Check if point is on line (cross product = 0) and between endpoints
                    if (dx * py == dy * px) // On the line
                    {
                        var t = dx != 0 ? (double)px / dx : (double)py / dy;
                        if (t > 0 && t < 1)
                            return link;
                    }
                }
            }
            return null;
        }
    }
}
