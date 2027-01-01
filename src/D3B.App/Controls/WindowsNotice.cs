using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace D3B.App.Controls;

/// <summary>Says a few words through Windows' own notifications, from an icon by the clock (D798).</summary>
/// <remarks>Nothing but the shell's own call: no package, no service. Windows keeps them quiet when its own focus mode is on.</remarks>
internal static class WindowsNotice
{
    private const uint Add = 0;
    private const uint Modify = 1;
    private const uint Delete = 2;

    // The icon, its tip and the words; the information sign, quiet while Windows asks for it.
    private const uint Parts = 0x2 | 0x4 | 0x10;
    private const uint Information = 0x1 | 0x80;
    private const int MostText = 255;

    /// <summary>Says something.</summary>
    /// <param name="window">The app's window, which the icon belongs to.</param>
    /// <param name="text">What to say.</param>
    public static void Say(Window window, string text)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(text);

        if (!OperatingSystem.IsWindows() || window.TryGetPlatformHandle() is not { } handle)
            return;

        var notice = Of(handle.Handle);

        notice.Flags = Parts;
        notice.Icon = Environment.ProcessPath is { } app ? ExtractIcon(IntPtr.Zero, app, 0) : IntPtr.Zero;
        notice.Tip = "D3B";
        notice.Title = "D3B";
        notice.Text = text.Length > MostText ? text[..MostText] : text;
        notice.InfoFlags = Information;

        // A refusal says nothing: the toast in the window already did.
        if (!Notify(Modify, ref notice))
            _ = Notify(Add, ref notice);

        if (notice.Icon != IntPtr.Zero)
            _ = DestroyIcon(notice.Icon);
    }

    /// <summary>Takes the icon away, as the window closes.</summary>
    /// <param name="window">The app's window.</param>
    public static void Leave(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);

        if (!OperatingSystem.IsWindows() || window.TryGetPlatformHandle() is not { } handle)
            return;

        var notice = Of(handle.Handle);

        _ = Notify(Delete, ref notice);
    }

    private static NotifyIconData Of(IntPtr window)
    {
        return new NotifyIconData { Size = (uint)Marshal.SizeOf<NotifyIconData>(), Window = window, Id = 1, Tip = "", Text = "", Title = "" };
    }

    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Notify(uint message, ref NotifyIconData data);

    [DllImport("shell32.dll", EntryPoint = "ExtractIconW", CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr ExtractIcon(IntPtr instance, string file, uint index);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr icon);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint Size;
        public IntPtr Window;
        public uint Id;
        public uint Flags;
        public uint Message;
        public IntPtr Icon;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Tip;

        public uint State;
        public uint StateMask;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Text;

        public uint Version;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string Title;

        public uint InfoFlags;
        public Guid Item;
        public IntPtr BalloonIcon;
    }
}
