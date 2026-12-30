using System.Threading.Channels;
using Microsoft.Extensions.Logging.Abstractions;
using Tellurian.Trains.Communications.Channels;
using Tellurian.Trains.Protocols.LocoNet;
using YardController.Web.Hardware;
using YardController.Web.Services.Data;

namespace YardController.Tests;

[TestClass]
public sealed class LocoBufferUsbAdapterTests
{
    private const string FirstMessage = "E5100040021014007E0110090032041C";
    private const string SecondMessage = "E510004002100A007E01100900310401";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [Timeout(10000, CooperativeCancellation = true)]
    public async Task MessagesSplitBetweenReadsReachTheChannelWhole()
    {
        // As recorded from a LocoBuffer-USB, opened in the middle of a message.
        var device = new TestFtdiDevice();
        await using var channel = CreateChannel(device);
        var recorder = new CommunicationResultRecorder();
        using var subscription = channel.Subscribe(recorder);

        device.Receive($"7E011009{FirstMessage[..10]}");
        device.Receive($"{FirstMessage[10..]}{SecondMessage}");
        await channel.StartReceiveAsync(TestContext.CancellationToken);

        Assert.AreEqual(FirstMessage, Hex(await recorder.NextAsync(TestContext.CancellationToken)));
        Assert.AreEqual(SecondMessage, Hex(await recorder.NextAsync(TestContext.CancellationToken)));
    }

    [TestMethod]
    [Timeout(10000, CooperativeCancellation = true)]
    public async Task SendingOpensTheConfiguredDeviceAndWritesTheBytes()
    {
        var device = new TestFtdiDevice();
        await using var channel = CreateChannel(device, new() { SerialNumber = "ABC123", BaudRate = 19200 });
        byte[] message = [0xB0, 0x00, 0x30, 0x7F];

        var result = await channel.SendAsync(message, TestContext.CancellationToken);

        Assert.IsInstanceOfType<SuccessResult>(result);
        Assert.AreEqual("ABC123", device.OpenedSerialNumber);
        Assert.AreEqual(19200, device.OpenedBaudRate);
        CollectionAssert.AreEqual(message, device.Written.Single());
    }

    [TestMethod]
    [Timeout(10000, CooperativeCancellation = true)]
    public async Task UnpluggingIsReportedToTheObserver()
    {
        var device = new TestFtdiDevice();
        await using var channel = CreateChannel(device);
        var recorder = new CommunicationResultRecorder();
        using var subscription = channel.Subscribe(recorder);
        await channel.StartReceiveAsync(TestContext.CancellationToken);

        device.Unplug();

        var closed = await Assert.ThrowsAsync<ChannelClosedException>(
            async () => await recorder.NextAsync(TestContext.CancellationToken));
        Assert.IsNotNull(closed.InnerException);
    }

    [TestMethod]
    [Timeout(10000, CooperativeCancellation = true)]
    public async Task ClosingEndsAWaitingReadAndClosesTheDeviceOnce()
    {
        var device = new TestFtdiDevice();
        var adapter = new LocoBufferUsbAdapter(device, new());
        adapter.Open();
        var read = adapter.ReadByteAsync(TestContext.CancellationToken).AsTask();

        adapter.Close();
        adapter.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => read);
        Assert.AreEqual(1, device.CloseCount);
    }

    [TestMethod]
    [Timeout(10000, CooperativeCancellation = true)]
    public async Task ReadTimeoutGivesMinusOne()
    {
        using var adapter = new LocoBufferUsbAdapter(new TestFtdiDevice(), new()) { ReadTimeout = 20 };
        adapter.Open();

        Assert.AreEqual(-1, await adapter.ReadByteAsync(TestContext.CancellationToken));
    }

    private static SerialDataChannel CreateChannel(TestFtdiDevice device, LocoBufferUsbSettings? settings = null) =>
        new(new LocoBufferUsbAdapter(device, settings ?? new()), new LocoNetFramer(), NullLogger<SerialDataChannel>.Instance);

    private static string Hex(CommunicationResult result) =>
        Convert.ToHexString(Assert.IsInstanceOfType<SuccessResult>(result).Data());
}
