using System.Text.RegularExpressions;
namespace Prism;

public enum Mode
{
    Hidden, Ambient, Preview, Expanded, Replying, Pinned, Suppressed
}
public record Options
{
    public string Language { get; set; } = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru" ? "ru" : "en";
    public int Tint { get; set; } = 77;
    public bool Blur { get; set; } = true;
    public int Visibility { get; set; } = 45;
    public int Width { get; set; } = 58;
    public int Panel { get; set; } = 398;
    public int Duration { get; set; } = 2000;
    public int Hover { get; set; } = 230;
    public int Motion { get; set; } = 100;
    public int Anchor { get; set; } = 1;
    public string Display { get; set; } = "";
    public string Theme { get; set; } = "System";
    public string Key { get; set; } = "P";
    public string PrivateKey { get; set; } = "H";
    public bool Ghost
    {
        get; set;
    }
    public bool Privacy
    {
        get; set;
    }
    public bool Dnd
    {
        get; set;
    }
    public bool ImportantOnly
    {
        get; set;
    }
    public bool Fullscreen { get; set; } = true;
    public bool Capture
    {
        get; set;
    }
    public bool Startup
    {
        get; set;
    }
    public bool Stats
    {
        get; set;
    }
    public bool Avatars
    {
        get; set;
    }
    public int Cache { get; set; } = 64;
    public HashSet<long> Important { get; set; } = [];
    public HashSet<long> Private { get; set; } = [];
    public void Normalize()
    {
        Width = Math.Clamp(Width, 48, 64);
        Panel = Math.Clamp(Panel, 350, 560);
        Tint = Math.Clamp(Tint, 50, 100);
        Visibility = Math.Clamp(Visibility, 0, 100);
        Duration = Math.Clamp(Duration, 500, 30000);
        Hover = Math.Clamp(Hover, 50, 2000);
        Motion = Math.Clamp(Motion, 0, 150);
        Cache = Math.Clamp(Cache, 8, 512);
        Anchor = Math.Clamp(Anchor, 0, 5);
    }
}
public record Note(long Chat, long Id, string Name, string Body, int Count, bool Muted = false, bool Secret = false, string? Avatar = null, long Date = 0, int Voice = 0, bool Saveable = true)
{
    public bool Mask(Options o) => Secret || o.Privacy || o.Private.Contains(Chat);
    public string Title(Options o) => Mask(o) ? o.Language == "en" ? "Private chat" : "Личный чат" : Name;
    public string Text(Options o) => Mask(o) ? o.Language == "en" ? "Content hidden" : "Содержимое скрыто" : Body;
}
public class Island(Options options)
{
    public Options O = options;
    public bool Blocked, Hovering, Pinned, Editing, Open;
    public long Until;
    public Note? Last;
    public Dictionary<long, string> Drafts = new();
    public Mode State(long now) => Blocked ? Mode.Suppressed : O.Ghost || O.Visibility == 0 ? Mode.Hidden : Editing ? Mode.Replying : Pinned ? Mode.Pinned : Open ? Mode.Expanded : now < Until ? Mode.Preview : Mode.Ambient;
    public bool Arrive(Note n, long now, int entrance, bool allowed)
    {
        if (Blocked || O.Ghost || O.Visibility == 0 || O.Dnd || n.Muted || !allowed || n.Chat != 0 && O.ImportantOnly && !O.Important.Contains(n.Chat))
            return false;
        Last = n;
        Until = now + entrance + O.Duration;
        return true;
    }
    public void Leave()
    {
        if (!Editing && !Pinned && !Hovering)
            Open = false;
    }
    public void Close()
    {
        Open = Editing = Pinned = Hovering = false;
        Until = 0;
    }
    public void Reveal()
    {
        O.Ghost = false;
        if (O.Visibility == 0)
            O.Visibility = 45;
        Open = true;
    }
    public void Block(bool value)
    {
        Blocked = value;
        if (value)
            Until = 0;
    }
}
public static partial class Safe
{
    [GeneratedRegex(@"[\u0000-\u0008\u000B-\u001F\u202A-\u202E\u2066-\u2069]")] private static partial Regex Controls();
    public static string Clean(string? s) => Controls().Replace((s ?? "")[..Math.Min(s?.Length ?? 0, 4096)], "");
    public static string Shield(string s)
    {
        foreach (var part in s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!part.Contains("://") && !part.StartsWith("www."))
                continue;
            if (!Uri.TryCreate(part, UriKind.Absolute, out var u) || u.Scheme != "https" || u.UserInfo != "" || u.HostNameType != UriHostNameType.Dns || u.Host.Any(c => c > 127) || u.Host.Contains("xn--", StringComparison.OrdinalIgnoreCase) || u.Host is "bit.ly" or "tinyurl.com")
                return "⚠ TG Shield · проверьте адрес и отправителя";
            return "TG Shield · ссылка не проверена";
        }
        return "";
    }
    public static int Snap(double x, double y) => (y >= .5 ? 3 : 0) + Math.Clamp((int)(x * 3), 0, 2);
}
public interface IFeed : IDisposable
{
    event Action<Note, bool>? Changed;
    event Action<string, string>? Status;
    event Action<long, long, bool, string>? Sent;
    void Start();
    void Auth(string state, string value);
    void Send(Note n, string text, bool quote, long retry = 0);
    void Read(Note n);
    void Open(Note n);
    void Trim(int mb);
    void Typing(Note n);
    void Translate(Note n, string language);
    void Voice(Note n, string file, int duration);
    void Listen(Note n);
    event Action<long, long, string, bool>? Media;
}
public sealed class Demo : IFeed
{
    public event Action<Note, bool>? Changed;
    public event Action<string, string>? Status;
    public event Action<long, long, bool, string>? Sent;
    public static Note[] Samples = [new(1, 11, "Алиса Миронова", "Встретимся в кофейне в 18:30? ☕", 2), new(2, 12, "Prism Design", "The new icons are ready ✨", 4), new(3, 13, "Марк Волков", "Отправил маршрут на выходные", 1)];
    public void Start()
    {
        Status?.Invoke("Ready", "ДЕМО");
        foreach (var n in Samples.Reverse())
            Changed?.Invoke(n, false);
    }
    public void Ping() => Changed?.Invoke(Samples[0], true);
    public void Send(Note n, string text, bool quote, long retry = 0)
    {
        Changed?.Invoke(n with
        {
            Body = "Вы · " + text,
            Count = 0
        }, false);
        Sent?.Invoke(n.Chat, 0, true, "ДЕМО · локально");
    }
    public void Read(Note n) => Changed?.Invoke(n with { Count = 0 }, false);
    public void Auth(string s, string v) => Status?.Invoke(s, "ДЕМО");
    public void Open(Note n) => Status?.Invoke("Ready", "ДЕМО · нет ссылки");
    public event Action<long, long, string, bool>? Media;
    public void Translate(Note n, string language) => Media?.Invoke(n.Chat, n.Id, "ДЕМО · перевод недоступен", false);
    public void Voice(Note n, string file, int duration) => Send(n, "Голосовое сообщение", false);
    public void Listen(Note n)
    {
    }
    public void Typing(Note n)
    {
    }
    public void Trim(int mb)
    {
    }
    public void Dispose()
    {
    }
}
