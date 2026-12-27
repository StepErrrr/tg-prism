using System.Windows.Automation;
using System.Windows.Media.Effects;
namespace Prism;

public partial class Shell
{
    int page = -1;
    Border? center;
    Border? sample;
    Grid? stageView;
    bool sampleOpen = true;
    DispatcherTimer sampleTimeout = new();
    readonly string[] symbols = ["\uE80F", "\uE790", "\uE9D9", "\uEA8F", "\uE945", "\uE72E", "\uE77B", "\uE895"];
    string[] Pages => O.Language == "en" ? ["General", "Appearance", "Ambient Island", "Notifications", "Intelligence", "Privacy", "Telegram account", "Updates"] : ["Основные", "Оформление", "Островок", "Уведомления", "Интеллект", "Приватность", "Аккаунт Telegram", "Обновления"];
    void Settings()
    {
        if (locked)
            return;
        if (settings != null)
        {
            settings.Activate();
            return;
        }
        if (page < 0)
            page = stage is "Ready" or "Connecting" ? 0 : 6;
        var bounds = SystemParameters.WorkArea;
        settings = new Window { Title = "TG Prism", Width = Math.Min(824, bounds.Width), Height = Math.Min(630, bounds.Height), WindowStartupLocation = WindowStartupLocation.CenterScreen, ResizeMode = ResizeMode.NoResize, FontFamily = FontFamily, FontSize = 14 };
        Chrome(settings);
        settings.Closed += (_, _) => { Save(); sampleTimeout.Stop(); settings = null; sample = null; stageView = null; center = null; account.Children.Clear(); };
        BuildCenter();
        settings.Show();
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
        UpdateSample();
        if (settings != null && center != null)
        {
            settings.Background = Backdrop(settings) ? Brushes.Transparent : B(dark ? "#151E31" : "#E8F0FB");
            center.Background = Lens();
        }
    }
    void BuildCenter()
    {
        if (settings == null)
            return;
        sampleTimeout.Stop();
        sample = null;
        stageView = null;
        if (account.Parent is Panel old)
            old.Children.Remove(account);
        var rail = Stack();
        rail.Width = 195;
        rail.Margin = new(12, 21, 12, 12);
        var brand = Line(Logo(), T("  TG Prism", 19, ink, true));
        brand.Margin = new(10, 0, 0, 24);
        brand.MouseLeftButtonDown += (_, _) => settings?.DragMove();
        rail.Children.Add(brand);
        for (int i = 0; i < 8; i++)
        {
            int k = i;
            bool active = k == page;
            var btn = Btn("", () => { page = k; BuildCenter(); }, Pages[i], active);
            var icon = Glyph(symbols[i], 16, active ? mint : dim);
            icon.Width = 31;
            btn.Content = Line(icon, T(Pages[i], 14, active ? mint : ink, active));
            btn.Padding = new(13, 11, 8, 11);
            btn.Margin = new(0, 2, 0, 2);
            btn.Background = active ? B(dark ? "#3039D8D1" : "#2D009483") : Brushes.Transparent;
            rail.Children.Add(btn);
        }
        var version = T(demo ? L("ДЕМО    /    0.2.0", "DEMO    /    0.2.0") : "TG PRISM    /    0.2.0", 11, dim, true);
        version.Margin = new(26, 12, 0, 19);
        var sidebar = new DockPanel();
        DockPanel.SetDock(version, Dock.Bottom);
        sidebar.Children.Add(version);
        sidebar.Children.Add(new ScrollViewer { Content = rail, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Width = 219 });
        var nav = Box(sidebar, B(dark ? "#30091321" : "#54FFFFFF"), 0, 0);
        var close = Btn("×", () => settings?.Close(), L("Закрыть", "Close"));
        close.Content = Glyph("\uE8BB", 13, ink);
        close.Padding = new(10);
        var title = Split(T(Pages[page], 22, ink, true), close, T(""));
        title.Background = Brushes.Transparent;
        title.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) settings?.DragMove(); };
        title.Margin = new(26, 17, 19, 14);
        var pane = Stack();
        pane.Margin = new(26, 0, 26, 20);
        var content = new DockPanel();
        DockPanel.SetDock(title, Dock.Top);
        content.Children.Add(title);
        content.Children.Add(new ScrollViewer { Content = pane, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        var root = new DockPanel();
        DockPanel.SetDock(nav, Dock.Left);
        root.Children.Add(nav);
        root.Children.Add(content);
        center = Box(root, Lens(), 8, 0);
        center.BorderBrush = Rim(false);
        center.BorderThickness = new(1);
        settings.Content = center;
        void Add(UIElement e) => pane.Children.Add(e);
        void Card(params UIElement[] controls)
        {
            var block = Box(Stack(controls), wash, 16, 14);
            block.Margin = new(0, 0, 0, 12);
            block.BorderBrush = B(dark ? "#1DDBFBFF" : "#A8FFFFFF");
            block.BorderThickness = new(1);
            Add(block);
        }
        FrameworkElement Flag(string label, bool value, Action<bool> apply)
        {
            var toggle = Toggle(label, value, x => { apply(x); Commit(); });
            toggle.Margin = new(2, 8, 2, 8);
            return toggle;
        }
        FrameworkElement Setting(string label, UIElement right)
        {
            var row = Split(T(label, 14, ink), right, T(""));
            row.Margin = new(2, 5, 2, 5);
            return row;
        }
        FrameworkElement Pick(string label, string[] choices, int index, Action<int> change)
        {
            var group = Line();
            for (int i = 0; i < choices.Length; i++)
            {
                int j = i;
                var button = Btn(choices[i], () => { change(j); Commit(); BuildCenter(); }, null, i == index);
                group.Children.Add(button);
            }
            return Setting(label, group);
        }
        FrameworkElement Range(string name, int value, int min, int max, int step, Action<int> set, string unit = "")
        {
            var read = T(value + unit, 13, mint, true);
            read.Width = 78;
            read.TextAlignment = TextAlignment.Right;
            var slider = new Slider { Minimum = min, Maximum = max, TickFrequency = step, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true, Value = value, Width = 178, Foreground = mint, Template = (ControlTemplate)templates["Range"] };
            AutomationProperties.SetName(slider, name);
            slider.ValueChanged += (_, _) => { int v = (int)slider.Value; set(v); read.Text = v + unit; O.Normalize(); UpdateSample(); if (center != null) center.Background = Lens(); if (!vm.Editing) Render(true); };
            slider.PreviewMouseLeftButtonUp += (_, _) => Save();
            slider.LostKeyboardFocus += (_, _) => Save();
            slider.KeyUp += (_, _) => Save();
            return Setting(name, Line(slider, read));
        }
        FrameworkElement KeyChoice(string name, string selected, Action<string> set)
        {
            var key = Field(name, selected);
            key.Width = 42;
            key.IsReadOnly = true;
            key.HorizontalContentAlignment = HorizontalAlignment.Center;
            key.PreviewKeyDown += (_, e) => { if (e.Key is >= Key.A and <= Key.Z) { e.Handled = true; var v = e.Key.ToString(); if (v != O.Key && v != O.PrivateKey) { key.Text = v; set(v); Commit(); } } };
            return Setting(name, Line(T("Ctrl  +  Alt  +   ", 13, dim), key));
        }
        if (page <= 3)
            Add(PreviewStage());
        switch (page)
        {
            case 0:
                Card(Pick(L("Язык", "Language"), ["Русский", "English"], O.Language == "ru" ? 0 : 1, i => O.Language = i == 0 ? "ru" : "en"),
                KeyChoice(L("Открыть панель", "Open panel"), O.Key, k => O.Key = k), KeyChoice(L("Скрыть содержимое", "Mask content"), O.PrivateKey, k => O.PrivateKey = k));
                if (!demo)
                    Card(Flag(L("Запускать при входе в Windows", "Start with Windows"), O.Startup, v => { Platform.StartAtLogin(v); O.Startup = v; }));
                Add(Btn(L("Сбросить настройки", "Restore defaults"), () => { if (!demo) Platform.StartAtLogin(false); vm.O = new(); Commit(); BuildCenter(); }));
                break;
            case 1:
                Card(Pick(L("Тема", "Theme"), [L("Система", "System"), L("Светлая", "Light"), L("Тёмная", "Dark")], Array.IndexOf(new[] { "System", "Light", "Dark" }, O.Theme), i => O.Theme = new[] { "System", "Light", "Dark" }[i]),
                Flag(L("Размытие фона Windows", "Windows backdrop blur"), O.Blur, x => O.Blur = x),
                Range(L("Плотность стекла", "Glass tint"), O.Tint, 50, 100, 1, x => O.Tint = x, "%"),
                Range(L("Анимация", "Motion"), O.Motion, 0, 150, 10, x => O.Motion = x, "%"),
                Range(L("Видимость в покое", "Idle opacity"), O.Visibility, 0, 100, 1, x => O.Visibility = x, "%"));
                Add(Paragraph(L("Ноль отключает анимацию. При экономии энергии используется сплошной фон.", "Set motion to zero to disable it. On battery power the surface becomes solid.")));
                break;
            case 2:
                var screens = Forms.Screen.AllScreens;
                Card(Pick(L("Экран", "Display"), screens.Select((_, i) => (i + 1).ToString()).ToArray(), Array.FindIndex(screens, s => s.DeviceName == screen.DeviceName), i => O.Display = screens[i].DeviceName),
                Pick(L("Положение", "Position"), ["↖", "↑", "↗", "↙", "↓", "↘"], O.Anchor, i => O.Anchor = i),
                Range(L("Полоска", "Indicator"), O.Width, 48, 64, 1, x => O.Width = x, " DIP"),
                Range(L("Панель", "Panel width"), O.Panel, 350, 560, 2, x => O.Panel = x, " DIP"),
                Range(L("Наведение", "Hover delay"), O.Hover, 50, 2000, 10, x => O.Hover = x, L(" мс", " ms")));
                Card(Flag("Ghost Mode", O.Ghost, v => O.Ghost = v), Flag(L("Скрывать в полноэкранном режиме", "Hide in fullscreen"), O.Fullscreen, v => O.Fullscreen = v),
                Btn(L("Перетащить к краю экрана", "Drag to a screen edge"), () => { settings?.Close(); Reveal(); vm.Pinned = true; drag = true; status = L("Перетащите панель", "Drag the panel"); Render(true); }));
                break;
            case 3:
                Card(Range(L("Длительность", "Preview duration"), O.Duration, 500, 30000, 100, x => O.Duration = x, L(" мс", " ms")),
                Flag(L("Не беспокоить", "Do not disturb"), O.Dnd, x => O.Dnd = x),
                Flag(L("Только важные чаты", "Only starred chats"), O.ImportantOnly, x => O.ImportantOnly = x),
                Flag(L("Загружать аватары", "Load avatars"), O.Avatars, x => O.Avatars = x));
                break;
            case 4:
                Card(T(L("Локальная сводка", "Local overview"), 16, mint, true), Paragraph(L("Поиск по недавним сообщениям и счётчики непрочитанных доступны без модели.", "Recent message search and unread counts work without a model.")), Btn(L("Открыть сводку", "Show summary"), Summary));
                Card(Flag(L("TG Wrapped · считать события без текста", "TG Wrapped · count events without text"), O.Stats, v => { O.Stats = v; if (!v) { activity = new(); store.Drop("activity"); } }));
                Card(T(L("ИИ отключён", "AI disabled"), 15, ink, true), Paragraph(L("Условия Telegram ограничивают обработку данных. Генерация ответов, расшифровка и ИИ-сводки недоступны. Перевод запрашивается у Telegram только с подтверждением.", "Telegram restricts AI use. Generated replies, transcription and AI summaries are unavailable. Translation uses Telegram only after confirmation.")));
                break;
            case 5:
                Card(Flag(L("Скрыть отправителей и сообщения", "Mask names and text"), O.Privacy, x => O.Privacy = x), Flag(L("Исключать окна из захвата", "Exclude windows from capture"), O.Capture, x => O.Capture = x),
                Paragraph(L("Не все программы захвата поддерживают защиту.", "Some screen sharing tools ignore capture exclusion.")));
                Card(Range(L("Кэш медиа", "Media budget"), O.Cache, 8, 512, 8, x => O.Cache = x, L(" МБ", " MB")),
                Btn(L("Очистить кэш", "Clear media cache"), () => feed?.Trim(0)),
                Paragraph(L("Ключи и настройки защищены Windows DPAPI. Медиа могут храниться открыто.", "Windows DPAPI protects keys and settings. Media files can remain unencrypted.")));
                break;
            case 6:
                Account();
                Card(account);
                break;
            case 7:
                Card(T("TG Prism   0.2.0   /   x64", 17, mint, true), Paragraph(L("Проверка обращается к GitHub. Загрузка и запуск требуют вашего подтверждения.", "Checks contact GitHub. Download and setup require your approval.")), Btn(L("Проверить обновления", "Check for updates"), async () => await Updates(), null, true), Btn(L("Скопировать адрес релизов", "Copy releases URL"), () => { try { Clipboard.SetText("https://github.com/StepErrrr/tg-prism/releases"); } catch { MessageBox.Show(L("Буфер занят", "Clipboard busy")); } }));
                break;
        }
        Slide(pane);
    }
    FrameworkElement PreviewStage()
    {
        stageView = new Grid { Height = 144, ClipToBounds = true };
        var bg = Box(stageView, Gradient(dark ? "#203557" : "#A5DDE9", dark ? "#765EA7" : "#A09CE2"), 17, 0);
        bg.Margin = new(0, 0, 0, 16);
        stageView.SizeChanged += (_, _) => { if (stageView != null) stageView.Clip = new RectangleGeometry(new Rect(0, 0, stageView.ActualWidth, 144), 16, 16); };
        var landscape = new Canvas { Width = 560, Height = 144 };
        void Shape(string d, string from, string to) => landscape.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse(d), Fill = Gradient(from, to) });
        Shape("M0,82 C90,24 100,110 182,82 S315,120 365,69 S472,42 560,7 L560,144 0,144Z", "#567ABE", "#A38CCC");
        Shape("M0,50 C104,52 120,116 232,102 S398,82 450,87 S525,38 560,39 L560,144 0,144Z", "#244772", "#5961B5");
        Shape("M0,89 C122,61 164,172 334,109 S450,142 560,85 L560,144 0,144Z", "#0F2B51", "#324B80");
        stageView.Children.Add(new Viewbox { Child = landscape, Stretch = Stretch.Fill });
        sample = Box(T(""), Lens(), 18, 10);
        sample.BorderThickness = new(1);
        sample.Effect = new DropShadowEffect { BlurRadius = 15, ShadowDepth = 4, Opacity = .28 };
        stageView.Children.Add(sample);
        var play = Btn("", () => { sampleTimeout.Stop(); sampleOpen = !sampleOpen; UpdateSample(); if (sampleOpen) After(sampleTimeout, O.Duration + Speed); }, L("Переключить предпросмотр", "Toggle preview"));
        play.Content = Line(Glyph("\uE768", 12, Brushes.White), T(L("  Предпросмотр", "  Preview"), 12, Brushes.White, true));
        play.Background = B("#630F2046");
        play.VerticalAlignment = VerticalAlignment.Center;
        play.HorizontalAlignment = HorizontalAlignment.Left;
        play.Margin = new(12, 0, 0, 0);
        stageView.Children.Add(play);
        sampleTimeout.Tick -= EndSample;
        sampleTimeout.Tick += EndSample;
        UpdateSample();
        return bg;
    }
    void EndSample(object? _, EventArgs e)
    {
        sampleTimeout.Stop();
        sampleOpen = false;
        UpdateSample();
    }
    void UpdateSample()
    {
        if (sample == null)
            return;
        sample.HorizontalAlignment = new[] { HorizontalAlignment.Left, HorizontalAlignment.Center, HorizontalAlignment.Right }[O.Anchor % 3];
        sample.VerticalAlignment = O.Anchor < 3 ? VerticalAlignment.Top : VerticalAlignment.Bottom;
        sample.Margin = new(7, 6, 7, 6);
        sample.BorderBrush = Rim(false);
        sample.Background = sampleOpen ? Lens(true) : Gradient("#62FAE8", "#C59BFF");
        sample.Padding = sampleOpen ? new Thickness(11, 5, 11, 5) : new Thickness(0);
        sample.CornerRadius = new(sampleOpen ? 16 : 2);
        sample.Opacity = sampleOpen ? 1 : O.Visibility / 100d;
        sample.Child = sampleOpen ? Row(new Note(0, 0, "TG Prism", L("Ваше уведомление", "Your notification"), 2)) : null;
        if (double.IsNaN(sample.Width))
        {
            sample.Width = O.Width;
            sample.Height = 3;
        }
        Animate(sample, WidthProperty, sampleOpen ? O.Panel * .69 : O.Width, Speed);
        Animate(sample, HeightProperty, sampleOpen ? 60 : 3, Speed);
    }
}
