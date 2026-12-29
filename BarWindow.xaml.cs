using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using static BackBeatHud.NativeMethods;

namespace BackBeatHud;

public partial class BarWindow : Window
{
    private readonly IntPtr _handle;
    private BarPosition _position;
    private IntPtr _monitor;

    public BarWindow(BarModel model)
    {
        InitializeComponent();
        View.SetModel(model);

        // À direita, no centro ou embaixo, a posição depende do tamanho, que muda com os valores.
        SizeChanged += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Place(force: false));
        _handle = new WindowInteropHelper(this).EnsureHandle();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var handle = new WindowInteropHelper(this).Handle;
        var style = GetWindowLongPtr(handle, GWL_EXSTYLE).ToInt64();
        style |= WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        SetWindowLongPtr(handle, GWL_EXSTYLE, new IntPtr(style));
    }

    public void Apply(Settings settings)
    {
        _position = settings.Position;
        View.Apply(settings);
        if (IsVisible) Place(force: false);
    }

    public void ShowOn(IntPtr monitor)
    {
        var monitorChanged = _monitor != monitor;
        _monitor = monitor;
        Place(force: !IsVisible || monitorChanged);

        if (IsVisible) return;
        Show();
        Place(force: false);
    }

    public void HideBar()
    {
        if (IsVisible) Hide();
    }

    // Em pixels físicos, porque Left e Top do WPF dependem da escala do monitor atual.
    private void Place(bool force)
    {
        if (_monitor == IntPtr.Zero
            || !TryGetMonitorBounds(_monitor, out var bounds)
            || !GetWindowRect(_handle, out var bar)) return;

        var width = bar.Right - bar.Left;
        var x = _position switch
        {
            BarPosition.TopLeft or BarPosition.BottomLeft => bounds.Left,
            BarPosition.TopRight or BarPosition.BottomRight => bounds.Right - width,
            _ => bounds.Left + (bounds.Right - bounds.Left - width) / 2,
        };
        var y = _position < BarPosition.BottomLeft ? bounds.Top : bounds.Bottom - (bar.Bottom - bar.Top);

        if (!force && bar.Left == x && bar.Top == y) return;
        SetWindowPos(_handle, HWND_TOPMOST, x, y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
    }
}
