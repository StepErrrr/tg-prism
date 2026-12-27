using System.Security.Cryptography;
using System.Windows.Automation;
using System.Text.Json;
using System.Net.Http;
namespace Prism;

public partial class Shell
{
    readonly StackPanel account = new();
    Window Dialog(string title, UIElement content) => new() { Title = "TG Prism   /   " + title, Width = 480, Height = Math.Min(700, SystemParameters.WorkArea.Height), MinWidth = 405, Background = B(dark ? "#151F31" : "#F3F7FF"), Foreground = ink, FontFamily = FontFamily, FontSize = 14, WindowStartupLocation = WindowStartupLocation.CenterScreen, Content = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new(20) } };
    void Settings()
    {
        if (locked)
            return;
        if (settings != null)
        {
            settings.Activate();
            return;
        }
        if (account.Parent is Panel old)
            old.Children.Remove(account);
        var pane = Stack(T("◭  TG Prism", 25, mint, true), T("Неофициальный клиент на базе Telegram API", 13, dim), account);
        void Add(UIElement item) => pane.Children.Add(item);
        void Label(string s)
        {
            var label = T(s, 17, mint, true);
            label.Margin = new(0, 14, 0, 6);
            Add(label);
        }
        void Pick(string name, string[] items, int index, Action<int> change)
        {
            var select = new ComboBox { ItemsSource = items, SelectedIndex = Math.Max(0, index), Width = 183, Margin = new(3), Padding = new(5) };
            AutomationProperties.SetName(select, name);
            select.SelectionChanged += (_, _) => { change(select.SelectedIndex); Commit(); };
            Add(Split(T(name), select, T("")));
        }
        void Range(string name, int value, int min, int max, int step, Action<int> change)
        {
            var slider = new Slider { Minimum = min, Maximum = max, TickFrequency = step, IsSnapToTickEnabled = true, Value = value, Width = 164, Margin = new(4) };
            AutomationProperties.SetName(slider, name);
            var read = T(value.ToString(), 13, mint);
            read.Width = 46;
            slider.ValueChanged += (_, _) => { read.Text = ((int)slider.Value).ToString(); change((int)slider.Value); O.Normalize(); Save(); Render(true); };
            Add(Split(T(name), Line(read, slider), T("")));
        }
        void Flag(string name, bool value, Action<bool> change) => Add(Toggle(name, value, v => { change(v); Commit(); }));
        Account();
        Label("Островок");
        string[] themes = ["System", "Light", "Dark"];
        Pick("Оформление", themes, Array.IndexOf(themes, O.Theme), i => { O.Theme = themes[i]; Dispatcher.InvokeAsync(() => { settings?.Close(); Settings(); }); });
        var displays = Forms.Screen.AllScreens.Select(x => x.DeviceName).ToArray();
        Pick("Монитор", displays, Array.IndexOf(displays, screen.DeviceName), i => O.Display = displays[i]);
        Pick("Привязка", ["↖  Слева", "↑  Центр", "↗  Справа", "↙  Слева", "↓  Центр", "↘  Справа"], O.Anchor, i => O.Anchor = i);
        Add(Btn("Перетащить к краю", () => { settings?.Close(); Reveal(); vm.Pinned = true; drag = true; status = "Перетащите панель и отпустите"; Render(true); }));
        Range("Видимость, %", O.Visibility, 0, 100, 1, x => O.Visibility = x);
        Range("Полоска, DIP", O.Width, 48, 64, 1, x => O.Width = x);
        Range("Панель, DIP", O.Panel, 350, 560, 2, x => O.Panel = x);
        Range("Показ, мс", O.Duration, 500, 30000, 100, x => O.Duration = x);
        Range("Наведение, мс", O.Hover, 50, 2000, 10, x => O.Hover = x);
        Range("Анимация, %", O.Motion, 0, 150, 10, x => O.Motion = x);
        Flag("Ghost Mode · скрыть островок", O.Ghost, v => O.Ghost = v);
        Flag("Скрывать поверх полноэкранных приложений", O.Fullscreen, v => O.Fullscreen = v);
        Flag("Не беспокоить", O.Dnd, v => O.Dnd = v);
        Flag("Уведомления только для ★", O.ImportantOnly, v => O.ImportantOnly = v);
        Flag("Скрыть имена и сообщения", O.Privacy, v => O.Privacy = v);
        Flag("Исключать окно из захвата (без гарантии)", O.Capture, v => O.Capture = v);
        Flag("TG Wrapped · считать события без текста", O.Stats, v => { O.Stats = v; if (!v) { activity = new(); store.Drop("activity"); } });
        Flag("Загружать аватары", O.Avatars, v => O.Avatars = v);
        if (!demo)
            Flag("Запускать при входе", O.Startup, v => { Platform.StartAtLogin(v); O.Startup = v; });
        Label("Ctrl + Alt");
        var keys = "ABCDEFGHIJKLMNOPQRSTUVWXYZ".Select(c => c.ToString()).ToArray();
        Pick("Открыть", keys, Array.IndexOf(keys, O.Key), i => O.Key = keys[i]);
        Pick("Приватность", keys, Array.IndexOf(keys, O.PrivateKey), i => O.PrivateKey = keys[i]);
        Label("Хранилище");
        Range("Медиа, МБ", O.Cache, 8, 512, 8, x => O.Cache = x);
        Add(Line(Btn("Очистить кэш", () => feed?.Trim(0)), Btn("Сбросить настройки", () => { if (!demo) Platform.StartAtLogin(false); vm.O = new(); Commit(); settings?.Close(); Settings(); })));
        Add(Btn("Проверить обновления на GitHub", async () => await Updates()));
        Add(T("0.1.0   ·   x64   ·   локальные данные защищены DPAPI¹", 12, dim));
        Add(T("¹ Настройки и ключи. Кэш медиа не шифруется.", 12, dim));
        settings = Dialog("Настройки", pane);
        settings.Closed += (_, _) => settings = null;
        settings.Show();
        Platform.SetWindowDisplayAffinity(new WindowInteropHelper(settings).Handle, O.Capture ? 17u : 0);
        settings.Activate();
    }
    void Commit()
    {
        if (O.Privacy)
        {
            safeWindow?.Close();
            Collapse();
        }
        Save();
        Apply();
        Check();
        Render(true);
    }
    void Account()
    {
        account.Children.Clear();
        account.Children.Add(T("\n" + status, 13, mint));
        if (demo)
        {
            account.Children.Add(Btn("ДЕМО · уведомление", () => { settings?.Close(); Collapse(); ((Demo)feed!).Ping(); }));
            return;
        }
        if (stage == "Setup")
        {
            var id = Field("API ID");
            var hash = new PasswordBox { Padding = new(5), Margin = new(2), MaxLength = 32 };
            AutomationProperties.SetName(hash, "API hash");
            account.Children.Add(Stack(T("Ваши данные с my.telegram.org · API ID"), id, T("API hash"), hash, Btn("Подключить", () =>
            {
                if (!int.TryParse(id.Text, out int num) || num <= 0 || hash.Password.Length != 32 || !hash.Password.All(Uri.IsHexDigit))
                {
                    MessageBox.Show("Проверьте API ID и API hash");
                    return;
                }
                var prev = store.Get<Credentials?>("account", null);
                var c = new Credentials(num, hash.Password, prev?.Key ?? Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
                hash.Clear();
                store.Save("account", c);
                StartTd(c);
                Account();
            }, null, true)));
            return;
        }
        if (stage is "Phone" or "Connecting" or "Unsupported")
            account.Children.Add(Btn("Исправить API ID / hash", () => { var old = feed; feed = null; old?.Dispose(); stage = "Setup"; status = "Введите данные приложения"; Account(); }));
        if (stage is "Phone" or "Code" or "Password")
        {
            var secret = new PasswordBox { Padding = new(6) };
            AutomationProperties.SetName(secret, stage);
            var phone = Field("Телефон");
            void Next()
            {
                var v = stage == "Phone" ? phone.Text : secret.Password;
                if (v.Length > 0)
                    feed?.Auth(stage, v);
                secret.Clear();
                phone.Clear();
            }
            var row = Stack(T(stage switch
            {
                "Phone" => "Телефон",
                "Code" => "Код",
                _ => "Пароль 2FA"
            }), stage == "Phone" ? phone : secret, Btn("Продолжить", Next, null, true));
            row.KeyDown += (_, e) => { if (e.Key == Key.Enter) Next(); };
            account.Children.Add(row);
        }
        account.Children.Add(Line(Btn("Переподключиться", Reconnect), Btn("Выйти из аккаунта", () => { if (MessageBox.Show("Завершить сеанс и удалить локальный сейф?", "TG Prism", MessageBoxButton.YesNo) == MessageBoxResult.Yes) feed?.Auth("Logout", ""); })));
    }
    Window? safeWindow;
    void VaultView()
    {
        if (O.Privacy || locked)
            return;
        if (safeWindow != null)
        {
            safeWindow.Activate();
            return;
        }
        var list = Stack();
        var info = T("", 13, mint);
        void ShowItems()
        {
            list.Children.Clear();
            info.Text = status;
            foreach (var x in vault.Items)
            {
                var t = T((x.Due?.ToLocalTime().ToShortTimeString() ?? "") + "  " + x.Value);
                list.Children.Add(Split(Btn("×", () => { vault.Items.Remove(x); store.Save("vault", vault); ShowItems(); }, "Удалить"), Btn("Копия", () => { try { Clipboard.SetText(x.Value); } catch { info.Text = "Буфер занят"; } }), t));
            }
        }
        var pane = Stack(T("Личный сейф", 22, mint, true), T("Текст, ссылки и пути к файлам · до 100 записей", 13, dim), Line(Btn("Из буфера", () => { try { Keep(Clipboard.GetText()); ShowItems(); } catch { info.Text = "Буфер занят"; } }), Btn("Файл · SHA-256", async () =>
        {
            var file = new OpenFileDialog();
            if (file.ShowDialog() != true)
                return;
            try
            {
                var path = file.FileName;
                if (path.StartsWith(@"\\") || new DriveInfo(Path.GetPathRoot(path)!).DriveType != DriveType.Fixed || File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                    throw new IOException();
                using var stream = File.OpenRead(path);
                if (stream.Length > 536870912)
                    throw new IOException();
                var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream));
                if (safeWindow != null)
                {
                    Keep(path, null, hash);
                    ShowItems();
                }
            }
            catch { info.Text = "Нужен локальный файл до 512 МБ"; }
        })), info, list);
        ShowItems();
        safeWindow = Dialog("Сейф", pane);
        safeWindow.Closed += (_, _) => safeWindow = null;
        safeWindow.Show();
        Platform.SetWindowDisplayAffinity(new WindowInteropHelper(safeWindow).Handle, O.Capture ? 17u : 0);
    }
    async Task Updates()
    {
        try
        {
            using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 1048576 };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TGPrism/0.1.0");
            using var doc = JsonDocument.Parse(await client.GetStringAsync("https://api.github.com/repos/StepErrrr/tg-prism/releases"));
            foreach (var r in doc.RootElement.EnumerateArray())
            {
                if (r.GetProperty("prerelease").GetBoolean() || r.GetProperty("draft").GetBoolean() || !Version.TryParse(r.GetProperty("tag_name").GetString()?.TrimStart('v'), out var version) || version <= new Version(0, 1, 0))
                    continue;
                foreach (var a in r.GetProperty("assets").EnumerateArray())
                {
                    string? digest = a.GetProperty("digest").GetString();
                    if (a.GetProperty("name").GetString() != $"TGPrism-{version}-x64-Setup.exe" || digest?.StartsWith("sha256:") != true)
                        continue;
                    if (MessageBox.Show($"Доступна версия {version}. Проверить скачанный вручную установщик по SHA-256?", "GitHub · TG Prism", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                        return;
                    var file = new OpenFileDialog { Filter = "Setup|*.exe" };
                    if (file.ShowDialog() != true)
                        return;
                    using var stream = File.OpenRead(file.FileName);
                    MessageBox.Show(digest[7..].Equals(Convert.ToHexString(await SHA256.HashDataAsync(stream)), StringComparison.OrdinalIgnoreCase) ? "Хеш совпадает. Это не проверка подписи." : "Хеш не совпадает. Не запускайте файл.");
                    return;
                }
            }
            MessageBox.Show("Новых стабильных установщиков с SHA-256 нет.");
        }
        catch { MessageBox.Show("Проверка недоступна. Проверьте сеть и релизы GitHub."); }
    }
}



