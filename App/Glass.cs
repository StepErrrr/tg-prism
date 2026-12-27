using System.Runtime.InteropServices;
using System.Windows.Shell;
using System.Windows.Automation;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
namespace Prism;

public partial class Shell
{
    readonly ResourceDictionary templates = new() { Source = new Uri("/TGPrism;component/Glass.xaml", UriKind.Relative) };
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    [DllImport("dwmapi")] static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins margins);
    [StructLayout(LayoutKind.Sequential)]
    struct Margins
    {
        public int Left, Right, Top, Bottom;
    }
    bool Backdrop(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == 0)
            return false;
        int Attr(int attr, int value) => DwmSetWindowAttribute(handle, attr, ref value, 4);
        Attr(20, dark ? 1 : 0);
        Attr(33, 2);
        var margins = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        DwmExtendFrameIntoClientArea(handle, ref margins);
        var result = Attr(38, solid || !O.Blur ? 1 : 3);
        Platform.SetWindowDisplayAffinity(handle, O.Capture ? 17u : 0);
        return result == 0 && !solid && O.Blur;
    }
    void Chrome(Window window)
    {
        window.WindowStyle = WindowStyle.None;
        window.Background = Brushes.Transparent;
        WindowChrome.SetWindowChrome(window, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new(0), GlassFrameThickness = new(-1), UseAeroCaptionButtons = false });
        window.SourceInitialized += (_, _) =>
        {
            var source = HwndSource.FromHwnd(new WindowInteropHelper(window).Handle);
            source.CompositionTarget.BackgroundColor = Colors.Transparent;
            if (!Backdrop(window))
                window.Background = B(dark ? "#151E31" : "#E8F0FB");
        };
        window.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) window.Close(); };
    }
    LinearGradientBrush Lens(bool dense = false)
    {
        var c = SystemParameters.WindowGlassColor;
        Color Mix(string hex, double amount, double opacity)
        {
            var b = B(hex).Color;
            byte Blend(byte a, byte x) => (byte)(a * (1 - amount) + x * amount);
            return Color.FromArgb((byte)(solid ? 255 : Math.Min(255, (O.Tint + (dense ? 7 : 0)) * 2.55 * opacity)), Blend(b.R, c.R), Blend(b.G, c.G), Blend(b.B, c.B));
        }
        var g = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, .8) };
        g.GradientStops.Add(new(Mix(dark ? "#293F51" : "#E6FAFF", .11, 1), 0));
        g.GradientStops.Add(new(Mix(dark ? "#182335" : "#F3F8FF", .025, 1.05), .42));
        g.GradientStops.Add(new(Mix(dark ? "#171E32" : "#F4F2FF", .04, 1.09), .78));
        g.GradientStops.Add(new(Mix(dark ? "#2D294A" : "#E8E6FA", .075, 1), 1));
        return g;
    }
    Brush Rim(bool animate)
    {
        var b = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, .85) };
        var flash = new GradientStop(B("#DFFFFFFF").Color, .22);
        b.GradientStops.Add(new(B("#589DF4FD").Color, 0));
        b.GradientStops.Add(flash);
        b.GradientStops.Add(new(B("#2985BBD6").Color, .55));
        b.GradientStops.Add(new(B("#93969DE2").Color, 1));
        if (animate && Speed > 0)
            flash.BeginAnimation(GradientStop.OffsetProperty, new DoubleAnimation(0, .42, TimeSpan.FromMilliseconds(Speed * 2)) { AutoReverse = true, FillBehavior = FillBehavior.Stop });
        return b;
    }
    void StyleChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        if (e.Category is Microsoft.Win32.UserPreferenceCategory.Color or Microsoft.Win32.UserPreferenceCategory.General or Microsoft.Win32.UserPreferenceCategory.VisualStyle)
            Dispatcher.InvokeAsync(() => { if (!shutdown) { Apply(); Render(true); if (settings != null) BuildCenter(); } });
    }
    void Slide(FrameworkElement element)
    {
        if (Speed == 0)
            return;
        var t = new TranslateTransform(0, 7);
        element.RenderTransform = t;
        Animate(t, TranslateTransform.YProperty, 0, Speed);
        element.Opacity = 0;
        Animate(element, OpacityProperty, 1, Speed);
    }
    TextBlock Glyph(string s, double size, Brush color)
    {
        var t = T(s, size, color);
        t.FontFamily = new("Segoe Fluent Icons");
        return t;
    }
    TextBlock Paragraph(string text)
    {
        var t = T(text, 14, dim);
        t.TextWrapping = TextWrapping.Wrap;
        t.LineHeight = 21;
        t.Margin = new(0, 5, 0, 14);
        return t;
    }
    string L(string ru, string en) => O.Language == "en" ? en : ru;
    string Local(string text) => O.Language != "en" ? text : text switch
    {
        "ДЕМО" => "DEMO",
        "Подключено" => "Connected",
        "Соединение…" => "Connecting…",
        "Настройка подключения" => "Set up Telegram",
        "Ожидание сети…" => "Waiting for network…",
        "Отправлено" => "Sent",
        "ДЕМО · локально" => "DEMO · local",
        "Настройки" => "Settings",
        "Сводка" => "Summary",
        "Сейф" => "Vault",
        "Открыть" => "Open",
        "Выход" => "Quit",
        "Пауза / продолжить" => "Pause / resume",
        "Переподключиться" => "Reconnect",
        "Тест уведомления" => "Test notification",
        "Поиск  " => "Search  ",
        "Поиск по последним сообщениям" => "Search recent messages",
        "Важный чат" => "Important chat",
        "Показать" => "Show",
        "Скрыть" => "Hide",
        "Скрывать чат" => "Hide chat",
        "Прочитано" => "Read",
        "+15 мин" => "+15 min",
        "Микрофон" => "Record",
        "Отправить ↑" => "Send ↑",
        "Ответ" => "Reply",
        "Цитата" => "Quote",
        "Закрепить" => "Pin",
        "Свернуть" => "Collapse",
        "Только важные" => "Starred only",
        "Подключить Telegram" => "Connect Telegram",
        "Назад" => "Back",
        "Сохранить текст" => "Save text",
        "Вставить эмодзи" => "Insert emoji",
        "Напомнить через 15 минут" => "Remind in 15 minutes",
        "Перевод через Telegram" => "Translate via Telegram",
        "Телефон с кодом страны" => "International phone number",
        "Пароль двухэтапной проверки" => "Two-step password",
        "Код Telegram" => "Telegram code",
        "Удалить" => "Delete",
        "Копия" => "Copy",
        "Из буфера" => "From clipboard",
        "Файл · SHA-256" => "File · SHA-256",
        "Прослушать" => "Listen",
        "Стоп" => "Stop",
        "Начать запись" => "Start recording",
        "Отправить" => "Send",
        "Голосовое сообщение" => "Voice message",
        "Ссылка недоступна" => "Link unavailable",
        "Сеанс закрыт" => "Signed out",
        "Выход…" => "Signing out…",
        "⚠ TG Shield · проверьте адрес и отправителя" => "⚠ TG Shield · check the link and sender",
        "TG Shield · ссылка не проверена" => "TG Shield · unverified link",
        _ => text
    };
}
