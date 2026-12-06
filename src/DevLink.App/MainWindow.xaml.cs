using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DevLink.App.Input;
using DevLink.App.Rendering;
using DevLink.DevicePortal;
using Microsoft.Win32;

namespace DevLink.App;

public partial class MainWindow : Window
{
    public const string RepoUrl = "https://github.com/raze-raptor/DevLink";

    ConsoleProfile? _profile;
    DevicePortalClient? _client;
    FramePump? _pump;
    InputRouter? _input;
    List<InstalledPackage> _apps = [];
    readonly DispatcherTimer _statTimer = new() { Interval = TimeSpan.FromMilliseconds(1000) };
    volatile bool _gamepadGate; // read by the gamepad thread; written on the UI thread
    WindowState _preFullState;
    WindowStyle _preFullStyle;

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => NativeTheme.UseDarkTitleBar(this);
        Loaded += async (_, _) =>
        {
            UpdateEnabled();
            _profile = SafeLoadProfile();
            if (_profile != null) await ConnectAsync(_profile);
            else HomeInfo.Text = "Start by connecting to your console.";
        };
        Closing += async (_, _) => await DisconnectAsync();
        StateChanged += (_, _) => UpdatePumpState();
        Activated += (_, _) => UpdatePumpState();
        Deactivated += (_, _) => UpdatePumpState();
        _statTimer.Tick += (_, _) => UpdateStats();
        ContentRendered += (_, _) =>
        {
            using var proc = Process.GetCurrentProcess();
            Log.Write($"startup: first frame {(DateTime.Now - proc.StartTime).TotalMilliseconds:0} ms, ws={proc.WorkingSet64 / 1048576}MB");
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F11) { ToggleFullScreen(); e.Handled = true; }
        };
    }

    static ConsoleProfile? SafeLoadProfile()
    {
        try { return ConsoleProfile.Load(); }
        catch (Exception ex) { Log.Write("profile load failed: " + ex.Message); return null; }
    }

    // ---- Connection ---------------------------------------------------------

    async void Connect_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new ConnectDialog(_profile) { Owner = this };
        if (dlg.ShowDialog() != true || dlg.Profile == null) return;
        _profile = dlg.Profile;
        _profile.Save();
        await ConnectAsync(_profile);
    }

    async Task ConnectAsync(ConsoleProfile p)
    {
        await DisconnectAsync();
        SetStatus("Connecting...", null);
        try
        {
            _client = p.CreateClient();
            var os = await _client.GetOsInfoAsync();
            var name = os.ComputerName;
            ConsoleNode.Text = name;
            ConsoleTabTitle.Text = name;
            Title = $"{name} - DevLink";
            SetStatus($"Connected to {name}  ·  {os.Platform}  ·  {os.OsVersion.Split('.')[0]}.{os.OsVersion.Split('.').ElementAtOrDefault(1)}", true);
            HomeInfo.Text = $"Connected to {name} ({os.Platform}).";
            Log.Write($"connected: {os.Platform} {os.OsVersion}");

            _pump = new FramePump(_client, msg => ScreenMessage("Lost the screen feed: " + Log.Redact(msg) + "\nRetrying..."));
            UpdateTargetWidth();
            _pump.BitmapCreated += bmp => { Screen.Source = bmp; ScreenOverlay.Visibility = Visibility.Collapsed; };
            ScreenMessage("Waiting for the first frame...");

            var ri = p.CreateInput();
            _input = new InputRouter(ri) { GamepadAllowed = () => _gamepadGate };
            try { await ri.ConnectAsync(p.BaseUri); if (MenuGamepad.IsChecked) _input.StartGamepad(); }
            catch (Exception ex) { Log.Write("remote input unavailable: " + ex.Message); StatInput.Text = "Input unavailable"; }

            if (Bench)
            {
                _pump.MaxFps = int.TryParse(Environment.GetEnvironmentVariable("DEVLINK_FPS"), out var cap) ? cap : 60;
                Tabs.SelectedItem = ConsoleTab;
            }
            _statTimer.Start();
            UpdateEnabled();
            UpdatePumpState();
            await RefreshAppsAsync();
        }
        catch (Exception ex)
        {
            Log.Write("connect failed: " + ex);
            SetStatus("Connection failed: " + Log.Redact(ex.Message), false);
            HomeInfo.Text = "Could not connect. Use \"Connect to a Console\" to check the address and credentials.";
            await DisconnectAsync(keepStatus: true);
        }
    }

    async Task DisconnectAsync(bool keepStatus = false)
    {
        _statTimer.Stop();
        _pump?.Stop(); _pump = null;
        if (_input != null) { await _input.DisposeAsync(); _input = null; }
        _client?.Dispose(); _client = null;
        _apps = []; AppsList.ItemsSource = null;
        Screen.Source = null;
        ScreenMessage("Not connected");
        ConsoleNode.Text = "No console";
        ConsoleTabTitle.Text = "Console";
        Title = "DevLink";
        StatFps.Text = StatInput.Text = "";
        if (!keepStatus) SetStatus("Not connected", null);
        UpdateEnabled();
    }

    async void Disconnect_Click(object sender, RoutedEventArgs e) => await DisconnectAsync();

    void SetStatus(string text, bool? ok)
    {
        StatText.Text = text;
        StatDot.Fill = (Brush)FindResource(ok switch { true => "Ok", false => "Bad", _ => "Muted" });
    }

    void UpdateEnabled()
    {
        bool on = _client != null;
        foreach (var c in new UIElement[] { MenuDisconnect, MenuInstall, MenuConsole, TbInstall, TbShot, TbRefresh, CardConsole, CardInstall })
            c.IsEnabled = on;
        bool sel = on && AppsList.SelectedItem != null;
        TbLaunch.IsEnabled = TbStop.IsEnabled = sel;
    }

    static readonly bool Bench = Environment.GetEnvironmentVariable("DEVLINK_BENCH") == "1";

    void UpdateStats()
    {
        if (Bench && _pump is { Running: true })
        {
            using var proc = Process.GetCurrentProcess();
            Log.Write($"bench issued={_pump.Issued} dropped={_pump.Dropped} fps={_pump.Fps:0} latency={_pump.LatencyMs:0}ms cap={_pump.MaxFps} ws={proc.WorkingSet64 / 1048576}MB private={proc.PrivateMemorySize64 / 1048576}MB gc={GC.GetTotalMemory(false) / 1048576}MB maxGap={_pump.MaxGapMs:0} maxFetch={_pump.MaxFetchMs:0} slotWait={_pump.SlotWaitMs:0}");
            _pump.MaxGapMs = _pump.MaxFetchMs = _pump.SlotWaitMs = 0;
        }
        if (_pump is { Running: true })
            StatFps.Text = $"{_pump.Fps:0} fps  ·  {_pump.LatencyMs:0} ms frame";
        else StatFps.Text = _client != null ? "View paused" : "";
        if (_input != null && StatInput.Text != "Input unavailable")
            StatInput.Text = _input.LastSendMs > 0 ? $"Input {_input.LastSendMs:0.0} ms" : "Input ready";
    }

    // ---- Live view ----------------------------------------------------------

    /// <summary>Only pull frames when someone can see them.</summary>
    void UpdatePumpState()
    {
        if (_pump == null) return;
        bool visible = Tabs.SelectedItem == ConsoleTab && WindowState != WindowState.Minimized;
        _gamepadGate = visible && IsActive && MenuGamepad.IsChecked;
        if (visible) _pump.Start(); else _pump.Stop();
    }

    void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source != Tabs) return;
        UpdatePumpState();
        if (Tabs.SelectedItem == ConsoleTab && _client != null)
        {
            FocusHint.Visibility = Visibility.Visible;
            Dispatcher.BeginInvoke(() => ScreenHost.Focus(), DispatcherPriority.Input);
        }
    }

    void UpdateTargetWidth()
    {
        if (_pump == null) return;
        var dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        // Uniform stretch: the frame fills the narrower of width or height*16/9.
        var w = Math.Min(ScreenHost.ActualWidth, ScreenHost.ActualHeight * 16 / 9) * dpi;
        _pump.TargetWidth = w > 0 ? (int)Math.Ceiling(w) : 0;
    }

    void ScreenMessage(string text)
    {
        ScreenOverlayText.Text = text;
        ScreenOverlay.Visibility = Visibility.Visible;
    }

    void Screen_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateTargetWidth();

    void Screen_MouseDown(object sender, MouseButtonEventArgs e) => ScreenHost.Focus();

    void Screen_KeyDown(object sender, KeyEventArgs e)
    {
        FocusHint.Visibility = Visibility.Collapsed;
        if (Keyboard.Modifiers != ModifierKeys.None || _input == null) return;
        if (_input.OnKey(e.Key == Key.System ? e.SystemKey : e.Key, true)) e.Handled = true;
    }

    void Screen_KeyUp(object sender, KeyEventArgs e)
    {
        if (_input?.OnKey(e.Key == Key.System ? e.SystemKey : e.Key, false) == true) e.Handled = true;
    }

    void Screen_LostFocus(object sender, KeyboardFocusChangedEventArgs e) => _input?.ReleaseAll();

    void Fps_Click(object sender, RoutedEventArgs e)
    {
        if (_pump != null && sender is MenuItem { Tag: string t }) _pump.MaxFps = int.Parse(t);
    }

    void SendButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string t } && Enum.TryParse<GamepadButton>(t, out var b)) _input?.Tap(b);
    }

    void Gamepad_Click(object sender, RoutedEventArgs e)
    {
        if (MenuGamepad.IsChecked) _input?.StartGamepad(); else _input?.StopGamepad();
        UpdatePumpState();
    }

    async void SaveShot_Click(object sender, RoutedEventArgs e)
    {
        if (_client == null) return;
        var dlg = new SaveFileDialog { Filter = "PNG image|*.png", FileName = $"{ConsoleNode.Text}-{DateTime.Now:yyyyMMdd-HHmmss}.png" };
        if (dlg.ShowDialog(this) != true) return;
        await Run("Saving screenshot", async () => await File.WriteAllBytesAsync(dlg.FileName, await _client.GetScreenshotAsync()));
    }

    void ShowHome_Click(object sender, RoutedEventArgs e) => Tabs.SelectedItem = HomeTab;
    void ShowConsole_Click(object sender, RoutedEventArgs e) => Tabs.SelectedItem = ConsoleTab;
    void FullScreen_Click(object sender, RoutedEventArgs e) => ToggleFullScreen();

    void ToggleFullScreen()
    {
        bool goingFull = WindowStyle != WindowStyle.None;
        if (goingFull)
        {
            _preFullState = WindowState; _preFullStyle = WindowStyle;
            Tabs.SelectedItem = ConsoleTab;
            WindowStyle = WindowStyle.None;
            if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal; // force re-layout over taskbar
            WindowState = WindowState.Maximized;
        }
        else
        {
            WindowStyle = _preFullStyle;
            WindowState = _preFullState;
        }
        var vis = goingFull ? Visibility.Collapsed : Visibility.Visible;
        foreach (var child in ((DockPanel)Content).Children.OfType<Border>()) child.Visibility = vis;
        SetLibraryVisible(!goingFull && MenuLibrary.IsChecked);
    }

    void ToggleLibrary_Click(object sender, RoutedEventArgs e) => SetLibraryVisible(MenuLibrary.IsChecked);

    void SetLibraryVisible(bool show)
    {
        LibraryPane.Visibility = LibrarySplitter.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        LibraryColumn.MinWidth = show ? 160 : 0;
        LibraryColumn.Width = show ? new GridLength(240) : new GridLength(0);
    }

    // ---- Apps ---------------------------------------------------------------

    async Task RefreshAppsAsync()
    {
        if (_client == null) return;
        try
        {
            _apps = [.. (await _client.GetInstalledPackagesAsync()).OrderBy(a => a.DisplayName, StringComparer.CurrentCultureIgnoreCase)];
            ApplyFilter();
        }
        catch (Exception ex) { Log.Write("list apps failed: " + ex.Message); AppsToggle.Tag = "Installed apps (failed to load)"; }
    }

    async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshAppsAsync();

    void ApplyFilter()
    {
        var q = SearchBox.Text.Trim();
        SearchHint.Visibility = q.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var items = q.Length == 0 ? _apps : _apps.Where(a =>
            a.DisplayName.Contains(q, StringComparison.CurrentCultureIgnoreCase) ||
            a.PackageFamilyName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        AppsList.ItemsSource = items;
        AppsToggle.Tag = _client == null ? "Installed apps" : $"Installed apps ({items.Count})";
        if (q.Length > 0) AppsToggle.IsChecked = true; // searching opens the list
    }

    void AppsToggle_Changed(object sender, RoutedEventArgs e) =>
        AppsList.Visibility = AppsToggle.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

    void Search_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();
    void AppsList_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateEnabled();

    InstalledPackage? Selected => AppsList.SelectedItem as InstalledPackage;

    async void AppsList_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Selected is { } p && _client != null) await LaunchAsync(p);
    }

    async void Launch_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is { } p && _client != null) await LaunchAsync(p);
    }

    async Task LaunchAsync(InstalledPackage p)
    {
        if (await Run($"Launching {p.DisplayName}", () => _client!.LaunchAsync(p)))
            Tabs.SelectedItem = ConsoleTab;
    }

    async void Terminate_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is { } p && _client != null) await Run($"Stopping {p.DisplayName}", () => _client.TerminateAsync(p));
    }

    void CopyName_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is { } p) Clipboard.SetText(p.PackageFullName);
    }

    async void Uninstall_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } p || _client == null) return;
        if (MessageBox.Show(this, $"Uninstall {p.DisplayName} from the console?\n\n{p.PackageFullName}\n\nThis removes the app and its data.",
                "Uninstall App", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) != MessageBoxResult.OK) return;
        if (await Run($"Uninstalling {p.DisplayName}", () => _client.UninstallAsync(p))) await RefreshAppsAsync();
    }

    async void Install_Click(object sender, RoutedEventArgs e)
    {
        if (_client == null) return;
        var dlg = new OpenFileDialog { Filter = "App packages|*.appx;*.msix;*.appxbundle;*.msixbundle|All files|*.*" };
        if (dlg.ShowDialog(this) != true) return;
        var name = Path.GetFileName(dlg.FileName);
        var ok = await Run($"Uploading {name}", async () =>
        {
            await _client.InstallAsync(dlg.FileName);
            SetStatus($"Installing {name}...", null);
            InstallState? st;
            var sw = Stopwatch.StartNew();
            while ((st = await _client.GetInstallStateAsync()) == null)
            {
                if (sw.Elapsed > TimeSpan.FromMinutes(10)) throw new TimeoutException("Install did not finish within 10 minutes.");
                await Task.Delay(1000);
            }
            if (!st.Success) throw new InvalidOperationException($"Install failed: {st.Reason} (0x{st.Code:X8})");
        });
        if (ok) { SetStatus($"Installed {name}", true); await RefreshAppsAsync(); }
    }

    // ---- Power --------------------------------------------------------------

    async void Restart_Click(object sender, RoutedEventArgs e)
    {
        if (_client == null || !Confirm("Restart the console now? Running apps will close.")) return;
        if (await Run("Restarting console", () => _client.RestartAsync())) await DisconnectAsync();
        SetStatus("Console restarting. Reconnect in about a minute.", null);
    }

    async void Shutdown_Click(object sender, RoutedEventArgs e)
    {
        if (_client == null || !Confirm("Shut down the console? You will need physical access to turn it back on.")) return;
        if (await Run("Shutting down console", () => _client.ShutdownAsync())) await DisconnectAsync();
        SetStatus("Console shut down.", null);
    }

    bool Confirm(string msg) =>
        MessageBox.Show(this, msg, "DevLink", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) == MessageBoxResult.OK;

    /// <summary>Runs an operation with status feedback; errors are shown, logged and redacted.</summary>
    async Task<bool> Run(string what, Func<Task> op)
    {
        SetStatus(what + "...", null);
        Cursor = Cursors.AppStarting;
        try
        {
            await op();
            SetStatus(what + " - done", true);
            return true;
        }
        catch (Exception ex)
        {
            Log.Write($"{what} failed: {ex}");
            SetStatus($"{what} failed: {Log.Redact(ex.Message)}", false);
            MessageBox.Show(this, Log.Redact(ex.Message), what + " failed", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
        finally { Cursor = null; }
    }

    // ---- Misc ---------------------------------------------------------------

    void OpenPortal_Click(object sender, RoutedEventArgs e)
    {
        if (_profile != null) Open(_profile.BaseUri.ToString());
    }

    void KeyHelp_Click(object sender, RoutedEventArgs e) => MessageBox.Show(this,
        "Click the console view, then:\n\n" +
        "Enter / Space\tA\nEsc / Backspace\tB\nX, Y\t\tX, Y\nArrows / WASD\tD-pad\n" +
        "M\t\tMenu\nV\t\tView\nQ / E, PgUp / PgDn\tLB / RB\n1 / 3\t\tLT / RT\nF11\t\tFull screen\n\n" +
        "A connected Xbox controller is forwarded while the console view is active (Console > Forward Gamepad).",
        "Keyboard Controls");

    void Mcp_Click(object sender, RoutedEventArgs e)
    {
        var exe = Path.Combine(AppContext.BaseDirectory, "DevLink.Mcp.exe");
        var json = "{\n  \"mcpServers\": {\n    \"devlink\": {\n      \"command\": " +
                   System.Text.Json.JsonSerializer.Serialize(exe) + "\n    }\n  }\n}";
        var found = File.Exists(exe) ? "" : "\n\nNote: DevLink.Mcp.exe was not found next to DevLink.exe in this build.";
        if (MessageBox.Show(this,
                "AI agents (Claude Code, Claude Desktop, Cursor, VS Code and other MCP clients) can control this console through DevLink's MCP server. " +
                "It uses the console connection saved in this app and can do everything you can: view the screen, press buttons, launch, install and uninstall apps, and restart or shut down the console.\n\n" +
                "Add this to your MCP client configuration:\n\n" + json +
                "\n\nFor Claude Code you can instead run:\nclaude mcp add devlink -- \"" + exe + "\"" + found +
                "\n\nCopy the configuration to the clipboard?",
                "Connect an AI Agent", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
            Clipboard.SetText(json);
    }

    void Docs_Click(object sender, RoutedEventArgs e) => Open(RepoUrl + "#readme");
    void Issues_Click(object sender, RoutedEventArgs e) => Open(RepoUrl + "/issues");
    void About_Click(object sender, RoutedEventArgs e) => new AboutWindow { Owner = this }.ShowDialog();
    void Exit_Click(object sender, RoutedEventArgs e) => Close();

    static void Open(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
}
