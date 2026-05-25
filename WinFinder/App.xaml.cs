using System.Windows;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Drawing;
using System.Reflection;
using Forms = System.Windows.Forms;
using WpfApp = System.Windows.Application;

namespace WinFinder;

public partial class App : WpfApp
{
    private Forms.NotifyIcon? _trayIcon;
    private SearchWindow? _searchWindow;
    private HotkeyManager? _hotkey;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // System Tray Icon
        _trayIcon = new Forms.NotifyIcon
        {
            Icon = SystemIcons.Application,
            Visible = true,
            Text = "Win-Finder"
        };

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Öffnen (Alt+Space)", null, (_, _) => ShowSearch());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Beenden", null, (_, _) => Quit());
        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.DoubleClick += (_, _) => ShowSearch();

        // Globaler Hotkey Win+Space
        _hotkey = new HotkeyManager();
        _hotkey.HotkeyPressed += ShowSearch;

        // Autostart eintragen
        AutostartManager.Enable();
    }

    private void ShowSearch()
    {
        if (_searchWindow == null || !_searchWindow.IsLoaded)
        {
            _searchWindow = new SearchWindow();
        }
        _searchWindow.ShowCentered();
    }

    private void Quit()
    {
        _hotkey?.Dispose();
        _trayIcon?.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _hotkey?.Dispose();
        _trayIcon?.Dispose();
        base.OnExit(e);
    }
}

