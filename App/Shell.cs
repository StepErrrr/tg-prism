using System.Windows.Media.Animation;
using System.Windows.Automation;
using System.Security.Cryptography;
using System.Windows.Media.Imaging;
using System.Diagnostics;
namespace Prism;

public partial class Shell : Window
{
    readonly Store store;
    readonly Island vm;
    Options O => vm.O;
    readonly bool demo;
    readonly string[] args;
    readonly Forms.NotifyIcon tray;
    readonly DispatcherTimer pulse = new() { Interval = TimeSpan.FromSeconds(1) }, timer = new(), hover = new(), leave = new();
    readonly Border glass = new() { ClipToBounds = true };
    readonly Dictionary<long, Note> chats = new();
    readonly Vault vault;
    IFeed? feed;
    IntPtr hwnd, previous;
    Mode? current;
    string stage = "Setup", status = "Настройка подключения";
    bool logoutPending, locked, dark, pause, starred, drag, shutdown, solid;
    long now => Environment.TickCount64;
    Forms.Screen screen => Forms.Screen.AllScreens.FirstOrDefault(x => x.DeviceName == O.Display) ?? Forms.Screen.PrimaryScreen!;
    Window? settings;
    public Shell(Store s, bool isDemo, string[] argv)
    {
        store = s;
        demo = isDemo;
        args = argv;
        vm = new(s.Get("options", new Options()));
        activity = s.Get("activity", new ActivityData());
        O.Normalize();
        vault = s.Get("vault", new Vault());
        foreach (var file in Directory.EnumerateFiles(store.Root, "*.m4a").Where(path => Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out _)))
            try
            {
                File.Delete(file);
            }
            catch (IOException) { }
        if (demo)
        {
            vm.O = new Options { Theme = args.Contains("--light") ? "Light" : "Dark" };
            O.Important.Add(2);
        }
        Title = "TG Prism";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowActivated = false;
        ShowInTaskbar = false;
        Width = O.Width;
        Height = 3;
        FontFamily = new("Segoe UI Variable Text");
        Content = glass;
        hwnd = new WindowInteropHelper(this).EnsureHandle();
        HwndSource.FromHwnd(hwnd).AddHook(Hook);
        FocusMode(false);
        tray = new()
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!),
            Text = demo ? "TG Prism · ДЕМО" : "TG Prism",
            Visible = true,
            ContextMenuStrip = new()
        };
        void Menu(string t, Action a) => tray.ContextMenuStrip.Items.Add(Local(t), null, (_, _) => a());
        Menu("Открыть", Reveal);
        Menu("Настройки", Settings);
        Menu("Пауза / продолжить", () => { pause = !pause; tray.Text = pause ? "TG Prism · пауза" : "TG Prism"; Check(); });
        Menu("Переподключиться", Reconnect);
        if (demo)
            Menu("Тест уведомления", () => ((Demo)feed!).Ping());
        Menu("Выход", Quit);
        tray.DoubleClick += (_, _) => Reveal();
        MouseEnter += (_, _) => { leave.Stop(); vm.Hovering = true; After(hover, O.Hover); };
        hover.Tick += (_, _) => { hover.Stop(); if (vm.Hovering && !vm.Blocked) { vm.Open = true; Render(); } };
        MouseLeave += (_, _) => { hover.Stop(); vm.Hovering = false; After(leave, 470); };
        leave.Tick += (_, _) => { leave.Stop(); if (!vm.Hovering) { vm.Leave(); Render(); } };
        PreviewMouseLeftButtonDown += (_, e) => { if (drag) { CaptureMouse(); e.Handled = true; } else if (current is Mode.Ambient or Mode.Preview) { e.Handled = true; Reveal(); } };
        PreviewMouseLeftButtonUp += (_, _) =>
        {
            if (!drag)
                return;
            ReleaseMouseCapture();
            drag = false;
            var p = Forms.Cursor.Position;
            var d = Forms.Screen.FromPoint(p);
            var b = d.WorkingArea;
            O.Display = d.DeviceName;
            O.Anchor = Safe.Snap((p.X - b.Left) / (double)b.Width, (p.Y - b.Top) / (double)b.Height);
            Save();
            Render(true);
        };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { Collapse(); e.Handled = true; } };
        timer.Tick += (_, _) => { timer.Stop(); Render(); };
        pulse.Tick += (_, _) => Check();
        pulse.Start();
        SystemEvents.UserPreferenceChanged += StyleChanged;
        SystemEvents.SessionSwitch += Session;
        SystemEvents.DisplaySettingsChanged += Display;
        SystemEvents.PowerModeChanged += Power;
        DpiChanged += (_, _) => Dispatcher.InvokeAsync(Place);
        SizeChanged += (_, _) => { glass.CornerRadius = new(Math.Min(23, Height / 2)); Place(); };
        Closing += (_, e) => { if (!shutdown) { e.Cancel = true; Collapse(); } };
        Apply();
        Check();
        Render(true);
        var cred = demo ? null : Configuration.Load(s);
        if (demo)
            Connect(new Demo());
        else if (cred != null)
            StartTd(cred);
        else if (!vm.Blocked && !O.Ghost)
            Settings();
        if (demo)
            Dispatcher.InvokeAsync(async () => { await Task.Delay(500); if (args.Contains("--preview")) ((Demo)feed!).Ping(); if (args.Contains("--expanded")) { vm.Pinned = true; Render(true); } if (args.Contains("--qa")) await Inspect(); });
    }
    void Session(object sender, SessionSwitchEventArgs e) => Dispatcher.InvokeAsync(() => { if (e.Reason == SessionSwitchReason.SessionLock) { locked = true; safeWindow?.Close(); StopMedia(); settings?.Hide(); vm.Close(); } else if (e.Reason == SessionSwitchReason.SessionUnlock) { locked = false; settings?.Close(); } Check(); });
    void Display(object? sender, EventArgs e) => Dispatcher.InvokeAsync(() => { Apply(); Place(); });
    void Power(object sender, PowerModeChangedEventArgs e) => Dispatcher.InvokeAsync(() => { Apply(); if (e.Mode == PowerModes.Resume) Reconnect(); });
    void Quit()
    {
        shutdown = true;
        StopMedia();
        pulse.Stop();
        timer.Stop();
        hover.Stop();
        leave.Stop();
        SystemEvents.UserPreferenceChanged -= StyleChanged;
        SystemEvents.SessionSwitch -= Session;
        SystemEvents.DisplaySettingsChanged -= Display;
        SystemEvents.PowerModeChanged -= Power;
        tray.Visible = false;
        tray.Dispose();
        feed?.Dispose();
        Application.Current.Shutdown();
    }
    void Reconnect()
    {
        if (feed == null)
            Settings();
        else
            feed.Auth("Reconnect", "");
    }
    void StartTd(Credentials c)
    {
        try
        {
            Connect(new Td(c, Path.Combine(store.Root, "tddata"), O));
        }
        catch (Exception) { feed = null; stage = "Setup"; status = "TDLib недоступна · проверьте Visual C++ x64"; Render(true); }
    }
    void Connect(IFeed f)
    {
        feed = f;
        stage = "Connecting";
        status = "Соединение…";
        void UI(Action a) => Dispatcher.InvokeAsync(() => { if (!shutdown && feed == f) a(); });
        if (f is Td td)
            td.LoginLink += link => UI(() => { stage = "QR"; loginLink = link; status = L("Подтверждение входа", "Confirm sign-in"); if (settings?.IsVisible == true && page == 6) Account(); });
        f.Media += (chat, mid, value, audio) => UI(() => Media(chat, mid, value, audio));
        f.Changed += (n, ping) => UI(() => Update(n, ping));
        f.Sent += (id, retry, ok, msg) => UI(() => Delivery(id, retry, ok, msg));
        f.Status += (state, msg) => UI(() =>
        {
            status = msg;
            if (state != "")
                stage = state;
            if (state != "" && state != "QR")
                loginLink = null;
            if (state is "Phone" or "Code" or "Password" or "Unsupported")
                ShowLogin();
            if (state == "Logout")
            {
                logoutPending = true;
                ClearAccount();
            }
            if (state == "Closed" && logoutPending)
            {
                store.Drop("account");
                logoutPending = false;
            }
            if (state == "Closed")
            {
                feed = null;
                stage = "Setup";
                Collapse();
                chats.Clear();
            }
            if (settings != null && settings.IsVisible && page == 6)
                Account();
            if (!vm.Editing)
                Render(true);
            else if (result != null)
                result.Text = status;
        });
        f.Start();
    }
    void ClearAccount()
    {
        activity = new();
        store.Drop("activity");
        safeWindow?.Close();
        StopMedia();
        vm.Close();
        vm.Last = null;
        vm.Drafts.Clear();
        chats.Clear();
        pending.Clear();
        vault.Items.Clear();
        store.Drop("vault");
        O.Private.Clear();
        O.Important.Clear();
        Save();
        Collapse();
    }
    void Update(Note n, bool ping)
    {
        if (n.Id == 0)
        {
            chats.Remove(n.Chat);
            if (vm.Last?.Chat == n.Chat)
            {
                vm.Last = null;
                vm.Until = 0;
            }
        }
        else
            chats[n.Chat] = n;
        if (vm.Last?.Chat == n.Chat)
            vm.Last = n;
        if (ping && O.Stats)
            CountActivity(false);
        if (ping && vm.Arrive(n, now, current == Mode.Ambient ? Speed : 0, demo || Platform.Allowed() && (!O.Fullscreen || !Platform.Full(screen, hwnd))))
        {
            After(timer, (int)(vm.Until - now));
        }
        if (vm.Editing && selected?.Chat == n.Chat && (n.Id == 0 || n.Mask(O) || selected.Id == n.Id && selected.Body != n.Body))
        {
            Collapse();
            return;
        }
        if (vm.Editing)
            return;
        if (current is Mode.Expanded or Mode.Pinned)
        {
            RefreshRows();
            return;
        }
        if (current != Mode.Ambient || vm.Until > now)
            Render(true);
    }
    static void After(DispatcherTimer t, int ms)
    {
        t.Stop();
        t.Interval = TimeSpan.FromMilliseconds(Math.Max(1, ms));
        t.Start();
    }
    void Save()
    {
        if (!demo)
            store.Save("options", O);
    }
    void FocusMode(bool yes)
    {
        int flags = Platform.GetWindowLong(hwnd, -20) | 128;
        Platform.SetWindowLong(hwnd, -20, yes ? flags & ~0x08000000 : flags | 0x08000000);
        var foreground = Platform.GetForegroundWindow();
        if (yes)
        {
            if (foreground != hwnd)
                previous = foreground;
            Show();
            Activate();
        }
        else if (foreground == hwnd && previous != 0)
        {
            Platform.SetForegroundWindow(previous);
            previous = 0;
        }
    }
    void Reveal()
    {
        pause = false;
        Check();
        if (vm.Blocked)
            return;
        vm.Reveal();
        Save();
        Render(true);
        FocusMode(true);
        MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }
    void Collapse()
    {
        StopMedia();
        drag = false;
        vm.Close();
        selected = null;
        FocusMode(false);
        Render(true);
    }
    void Check()
    {
        bool block = pause || locked || O.Fullscreen && Platform.Full(screen, hwnd);
        if (block != vm.Blocked)
        {
            if (block)
                StopMedia();
            vm.Block(block);
            Render(true);
        }
        if (!block && !O.Privacy && vault.Items.FirstOrDefault(x => x.Due <= DateTime.UtcNow) is Saved due && !O.Dnd && !O.Ghost && O.Visibility > 0 && Platform.Allowed() && current == Mode.Ambient)
        {
            vault.Items.Remove(due);
            vault.Add(due with
            {
                Due = null
            });
            store.Save("vault", vault);
            vm.Arrive(new(0, 1, "Напоминание", due.Value, 1), now, Speed, true);
            After(timer, Speed + O.Duration);
            Render(true);
        }
    }
    void Apply()
    {
        dark = O.Theme == "Dark" || O.Theme == "System" && Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;
        solid = SystemParameters.HighContrast || Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 1) is 0 || Forms.SystemInformation.PowerStatus.PowerLineStatus == Forms.PowerLineStatus.Offline;
        if (SystemParameters.HighContrast)
            dark = SystemColors.WindowColor.R < 128;
        Platform.SetWindowDisplayAffinity(hwnd, O.Capture ? 17u : 0);
        Platform.Blur(hwnd, !solid && O.Blur, dark);
        ThemeMenu();
        if (!demo)
        {
            Platform.UnregisterHotKey(hwnd, 1);
            Platform.UnregisterHotKey(hwnd, 2);
            if (!Platform.RegisterHotKey(hwnd, 1, 0x4003, O.Key[0]) || !Platform.RegisterHotKey(hwnd, 2, 0x4003, O.PrivateKey[0]))
                status = "Сочетание занято · выберите другое";
        }
    }
    IntPtr Hook(IntPtr h, int m, IntPtr w, IntPtr l, ref bool handled)
    {
        if (m == 0x312)
        {
            handled = true;
            if (w == 1)
                Reveal();
            else
            {
                O.Privacy = !O.Privacy;
                safeWindow?.Close();
                settings?.Close();
                Save();
                Collapse();
            }
        }
        return 0;
    }
    void Place()
    {
        var b = screen.WorkingArea;
        var scale = VisualTreeHelper.GetDpi(this);
        int dx = Math.Max(0, b.Width - (int)Math.Ceiling(Width * scale.DpiScaleX)), dy = Math.Max(0, b.Height - (int)Math.Ceiling(Height * scale.DpiScaleY));
        Platform.SetWindowPos(hwnd, -1, b.Left + dx * (O.Anchor % 3) / 2, b.Top + (O.Anchor >= 3 ? dy : 0), 0, 0, 0x11);
    }
    int Speed => !SystemParameters.ClientAreaAnimation || solid ? 0 : 230 * O.Motion / 100;
    void Animate(DependencyObject target, DependencyProperty prop, double end, int duration)
    {
        var start = (double)target.GetValue(prop);
        var a = (System.Windows.Media.Animation.IAnimatable)target;
        a.BeginAnimation(prop, null);
        target.SetValue(prop, end);
        if (duration > 0 && Math.Abs(start - end) > .001)
            a.BeginAnimation(prop, new DoubleAnimation(start, end, TimeSpan.FromMilliseconds(duration)) { EasingFunction = new Spring { EasingMode = EasingMode.EaseIn }, FillBehavior = FillBehavior.Stop });
    }
    void Render(bool force = false)
    {
        var state = vm.State(now);
        if (current == state && !force)
            return;
        var old = current;
        current = state;
        if (state is Mode.Suppressed or Mode.Hidden)
        {
            BeginAnimation(WidthProperty, null);
            BeginAnimation(HeightProperty, null);
            BeginAnimation(OpacityProperty, null);
            Hide();
            return;
        }
        bool idle = state == Mode.Ambient, preview = state == Mode.Preview;
        if (idle || preview)
            FocusMode(false);
        var b = screen.WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(this);
        double width = idle ? O.Width : Math.Min(O.Panel, b.Width / dpi.DpiScaleX);
        double height = idle ? 3 : preview ? 78 : Math.Min(vm.Editing ? 344 : Math.Min(490, 184 + Math.Max(2, chats.Count) * 64), b.Height / dpi.DpiScaleY);
        int speed = old == state || !IsVisible ? 0 : Speed;
        glass.CornerRadius = new(idle ? 1.5 : 23);
        glass.BorderThickness = new(idle ? 0 : 1);
        glass.BorderBrush = Rim(speed > 0);
        glass.Background = idle ? Gradient("#5DEAD8", "#A48AF9") : Lens(true);
        glass.Padding = new(idle ? 0 : 16, idle ? 0 : 12, idle ? 0 : 16, idle ? 0 : 12);
        if (idle)
            glass.Child = null;
        else if (preview && vm.Last != null)
            glass.Child = Row(vm.Last);
        else if (!(vm.Editing && old == Mode.Suppressed && glass.Child != null))
            glass.Child = vm.Editing ? Editor() : PanelView();
        Animate(this, WidthProperty, width, speed);
        Animate(this, HeightProperty, height, speed);
        Animate(this, OpacityProperty, idle ? O.Visibility / 100d : 1, speed);
        if (speed > 0 && glass.Child is FrameworkElement child)
        {
            child.Opacity = 0;
            Animate(child, OpacityProperty, 1, speed);
        }
        if (!IsVisible)
            Show();
        Place();
    }
}
