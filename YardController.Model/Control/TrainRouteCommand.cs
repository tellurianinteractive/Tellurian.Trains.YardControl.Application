using Tellurian.Trains.YardController.Model.Control.Extensions;

namespace Tellurian.Trains.YardController.Model.Control;

public record TrainRouteCommand(int FromSignal, int ToSignal, TrainRouteState State, IEnumerable<PointCommand> PointCommands)
{
    /// <summary>
    /// Optional hardware address for setting the route with a single command.
    /// When set, the control system handles all point switching internally.
    /// </summary>
    public int? Address { get; init; }

    /// <summary>
    /// Whether this route has a hardware address for direct route setting.
    /// </summary>
    public bool HasAddress => Address.HasValue;

    /// <summary>
    /// Signals the route passes on its way, in order: those named by a composite route
    /// (e.g., 64.66.72 → [66]), or found along the track of a derived one.
    /// Used by the GUI to trace the correct path through intermediate signals.
    /// </summary>
    public IReadOnlyList<int> IntermediateSignals { get; init; } = [];

    /// <summary>
    /// Whether the points and signals along the route were found from the topology rather than
    /// spelled out in the station file.
    /// </summary>
    public bool IsDerived { get; init; }

    /// <summary>Whether the route is declared as a chain of shorter ones, whose points it takes over.</summary>
    public bool IsComposite { get; init; }

    /// <summary>
    /// Gets points that are part of the physical route.
    /// </summary>
    public IEnumerable<PointCommand> OnRoutePoints => PointCommands.Where(p => p.IsOnRoute);

    /// <summary>
    /// Gets points that are not on the route but are locked for flank protection.
    /// </summary>
    public IEnumerable<PointCommand> OffRoutePoints => PointCommands.Where(p => !p.IsOnRoute);

    public override string ToString() =>
        this.IsUndefined
        ? "Undefined"
        : FromSignal == 0 ? $"-{ToSignal}:{State}"
        : $"{FromSignal}-{ToSignal}: [{string.Join(" → ", PointCommands.Select(p => $"{(p.IsOnRoute ? "" : "x")}{p.Number}{p.Position.Sign}"))}]";
};
