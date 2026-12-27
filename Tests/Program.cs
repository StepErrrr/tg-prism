using Prism;
using System.Text.Json.Nodes;
int passed = 0;
void Check(bool ok, string name) { if (!ok) throw new Exception(name); passed++; }
var o = new Options();
var vm = new Island(o);
var n = Demo.Samples[0];
Check(o.Visibility == 45 && o.Width == 58 && o.Duration == 2000 && o.Fullscreen, "defaults");
Check(vm.State(0) == Mode.Ambient, "idle");
Check(vm.Arrive(n, 0, 180, true) && vm.State(2179) == Mode.Preview && vm.State(2180) == Mode.Ambient, "preview duration");
Check(vm.Arrive(Demo.Samples[1], 200, 0, true) && vm.Last?.Chat == 2 && vm.Until == 2200, "merge");
vm.Hovering = vm.Open = true;
vm.Leave();
Check(vm.State(3000) == Mode.Expanded, "hover");
vm.Hovering = false;
vm.Leave();
Check(vm.State(3000) == Mode.Ambient, "leave");
vm.Pinned = true;
vm.Leave();
Check(vm.State(3000) == Mode.Pinned, "pin");
vm.Editing = true;
vm.Drafts[1] = "test";
vm.Block(true);
Check(vm.State(3000) == Mode.Suppressed && !vm.Arrive(n, 0, 0, true), "suppress");
vm.Block(false);
Check(vm.State(3000) == Mode.Replying && vm.Drafts[1] == "test", "restore");
vm.Close();
o.Ghost = true;
Check(vm.State(0) == Mode.Hidden, "ghost");
o.Visibility = 0;
vm.Reveal();
Check(vm.State(0) == Mode.Expanded, "restore ghost");
Check(!vm.Arrive(n with { Muted = true }, 1, 1, true) && !vm.Arrive(n, 1, 1, false), "mute/OS");
o.Dnd = true;
Check(!vm.Arrive(n, 0, 0, true), "DND");
o.Dnd = false;
o.ImportantOnly = true;
Check(!vm.Arrive(n, 0, 0, true), "filter");
o.Important.Add(1);
Check(vm.Arrive(n, 0, 0, true), "allow");
o.Private.Add(1);
Check(n.Title(o) != n.Name && n.Text(o) != n.Body, "mask");
o.Privacy = true;
Check(Demo.Samples[1].Mask(o), "privacy");
Check(Safe.Clean("a\u202eb") == "ab" && Safe.Clean(new string('t', 5000)).Length == 4096, "sanitize");
Check(Safe.Shield("https://t.me@fake.invalid").Contains('⚠'), "userinfo");
Check(Safe.Snap(.5, .2) == 1 && Safe.Snap(1, 1) == 5, "snapping");
var send = Td.Request(n, "text", true, 0);
Check((long)send["chat_id"]! == 1 && (long)send["reply_to"]!["message_id"]! == 11, "destination");
Check(Td.Request(n, "text", false, 0)["reply_to"] == null, "no reply");
var resend = Td.Request(n, "ignored", false, 99);
Check((long)resend["message_ids"]![0]! == 99 && resend["input_message_content"] == null, "retry");
Check(!Td.Permitted(JsonNode.Parse("""{"auto_delete_in":5}""")), "expiration");
Check(Td.Body(JsonNode.Parse("""{"text":{"text":"Привет"}}""")) == "Привет", "parse");
var vault = new Vault();
for (int i = 0; i < 110; i++) vault.Add(new(i.ToString(), Vault.Hash(i.ToString())));
Check(vault.Items.Count == 100 && !vault.Add(vault.Items[0]), "vault");
string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
using (var db = new Store(root)) { db.Save("old", new { Width = 999 }); var a = db.Get("old", new Options()); a.Normalize(); Check(a.Width == 64 && a.Duration == 2000, "migration"); o.Language = "en"; o.Tint = 65; o.Blur = false; db.Save("options", o); var loaded = db.Get("options", new Options()); Check(loaded.Language == "en" && loaded.Tint == 65 && !loaded.Blur, "center persistence"); Check(db.Get("options", new Options()).Private.Contains(1), "DPAPI"); db.Drop("options"); Check(!db.Get("options", new Options()).Privacy, "delete"); }
using (var fake = new Td(new(0, "", ""), root, o))
{
    int links = 0;
    fake.LoginLink += _ => links++;
    foreach (string link in new[] { "tg://login?token=syntheticA", "tg://login?token=syntheticB", "https://invalid.invalid/" })
        fake.Handle(new JsonObject { ["@type"] = "updateAuthorizationState", ["authorization_state"] = new JsonObject { ["@type"] = "authorizationStateWaitOtherDeviceConfirmation", ["link"] = link } });
    Check(links == 2, "QR rotation and rejection");
    Check(Td.QrRequest()["@type"]!.ToString() == "requestQrCodeAuthentication", "QR command");
    int events = 0;
    fake.Sent += (chat, retry, success, error) => { events++; Check(chat == 1 && retry == 19 && !success, "retry matches failed send"); };
    fake.Handle(JsonNode.Parse("""{"@type":"message","@extra":"send/1","chat_id":1,"id":18,"sending_state":{"@type":"messageSendingStatePending"}}""")!);
    fake.Handle(JsonNode.Parse("""{"@type":"updateMessageSendSucceeded","old_message_id":8,"message":{"chat_id":1}}""")!);
    Check(events == 0, "ignore unrelated send");
    var failure = JsonNode.Parse("""{"@type":"updateMessageSendFailed","old_message_id":18,"message":{"chat_id":1,"id":19,"sending_state":{"can_retry":true}},"error":{"code":500}}""")!;
    fake.Handle(failure);
    fake.Handle(failure);
    Check(events == 1, "failure delivered once");
    string stateText = "";
    fake.Status += (s, t) => stateText = t;
    fake.Handle(JsonNode.Parse("""{"@type":"authorizationStateReady","@extra":"state"}""")!);
    fake.Handle(JsonNode.Parse("""{"@type":"updateConnectionState","state":{"@type":"connectionStateWaitingForNetwork"}}""")!);
    Check(stateText.Contains("сети"), "network loss");
    fake.Handle(JsonNode.Parse("""{"@type":"updateConnectionState","state":{"@type":"connectionStateReady"}}""")!);
    Check(stateText == "Подключено", "reconnect");
}
var version = Td.Version();
Console.WriteLine(version);
Check(version.Contains("1.8"), "native");
using (var td = new Td(new(0, "", Convert.ToBase64String(new byte[32])), Path.Combine(root, "test"), o))
{
    var wait = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
    td.Status += (state, message) => wait.TrySetResult(state + " " + message);
    td.Start();
    var result = await wait.Task.WaitAsync(TimeSpan.FromSeconds(10));
    Console.WriteLine(result);
    Check(result.Contains("TDLib"), "invalid credentials rejected");
}
Directory.Delete(root, true);
Console.WriteLine($"{passed} checks passed");
