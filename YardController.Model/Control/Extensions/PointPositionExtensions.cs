namespace Tellurian.Trains.YardController.Model.Control.Extensions;

public static class PointPositionExtensions
{
    extension(PointPosition position)
    {
        public char Sign => position switch
        {
            PointPosition.Straight => '+',
            PointPosition.Diverging => '-',
            _ => '?'
        };

        public PointPosition Opposite =>
            position == PointPosition.Straight ? PointPosition.Diverging :
            position == PointPosition.Diverging ? PointPosition.Straight :
            PointPosition.Undefined;

        public PointPosition WithAddressSignConsidered(short address) => address < 0 ? position.Opposite : position;
    }

    extension(IReadOnlyCollection<PointPosition> positions)
    {
        /// <summary>
        /// The position to throw a point to, given where its halves stand. Where they differ or are unknown,
        /// it is the opposite of what was last asked for, so that asking again never repeats a command
        /// the point did not answer; the first time it is straight.
        /// </summary>
        public PointPosition Next(PointPosition lastWanted)
        {
            if (positions.Distinct().ToArray() is [PointPosition.Straight or PointPosition.Diverging] and [var position]) return position.Opposite;
            return lastWanted == PointPosition.Straight ? PointPosition.Diverging : PointPosition.Straight;
        }
    }

    extension(char c)
    {
        public PointPosition PointPosition => c switch
        {
            '+' => PointPosition.Straight,
            '-' => PointPosition.Diverging,
            _ => PointPosition.Undefined
        };
    }
}
