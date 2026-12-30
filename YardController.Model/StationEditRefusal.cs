namespace Tellurian.Trains.YardController.Model;

/// <summary>Why an edit of a station cannot be made.</summary>
public enum StationEditRefusal
{
    /// <summary>Nothing in the station has the coordinate or number to be changed.</summary>
    NotFound,
    /// <summary>There is already track at the coordinate to move to.</summary>
    CoordinateOccupied,
    /// <summary>There is no track there for it to stand on.</summary>
    NoTrack,
    /// <summary>A point stands where three tracks meet, one on one side and two on the other.</summary>
    NoJunction,
    /// <summary>A link would run from right to left.</summary>
    RunsBackwards,
    /// <summary>A link along a row would run over coordinates of other track.</summary>
    RunsOverOtherTrack,
    /// <summary>The row or column holds more than track running straight through it.</summary>
    RowOrColumnInUse,
    /// <summary>Another point or signal already has the number.</summary>
    NumberTaken,
    /// <summary>The number is not one that can be used.</summary>
    InvalidNumber,
    /// <summary>The text is not in the notation of the station file.</summary>
    NotUnderstood,
    /// <summary>What is asked for only means something with an address.</summary>
    AddressNeeded,
    /// <summary>No chain of short routes leads from one signal to the other.</summary>
    NoRoute,
    /// <summary>There is a route between the two signals already.</summary>
    RouteExists,
    /// <summary>The short routes of a chain need the same point in different positions.</summary>
    PointsContradict
}
