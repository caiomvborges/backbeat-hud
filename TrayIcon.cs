using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace BackBeatHud;

/// <summary>
/// Ícone e menu da bandeja, direto pela API do Windows: usar o NotifyIcon carregaria o Windows Forms inteiro.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private const string WindowName = "BackBeatHUD.Tray";
    private const int ConfigureCommand = 1, ToggleCommand = 2, ExitCommand = 3;

    private readonly HwndSource _window;
    private readonly uint _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private readonly IntPtr _icon;

    public TrayIcon()
    {
        // Janela comum, nunca exibida: uma janela só de mensagens não recebe o aviso TaskbarCreated.
        _window = new HwndSource(new HwndSourceParameters(WindowName)
        {
            Width = 0,
            Height = 0,
            WindowStyle = WS_POPUP,
            ExtendedWindowStyle = (int)NativeMethods.WS_EX_TOOLWINDOW,
        });
        _window.AddHook(OnMessage);

        _icon = LoadImage(GetModuleHandle(null), IDI_APPLICATION, IMAGE_ICON,
            GetSystemMetrics(SM_CXSMICON), GetSystemMetrics(SM_CYSMICON), 0);
        Add();
    }

    public event Action? ConfigureRequested;

    public event Action? ToggleRequested;

    public event Action? ExitRequested;

    /// <summary>Diz se a próxima escolha no menu deve ser "Ocultar" em vez de "Mostrar".</summary>
    public Func<bool>? IsBarOn { get; set; }

    /// <summary>Pede à instância já aberta que mostre a configuração.</summary>
    public static void ActivateRunningInstance()
    {
        var window = FindWindow(null, WindowName);
        if (window == IntPtr.Zero) return;

        // Quem acabou de ser aberto pelo usuário pode ceder o direito de vir para a frente.
        NativeMethods.GetWindowThreadProcessId(window, out var processId);
        AllowSetForegroundWindow(processId);
        PostMessage(window, WM_CONFIGURE, IntPtr.Zero, IntPtr.Zero);
    }

    public void Dispose()
    {
        var data = CreateData(0);
        Shell_NotifyIcon(NIM_DELETE, ref data);
        _window.Dispose();
        DestroyIcon(_icon);
    }

    private void Add()
    {
        var data = CreateData(NIF_MESSAGE | NIF_ICON | NIF_TIP | NIF_SHOWTIP);
        Shell_NotifyIcon(NIM_ADD, ref data);
        Shell_NotifyIcon(NIM_SETVERSION, ref data);
    }

    private NotifyIconData CreateData(uint flags) => new()
    {
        Size = Marshal.SizeOf<NotifyIconData>(),
        Window = _window.Handle,
        Id = 1,
        Flags = flags,
        CallbackMessage = WM_TRAY,
        Icon = _icon,
        Tip = "BackBeat HUD",
        Info = "",
        InfoTitle = "",
        Version = NOTIFYICON_VERSION_4,
    };

    private IntPtr OnMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WM_TRAY)
        {
            handled = true;
            switch ((int)(lParam.ToInt64() & 0xFFFF))
            {
                case NIN_SELECT or NIN_KEYSELECT:
                    ConfigureRequested?.Invoke();
                    break;
                case WM_CONTEXTMENU:
                    ShowMenu();
                    break;
            }
        }
        else if (message == WM_CONFIGURE)
        {
            handled = true;
            ConfigureRequested?.Invoke();
        }
        else if (message == WM_CLOSE)
        {
            handled = true;
            ExitRequested?.Invoke();
        }
        else if (message == (int)_taskbarCreated)
        {
            Add();   // O Explorer reiniciou e perdeu os ícones.
        }

        return IntPtr.Zero;
    }

    private void ShowMenu()
    {
        var menu = CreatePopupMenu();
        AppendMenu(menu, 0, ConfigureCommand, "Configurar");
        AppendMenu(menu, 0, ToggleCommand, IsBarOn?.Invoke() == true ? "Ocultar barra" : "Mostrar barra");
        AppendMenu(menu, MF_SEPARATOR, 0, null);
        AppendMenu(menu, 0, ExitCommand, "Sair");
        SetMenuDefaultItem(menu, ConfigureCommand, 0);

        // Sem isto, o menu não fecha ao clicar fora dele.
        SetForegroundWindow(_window.Handle);
        GetCursorPos(out var cursor);
        var command = TrackPopupMenu(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON, cursor.X, cursor.Y, 0, _window.Handle, IntPtr.Zero);
        DestroyMenu(menu);

        switch (command)
        {
            case ConfigureCommand: ConfigureRequested?.Invoke(); break;
            case ToggleCommand: ToggleRequested?.Invoke(); break;
            case ExitCommand: ExitRequested?.Invoke(); break;
        }
    }

    private const int WS_POPUP = unchecked((int)0x80000000);
    private const int WM_CLOSE = 0x0010, WM_CONTEXTMENU = 0x007B, WM_TRAY = 0x8001, WM_CONFIGURE = 0x8002;
    private const int NIN_SELECT = 0x0400, NIN_KEYSELECT = 0x0401;
    private const uint NIM_ADD = 0, NIM_DELETE = 2, NIM_SETVERSION = 4, NOTIFYICON_VERSION_4 = 4;
    private const uint NIF_MESSAGE = 0x01, NIF_ICON = 0x02, NIF_TIP = 0x04, NIF_SHOWTIP = 0x80;
    private const uint MF_SEPARATOR = 0x0800, TPM_RIGHTBUTTON = 0x0002, TPM_RETURNCMD = 0x0100;
    private const uint IMAGE_ICON = 1;
    private const int SM_CXSMICON = 49, SM_CYSMICON = 50;
    private static readonly IntPtr IDI_APPLICATION = new(32512);   // O ID que o .NET dá ao ícone do executável.

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public int Size;
        public IntPtr Window;
        public uint Id, Flags;
        public int CallbackMessage;
        public IntPtr Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public uint InfoFlags;
        public Guid Item;
        public IntPtr BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X, Y;
    }

    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(uint message, ref NotifyIconData data);

    [DllImport("user32.dll", EntryPoint = "RegisterWindowMessageW", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);

    [DllImport("user32.dll", EntryPoint = "FindWindowW", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string? className, string name);

    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(uint processId);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? name);

    [DllImport("user32.dll", EntryPoint = "LoadImageW")]
    private static extern IntPtr LoadImage(IntPtr module, IntPtr name, uint type, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", EntryPoint = "AppendMenuW", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(IntPtr menu, uint flags, nint id, string? text);

    [DllImport("user32.dll")]
    private static extern bool SetMenuDefaultItem(IntPtr menu, uint item, uint byPosition);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reserved, IntPtr window, IntPtr rect);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr menu);
}
