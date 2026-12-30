namespace Tellurian.Trains.YardController.Model.Control;

/// <param name="FeedbackAddresses">
/// The address that reports the position of a motor, keyed by the motor's absolute address. The
/// feedback address has a sign of its own: positive when closed means straight, negative when closed
/// means diverging, whatever the sign of the motor address. A motor not listed reports on its own address.
/// </param>
/// <param name="OtherEndAddresses">
/// The address that reports the other end position than the feedback address does, keyed by the motor's
/// absolute address. Where it is not given, it is the address after the feedback address.
/// </param>
public sealed record Point(
    int Number,
    IReadOnlyList<int> StraightAddresses,
    IReadOnlyList<int> DivergingAddresses,
    int LockAddressOffset,
    IReadOnlyDictionary<int, char>? SubPointMap = null,
    bool IsAddressOnly = false,
    bool IsHidden = false,
    IReadOnlyDictionary<int, AccessoryMessageKind>? MessageKinds = null,
    IReadOnlyList<SlaveCommand>? Slaves = null,
    IReadOnlyDictionary<int, int>? FeedbackAddresses = null,
    IReadOnlyDictionary<int, int>? OtherEndAddresses = null);

/// <summary>
/// A slave command that fires when a master point is set to <see cref="WhenMaster"/>.
/// Used to model coupled positions on single-slip points and similar constraints.
/// </summary>
public sealed record SlaveCommand(PointPosition WhenMaster, int Number, PointPosition Position);
