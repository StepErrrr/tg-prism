using System.Windows.Automation;
using System.Windows.Media.Imaging;
using System.Globalization;
using System.Security.Cryptography;
namespace Prism;

public partial class Shell
{
    static SolidColorBrush B(string c) => new((Color)ColorConverter.ConvertFromString(c));
    static LinearGradientBrush Gradient(string a, string b) => new(B(a).Color, B(b).Color, 28);
    Brush ink => B(dark ? "#F4F8FF" : "#192445");
    Brush dim => B(dark ? "#BECDDD" : "#495970");
    Brush mint => B(dark ? "#80EEDF" : "#006B69");
    Brush wash => B(dark ? "#18FFFFFF" : "#100B215A");
    TextBlock T(string s, double size = 14, Brush? color = null, bool bold = false) => new() { Text = s, FontSize = size, Foreground = color ?? ink, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    static StackPanel Stack(params UIElement[] items)
    {
        var p = new StackPanel();
        foreach (var item in items)
            p.Children.Add(item);
        return p;
    }
    static StackPanel Line(params UIElement[] items)
    {
        var p = Stack(items);
        p.Orientation = Orientation.Horizontal;
        return p;
    }
    static DockPanel Split(UIElement left, UIElement right, UIElement center)
    {
        var p = new DockPanel();
        DockPanel.SetDock(left, Dock.Left);
        DockPanel.SetDock(right, Dock.Right);
        p.Children.Add(left);
        p.Children.Add(right);
        p.Children.Add(center);
        return p;
    }
    static Border Box(UIElement child, Brush background, int radius = 12, int pad = 6) => new() { Child = child, CornerRadius = new(radius), Background = background, Padding = new(pad) };
    Button Btn(string label, Action click, string? help = null, bool accent = false)
    {
        label = Local(label);
        if (help != null)
            help = Local(help);
        var btn = new Button { Content = T(label, 13, accent ? mint : ink, true), ToolTip = help ?? label, Background = accent ? B("#2832C6BE") : wash, BorderThickness = new(0), Padding = new(9, 5, 9, 5), Margin = new(2), Cursor = Cursors.Hand };
        var shape = new FrameworkElementFactory(typeof(Border));
        shape.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
        shape.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        shape.SetValue(Border.PaddingProperty, new TemplateBindingExtension(PaddingProperty));
        shape.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        btn.Template = new ControlTemplate(typeof(Button)) { VisualTree = shape };
        Brush? normal = null;
        btn.MouseEnter += (_, _) => { normal = btn.Background; btn.Background = B("#3973A7DC"); if (Speed > 0) { btn.Opacity = .78; Animate(btn, OpacityProperty, 1, 125); } };
        btn.MouseLeave += (_, _) => { if (normal != null) btn.Background = normal; };
        AutomationProperties.SetName(btn, help ?? label);
        btn.Click += (_, _) => click();
        return btn;
    }
    TextBox Field(string name, string value = "")
    {
        name = Local(name);
        var t = new TextBox { Template = (ControlTemplate)templates["Entry"], Text = value, ToolTip = name, Background = wash, Foreground = ink, CaretBrush = mint, BorderThickness = new(0), Padding = new(8, 6, 8, 6), Margin = new(2), FontSize = 14, MaxLength = 4096 };
        AutomationProperties.SetName(t, name);
        return t;
    }
    CheckBox Toggle(string name, bool value, Action<bool> change)
    {
        var c = new CheckBox { Template = (ControlTemplate)templates["Switch"], Content = Local(name), Foreground = ink, IsChecked = value, Margin = new(2, 6, 2, 6) };
        c.Click += (_, _) => change(c.IsChecked == true);
        return c;
    }
    UIElement Row(Note n)
    {
        var initial = T(n.Title(O).Length == 0 ? "•" : StringInfo.GetNextTextElement(n.Title(O)), 18, Brushes.White, true);
        initial.HorizontalAlignment = HorizontalAlignment.Center;
        var av = Box(initial, (n.Chat % 3) switch
        {
            1 => Gradient("#018C9D", "#4258B7"),
            2 => Gradient("#9C61CD", "#5441A6"),
            _ => Gradient("#DA805F", "#B43962")
        }, 22, 0);
        av.Width = av.Height = 42;
        av.VerticalAlignment = VerticalAlignment.Center;
        av.Margin = new(0, 0, 12, 0);
        if (!n.Mask(O) && O.Avatars && n.Avatar != null)
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.DecodePixelWidth = 96;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new(n.Avatar);
                bmp.EndInit();
                av.Background = new ImageBrush(bmp);
                av.Child = null;
            }
            catch { }
        var title = T((O.Important.Contains(n.Chat) ? "★  " : "") + n.Title(O), 15, ink, true);
        var subtitle = T(n.Text(O).Replace('\n', ' '), 13, dim);
        subtitle.Margin = new(0, 3, 0, 0);
        var text = Stack(title, subtitle);
        text.VerticalAlignment = VerticalAlignment.Center;
        var badge = Box(T(n.Count > 99 ? "99+" : n.Count.ToString(), 12, mint, true), B("#233AC9BC"), 12, 5);
        badge.Padding = new(8, 3, 8, 3);
        badge.VerticalAlignment = VerticalAlignment.Center;
        badge.Margin = new(6, 0, 0, 0);
        if (n.Count == 0)
            badge.Visibility = Visibility.Hidden;
        return Split(av, badge, text);
    }
    TextBox? search;
    readonly StackPanel rows = new();
    string query = "";
    UIElement PanelView()
    {
        var heading = Line(T("◭  Prism", 19, mint, true), T(demo ? L("   ДЕМО", "   DEMO") : "   " + chats.Values.Sum(n => n.Count) + L(" новых", " unread"), 12, dim));
        var bar = Split(heading, Line(Btn(vm.Pinned ? "●" : "○", () => { vm.Pinned = !vm.Pinned; Render(true); }, "Закрепить", vm.Pinned), Btn("⚙", Settings, "Настройки"), Btn("×", Collapse, "Свернуть")), T(""));
        search = Field("Поиск по последним сообщениям", query);
        search.MinWidth = 115;
        search.GotKeyboardFocus += (_, _) => vm.Pinned = true;
        search.PreviewMouseDown += (_, _) => FocusMode(true);
        search.TextChanged += (_, _) => { query = search.Text; RefreshRows(); };
        var find = Split(T(Local("Поиск  "), 13, dim), Btn(starred ? "★" : "☆", () => { starred = !starred; Render(true); }, "Только важные", starred), search);
        find.Margin = new(0, 10, 0, 7);
        if (rows.Parent is ScrollViewer old)
            old.Content = null;
        var scroll = new ScrollViewer { Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        RefreshRows();
        var foot = Split(T(Local(status), 12, dim), Line(Btn("Сводка", Summary), Btn("Сейф", VaultView)), T(""));
        var p = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top);
        DockPanel.SetDock(find, Dock.Top);
        DockPanel.SetDock(foot, Dock.Bottom);
        p.Children.Add(bar);
        p.Children.Add(find);
        p.Children.Add(foot);
        p.Children.Add(scroll);
        return p;
    }
    void RefreshRows()
    {
        rows.Children.Clear();
        foreach (var n in chats.Values.Where(n => (!starred || O.Important.Contains(n.Chat)) && (n.Title(O) + " " + n.Text(O)).Contains(query, StringComparison.CurrentCultureIgnoreCase)).OrderByDescending(n => O.Important.Contains(n.Chat)).ThenByDescending(n => n.Count > 0).ThenByDescending(n => n.Date).ThenBy(n => n.Chat))
        {
            var btn = Btn("", () => Edit(n), "Открыть · " + n.Title(O));
            btn.Content = Row(n);
            btn.Padding = new(10, 9, 10, 9);
            btn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            rows.Children.Add(btn);
        }
        if (rows.Children.Count == 0)
        {
            rows.Children.Add(T(stage == "Ready" ? L("Здесь пока пусто", "No messages yet") : L("TG Prism · неофициальный клиент Telegram", "TG Prism · unofficial Telegram client"), 14, dim));
            if (stage != "Ready")
                rows.Children.Add(Btn("Подключить Telegram", Settings));
        }
    }
    Note? selected;
    readonly Dictionary<long, (string Text, long Retry)> pending = new();
    TextBox? input; TextBlock? result; Button? send;
    bool quote = true;
    long typed;
    void Edit(Note n)
    {
        if (!chats.TryGetValue(n.Chat, out n!))
            return;
        selected = n;
        vm.Editing = true;
        vm.Open = true;
        FocusMode(true);
        Render(true);
        input?.Focus();
    }
    void Back()
    {
        StopMedia();
        vm.Editing = false;
        selected = null;
        input = null;
        Render(true);
    }
    UIElement Editor()
    {
        var n = selected!;
        long id = n.Chat;
        bool mask = n.Mask(O);
        input = null;
        result = null;
        send = null;
        var head = Split(Btn("‹", Back, "Назад"), Line(Btn(O.Important.Contains(id) ? "★" : "☆", () => { if (!O.Important.Add(id)) O.Important.Remove(id); Save(); Render(true); }, "Важный чат"), Btn(O.Private.Contains(id) ? "Показать" : "Скрыть", () => { if (!O.Private.Add(id)) O.Private.Remove(id); Save(); Render(true); }, "Скрывать чат")), T(n.Title(O), 16, ink, true));
        var body = T(n.Text(O), 15);
        body.TextWrapping = TextWrapping.Wrap;
        body.TextTrimming = TextTrimming.None;
        messageBody = body;
        var msg = new ScrollViewer { Content = body, Height = 58, Margin = new(4, 9, 4, 4), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var tools = Line(Btn("Telegram", () => feed?.Open(n)), Btn("Прочитано", () => feed?.Read(n)), Btn("+15 мин", () => Keep(n.Body, DateTime.UtcNow.AddMinutes(15)), "Напомнить через 15 минут"), Btn("＋", () => Keep(n.Body), "Сохранить текст"));
        if (!n.Saveable)
        {
            tools.Children.RemoveAt(3);
            tools.Children.RemoveAt(2);
        }
        if (mask)
            return Stack(head, msg, T(L("Отключите скрытие для ответа", "Unmask this chat to reply"), 13, dim));
        var field = input = Field("Ответ", vm.Drafts.GetValueOrDefault(id, ""));
        field.TextWrapping = TextWrapping.Wrap;
        field.Height = 62;
        field.AcceptsReturn = true;
        field.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        field.TextChanged += (_, _) => { vm.Drafts[id] = field.Text; if (now - typed > 5000 && field.Text.Length > 0) { typed = now; feed?.Typing(n); } };
        field.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None) { e.Handled = true; Submit(); } };
        result = T(Local(status), 12, dim);
        send = Btn("Отправить ↑", Submit, null, true);
        if (pending.TryGetValue(id, out var p))
        {
            field.IsReadOnly = true;
            send.IsEnabled = p.Retry != 0;
            send.Content = T(p.Retry == 0 ? L("В очереди", "Queued") : L("Повторить", "Retry"), 13, mint);
        }
        return Stack(head, msg, T(Local(Safe.Shield(n.Body)), 12, mint), tools, Line(Btn("RU", () => Translate(n, "ru"), "Перевод через Telegram"), Btn("EN", () => Translate(n, "en"), "Перевод через Telegram"), Btn("Микрофон", () => Record(n), L("Записать голосовое сообщение", "Record voice message")), n.Voice != 0 ? Btn("▶", () => feed?.Listen(n), L("Скачать и слушать", "Download and play")) : T("")), field, Split(Toggle("Цитата", quote, x => quote = x), send, Btn("☺", () => { field.Focus(); field.SelectedText = "🙂"; field.CaretIndex = field.Text.Length; }, "Вставить эмодзи")), result);
    }
    void Submit()
    {
        if (selected is not Note n || input == null || feed == null || stage != "Ready" || string.IsNullOrWhiteSpace(input.Text))
            return;
        if (pending.TryGetValue(n.Chat, out var p) && p.Retry == 0)
            return;
        pending[n.Chat] = (input.Text, 0);
        input.IsReadOnly = true;
        send!.IsEnabled = false;
        result!.Text = L("Отправка…", "Sending…");
        feed.Send(n, input.Text, quote, p.Retry);
    }
    void Delivery(long id, long retry, bool ok, string msg)
    {
        if (!pending.Remove(id, out var p))
            return;
        if (ok && O.Stats)
            CountActivity(true);
        if (p.Text == VoiceMarker)
        {
            RemoveAudio(id);
        }
        else if (ok)
            vm.Drafts.Remove(id);
        else if (retry != 0)
            pending[id] = (p.Text, retry);
        status = msg;
        if (selected?.Chat == id && vm.Editing)
        {
            Render(true);
            input?.Focus();
        }
    }
    void Keep(string value, DateTime? due = null, string? hash = null)
    {
        if (value.Length == 0 || value.Length > 4096 || O.Privacy)
            return;
        status = vault.Add(new(value, hash ?? Vault.Hash(value), due)) ? due == null ? L("Сохранено", "Saved") : L("Напоминание создано", "Reminder set") : L("Уже сохранено", "Already saved");
        store.Save("vault", vault);
        if (result != null)
            result.Text = status;
    }
    sealed class ActivityData
    {
        public int Year { get; set; } = DateTime.Today.Year;
        public int Incoming
        {
            get; set;
        }
        public int Outgoing
        {
            get; set;
        }
        public HashSet<int> Days { get; set; } = [];
    }
    ActivityData activity = new();
    void CountActivity(bool sent)
    {
        if (activity.Year != DateTime.Today.Year)
            activity = new();
        if (sent)
            activity.Outgoing++;
        else
            activity.Incoming++;
        activity.Days.Add(DateTime.Today.DayOfYear);
        store.Save("activity", activity);
    }
    void Summary()
    {
        var unread = chats.Values.Where(x => x.Count > 0).ToArray();
        MessageBox.Show(this, string.Join("\n", unread.OrderByDescending(x => x.Count).Take(12).Select(n => n.Title(O) + "  ·  " + n.Count)) + L("\n\nЧатов с непрочитанными · ", "\n\nUnread chats · ") + unread.Length + L("\nСообщений · ", "\nMessages · ") + unread.Sum(n => n.Count) + (O.Stats ? L($"\n\nTG Wrapped · {activity.Year}\nДней активности · {activity.Days.Count}\nУведомлений · {activity.Incoming}\nОтправлено из Prism · {activity.Outgoing}", $"\n\nTG Wrapped · {activity.Year}\nDays active · {activity.Days.Count}\nNotifications · {activity.Incoming}\nSent from Prism · {activity.Outgoing}") : ""), L("TG Prism · локальная сводка", "TG Prism · local summary"));
    }
}
