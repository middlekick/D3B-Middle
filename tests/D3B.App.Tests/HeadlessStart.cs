using Avalonia.Headless;

namespace D3B.App.Tests;

/// <summary>Sets the interface up on its own thread before any test may touch it from another.</summary>
public sealed class HeadlessStart : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(HeadlessStart).Assembly).Dispatch(() => true, CancellationToken.None);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }
}
