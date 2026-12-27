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
            var target = file.StartsWith("center") ? center! : glass;
            var img = new RenderTargetBitmap((int)target.ActualWidth * 2, (int)target.ActualHeight * 2, 192, 192, PixelFormats.Pbgra32);
            img.Render(target);
            if (file == "center-dark")
            {
                var pixel = new byte[4];
                img.CopyPixels(new Int32Rect(img.PixelWidth - 80, img.PixelHeight - 50, 1, 1), pixel, 4, 0);
                Log($"surface alpha {pixel[3]}/255");
            }
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(img));
            using var stream = File.Create(Path.Combine(path, file + ".png"));
            encoder.Save(stream);
        }
        await Task.Delay(350);
        Log($"displays {Forms.Screen.AllScreens.Length} dpi {VisualTreeHelper.GetDpi(this).DpiScaleX}");
        var initial = Platform.GetForegroundWindow();
        var pt = PointToScreen(new Point(Width / 2, 1));
        Log($"island hit {Platform.WindowFromPoint(new((int)pt.X, (int)pt.Y)) == hwnd} outside passes {Platform.WindowFromPoint(new((int)pt.X, (int)pt.Y + 12)) != hwnd} OS allows {Platform.Allowed()}");
        bool activated = false;
        void Observe(object? _, EventArgs e) => activated = true;
        Activated += Observe;
        Log($"idle {Width}x{Height} {Opacity} {current}");
        ((Demo)feed!).Ping();
        await Task.Delay(450);
        Log($"preview {current} focus preserved {initial == Platform.GetForegroundWindow()}");
        Snap("preview");
        Log($"Prism activation {activated} foreground {Platform.GetForegroundWindow() == hwnd}");
        Activated -= Observe;
        await Task.Delay(1450);
        Log($"1900 {current}");
        await Task.Delay(600);
        Log($"2500 {current}");
        vm.Pinned = true;
        Render();
        await Task.Delay(400);
        Snap("expanded");
        Edit(Demo.Samples[0]);
        await Task.Delay(400);
        input!.Text = "Да, до встречи!";
        await Task.Delay(150);
        Snap("reply");
        Submit();
        await Task.Delay(400);
        Log($"reply {pending.Count} {vm.Drafts.Count} {status}");
        Collapse();
        await Task.Delay(450);
        O.Theme = "Light";
        Apply();
        vm.Pinned = true;
        Render();
        await Task.Delay(400);
        Snap("light");
        Collapse();
        await Task.Delay(400);
        O.Motion = 0;
        O.Ghost = true;
        Render();
        Log($"ghost {!IsVisible}");
        Reveal();
        Log($"restore {IsVisible} {current}");
        Collapse();
        Settings();
        await Task.Delay(300);
        Log($"settings {settings?.IsVisible} DWM acrylic={Backdrop(settings!)} tier={RenderCapability.Tier >> 16}");
        Log($"QR image {LoginImage("tg://login?token=synthetic-test-only").Source.Width > 0}");
        O.Motion = 100;
        page = 1;
        O.Theme = "Dark";
        O.Language = "ru";
        Apply();
        BuildCenter();
        await Task.Delay(570);
        Snap("center-dark");
        page = 2;
        O.Language = "en";
        O.Theme = "Light";
        Apply();
        BuildCenter();
        await Task.Delay(570);
        Snap("center-light");
        foreach (var k in new[] { 3, 4, 5, 6, 7, 0 })
        {
            page = k;
            BuildCenter();
            await Task.Delay(70);
        }
        settings?.Close();
        var test = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Left = 0, Top = 0, Width = SystemParameters.PrimaryScreenWidth, Height = SystemParameters.PrimaryScreenHeight, Background = B("#14243D"), Title = "TG Prism · QA" };
        test.Show();
        var th = new WindowInteropHelper(test).Handle;
        var b = screen.Bounds;
        Platform.SetWindowPos(th, -1, b.X, b.Y, b.Width, b.Height, 0x40);
        test.Activate();
        await Task.Delay(250);
        Check();
        Log($"foreground detection {current} active={Platform.GetForegroundWindow() == th}");
        vm.Block(Platform.Covers(screen, hwnd, th));
        Render();
        Log($"coverage test {current} visible={IsVisible}");
        test.Close();
        O.Motion = 0;
        Check();
        Log($"recovery {current}");
        vm.Hovering = true;
        After(hover, O.Hover);
        await Task.Delay(O.Hover + 100);
        Log($"debounce {current}");
        vm.Hovering = false;
        After(leave, 470);
        await Task.Delay(570);
        Log($"exit {current}");
        Collapse();
        await Task.Delay(600);
        var p = Process.GetCurrentProcess();
        var cpu = p.TotalProcessorTime;
        await Task.Delay(10000);
        p.Refresh();
        Log($"CPU {(p.TotalProcessorTime - cpu).TotalSeconds * 10 / Environment.ProcessorCount:F3}% WS {p.WorkingSet64 / 1048576} MiB {current}");
        Quit();
    }
}
