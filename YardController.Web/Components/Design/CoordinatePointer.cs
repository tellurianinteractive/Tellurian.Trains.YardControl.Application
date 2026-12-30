using Tellurian.Trains.YardController.Model;

namespace YardController.Web.Components.Design;

/// <summary>
/// The coordinate under the pointer. Kept out of the parameters, so that moving the pointer
/// redraws only the text showing it and not the whole diagram.
/// </summary>
public sealed class CoordinatePointer
{
    public event Action? Changed;

    public GridCoordinate? Coordinate { get; private set; }

    public void MoveTo(GridCoordinate? coordinate)
    {
        if (coordinate == Coordinate) return;
        Coordinate = coordinate;
        Changed?.Invoke();
    }
}
