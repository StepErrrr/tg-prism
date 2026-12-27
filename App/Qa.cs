using System.Windows.Media.Imaging;
using System.Diagnostics;
namespace Prism;

public partial class Shell
{
    async Task Inspect()
    {
        string path = Environment.CurrentDirectory;
        void Log(string s) => File.AppendAllText(Path.Combine(path, "qa.txt"), s + "\n");
        void Snap(string file)
        {
            var img = new RenderTargetBitmap((int)ActualWidth * 2, (int)ActualHeight * 2, 192, 192, PixelFormats.Pbgra32);
            img.Render(glass); var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(img));
            using var stream = File.Create(Path.Combine(path, file + ".png")); encoder.Save(stream);
        }
        await Task.Delay(350);
        var initial = Platform.GetForegroundWindow(); Log($"idle {Width}x{Height} {Opacity} {current}");
        ((Demo)feed!).Ping(); await Task.Delay(450); Log($"preview {current} focus preserved {initial == Platform.GetForegroundWindow()}"); Snap("preview");
        await Task.Delay(1450); Log($"1900 {current}"); await Task.Delay(600); Log($"2500 {current}");
        vm.Pinned = true; Render(); await Task.Delay(400); Snap("expanded"); Edit(Demo.Samples[0]); await Task.Delay(400); input!.Text = "Да, до встречи!"; await Task.Delay(150); Snap("reply"); Submit(); await Task.Delay(400); Log($"reply {pending.Count} {vm.Drafts.Count} {status}"); Collapse();
        await Task.Delay(450); O.Theme = "Light"; Apply(); vm.Pinned = true; Render(); await Task.Delay(400); Snap("light"); Collapse();
        await Task.Delay(600); var p = Process.GetCurrentProcess(); var cpu = p.TotalProcessorTime; await Task.Delay(10000); p.Refresh(); Log($"CPU {(p.TotalProcessorTime - cpu).TotalSeconds * 10 / Environment.ProcessorCount:F3}% WS {p.WorkingSet64 / 1048576} MiB {current}"); Quit();
    }
}

