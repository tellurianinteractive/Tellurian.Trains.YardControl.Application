namespace YardController.Web.Services;

/// <summary>
/// Something in the diagram that can be selected in design mode. It names the object rather than
/// holding it, since every edit reads the station anew.
/// </summary>
public closed record DesignItem;

public sealed record SignalItem(string Name) : DesignItem;

/// <param name="Label">With its letter, since the halves of a crossover stand in different places.</param>
public sealed record PointItem(string Label) : DesignItem;

public sealed record StretchItem(int Number) : DesignItem;

/// <summary>A label has nothing to be known by but the line it is on.</summary>
public sealed record LabelItem(int LineNumber) : DesignItem;

/// <summary>A platform has nothing to be known by but the line it is on.</summary>
public sealed record PlatformItem(int LineNumber) : DesignItem;

public sealed record RouteItem(int FromSignal, int ToSignal) : DesignItem;
