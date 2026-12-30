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
                var motors = point.StraightAddresses
                    .Concat(point.DivergingAddresses)
                    .DistinctBy(Math.Abs)
                    .Select(a => (Address: Math.Abs(a), IsInverted: a < 0));

                return [.. motors
                    .GroupBy(m => point.SubPointOf(m.Address))
                    .SelectMany(half =>
                    {
                        var feedback = half
                            .Select(m => point.FeedbackSourceOf(m.Address, half.Key))
                            .OfType<PointPositionSource>()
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

        private PointPositionSource? FeedbackSourceOf(int motorAddress, char? subPoint)
        {
            if (point.FeedbackAddresses is null || !point.FeedbackAddresses.TryGetValue(motorAddress, out var feedback)) return null;
            var address = Math.Abs(feedback);
            var otherEnd = point.OtherEndAddresses is not null && point.OtherEndAddresses.TryGetValue(motorAddress, out var other) ? other : address + 1;
            return new PointPositionSource(address, feedback < 0, subPoint, otherEnd);
        }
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
