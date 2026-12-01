using Avalonia.Controls;
using System.Runtime.InteropServices;

namespace HunterPie.Linux.Overlay.Platform;

/// <summary>
/// X11 tweaks for the overlay window:
///  - GAMESCOPE_EXTERNAL_OVERLAY=1: gamescope composites the window on top of the game (like MangoApp).
///  - Empty input shape: mouse clicks pass through to whatever is below (desktop mode).
/// Inside gamescope, DISPLAY points to gamescope's own Xwayland, so this works in Steam game mode
/// and with nested `gamescope -- %command%`.
/// </summary>
internal static class X11Overlay
{
    private const string LibX11 = "libX11.so.6";
    private const string LibXext = "libXext.so.6";
    private const int PropModeReplace = 0;
    private static readonly IntPtr XA_CARDINAL = 6;
    private const int ShapeInput = 2;
    private const int ShapeSet = 0;

    [DllImport(LibX11)] private static extern IntPtr XOpenDisplay(IntPtr name);
    [DllImport(LibX11)] private static extern int XCloseDisplay(IntPtr display);
    [DllImport(LibX11)] private static extern IntPtr XInternAtom(IntPtr display, string name, bool onlyIfExists);
    [DllImport(LibX11)] private static extern int XFlush(IntPtr display);
    [DllImport(LibX11)]
    private static extern int XChangeProperty(IntPtr display, IntPtr window, IntPtr property, IntPtr type,
        int format, int mode, IntPtr[] data, int elements);
    [DllImport(LibXext)]
    private static extern void XShapeCombineRectangles(IntPtr display, IntPtr window, int kind, int x, int y,
        IntPtr rectangles, int count, int op, int ordering);

    public static bool IsGamescope =>
        Environment.GetEnvironmentVariable("GAMESCOPE_WAYLAND_DISPLAY") is { Length: > 0 }
        || Environment.GetEnvironmentVariable("SteamGamepadUI") == "1";

    public static string? Apply(Window window, bool clickThrough)
    {
        if (window.TryGetPlatformHandle() is not { HandleDescriptor: "XID" } handle)
            return "not an X11 window";

        IntPtr display = XOpenDisplay(IntPtr.Zero);
        if (display == IntPtr.Zero)
            return "XOpenDisplay failed";

        try
        {
            IntPtr overlayAtom = XInternAtom(display, "GAMESCOPE_EXTERNAL_OVERLAY", false);
            XChangeProperty(display, handle.Handle, overlayAtom, XA_CARDINAL, 32, PropModeReplace, [1], 1);

            if (clickThrough)
            {
                try
                {
                    XShapeCombineRectangles(display, handle.Handle, ShapeInput, 0, 0, IntPtr.Zero, 0, ShapeSet, 0);
                }
                catch (DllNotFoundException)
                {
                    return "libXext not found: overlay won't be click-through";
                }
            }

            XFlush(display);
            return null;
        }
        finally
        {
            XCloseDisplay(display);
        }
    }
}
