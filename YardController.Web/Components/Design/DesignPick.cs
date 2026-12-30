using Tellurian.Trains.YardController.Model;
using YardController.Web.Services;

namespace YardController.Web.Components.Design;

/// <summary>What was pointed at in the diagram.</summary>
/// <param name="Items">The items there, the one pointed at first.</param>
/// <param name="X">Where in the window, for a menu to open.</param>
/// <param name="Y">Where in the window, for a menu to open.</param>
/// <param name="WantsMenu">True for a right-click or long press.</param>
/// <param name="Track">The track pointed at, where it was one.</param>
/// <param name="Empty">The place pointed at, where nothing is there.</param>
public sealed record DesignPick(IReadOnlyList<DesignItem> Items, double X, double Y, bool WantsMenu, TrackLink? Track = null, GridCoordinate? Empty = null);
