using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Diagnostics;
using J = System.Text.Json.Nodes.JsonObject;
namespace Prism;

public sealed class Td(Credentials creds, string folder, Options options) : IFeed
{
    const string Lib = "tdjson";
    [DllImport(Lib)] static extern IntPtr td_json_client_create();
    [DllImport(Lib)] static extern void td_json_client_destroy(IntPtr client);
    [DllImport(Lib)] static extern void td_json_client_send(IntPtr client, [MarshalAs(UnmanagedType.LPUTF8Str)] string request);
    [DllImport(Lib)] static extern IntPtr td_json_client_receive(IntPtr client, double seconds);
    [DllImport(Lib)] static extern IntPtr td_json_client_execute(IntPtr client, [MarshalAs(UnmanagedType.LPUTF8Str)] string request);
    public static string Version() => Marshal.PtrToStringUTF8(td_json_client_execute(0, "{\"@type\":\"getOption\",\"name\":\"version\"}")) ?? "";
    public event Action<long, long, string, bool>? Media;
    public event Action<string>? LoginLink;
    public static J QrRequest() => new() { ["@type"] = "requestQrCodeAuthentication", ["other_user_ids"] = new JsonArray() };
    public event Action<Note, bool>? Changed;
    public event Action<string, string>? Status;
    public event Action<long, long, bool, string>? Sent;
    IntPtr client;
    Task? worker;
    volatile bool ready, closing;
    volatile bool closed;
    readonly HashSet<(long Chat, long TemporaryId)> submitted = new();
    readonly Dictionary<long, Note> chats = new();
    readonly Dictionary<long, JsonNode> settings = new();
    readonly Dictionary<string, JsonNode> scopes = new();
    readonly Dictionary<long, string> kinds = new();
    readonly Dictionary<long, long> photos = new();
    readonly HashSet<long> hidden = new();
    public static J Obj(string type) => new() { ["@type"] = type };
    static string TypeOf(JsonNode? n) => n?["@type"]?.ToString() ?? "";
    static long Num(JsonNode? n) => long.TryParse(n?.ToString(), out var i) ? i : 0;
    static bool Yes(JsonNode? n) => n?.GetValue<bool>() == true;
    void Call(J req, string extra = "")
    {
        lock (chats)
        {
            if (client == 0 || closed)
                return;
            req["@extra"] = extra;
            td_json_client_send(client, req.ToJsonString());
        }
    }
    public void Start()
    {
        td_json_client_execute(0, "{\"@type\":\"setLogVerbosityLevel\",\"new_verbosity_level\":0}");
        client = td_json_client_create();
        if (client == 0)
            throw new InvalidOperationException();
        worker = Task.Run(() =>
        {
            try
            {
                while (!closed)
                {
                    var ptr = td_json_client_receive(client, 1);
                    if (ptr != 0)
                        try
                        {
                            Handle(JsonNode.Parse(Marshal.PtrToStringUTF8(ptr)!)!);
                        }
                        catch (Exception) { Status?.Invoke("", "Ошибка обновления TDLib"); }
                }
            }
            finally { lock (chats) { td_json_client_destroy(client); client = 0; } }
        });
        Call(Obj("getAuthorizationState"));
    }
    public void Auth(string state, string value)
    {
        switch (state)
        {
            case "QR":
                Call(QrRequest(), "auth");
                break;
            case "Phone":
                Call(new()
                {
                    ["@type"] = "setAuthenticationPhoneNumber",
                    ["phone_number"] = value
                }, "auth");
                break;
            case "Code":
                Call(new()
                {
                    ["@type"] = "checkAuthenticationCode",
                    ["code"] = value
                }, "auth");
                break;
            case "Password":
                Call(new()
                {
                    ["@type"] = "checkAuthenticationPassword",
                    ["password"] = value
                }, "auth");
                break;
            case "Logout":
                Call(Obj("logOut"), "auth");
                break;
            case "Reconnect":
                Call(new()
                {
                    ["@type"] = "setNetworkType",
                    ["type"] = Obj("networkTypeOther")
                });
                Call(Obj("getAuthorizationState"), "state");
                if (ready)
                    Call(Obj("getMe"), "online");
                break;
        }
    }
    void State(JsonNode? state)
    {
        var s = TypeOf(state).Replace("authorizationState", "");
        switch (s)
        {
            case "WaitTdlibParameters":
                Call(new()
                {
                    ["@type"] = "setTdlibParameters",
                    ["database_directory"] = folder,
                    ["files_directory"] = folder,
                    ["database_encryption_key"] = creds.Key,
                    ["use_file_database"] = true,
                    ["use_chat_info_database"] = true,
                    ["use_message_database"] = true,
                    ["use_secret_chats"] = false,
                    ["api_id"] = creds.Id,
                    ["api_hash"] = creds.Hash,
                    ["system_language_code"] = "ru",
                    ["device_model"] = "TG Prism",
                    ["system_version"] = "Windows 11",
                    ["application_version"] = "0.2.0"
                }, "auth");
                break;
            case "WaitOtherDeviceConfirmation":
                var link = state?["link"]?.ToString();
                if (link is { Length: > 11 and < 1024 } && link.StartsWith("tg://login?token=", StringComparison.Ordinal) && link.Length > 17)
                    LoginLink?.Invoke(link);
                else
                    Status?.Invoke("Unsupported", "Invalid QR response");
                break;
            case "WaitPhoneNumber":
                Status?.Invoke("Phone", "Телефон с кодом страны");
                break;
            case "WaitCode":
                Status?.Invoke("Code", "Код Telegram");
                break;
            case "WaitPassword":
                Status?.Invoke("Password", "Пароль двухэтапной проверки");
                break;
            case "Ready":
                ready = true;
                Call(new()
                {
                    ["@type"] = "setOption",
                    ["name"] = "notification_group_count_max",
                    ["value"] = new J { ["@type"] = "optionValueInteger", ["value"] = 10 }
                });
                Status?.Invoke("Ready", "Подключено");
                foreach (string suffix in new[] { "PrivateChats", "GroupChats" })
                    Call(new()
                    {
                        ["@type"] = "getScopeNotificationSettings",
                        ["scope"] = Obj("notificationSettingsScope" + suffix)
                    }, "scope/" + suffix);
                Call(new()
                {
                    ["@type"] = "loadChats",
                    ["limit"] = 60
                });
                Trim(options.Cache);
                break;
            case "LoggingOut":
                ready = false;
                Status?.Invoke("Logout", "Выход…");
                break;
            case "Closing":
                break;
            case "Closed":
                closed = true;
                if (!closing)
                    Status?.Invoke("Closed", "Сеанс закрыт");
                break;
            default:
                Status?.Invoke("Unsupported", "Требуется " + s + " · используйте официальный клиент");
                break;
        }
    }
    public static string Body(JsonNode? c) => Safe.Clean(c?["text"]?["text"]?.ToString() ?? c?["caption"]?["text"]?.ToString() ?? (TypeOf(c) switch { "messagePhoto" => "Фотография", "messageVoiceNote" => "Голосовое сообщение", "messageVideo" => "Видео", "messageDocument" => "Документ", "messageSticker" => "Стикер", _ => "Открыть в Telegram" }));
    public static bool Permitted(JsonNode? m) => m != null && m["self_destruct_type"] == null && Num(m["auto_delete_in"]) == 0 && !Yes(m["is_channel_post"]) && m["restriction_info"] == null;
    void Message(long id, JsonNode? m, bool ping = false, bool mask = false)
    {
        if (!chats.TryGetValue(id, out var n))
            return;
        if (!Permitted(m))
        {
            if (!ping)
                Push(n with
                {
                    Id = 0,
                    Body = "",
                    Count = 0
                });
            return;
        }
        long mid = Num(m!["id"]);
        if (ping && (Yes(m["is_outgoing"]) || Num(m["date"]) < DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 120))
            return;
        if (ping && mid != n.Id && n.Date > Num(m["date"]))
            return;
        if (mask)
            hidden.Add(id);
        else if (mid != n.Id)
            hidden.Remove(id);
        Push(n with
        {
            Id = mid,
            Body = Body(m["content"]),
            Date = Num(m["date"]),
            Saveable = Yes(m["can_be_saved"]),
            Voice = (int)Num(m["content"]?["voice_note"]?["voice"]?["id"])
        }, ping);
    }
    void Push(Note n, bool ping = false)
    {
        var id = n.Chat;
        var s = settings.GetValueOrDefault(id);
        var scope = scopes.GetValueOrDefault(kinds.GetValueOrDefault(id, ""));
        var mute = Yes(s?["use_default_mute_for"]) ? scope : s;
        var show = Yes(s?["use_default_show_preview"]) ? scope : s;
        n = n with
        {
            Muted = mute == null || Num(mute["mute_for"]) > 0,
            Secret = hidden.Contains(id) || !Yes(show?["show_preview"])
        };
        chats[id] = n;
        Changed?.Invoke(n, ping);
    }
    void Photo(long id, JsonNode? f)
    {
        if (!options.Avatars || f == null || Num(f["size"]) > 512000)
            return;
        string? p = f["local"]?["path"]?.ToString();
        if (Yes(f["local"]?["is_downloading_completed"]) && p != null && Path.GetFullPath(p).StartsWith(Path.GetFullPath(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && chats.TryGetValue(id, out var n))
            Push(n with
            {
                Avatar = p
            });
        else if (photos.Count < 60)
        {
            photos[Num(f["id"])] = id;
            Call(new()
            {
                ["@type"] = "downloadFile",
                ["file_id"] = Num(f["id"]),
                ["priority"] = 1
            });
        }
    }
    internal void Handle(JsonNode u)
    {
        string type = TypeOf(u), tag = u["@extra"]?.ToString() ?? "";
        long id = Num(u["chat_id"]);
        var m = u["message"];
        chats.TryGetValue(id, out var n);
        if (type == "error")
        {
            string error = "TDLib " + Num(u["code"]) + " · " + new string((u["message"]?.ToString() ?? "").TakeWhile(c => c is >= 'A' and <= 'Z' or '_').Take(48).ToArray());
            if (tag == "auth")
                error = Num(u["code"]) switch
                {
                    429 => "Слишком много попыток. Подождите.",
                    401 => "Проверьте пароль",
                    _ => "Проверьте данные входа · " + error
                };
            if (tag.StartsWith("send/"))
                Sent?.Invoke(long.Parse(tag.Split('/')[1]), 0, false, error);
            else if (tag != "")
                Status?.Invoke("", tag == "link" ? "Ссылка недоступна" : error);
            return;
        }
        if (tag.StartsWith("audio/") || tag.StartsWith("translate/"))
        {
            var parts = tag.Split('/');
            bool audio = parts[0] == "audio";
            var data = audio ? u["local"]?["path"]?.ToString() : Safe.Clean(u["text"]?.ToString());
            if (!string.IsNullOrEmpty(data) && (!audio || Path.GetFullPath(data).StartsWith(Path.GetFullPath(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
                Media?.Invoke(long.Parse(parts[1]), long.Parse(parts[2]), data, audio);
            return;
        }
        if (tag.StartsWith("send/"))
        {
            var expected = long.Parse(tag.Split('/')[1]);
            var sent = type == "messages" ? u["messages"]?.AsArray().FirstOrDefault() : u;
            if (sent == null || Num(sent["chat_id"]) != expected)
            {
                Sent?.Invoke(expected, 0, false, "Проверьте отправку в Telegram");
                return;
            }
            if (sent["sending_state"] == null)
                Sent?.Invoke(expected, 0, true, "Отправлено");
            else
                submitted.Add((expected, Num(sent["id"])));
            return;
        }
        if (tag == "state")
        {
            State(u);
            return;
        }
        if (tag == "online")
            Status?.Invoke("Ready", "Подключено");
        switch (type)
        {
            case "updateAuthorizationState":
                State(u["authorization_state"]);
                break;
            case "updateConnectionState":
                if (ready)
                    Status?.Invoke("Ready", TypeOf(u["state"]) == "connectionStateReady" ? "Подключено" : "Ожидание сети…");
                break;
            case "updateNewChat":
                {
                    var c = u["chat"]!;
                    id = Num(c["id"]);
                    var kind = TypeOf(c["type"]);
                    if (kind == "chatTypeSecret" || Yes(c["type"]?["is_channel"]))
                        break;
                    if (chats.Count >= 200)
                    {
                        var old = chats.MinBy(x => x.Value.Date).Key;
                        chats.Remove(old);
                        settings.Remove(old);
                        hidden.Remove(old);
                        kinds.Remove(old);
                        Changed?.Invoke(new(old, 0, "", "", 0), false);
                    }
                    kinds[id] = kind == "chatTypePrivate" ? "notificationSettingsScopePrivateChats" : "notificationSettingsScopeGroupChats";
                    settings[id] = c["notification_settings"]!;
                    chats[id] = new(id, 0, Safe.Clean(c["title"]?.ToString()), "", (int)Num(c["unread_count"]));
                    Message(id, c["last_message"]);
                    Photo(id, c["photo"]?["small"]);
                    break;
                }
            case "scopeNotificationSettings" when tag.StartsWith("scope/"):
                scopes["notificationSettingsScope" + tag[6..]] = u;
                foreach (var x in chats.Values.ToArray())
                    Push(x);
                break;
            case "updateScopeNotificationSettings":
                scopes[TypeOf(u["scope"])] = u["notification_settings"]!;
                foreach (var x in chats.Values.ToArray())
                    Push(x);
                break;
            case "updateChatNotificationSettings" when n != null:
                settings[id] = u["notification_settings"]!;
                Push(n);
                break;
            case "updateChatLastMessage":
                Message(id, u["last_message"]);
                break;
            case "updateChatReadInbox" when n != null:
                Push(n with
                {
                    Count = (int)Num(u["unread_count"])
                });
                break;
            case "updateChatTitle" when n != null:
                Push(n with
                {
                    Name = Safe.Clean(u["title"]?.ToString())
                });
                break;
            case "updateChatPhoto" when n != null:
                Push(n with
                {
                    Avatar = null
                });
                Photo(id, u["photo"]?["small"]);
                break;
            case "updateFile":
                var f = u["file"]!;
                if (Yes(f["local"]?["is_downloading_completed"]) && photos.Remove(Num(f["id"]), out long chat))
                    Photo(chat, f);
                break;
            case "updateMessageContent" when n != null && n.Id == Num(u["message_id"]):
                Push(n with
                {
                    Body = Body(u["new_content"])
                });
                break;
            case "updateDeleteMessages" when n != null && u["message_ids"]!.AsArray().Any(x => Num(x) == n.Id):
                Push(n with
                {
                    Id = 0,
                    Body = "",
                    Count = 0
                });
                break;
            case "updateNotificationGroup":
                foreach (var a in u["added_notifications"]!.AsArray())
                {
                    var t = a!["type"];
                    if (!Yes(a["is_silent"]) && TypeOf(t) == "notificationTypeNewMessage")
                        Message(id, t!["message"], true, !Yes(t!["show_preview"]));
                }
                break;
            case "updateMessageSendSucceeded" when submitted.Remove((Num(m?["chat_id"]), Num(u["old_message_id"]))):
                Sent?.Invoke(Num(m!["chat_id"]), 0, true, "Отправлено");
                break;
            case "updateMessageSendFailed" when submitted.Remove((Num(m?["chat_id"]), Num(u["old_message_id"]))):
                Sent?.Invoke(Num(m!["chat_id"]), Yes(m["sending_state"]?["can_retry"]) ? Num(m["id"]) : 0, false, "Не отправлено · " + Num(u["error"]?["code"]));
                break;
            case "messageLink" when tag == "link":
                if (Uri.TryCreate(u["link"]?.ToString(), UriKind.Absolute, out var url) && url.Scheme == "https" && url.Host == "t.me" && url.IsDefaultPort && url.UserInfo == "")
                    Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true });
                break;
        }
    }
    public static J Request(Note n, string text, bool quote, long retry) => retry != 0 ? new() { ["@type"] = "resendMessages", ["chat_id"] = n.Chat, ["message_ids"] = new JsonArray(JsonValue.Create(retry)) } : new() { ["@type"] = "sendMessage", ["chat_id"] = n.Chat, ["reply_to"] = quote ? new J { ["@type"] = "inputMessageReplyToMessage", ["message_id"] = n.Id } : null, ["input_message_content"] = new J { ["@type"] = "inputMessageText", ["text"] = new J { ["@type"] = "formattedText", ["text"] = text }, ["link_preview_options"] = new J { ["@type"] = "linkPreviewOptions", ["is_disabled"] = true } } };
    public void Send(Note n, string text, bool quote, long retry = 0) => Call(Request(n, text, quote, retry), "send/" + n.Chat);
    public void Translate(Note n, string language) => Call(new() { ["@type"] = "translateMessageText", ["chat_id"] = n.Chat, ["message_id"] = n.Id, ["to_language_code"] = language }, $"translate/{n.Chat}/{n.Id}");
    public void Listen(Note n) => Call(new() { ["@type"] = "downloadFile", ["file_id"] = n.Voice, ["priority"] = 16, ["synchronous"] = true, ["limit"] = 16777216 }, $"audio/{n.Chat}/{n.Id}");
    public void Voice(Note n, string file, int duration)
    {
        var req = Request(n, "", false, 0);
        req["input_message_content"] = new J { ["@type"] = "inputMessageVoiceNote", ["voice_note"] = new J { ["@type"] = "inputVoiceNote", ["voice_note"] = new J { ["@type"] = "inputFileLocal", ["path"] = file }, ["duration"] = duration, ["waveform"] = "" } };
        Call(req, "send/" + n.Chat);
    }
    public void Typing(Note n) => Call(new() { ["@type"] = "sendChatAction", ["chat_id"] = n.Chat, ["action"] = Obj("chatActionTyping") });
    public void Read(Note n) => Call(new() { ["@type"] = "viewMessages", ["chat_id"] = n.Chat, ["message_ids"] = new JsonArray(JsonValue.Create(n.Id)), ["force_read"] = true }, "read");
    public void Open(Note n) => Call(new() { ["@type"] = "getMessageLink", ["chat_id"] = n.Chat, ["message_id"] = n.Id }, "link");
    public void Trim(int mb) => Call(new() { ["@type"] = "optimizeStorage", ["size"] = mb * 1048576L, ["ttl"] = mb == 0 ? 0 : 2592000, ["count"] = mb == 0 ? 0 : 1000, ["immunity_delay"] = 0 }, "trim");
    public void Dispose()
    {
        closing = true;
        if (client == 0)
            return;
        Call(Obj("close"));
        if (worker?.Wait(3500) == false)
        {
            closed = true;
            worker.Wait(1500);
        }
    }
}
