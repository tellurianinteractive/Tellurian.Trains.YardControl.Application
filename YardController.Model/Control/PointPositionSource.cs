namespace Tellurian.Trains.YardController.Model.Control;

/// <summary>
/// An address that reports where a point, or one half of a paired point, stands.
/// </summary>
/// <param name="Address">The absolute accessory address.</param>
/// <param name="IsInverted">True when closed means diverging rather than straight.</param>
/// <param name="SubPoint">The half of a paired point reported, or null for the whole point.</param>
public sealed record PointPositionSource(int Address, bool IsInverted, char? SubPoint)
{
    public PointPosition PositionWhen(bool isClosed) =>
        isClosed == IsInverted ? PointPosition.Diverging : PointPosition.Straight;
}
