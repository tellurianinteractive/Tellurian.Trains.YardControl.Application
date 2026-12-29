using Tellurian.Trains.YardController.Model.Control;

namespace YardController.Web.Services;

public sealed class PointNotificationService : IPointNotificationService
{
    public event Action<PointResult>? PointChanged;

    public void NotifyPointSet(string stationName, PointCommand point, string message, OperatorRole? audience = null)
    {
        PointChanged?.Invoke(new PointResult(stationName, point.Number, PointActionResult.Set, point, message, audience));
    }

    public void NotifyPointRejected(string stationName, int pointNumber, string reason, OperatorRole? audience = null)
    {
        PointChanged?.Invoke(new PointResult(stationName, pointNumber, PointActionResult.Rejected, Message: reason, Audience: audience));
    }

    public void NotifyPointLocked(string stationName, PointCommand point, string reason, OperatorRole? audience = null)
    {
        PointChanged?.Invoke(new PointResult(stationName, point.Number, PointActionResult.Locked, point, reason, audience));
    }

    public void NotifyPointAlreadyInPosition(string stationName, PointCommand point, string message, OperatorRole? audience = null)
    {
        PointChanged?.Invoke(new PointResult(stationName, point.Number, PointActionResult.AlreadyInPosition, point, message, audience));
    }

    public void NotifyOccupancyHoldChanged(string stationName, string message, OperatorRole? audience = null)
    {
        PointChanged?.Invoke(new PointResult(stationName, 0, PointActionResult.OccupancyHoldChanged, Message: message, Audience: audience));
    }
}
