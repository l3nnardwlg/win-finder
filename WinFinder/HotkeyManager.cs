using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace WinFinder;

/// <summary>
/// Registriert einen globalen Win+Space Hotkey via Win32 API.
/// </summary>
public class HotkeyManager : IDisposable
{
    private const int HOTKEY_ID = 0x4242;
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_NOREPEAT = 0x4000;
    private const uint VK_SPACE = 0x20;

    private readonly IntPtr _hwnd;
    private readonly HwndSource _source;

    public event Action? HotkeyPressed;

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public HotkeyManager()
    {
        // Unsichtbares Nachrichtenfenster
        var param = new HwndSourceParameters("WinFinderHotkeyHost")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0,
            ExtendedWindowStyle = 0x08000000 // WS_EX_NOACTIVATE
        };
        _source = new HwndSource(param);
        _hwnd = _source.Handle;
        _source.AddHook(WndProc);
        RegisterHotKey(_hwnd, HOTKEY_ID, MOD_ALT | MOD_NOREPEAT, VK_SPACE);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_HOTKEY = 0x0312;
        if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
        {
            System.Windows.Application.Current.Dispatcher.Invoke(() => HotkeyPressed?.Invoke());
            handled = true;
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        UnregisterHotKey(_hwnd, HOTKEY_ID);
        _source.Dispose();
    }
}
