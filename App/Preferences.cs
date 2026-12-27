using System.Security.Cryptography;
using System.Windows.Automation;
using System.Text.Json;
using System.Net.Http;
namespace Prism;

public partial class Shell
{
    readonly StackPanel account = new();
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
                list.Children.Add(Split(Btn("×", () => { vault.Items.Remove(x); store.Save("vault", vault); ShowItems(); }, "Удалить"), Btn("Копия", () => { try { Clipboard.SetText(x.Value); } catch { info.Text = L("Буфер занят", "Clipboard busy"); } }), t));
            }
        }
        var pane = Stack(T(L("Личный сейф", "Personal vault"), 22, mint, true), T(L("Текст, ссылки и пути к файлам · до 100 записей", "Text, links and file paths · 100 entries"), 13, dim), Line(Btn("Из буфера", () => { try { Keep(Clipboard.GetText()); ShowItems(); } catch { info.Text = L("Буфер занят", "Clipboard busy"); } }), Btn("Файл · SHA-256", async () =>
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
            catch { info.Text = L("Нужен локальный файл до 512 МБ", "Select a local file up to 512 MB"); }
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
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TGPrism/0.2.0");
            using var doc = JsonDocument.Parse(await client.GetStringAsync("https://api.github.com/repos/StepErrrr/tg-prism/releases"));
            foreach (var r in doc.RootElement.EnumerateArray())
            {
                if (r.GetProperty("prerelease").GetBoolean() || r.GetProperty("draft").GetBoolean() || !Version.TryParse(r.GetProperty("tag_name").GetString()?.TrimStart('v'), out var version) || version <= new Version(0, 2, 0))
                    continue;
                foreach (var a in r.GetProperty("assets").EnumerateArray())
                {
                    string? digest = a.GetProperty("digest").GetString();
                    if (a.GetProperty("name").GetString() != $"TGPrism-{version}-x64-Setup.exe" || digest?.StartsWith("sha256:") != true)
                        continue;
                    if (MessageBox.Show(L($"Доступна версия {version}. Проверить скачанный вручную установщик по SHA-256?", $"Version {version} available. Verify the installer you downloaded?"), "GitHub · TG Prism", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                        return;
                    var file = new OpenFileDialog { Filter = "Setup|*.exe" };
                    if (file.ShowDialog() != true)
                        return;
                    using var stream = File.OpenRead(file.FileName);
                    MessageBox.Show(digest[7..].Equals(Convert.ToHexString(await SHA256.HashDataAsync(stream)), StringComparison.OrdinalIgnoreCase) ? L("Хеш совпадает. Это не проверка подписи.", "Digest matches. Publisher not verified.") : L("Хеш не совпадает. Не запускайте файл.", "Digest mismatch. Do not run this file."));
                    return;
                }
            }
            MessageBox.Show(L("Новых стабильных установщиков с SHA-256 нет.", "No newer stable installers with SHA-256."));
        }
        catch { MessageBox.Show(L("Проверка недоступна. Проверьте сеть и релизы GitHub.", "Check your connection and GitHub Releases.")); }
    }
}
