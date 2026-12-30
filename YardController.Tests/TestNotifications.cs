using Tellurian.Trains.Communications.Interfaces;

namespace YardController.Tests;

internal sealed class TestNotifications : IObservable<Notification>
{
    private readonly TaskCompletionSource<IObserver<Notification>> _subscribed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task<IObserver<Notification>> Subscribed => _subscribed.Task;

    public IDisposable Subscribe(IObserver<Notification> observer)
    {
        _subscribed.SetResult(observer);
        return new Subscription();
    }

    private sealed class Subscription : IDisposable
    {
        public void Dispose()
        {
        }
    }
}
