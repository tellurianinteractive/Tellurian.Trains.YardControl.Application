using System.Globalization;
using Tellurian.Trains.YardController.Model.Control;
using YardController.Web.Resources;

namespace YardController.Web.Components.Design;

/// <summary>Says in words what the addresses of a point mean, so that a mistyped sign or letter is seen.</summary>
internal static class PointAddressExplanation
{
    public static IEnumerable<string> Of(Point point)
    {
        foreach (var address in point.StraightAddresses.Union(point.DivergingAddresses))
        {
            var motor = Math.Abs(address);
            var half = point.SubPointMap?.TryGetValue(motor, out var letter) == true ? $" {letter}" : "";
            var parts = new List<string>
            {
                DesignMessages.With(address > 0 ? DesignMessages.ClosedIsStraight : DesignMessages.ClosedIsDiverging, $"{motor.ToString(CultureInfo.InvariantCulture)}{half}")
            };
            if (!point.DivergingAddresses.Contains(address)) parts.Add(DesignMessages.OnlyStraight);
            else if (!point.StraightAddresses.Contains(address)) parts.Add(DesignMessages.OnlyDiverging);

            if (point.FeedbackAddresses?.TryGetValue(motor, out var feedback) == true)
            {
                if (point.OtherEndAddresses?.TryGetValue(motor, out var otherEnd) == true)
                {
                    var (straight, diverging) = feedback > 0 ? (feedback, otherEnd) : (otherEnd, -feedback);
                    parts.Add(DesignMessages.With(DesignMessages.EndsReportedOn, straight, diverging));
                }
                else
                {
                    parts.Add(DesignMessages.With(DesignMessages.ReportedOn, feedback));
                }
            }
            yield return string.Join("; ", parts);
        }
    }
}
