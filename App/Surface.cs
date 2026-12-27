using System.Windows.Media.Animation;
namespace Prism;

public partial class Shell
{
    Window Dialog(string title, UIElement content)
    {
        var window = new Window { Title = "TG Prism   /   " + Local(title), Width = Math.Min(500, SystemParameters.WorkArea.Width), Height = Math.Min(630, SystemParameters.WorkArea.Height), FontSize = 14, FontFamily = FontFamily, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen };
        Chrome(window);
        var bar = Split(T(Local(title), 16, mint, true), Btn("×", window.Close, L("Закрыть", "Close")), T(""));
        bar.Background = Brushes.Transparent;
        bar.MouseLeftButtonDown += (_, _) => window.DragMove();
        var root = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top);
        root.Children.Add(bar);
        root.Children.Add(new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new(0, 10, 0, 0) });
        var box = Box(root, Lens(true), 9, 18);
        box.BorderBrush = Rim(true);
        box.BorderThickness = new(1);
        window.Content = box;
        return window;
    }
    UIElement Logo()
    {
        var grid = new Grid { Width = 34, Height = 34 };
        void Slice(string path, string a, string b) => grid.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse(path), Fill = Gradient(a, b) });
        Slice("M2,29 L16,3 16,21Z", "#80FFE4", "#26ACC6");
        Slice("M18,3 L32,29 18,21Z", "#92CAFF", "#9C6DFF");
        Slice("M5,30 L17,23 29,30Z", "#5CD5FF", "#7274F8");
        return grid;
    }
    sealed class Spring : EasingFunctionBase
    {
        protected override Freezable CreateInstanceCore() => new Spring();
        protected override double EaseInCore(double x)
        {
            double y = 1 - x;
            return (1 - (1 + 8 * y) * Math.Exp(-8 * y)) / (1 - 9 * Math.Exp(-8));
        }
    }
    sealed class TrayDesign(bool dark) : Forms.ToolStripProfessionalRenderer
    {
        protected override void OnRenderToolStripBackground(Forms.ToolStripRenderEventArgs e)
        {
            using var brush = new System.Drawing.SolidBrush(dark ? System.Drawing.Color.FromArgb(25, 34, 54) : System.Drawing.Color.FromArgb(242, 247, 255));
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }
        protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected)
                return;
            using var brush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(60, 55, 179, 187));
            e.Graphics.FillRectangle(brush, 3, 1, e.Item.Width - 6, e.Item.Height - 2);
        }
        protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = dark ? System.Drawing.Color.White : System.Drawing.Color.FromArgb(30, 48, 69);
            base.OnRenderItemText(e);
        }
        protected override void OnRenderToolStripBorder(Forms.ToolStripRenderEventArgs e)
        {
        }
    }
    void ThemeMenu()
    {
        var menu = tray.ContextMenuStrip!;
        menu.ShowImageMargin = false;
        menu.Renderer = new TrayDesign(dark);
        var labels = new List<string> { "Открыть", "Настройки", "Пауза / продолжить", "Переподключиться" };
        if (demo)
            labels.Add("Тест уведомления");
        labels.Add("Выход");
        for (int i = 0; i < menu.Items.Count; i++)
        {
            menu.Items[i].Text = Local(labels[i]);
            menu.Items[i].Padding = new Forms.Padding(9, 6, 9, 6);
        }
    }
}
