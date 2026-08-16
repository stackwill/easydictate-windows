using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace EasyDictate.App;

public sealed class GlobalHotKey : IDisposable
{
    private const int HotKeyId = 0xED01;
    private const int WmHotKey = 0x0312;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModNoRepeat = 0x4000;
    private const uint VkSpace = 0x20;
    private HwndSource? source;
    private Action? callback;

    public void Register(HwndSource hwndSource, Action onPressed)
    {
        source = hwndSource;
        callback = onPressed;
        source.AddHook(WindowProcedure);
        if (!RegisterHotKey(source.Handle, HotKeyId, ModControl | ModAlt | ModNoRepeat, VkSpace))
        {
            throw new InvalidOperationException("Ctrl+Alt+Space is already being used by another application.");
        }
    }

    private IntPtr WindowProcedure(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmHotKey && wParam.ToInt32() == HotKeyId)
        {
            handled = true;
            callback?.Invoke();
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (source is null)
        {
            return;
        }
        UnregisterHotKey(source.Handle, HotKeyId);
        source.RemoveHook(WindowProcedure);
        source = null;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
}
