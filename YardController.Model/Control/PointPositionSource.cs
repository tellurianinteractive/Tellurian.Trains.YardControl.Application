namespace Tellurian.Trains.YardController.Model.Control;

/// <summary>
/// An address that reports where a point, or one half of a paired point, stands.
/// </summary>
/// <param name="Address">The absolute accessory address.</param>
/// <param name="IsInverted">True when closed means diverging rather than straight.</param>
/// <param name="SubPoint">The half of a paired point reported, or null for the whole point.</param>
/// <param name="OtherEndAddress">
/// The address that reports the other end position, where the decoder reports each end on its own address.
/// Null for a motor address, which only reports its own commands.
/// </param>
public sealed record PointPositionSource(int Address, bool IsInverted, char? SubPoint, int? OtherEndAddress = null)
{
    public PointPosition PositionWhen(bool isClosed) =>
        isClosed == IsInverted ? PointPosition.Diverging : PointPosition.Straight;

    /// <summary>
    /// Where the point stands according to a decoder that reports each end position on an address of
    /// its own: straight on <see cref="Address"/> and diverging on <see cref="OtherEndAddress"/>, or the reverse if inverted. It is known only while
    /// exactly one end reports it, so not while the point is moving.
    /// </summary>
    public PointPosition PositionWhen(bool isAtEnd, bool isAtOtherEnd) =>
        isAtEnd == isAtOtherEnd ? PointPosition.Undefined : PositionWhen(isClosed: isAtEnd);
}
