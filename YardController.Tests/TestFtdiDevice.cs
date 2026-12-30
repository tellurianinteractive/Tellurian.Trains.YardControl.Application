using System.Collections.Concurrent;
using YardController.Web.Hardware;

namespace YardController.Tests;

internal sealed class TestFtdiDevice : IFtdiDevice
{
    private readonly BlockingCollection<byte[]> _incoming = [];
    private volatile bool _isUnplugged;

    public List<byte[]> Written { get; } = [];
    public string? OpenedSerialNumber { get; private set; }
    public int OpenedBaudRate { get; private set; }
    public int CloseCount { get; private set; }

    public void Receive(string hex) => _incoming.Add(Convert.FromHexString(hex));

    public void Unplug() => _isUnplugged = true;

    public void Open(string serialNumber, int baudRate) => (OpenedSerialNumber, OpenedBaudRate) = (serialNumber, baudRate);

    public int Read(byte[] buffer)
    {
        if (_isUnplugged) throw new IOException("Unplugged");
        if (!_incoming.TryTake(out var data, millisecondsTimeout: 10)) return 0;
        data.CopyTo(buffer, 0);
        return data.Length;
    }

    public void Write(byte[] data) => Written.Add(data);

    public void Close() => CloseCount++;
}
