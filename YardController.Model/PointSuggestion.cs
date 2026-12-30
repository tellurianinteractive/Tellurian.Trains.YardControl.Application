namespace Tellurian.Trains.YardController.Model;

/// <summary>What the tracks say about a point that is to stand where they meet.</summary>
public static class PointSuggestion
{
    private const double InLine = 0.001;

    extension(YardTopology topology)
    {
        /// <summary>
        /// The point where three tracks meet: it turns towards the side with two of them. Where the
        /// diverging track leads to another place where three meet, and that one turns back along it,
        /// the two are the halves of a crossover. Empty where there is a point already, or the
        /// tracks do not make one.
        /// </summary>
        public IReadOnlyList<PointDefinition> SuggestPointAt(GridCoordinate coordinate, int number)
        {
            var isLevelStraight = topology.TakesLevelTrackAsStraight();
            if (topology.HasPointAt(coordinate) || topology.Graph.TurnoutAt(coordinate) is not { } turnout) return [];

            var diverging = turnout.Diverging(isLevelStraight);
            var other = topology.Graph.FarEndOf(coordinate, diverging);
            if (!topology.HasPointAt(other)
                && topology.Graph.TurnoutAt(other) is { } opposite
                && topology.Graph.FarEndOf(other, opposite.Diverging(isLevelStraight)) == coordinate)
            {
                return
                [
                    new PointDefinition($"{number}a", coordinate, other, turnout.Direction),
                    new PointDefinition($"{number}b", other, coordinate, opposite.Direction)
                ];
            }
            return [new PointDefinition($"{number}", coordinate, diverging, turnout.Direction)];
        }

        private bool HasPointAt(GridCoordinate coordinate) => topology.Points.Any(point => point.SwitchPoint == coordinate);

        /// <summary>
        /// Where a level track leaves a slanting one, the drawing does not tell which of them is
        /// straight: at Munkeröd it is the level one, at Öxnered the slanting one. A station does as
        /// it has done before, and otherwise takes the one that runs in line.
        /// </summary>
        private bool TakesLevelTrackAsStraight()
        {
            var alike = topology.Points
                .Select(point => (Point: point, Turnout: topology.Graph.TurnoutAt(point.SwitchPoint)))
                .Where(at => at.Turnout is { IsLevelAgainstSlanting: true })
                .ToList();
            var level = alike.Count(at => topology.Graph.DeduceDivergingEnd(at.Point).Row != at.Point.SwitchPoint.Row);
            return level * 2 > alike.Count;
        }
    }

    extension(TrackGraph graph)
    {
        private Turnout? TurnoutAt(GridCoordinate coordinate)
        {
            if (graph.GetNode(coordinate) is not { Degree: 3 } node) return null;
            var after = node.OutgoingLinks.Select(link => link.ToNode.Coordinate).ToList();
            var before = node.IncomingLinks.Select(link => link.FromNode.Coordinate).ToList();
            return after.Count switch
            {
                2 => new Turnout(coordinate, before[0], after, DivergeDirection.Forward),
                1 => new Turnout(coordinate, after[0], before, DivergeDirection.Backward),
                _ => null
            };
        }

        /// <summary>Follows a track from one coordinate past the next, as long as it runs straight on with nothing branching off.</summary>
        private GridCoordinate FarEndOf(GridCoordinate from, GridCoordinate next)
        {
            while (graph.GetNode(next) is { Degree: 2 or 4 } node)
            {
                var onward = graph.GetAdjacentCoordinates(node.Coordinate).Where(other => other != from && Bend(from, next, other) < InLine).ToList();
                if (onward.Count != 1) break;
                (from, next) = (next, onward[0]);
            }
            return next;
        }
    }

    /// <summary>Three tracks meeting: one on its own side, the stem, and two on the other, the arms.</summary>
    private sealed record Turnout(GridCoordinate Coordinate, GridCoordinate Stem, IReadOnlyList<GridCoordinate> Arms, DivergeDirection Direction)
    {
        /// <summary>One arm goes straight on from a slanting stem while the other is level.</summary>
        public bool IsLevelAgainstSlanting => Stem.Row != Coordinate.Row
            && Arms.Count(IsLevel) == 1
            && Bend(Stem, Coordinate, Arms.Single(arm => !IsLevel(arm))) < InLine;

        public GridCoordinate Diverging(bool isLevelStraight) => isLevelStraight && IsLevelAgainstSlanting
            ? Arms.Single(arm => !IsLevel(arm))
            : Arms.MaxBy(arm => Bend(Stem, Coordinate, arm));

        private bool IsLevel(GridCoordinate arm) => arm.Row == Coordinate.Row;
    }

    /// <summary>How much a movement from one coordinate by way of another turns on its way to a third, in radians.</summary>
    private static double Bend(GridCoordinate from, GridCoordinate by, GridCoordinate to)
    {
        var before = Math.Atan2(by.Row - from.Row, by.Column - from.Column);
        var after = Math.Atan2(to.Row - by.Row, to.Column - by.Column);
        var turn = Math.Abs(after - before);
        return Math.Min(turn, 2 * Math.PI - turn);
    }
}
