namespace YardController.Web.Hardware;

internal interface IFtdiDevice
{
    /// <param name="serialNumber">Empty opens the LocoBuffer-USB that is connected.</param>
    /// <param name="baudRate">The speed the LocoBuffer-USB is set to.</param>
    void Open(string serialNumber, int baudRate);

    /// <summary>
    /// Waits a short while for data. Returns the number of bytes read, 0 when none arrived.
    /// </summary>
    int Read(byte[] buffer);

    void Write(byte[] data);

    void Close();
}
