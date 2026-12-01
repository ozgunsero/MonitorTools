using System.Threading;

namespace MonitorTools.Services;

/// <summary>
/// Tek örnek: ikinci kez açılan uygulama, çalışan örneğe "pencereni göster" sinyali gönderip kapanır.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\MonitorTools-6b1f0c2e";
    private const string EventName = @"Local\MonitorTools-6b1f0c2e-show";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showEvent;
    private readonly RegisteredWaitHandle? _wait;
    private bool _owned;

    private SingleInstance(Mutex mutex, EventWaitHandle showEvent, Action onShowRequested)
    {
        _mutex = mutex;
        _showEvent = showEvent;
        _owned = true;
        _wait = ThreadPool.RegisterWaitForSingleObject(_showEvent, (_, _) => onShowRequested(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>
    /// Kilidi alır; başka örnek çalışıyorsa ona sinyal gönderip null döner.
    /// <paramref name="wait"/>: güncelleme sonrası eski sürümün kapanmasını beklemek için.
    /// </summary>
    public static SingleInstance? TryAcquire(Action onShowRequested, TimeSpan wait)
    {
        var mutex = new Mutex(false, MutexName);
        bool acquired;
        try
        {
            acquired = mutex.WaitOne(wait);
        }
        catch (AbandonedMutexException)
        {
            acquired = true;
        }

        var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
        if (!acquired)
        {
            showEvent.Set();
            showEvent.Dispose();
            mutex.Dispose();
            return null;
        }

        return new SingleInstance(mutex, showEvent, onShowRequested);
    }

    /// <summary>Kilidi bırakır (güncellemede yeni sürüm başlamadan önce).</summary>
    public void Release()
    {
        if (!_owned)
            return;

        _owned = false;
        _mutex.ReleaseMutex();
    }

    public void Dispose()
    {
        _wait?.Unregister(null);
        Release();
        _mutex.Dispose();
        _showEvent.Dispose();
    }
}
