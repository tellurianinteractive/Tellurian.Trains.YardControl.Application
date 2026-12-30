using System.Diagnostics.CodeAnalysis;
using System.Threading.Channels;
using Tellurian.Trains.Communications.Channels;
using YardController.Web.Services.Data;

namespace YardController.Web.Hardware;

/// <summary>
/// Stands in for a serial port where the operating system gives the LocoBuffer-USB none.
/// </summary>
internal sealed class LocoBufferUsbAdapter(IFtdiDevice device, LocoBufferUsbSettings settings) : ISerialPortAdapter
{
    private const int ReadBufferSize = 256;

    private readonly IFtdiDevice _device = device;
    private readonly LocoBufferUsbSettings _settings = settings;
    private readonly Lock _stateLock = new();
    private readonly Lock _writeLock = new();
    private Channel<byte>? _received;
    private Thread? _reader;
    private volatile bool _isOpen;
    private bool _disposed;

    public bool IsOpen => _isOpen;

    public string PortName => $"LocoBuffer-USB {_settings.SerialNumber}".TrimEnd();

    public int ReadTimeout { get; set; } = Timeout.Infinite;

    public void Open()
    {
        lock (_stateLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_isOpen) return;
            _device.Open(_settings.SerialNumber, _settings.BaudRate);
            var received = Channel.CreateUnbounded<byte>(new() { SingleWriter = true });
            _received = received;
            _isOpen = true;
            // The library only has blocking reads; a thread of its own keeps them off the thread pool.
            _reader = new Thread(() => ReadUntilClosed(received.Writer)) { IsBackground = true, Name = PortName };
            _reader.Start();
        }
    }

    public void Close()
    {
        lock (_stateLock)
        {
            if (!_isOpen) return;
            _isOpen = false;
            _reader?.Join();
            lock (_writeLock) _device.Close();
        }
    }

    public Task WriteAsync(byte[] data, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (data is null || data.Length == 0) return Task.CompletedTask;
        return Task.Run(() => Write(data), cancellationToken);
    }

    public async ValueTask<int> ReadByteAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var received = _received ?? throw new InvalidOperationException($"{PortName} is not open.");
        if (received.Reader.TryRead(out var waiting)) return waiting;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (ReadTimeout > 0) timeout.CancelAfter(ReadTimeout);
        try
        {
            return await received.Reader.ReadAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return -1;
        }
        catch (ChannelClosedException ex) when (ex.InnerException is null)
        {
            // How the receive loop of SerialDataChannel recognises an orderly close.
            throw new ObjectDisposedException(PortName);
        }
    }

    public void Dispose()
    {
        Close();
        _disposed = true;
    }

    private void Write(byte[] data)
    {
        lock (_writeLock)
        {
            if (!_isOpen) throw new IOException($"{PortName} is not open.");
            _device.Write(data);
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "Handed on to the reader; unhandled on this thread it would end the process.")]
    private void ReadUntilClosed(ChannelWriter<byte> received)
    {
        var buffer = new byte[ReadBufferSize];
        try
        {
            while (_isOpen)
            {
                var count = _device.Read(buffer);
                foreach (var value in buffer.AsSpan(0, count)) received.TryWrite(value);
            }
            received.Complete();
        }
        catch (Exception ex)
        {
            received.Complete(ex);
        }
    }
}
