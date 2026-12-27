global using System.IO;
global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using System.Windows.Input;
global using System.Windows.Interop;
global using System.Windows.Threading;
global using Forms = System.Windows.Forms;
global using Microsoft.Win32;
using System.Runtime.InteropServices;
namespace Prism;

public static class Platform
{
    [DllImport("user32")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32")] public static extern int SetWindowLong(IntPtr h, int i, int value);
    [DllImport("user32")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);
    [DllImport("user32")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint key);
    [DllImport("user32")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint mode);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32")] public static extern IntPtr WindowFromPoint(System.Drawing.Point p);
    [DllImport("user32")] static extern IntPtr GetShellWindow();
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h, out System.Drawing.Rectangle r);
    [DllImport("shell32")] static extern int SHQueryUserNotificationState(out int state);
    [DllImport("user32")] static extern bool SetWindowCompositionAttribute(IntPtr h, ref Data data);
    [StructLayout(LayoutKind.Sequential)]
    struct Data
    {
        public int Attr; public IntPtr Ptr; public int Size;
    }
    public static void Blur(IntPtr h, bool enabled, bool dark)
    {
        var policy = new int[] { enabled ? 3 : 0, 0, dark ? 0x22332211 : 0x22ffffff, 0 };
        var handle = GCHandle.Alloc(policy, GCHandleType.Pinned);
        try
        {
            var data = new Data { Attr = 19, Ptr = handle.AddrOfPinnedObject(), Size = 16 };
            SetWindowCompositionAttribute(h, ref data);
        }
        catch (EntryPointNotFoundException) { }
        finally { handle.Free(); }
    }
    public static bool Full(Forms.Screen display, IntPtr own)
    {
        return Covers(display, own, GetForegroundWindow());
    }
    public static bool Covers(Forms.Screen display, IntPtr own, IntPtr h)
    {
        var b = display.Bounds;
        return h != 0 && h != own && h != GetShellWindow() && GetWindowRect(h, out var r) && r.X <= b.Left && r.Y <= b.Top && r.Width >= b.Right && r.Height >= b.Bottom;
    }
    public static bool Allowed()
    {
        if (SHQueryUserNotificationState(out int state) != 0 || state != 5)
            return false;
        try
        {
            if (Windows.UI.Shell.FocusSessionManager.GetDefault().IsFocusActive)
                return false;
        }
        catch { }
        try
        {
            return Windows.UI.Notifications.ToastNotificationManager.CreateToastNotifier("TGPrism").Setting == Windows.UI.Notifications.NotificationSetting.Enabled;
        }
        catch { return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled", 1) is not 0; }
    }
    public static void StartAtLogin(bool on)
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if (on)
            key.SetValue("TGPrism", "\"" + Environment.ProcessPath + "\"");
        else
            key.DeleteValue("TGPrism", false);
    }
}
public class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        bool demo = args.Contains("--demo");
        using var mutex = new Mutex(true, @"Local\TGPrism" + (demo ? "Demo" : ""), out bool first);
        if (!first)
        {
            Forms.MessageBox.Show("TG Prism · Ctrl + Alt + P  /  значок в трее");
            return;
        }
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        try
        {
            using var store = new Store(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), demo ? "TGPrism.Demo" : "TGPrism"));
            var window = new Shell(store, demo, args);
            app.Run();
        }
        catch (Exception e)
        {
            if (demo && args.Contains("--qa"))
            {
                File.AppendAllText("qa.txt", e.ToString());
                Environment.ExitCode = 1;
                return;
            }
            Forms.MessageBox.Show("TG Prism · " + e.GetType().Name + " · проверьте доступ к локальным данным и компоненты Windows.");
        }
    }
}
