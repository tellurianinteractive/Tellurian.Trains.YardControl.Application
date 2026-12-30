using Tellurian.Trains.YardController.Model.Control;
using Tellurian.Trains.YardController.Model.Control.Extensions;

namespace Tellurian.Trains.YardController.Model;

public static class StationRouteExtensions
{
    extension(UnifiedStationData station)
    {
        /// <summary>
        /// The declared routes as they are operated: with the addresses of their points, and with
        /// the points coupled to those. They come in the order they are declared. A route whose
        /// couplings contradict each other is left without them, and says what the conflict is.
        /// </summary>
        public IReadOnlyList<(TrainRouteCommand Route, string? CouplingConflict)> RoutesAsOperated()
        {
            var points = station.Points.ToDictionary(point => point.Number);
            return [.. station.TrainRoutes.UpdateCommandsWithPointAddresses(points).Select(route =>
            {
                try
                {
                    return (route.WithSlavesExpanded(points), (string?)null);
                }
                catch (InvalidPointCascadeException ex)
                {
                    return (route, ex.Message);
                }
            })];
        }
    }
}
