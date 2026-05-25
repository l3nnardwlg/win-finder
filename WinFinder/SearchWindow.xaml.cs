using System.Collections.ObjectModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Diagnostics;
using System.Windows.Forms;

namespace WinFinder;

public partial class SearchWindow : Window
{
    private readonly SearchEngine _engine = new();
    private System.Threading.CancellationTokenSource? _cts;

    public SearchWindow() => InitializeComponent();

    public void ShowCentered()
    {
        var screen = Screen.PrimaryScreen?.Bounds ?? new System.Drawing.Rectangle(0, 0, 1920, 1080);
        double dpi = GetDpiScale();
        Left = (screen.Width / dpi - Width) / 2;
        Top = (screen.Height / dpi) * 0.28;
        SearchBox.Text = "";
        ResultsList.Visibility = Visibility.Collapsed;
        Divider.Visibility = Visibility.Collapsed;
        Placeholder.Visibility = Visibility.Visible;
        Show();
        Activate();
        SearchBox.Focus();
        EnableAcrylic();
    }

    private double GetDpiScale()
    {
        var source = PresentationSource.FromVisual(this);
        return source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        Hide();
    }

    private async void SearchBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        var query = SearchBox.Text.Trim();
        Placeholder.Visibility = string.IsNullOrEmpty(query) ? Visibility.Visible : Visibility.Collapsed;

        _cts?.Cancel();
        _cts = new System.Threading.CancellationTokenSource();

        if (string.IsNullOrWhiteSpace(query))
        {
            ResultsList.Visibility = Visibility.Collapsed;
            Divider.Visibility = Visibility.Collapsed;
            return;
        }

        try
        {
            var results = await _engine.SearchAsync(query, _cts.Token);
            if (!_cts.Token.IsCancellationRequested)
            {
                ResultsList.ItemsSource = results;
                bool any = results.Count > 0;
                ResultsList.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
                Divider.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
                if (any) ResultsList.SelectedIndex = 0;
            }
        }
        catch (OperationCanceledException) { }
    }

    private void SearchBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Hide(); return; }
        if (e.Key == Key.Enter) { ExecuteSelected(); return; }
        if (e.Key == Key.Down && ResultsList.Items.Count > 0)
        {
            ResultsList.Focus();
            ResultsList.SelectedIndex = 0;
            e.Handled = true;
        }
    }

    private void ResultsList_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter) ExecuteSelected();
        if (e.Key == Key.Escape) Hide();
        if (e.Key == Key.Up && ResultsList.SelectedIndex == 0)
        {
            SearchBox.Focus();
            e.Handled = true;
        }
    }

    private void ResultsList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => ExecuteSelected();

    private void ExecuteSelected()
    {
        if (ResultsList.SelectedItem is SearchResult result)
        {
            Hide();
            result.Execute();
        }
    }

    // Acrylic / Blur-Behind Effekt (Windows 10/11)
    private void EnableAcrylic()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            NativeMethods.EnableAcrylic(hwnd, 0x88111827);
        }
        catch { /* kein Acrylic-Support */ }
    }
}
