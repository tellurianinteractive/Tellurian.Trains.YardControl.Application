namespace YardController.Web;

/// <summary>
/// Whether the application runs without a layout: logging stand-ins instead of a command station,
/// a click on the track in place of a detector, and a short lock release delay. It is on in the
/// Development environment and, for a published build, wherever <c>Simulation</c> is true —
/// <c>--Simulation=true</c> on the command line, <c>Simulation=true</c> in the environment, or
/// <c>"Simulation": true</c> in <c>appsettings.json</c>. Deliberately separate from the environment
/// name, which also decides static web assets and error pages that a design session has no use for.
/// </summary>
public sealed class SimulationMode(bool isActive)
{
    public bool IsActive { get; } = isActive;

    public static SimulationMode From(IConfiguration configuration, IHostEnvironment environment) =>
        new(environment.IsDevelopment() || configuration.GetValue<bool>("Simulation"));
}
