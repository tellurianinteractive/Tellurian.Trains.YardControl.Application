namespace YardController.Web.Services;

/// <summary>What a change to the drawing does to routes that could be set before it.</summary>
/// <param name="Lost">Routes with no path any more.</param>
/// <param name="Rerouted">Routes that set other points, because another way has become the shortest.</param>
public sealed record RouteEffects(IReadOnlyList<string> Lost, IReadOnlyList<string> Rerouted)
{
    public bool IsNone => Lost.Count == 0 && Rerouted.Count == 0;
}
