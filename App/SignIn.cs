using System.Security.Cryptography;
using System.Text.Json;
using System.Windows.Media.Imaging;
using System.Windows.Automation;
using QRCoder;
namespace Prism;

static class Configuration
{
    record Registration(string Id, string Hash);
    public static Credentials? Load(Store store)
    {
        if (store.Get<Credentials?>("account", null) is { } saved)
            return saved;
        var id = Environment.GetEnvironmentVariable("TELEGRAM_API_ID");
        var hash = Environment.GetEnvironmentVariable("TELEGRAM_API_HASH");
        if (string.IsNullOrEmpty(id))
        {
            using var config = typeof(Configuration).Assembly.GetManifestResourceStream("Prism.Developer");
            if (config != null && JsonSerializer.Deserialize<Registration>(config) is { } app)
            {
                id = app.Id;
                hash = app.Hash;
            }
        }
        if (!int.TryParse(id, out int number) || number <= 0 || hash?.Length != 32 || !hash.All(Uri.IsHexDigit))
            return null;
        var result = new Credentials(number, hash, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        store.Save("account", result);
        return result;
    }
}
public partial class Shell
{
    string? loginLink;
    bool usePhone;
    void ShowLogin()
    {
        if (locked || vm.Blocked || O.Ghost)
            return;
        if (settings == null)
        {
            page = 6;
            Settings();
        }
        else if (page == 6)
            Account();
    }
    static Image LoginImage(string link)
    {
        using var qr = QRCodeGenerator.GenerateQrCode(link, QRCodeGenerator.ECCLevel.M);
        using var encoder = new PngByteQRCode(qr);
        using var stream = new MemoryStream(encoder.GetGraphic(8));
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        var image = new Image { Source = bitmap, Width = 208, Height = 208, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 8, 0, 12) };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        AutomationProperties.SetName(image, "Telegram QR");
        return image;
    }
    async void RestartLogin()
    {
        var old = feed;
        feed = null;
        loginLink = null;
        stage = "Connecting";
        status = L("Соединение…", "Connecting…");
        Account();
        await Task.Run(() => old?.Dispose());
        if (shutdown)
            return;
        if (Configuration.Load(store) is { } c)
            StartTd(c);
        else
            stage = "Setup";
        Account();
    }
    void Account()
    {
        account.Children.Clear();
        void Add(UIElement e) => account.Children.Add(e);
        Add(Paragraph(L("Неофициальное приложение на базе Telegram API", "Independent client using the Telegram API")));
        if (demo)
        {
            Add(Btn(L("ДЕМО · уведомление", "DEMO · notification"), () => { settings?.Close(); Collapse(); ((Demo)feed!).Ping(); }));
            return;
        }
        if (stage == "Setup")
        {
            Add(T(L("Вход недоступен", "Sign-in unavailable"), 18, ink, true));
            Add(Paragraph(feed == null && status.StartsWith("TDLib") ? status : L("Для этой сборки разработчик ещё не настроил подключение к Telegram. Используйте настроенную сборку или обратитесь к автору.", "Telegram has not been configured by the developer of this build. Use a configured build or contact the publisher.")));
            Add(Btn(L("Повторить подключение", "Try again"), RestartLogin));
            return;
        }
        if (stage == "QR" && loginLink != null)
        {
            Add(LoginImage(loginLink));
            Add(Paragraph(L("Telegram на телефоне  →  Настройки  →  Устройства  →  Подключить устройство. Код обновляется автоматически.", "On your phone open Telegram → Settings → Devices → Link Desktop Device. This code refreshes automatically.")));
            Add(Btn(L("Войти по телефону", "Use phone number"), () => { usePhone = true; RestartLogin(); }));
            return;
        }
        if (stage == "Phone" && !usePhone)
        {
            Add(T(L("Войти в Telegram", "Connect Telegram"), 19, ink, true));
            Add(Paragraph(L("Подтвердите вход в приложении на телефоне.", "Confirm the sign-in from your mobile app.")));
            var button = Btn(L("Показать QR-код", "Show QR code"), () => { }, null, true);
            button.Click += (_, _) => { button.IsEnabled = false; feed?.Auth("QR", ""); };
            Add(button);
            Add(Btn(L("Войти по телефону", "Use phone number"), () => { usePhone = true; Account(); }));
            if (status.Contains("TDLib"))
                Add(Paragraph(status));
            return;
        }
        Add(Paragraph(Local(status)));
        if (stage is "Phone" or "Code" or "Password")
        {
            var secret = new PasswordBox { Background = wash, Foreground = ink, CaretBrush = mint, BorderThickness = new(0), Padding = new(10) };
            AutomationProperties.SetName(secret, stage);
            var phone = Field(L("Номер телефона", "Phone number"), "+");
            string label = stage switch
            {
                "Phone" => L("Телефон с кодом страны", "International phone number"),
                "Code" => L("Код подтверждения", "Verification code"),
                _ => L("Пароль 2FA", "Two-step password")
            };
            Add(T(label, 14, ink, true));
            var next = Btn(L("Продолжить", "Continue"), () => { }, null, true);
            void SubmitCode()
            {
                if (!next.IsEnabled)
                    return;
                var value = stage == "Phone" ? phone.Text.Trim() : secret.Password;
                if (value.Length == 0)
                    return;
                next.IsEnabled = false;
                feed?.Auth(stage, value);
                secret.Clear();
                phone.Clear();
            }
            var form = Stack(stage == "Phone" ? phone : secret, next);
            next.Click += (_, _) => SubmitCode();
            form.KeyDown += (_, e) => { if (e.Key == Key.Enter) SubmitCode(); };
            Add(form);
            Add(Btn(L("Войти по QR-коду", "Use a QR code"), () => { usePhone = false; feed?.Auth("QR", ""); }));
            return;
        }
        if (stage == "Ready")
        {
            Add(Btn(L("Переподключиться", "Reconnect"), Reconnect));
            Add(Btn(L("Выйти из аккаунта", "Sign out"), () => { if (MessageBox.Show(L("Завершить сеанс и удалить локальный сейф?", "Sign out and clear your local vault?"), "TG Prism", MessageBoxButton.YesNo) == MessageBoxResult.Yes) feed?.Auth("Logout", ""); }));
        }
        else if (stage == "Unsupported")
            Add(Btn(L("Начать заново", "Start over"), RestartLogin));
    }
}
