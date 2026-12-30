using System.Threading.Channels;
using Tellurian.Trains.Communications.Channels;

namespace YardController.Tests;

internal sealed class CommunicationResultRecorder : IObserver<CommunicationResult>
{
    private readonly Channel<CommunicationResult> _results = Channel.CreateUnbounded<CommunicationResult>();

    public ValueTask<CommunicationResult> NextAsync(CancellationToken cancellationToken) => _results.Reader.ReadAsync(cancellationToken);

    public void OnNext(CommunicationResult value) => _results.Writer.TryWrite(value);

    public void OnError(Exception error) => _results.Writer.TryComplete(error);

    public void OnCompleted() => _results.Writer.TryComplete();
}
