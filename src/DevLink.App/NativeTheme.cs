using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace DevLink.App;

static class NativeTheme
{
    /// <summary>Dark title bar on Windows 10 20H1+ / 11. Silently ignored elsewhere.</summary>
    public static void UseDarkTitleBar(Window w)
    {
        var hwnd = new WindowInteropHelper(w).Handle;
        int on = 1;
        DwmSetWindowAttribute(hwnd, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref on, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
