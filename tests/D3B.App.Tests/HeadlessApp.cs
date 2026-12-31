using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(D3B.App.Tests.HeadlessApp))]

// One interface for them all, set up before the first test: made anew for each, it could be taken by the thread of a test that
// runs beside, which failed the next one under load.
[assembly: AvaloniaTestIsolation(AvaloniaTestIsolationLevel.PerAssembly)]
[assembly: AssemblyFixture(typeof(D3B.App.Tests.HeadlessStart))]

namespace D3B.App.Tests;

/// <summary>The app with no screen, its views drawn by Skia, for the tests that show them.</summary>
public static class HeadlessApp
{
    public static AppBuilder BuildAvaloniaApp()
    {
        return App.Configure(AppBuilder.Configure<App>())
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}
