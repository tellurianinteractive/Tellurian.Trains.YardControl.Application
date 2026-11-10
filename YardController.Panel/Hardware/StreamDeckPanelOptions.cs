namespace Tellurian.Trains.YardController.Panel.Hardware;

/// <summary>
/// The handful of things about a Stream Deck Module that cannot be settled without the module in
/// front of you. All of them are mounting questions rather than protocol ones, which is why they
/// are configuration and not code.
/// </summary>
public sealed record StreamDeckPanelOptions
{
    /// <summary>
    /// Turns every key image a half turn. The default, false, is for a complete Stream Deck
    /// standing upright, which works out of the box. A bare module is an OEM board meant to be
    /// built into a panel, and which way up a particular panel mounts it is the panel builder's
    /// decision: one mounted upside down sets this to true.
    /// </summary>
    public bool Rotate180 { get; init; }

    /// <summary>
    /// Counts keys from the opposite corner. A module mounted upside down reports the key at the
    /// operator's top left as the last key, not the first; turning the pictures without turning
    /// the numbering would put every command one press away from where it looks. The default,
    /// false, is for a device standing upright.
    /// </summary>
    public bool InvertKeys { get; init; }

    /// <summary>Backlight brightness, nought to a hundred.</summary>
    public byte Brightness { get; init; } = 80;

    /// <summary>
    /// How often to look for a module that is not there yet. A panel may be plugged in after the
    /// application has started, and an operating session should not need a restart for it.
    /// </summary>
    public int ReconnectSeconds { get; init; } = 5;

    /// <summary>
    /// A particular device by its USB path, where more than one is attached. Null takes the first.
    /// </summary>
    public string? DevicePath { get; init; }
}
