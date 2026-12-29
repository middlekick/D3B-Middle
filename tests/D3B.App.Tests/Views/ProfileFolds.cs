using Avalonia.Threading;
using D3B.App.ViewModels;

namespace D3B.App.Tests.Views;

/// <summary>Shows the rare settings of the profile being edited, for a test that reads every setting on the screen (D676).</summary>
internal static class ProfileFolds
{
    public static void Open(MainViewModel main)
    {
        main.Profiles.Editing!.Editor!.ToggleMore();

        Dispatcher.UIThread.RunJobs();
    }
}
