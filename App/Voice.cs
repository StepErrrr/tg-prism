using Windows.Media.Capture;
using Windows.Media.MediaProperties;
using Windows.Storage;
using Windows.Media.Playback;
using Windows.Media.Core;
namespace Prism;

public partial class Shell
{
    TextBlock? messageBody;
    MediaCapture? microphone;
    Windows.Media.Playback.MediaPlayer? player;
    Window? recorder;
    const string VoiceMarker = "\0voice";
    readonly Dictionary<long, string> audioFiles = new();
    void RemoveAudio(long id)
    {
        if (audioFiles.Remove(id, out var file))
            try
            {
                File.Delete(file);
            }
            catch (IOException) { }
    }
    void StopMedia()
    {
        recorder?.Close();
        player?.Dispose();
        player = null;
    }
    void Translate(Note n, string language)
    {
        if (MessageBox.Show(this, L("Запросить перевод этого сообщения у Telegram?", "Request a translation of this message from Telegram?"), "TG Prism", MessageBoxButton.YesNo) == MessageBoxResult.Yes && selected == n && !O.Privacy)
            feed?.Translate(n, language);
    }
    void Media(long chat, long id, string value, bool audio)
    {
        if (!vm.Editing || vm.Blocked || selected?.Chat != chat || selected.Id != id || selected.Mask(O))
            return;
        if (!audio)
        {
            if (messageBody != null)
                messageBody.Text = value;
            return;
        }
        try
        {
            player?.Dispose();
            player = new();
            player.MediaFailed += (_, _) => Dispatcher.InvokeAsync(() => { if (result != null) result.Text = L("Кодек недоступен", "Codec unavailable"); });
            player.Source = MediaSource.CreateFromUri(new Uri(value));
            player.Play();
        }
        catch { if (result != null) result.Text = L("Сбой воспроизведения", "Playback failed"); }
    }
    void Record(Note n)
    {
        if (recorder != null || pending.ContainsKey(n.Chat) || stage != "Ready")
            return;
        var label = T(L("Микрофон выключен · до 60 секунд", "Microphone off · up to 60 seconds"), 14, mint);
        var start = Btn("Начать запись", () => { });
        var stop = Btn("Стоп", () => { });
        var play = Btn("Прослушать", () => { });
        var submit = Btn("Отправить", () => { }, null, true);
        stop.IsEnabled = play.IsEnabled = submit.IsEnabled = false;
        var dialog = recorder = Dialog("Голосовое сообщение", Stack(T(n.Title(O), 18, ink, true), label, Line(start, stop, play, submit)));
        dialog.Height = 233;
        var file = Path.Combine(store.Root, Guid.NewGuid() + ".m4a");
        bool handed = false;
        var limit = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
        int duration = 0;
        long begin = 0;
        void Clean()
        {
            microphone?.Dispose();
            microphone = null;
            if (!handed)
                try
                {
                    File.Delete(file);
                }
                catch (IOException) { }
        }
        dialog.Closed += (_, _) => { limit.Stop(); player?.Dispose(); player = null; Clean(); recorder = null; };
        start.Click += async (_, _) =>
        {
            if (MessageBox.Show(dialog, L("Разрешить TG Prism включить микрофон и записать звук в локальный файл?", "Allow TG Prism to record microphone audio to a local file?"), L("Микрофон", "Microphone"), MessageBoxButton.YesNo) != MessageBoxResult.Yes || dialog != recorder)
                return;
            start.IsEnabled = false;
            try
            {
                var dir = await StorageFolder.GetFolderFromPathAsync(store.Root);
                var target = await dir.CreateFileAsync(Path.GetFileName(file));
                if (dialog != recorder)
                {
                    File.Delete(file);
                    return;
                }
                var mic = microphone = new();
                await mic.InitializeAsync(new MediaCaptureInitializationSettings { StreamingCaptureMode = StreamingCaptureMode.Audio });
                if (dialog != recorder)
                    return;
                await mic.StartRecordToStorageFileAsync(MediaEncodingProfile.CreateM4a(AudioEncodingQuality.Medium), target);
                if (dialog != recorder)
                    return;
                begin = now;
                label.Text = L("Идёт запись…", "Recording…");
                stop.IsEnabled = true;
                limit.Start();
            }
            catch { if (dialog == recorder) { label.Text = L("Проверьте разрешение на микрофон", "Check microphone permissions"); Clean(); } }
        };
        async void Finish()
        {
            if (!stop.IsEnabled || microphone == null)
                return;
            limit.Stop();
            stop.IsEnabled = false;
            try
            {
                await microphone.StopRecordAsync();
                if (dialog != recorder)
                    return;
                duration = (int)Math.Max(1, (now - begin) / 1000);
                microphone.Dispose();
                microphone = null;
                label.Text = L($"Готово · {duration} с", $"Ready · {duration} s");
                play.IsEnabled = submit.IsEnabled = true;
            }
            catch { if (dialog == recorder) { Clean(); label.Text = L("Запись не сохранена", "Recording was not saved"); } }
        }
        limit.Tick += (_, _) => Finish();
        stop.Click += (_, _) => Finish();
        play.Click += (_, _) => Media(n.Chat, n.Id, file, true);
        submit.Click += (_, _) =>
        {
            if (selected != n || vm.Blocked || n.Mask(O) || feed == null || pending.ContainsKey(n.Chat))
                return;
            handed = true;
            audioFiles[n.Chat] = file;
            pending[n.Chat] = (VoiceMarker, 0);
            feed.Voice(n, file, duration);
            dialog.Close();
            Render(true);
        };
        dialog.ShowDialog();
    }
}
