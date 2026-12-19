using System;
using System.Threading;
using System.Threading.Tasks;

namespace MultiShell.Services;

/// <summary>
/// Serializes asynchronous operations with a <see cref="SemaphoreSlim"/> and defers
/// semaphore disposal until all in-flight operations have completed.
/// </summary>
internal sealed class AsyncOperationGate(string ownerName) : IDisposable
{
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private readonly string _ownerName = ownerName;
    private int _disposed;
    private int _activeOperations;
    private int _semaphoreDisposed;

    public async Task<Releaser> EnterAsync(CancellationToken cancellationToken)
    {
        BeginOperation();
        bool acquired = false;
        try
        {
            await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
            acquired = true;
            return new Releaser(this);
        }
        catch
        {
            EndOperation(acquired);
            throw;
        }
    }

    private void BeginOperation()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, _ownerName);
        Interlocked.Increment(ref _activeOperations);
        if (Volatile.Read(ref _disposed) != 0)
        {
            EndOperation(acquired: false);
            throw new ObjectDisposedException(_ownerName);
        }
    }

    private void EndOperation(bool acquired)
    {
        if (acquired)
        {
            _semaphore.Release();
        }
        if (Interlocked.Decrement(ref _activeOperations) == 0 && Volatile.Read(ref _disposed) != 0)
        {
            TryDisposeSemaphore();
        }
    }

    private void TryDisposeSemaphore()
    {
        if (Interlocked.Exchange(ref _semaphoreDisposed, 1) == 0)
        {
            _semaphore.Dispose();
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        if (Volatile.Read(ref _activeOperations) == 0)
        {
            TryDisposeSemaphore();
        }
    }

    internal readonly struct Releaser(AsyncOperationGate gate) : IDisposable
    {
        public void Dispose() => gate.EndOperation(acquired: true);
    }
}
