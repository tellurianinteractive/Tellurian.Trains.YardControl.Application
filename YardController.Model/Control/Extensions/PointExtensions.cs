namespace Tellurian.Trains.YardController.Model.Control.Extensions;

public static class PointExtensions
{
    extension(Point point)
    {
        public bool IsUndefined => point.Number == 0 ||
            (point.StraightAddresses.Count == 0 && point.DivergingAddresses.Count == 0);

        /// <summary>
        /// The addresses to listen to for the point's position. A motor paired with a feedback address
        /// is not listened to: its own address only says what was commanded. Nor are the other motors
        /// of the same half, which would otherwise overrule what the feedback reported.
        /// </summary>
        public IReadOnlyList<PointPositionSource> PositionSources
        {
            get
            {
                var straightMotors = point.StraightAddresses.Select(Math.Abs).ToHashSet();
                // An address used only when diverging has the opposite convention: positive means closed is diverging.
                var motors = point.StraightAddresses
                    .Select(a => (Address: Math.Abs(a), IsInverted: a < 0))
                    .Concat(point.DivergingAddresses
                        .Where(a => !straightMotors.Contains(Math.Abs(a)))
                        .Select(a => (Address: Math.Abs(a), IsInverted: a > 0)));

                return [.. motors
                    .GroupBy(m => point.SubPointOf(m.Address))
                    .SelectMany(half =>
                    {
                        var feedback = half
                            .Select(m => point.FeedbackAddressOf(m.Address))
                            .OfType<int>()
                            .Select(a => new PointPositionSource(Math.Abs(a), a < 0, half.Key))
                            .Distinct()
                            .ToArray();
                        return feedback.Length > 0
                            ? feedback
                            : half.Select(m => new PointPositionSource(m.Address, m.IsInverted, half.Key));
                    })];
            }
        }

        private char? SubPointOf(int motorAddress) =>
            point.SubPointMap is not null && point.SubPointMap.TryGetValue(motorAddress, out var subPoint) ? subPoint : null;

        private int? FeedbackAddressOf(int motorAddress) =>
            point.FeedbackAddresses is not null && point.FeedbackAddresses.TryGetValue(motorAddress, out var address) ? address : null;
    }

    extension(IDictionary<int, Point> points)
    {
        public IReadOnlyList<int> AddressesFor(int pointNumber, PointPosition position) =>
            points.TryGetValue(pointNumber, out var point)
                ? position == PointPosition.Straight ? point.StraightAddresses : point.DivergingAddresses
                : [];

        public IReadOnlyDictionary<int, AccessoryMessageKind>? MessageKindsFor(int pointNumber) =>
            points.TryGetValue(pointNumber, out var point) ? point.MessageKinds : null;
    }

    extension(string? text)
    {
        public Point ToPoint()
        {

            if (text is null or { Length: < 2 }) return new Point(0, [], [], 0);
            var parts = text.Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length != 2) goto invalidPoint;
            var number = parts[0].ToIntOrZero;
            if (number == 0) goto invalidPoint;
            var addresses = parts[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(a => a.ToIntOrZero)
                .Where(a => a > 0)
                .ToArray();
            if (addresses.Length == 0) goto invalidPoint;
            // Backward compatible: same addresses for both positions
            return new Point(number, addresses, addresses, 0);

        invalidPoint:
            return new Point(0, [], [], 0);

        }
    }
}
