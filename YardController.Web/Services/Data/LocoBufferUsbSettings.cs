namespace YardController.Web.Services.Data;

public sealed record LocoBufferUsbSettings
{
    /// <summary>
    /// The serial number of the LocoBuffer-USB to use. Empty takes the one that is connected.
    /// </summary>
    public string SerialNumber { get; init; } = "";
    public int BaudRate { get; init; } = 57600;
}
