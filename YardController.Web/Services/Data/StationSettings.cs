namespace YardController.Web.Services.Data;

/// <summary>
/// Which device a station asks for. Naming a panel on any station creates the one panel the
/// application drives, which follows the station on screen; the keypad is never switched off, and
/// no attempt is made to reconcile input from both (Specifications/InputDevices.md, principle 2).
/// </summary>
public enum InputDevice
{
    /// <summary>A standard USB numeric keypad. The default, and never a prerequisite.</summary>
    NumericKeypad = 0,

    /// <summary>An Elgato Stream Deck (XL family or Module) driven over its USB HID protocol.</summary>
    StreamDeck = 1,
}

public record StationConfig
{
    public string Name { get; init; } = "";
    public string DataFolder { get; init; } = "Data";

    /// <summary>
    /// The device this station is worked with. Absent means the numeric keypad, so a station file
    /// that has never heard of a panel keeps working exactly as it did.
    /// </summary>
    public InputDevice InputDevice { get; init; } = InputDevice.NumericKeypad;
}

public record StationSettings
{
    public System.Collections.ObjectModel.Collection<StationConfig> Stations { get; init; } = [];

    /// <summary>Whether stations can be changed from the web page. Anyone on the layout network can, so it is off unless asked for.</summary>
    public bool AllowDesign { get; init; }
}
