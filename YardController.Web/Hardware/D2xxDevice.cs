namespace YardController.Web.Hardware;

internal sealed class D2xxDevice : IFtdiDevice
{
    private const uint VendorId = 0x0403;
    private const uint ProductId = 0xC7D0;
    private const string Description = "LocoBuffer-USB";

    private const uint Ok = 0;
    private const uint OpenBySerialNumber = 1;
    private const uint OpenByDescription = 2;
    private const byte EightDataBits = 8;
    private const byte OneStopBit = 0;
    private const byte NoParity = 0;
    private const ushort RtsCtsFlowControl = 0x0100;
    private const uint PurgeReceiveAndTransmit = 3;
    private const uint ReadTimeoutMilliseconds = 200;
    private const uint WriteTimeoutMilliseconds = 1000;

    private nint _handle;

    public void Open(string serialNumber, int baudRate)
    {
        try
        {
            Check(D2xxLibrary.FT_SetVIDPID(VendorId, ProductId), "select the LocoBuffer-USB product ID");
            var status = string.IsNullOrWhiteSpace(serialNumber)
                ? D2xxLibrary.FT_OpenEx(Description, OpenByDescription, out _handle)
                : D2xxLibrary.FT_OpenEx(serialNumber, OpenBySerialNumber, out _handle);
            Check(status, "open the LocoBuffer-USB; check that it is connected and not used by another program");
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException)
        {
            throw new IOException("FTDI's D2XX library could not be loaded. See 'LocoBuffer-USB on macOS' in the README.", ex);
        }

        try
        {
            Check(D2xxLibrary.FT_SetBaudRate(_handle, (uint)baudRate), "set the baud rate");
            Check(D2xxLibrary.FT_SetDataCharacteristics(_handle, EightDataBits, OneStopBit, NoParity), "set the data format");
            Check(D2xxLibrary.FT_SetFlowControl(_handle, RtsCtsFlowControl, 0, 0), "set the flow control");
            Check(D2xxLibrary.FT_SetTimeouts(_handle, ReadTimeoutMilliseconds, WriteTimeoutMilliseconds), "set the timeouts");
            Check(D2xxLibrary.FT_Purge(_handle, PurgeReceiveAndTransmit), "empty the buffers");
        }
        catch
        {
            Close();
            throw;
        }
    }

    public int Read(byte[] buffer)
    {
        // FT_Read waits until it has all the bytes asked for, so ask only for what is there.
        Check(D2xxLibrary.FT_GetQueueStatus(_handle, out var waiting), "read");
        var wanted = Math.Clamp(waiting, 1, (uint)buffer.Length);
        Check(D2xxLibrary.FT_Read(_handle, buffer, wanted, out var read), "read");
        return (int)read;
    }

    public void Write(byte[] data)
    {
        Check(D2xxLibrary.FT_Write(_handle, data, (uint)data.Length, out var written), "write");
        if (written != data.Length)
            throw new IOException($"The LocoBuffer-USB accepted only {written} of {data.Length} bytes.");
    }

    public void Close()
    {
        if (_handle == 0) return;
        _ = D2xxLibrary.FT_Close(_handle);
        _handle = 0;
    }

    private static void Check(uint status, string action)
    {
        if (status != Ok) throw new IOException($"Could not {action} (D2XX status {status}).");
    }
}
