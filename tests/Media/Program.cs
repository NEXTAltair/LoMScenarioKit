// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using LoMScenarioAddon;
using LoMScenarioAddon.Audio;
using LoMScenarioAddon.Shared;
using LoMScenarioTool;

internal static class Program
{
    private static int _checks;
    private static string _root;
    private static string _sample;

    private static void Main()
    {
        _sample = Path.GetFullPath(Path.Combine(Here(), "../../sample/scenario"));
        _root = Path.Combine(Path.GetTempPath(), "lom-media-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        try
        {
            CheckManifest();
            CheckVersions();
            CheckAudioFiles();
            CheckBank();
            CheckSoundLoader();
            CheckMp4();
            CheckValidator();
            CheckReference();
            Console.WriteLine($"Media checks passed: {_checks}");
        }
        finally
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private static string Here([CallerFilePath] string path = null) => Path.GetDirectoryName(path);

    // ---- scenario.json ----

    private static void CheckManifest()
    {
        var m = Load(@"{ ""line_mark"": ""my_mark"",
            ""title_screen"": { ""label"": false, ""update"": ""some-one/my.scenario_1"", ""partners"": [
                { ""id"": ""my_a"" },
                { ""id"": ""my_b"", ""x"": -10, ""y"": 20, ""size"": 9999, ""fps"": 0, ""hide_player"": true },
                { ""id"": ""my_a"" }, { ""id"": ""Bad Id"" } ] },
            ""map_points"": [ { ""id"": ""my_inn"", ""x"": -12.5, ""y"": 40, ""image"": ""my_dot"" }, { ""id"": ""my_nowhere"", ""x"": 1 } ] }", out var warnings);
        Check(m.LineMark == "my_mark" && !m.TitleScreen.Label && m.TitleScreen.Update == "some-one/my.scenario_1", "title screen and line mark");
        var a = m.TitleScreen.Partners[0];
        var b = m.TitleScreen.Partners[1];
        Check(m.TitleScreen.Partners.Count == 2 && a.X == 600 && a.Y == -157 && a.Size == 256 && a.Fps == 8 && !a.HidePlayer, "partner defaults");
        Check(b.X == -10 && b.Y == 20 && b.Size == 1080 && b.Fps == 0.1 && b.HidePlayer, "partner values are kept within limits");
        Check(m.MapPoints.Count == 1 && m.MapPoints[0].X == -12.5 && m.MapPoints[0].Y == 40 && m.MapPoints[0].Image == "my_dot", "map points");
        Check(warnings.Count == 3, "each rejected entry has a warning: " + string.Join(" / ", warnings));

        // セーブに書く番号なので、版が変わっても同じ ID からは同じ番号ができないといけない
        Check(a.Index == 430792071 && b.Index != a.Index && a.Index >= 1000 && b.Index >= 1000, "partner number in the save is stable: " + a.Index);

        m = Load("{ }", out warnings);
        Check(m.TitleScreen == null && m.LineMark == null && m.MapPoints.Count == 0 && warnings.Count == 0, "nothing is shown unless it is written");
        foreach (var repository in new[] { "https://github.com/a/b", "a", "a/b/c", "../b", "a/b?x=1" })
        {
            m = Load("{ \"title_screen\": { \"update\": \"" + repository + "\" } }", out warnings);
            Check(m.TitleScreen.Update == null && warnings.Count == 1, "not a repository name: " + repository);
        }
    }

    private static ScenarioManifest Load(string json, out List<string> warnings)
    {
        string path = Path.Combine(_root, "scenario.json");
        File.WriteAllText(path, json);
        warnings = new List<string>();
        return ScenarioManifest.Load(path, warnings);
    }

    private static void CheckVersions()
    {
        foreach (var (candidate, current) in new[] { ("v1.10", "1.9"), ("1.0.1", "1.0"), ("2", "1.9.9"), ("release-1.2.0-beta", "1.1"), ("0.2", "v0.1") })
            Check(VersionText.IsNewer(candidate, current) && !VersionText.IsNewer(current, candidate), $"{candidate} is newer than {current}");
        foreach (var (candidate, current) in new[] { ("1.0", "1.0.0"), ("v1.2", "1.2"), ("latest", "1.0"), ("1.0", "test"), (null, "1.0"), ("1.0", null) })
            Check(!VersionText.IsNewer(candidate, current), $"'{candidate}' is not newer than '{current}'");
    }

    // ---- 音源 ----

    private static void CheckAudioFiles()
    {
        RuntimeHelpers.RunClassConstructor(typeof(AudioFile).TypeHandle);
        var tables = (Array)typeof(NLayer.Decoder.Huffman).GetField("_llCache", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        Check(tables.Cast<object>().All(t => t != null), "tables shared by all mp3 files are ready before the first one is read");

        var ogg = AudioFile.Read(Path.Combine(_sample, "music/lsa_night.ogg"));
        Check(ogg.Channels == 2 && ogg.SampleRate == 44100 && Math.Abs(ogg.Seconds - 8) < 0.01 && Peak(ogg) > 3000, $"ogg: {ogg.Channels}ch {ogg.Seconds}s peak {Peak(ogg)}");
        Check(BitConverter.ToUInt32(ogg.SampleChunk, 44) == 88200 && BitConverter.ToUInt32(ogg.SampleChunk, 48) == 88200 + 264600 - 1, "loop points from the ogg tags");
        var mp3 = AudioFile.Read(Path.Combine(_sample, "voices/lsa_media_smile.mp3"));
        Check(mp3.Channels == 1 && mp3.SampleRate == 44100 && Math.Abs(mp3.Seconds - 0.8) < 0.1 && Peak(mp3) > 3000 && mp3.SampleChunk == null, $"mp3: {mp3.Channels}ch {mp3.Seconds}s peak {Peak(mp3)}");
        var wav = AudioFile.Read(Path.Combine(_sample, "sounds/lsa_chime.wav"));
        Check(wav.Channels == 1 && Math.Abs(wav.Seconds - 0.8) < 0.01, "wav");

        string dir = Path.Combine(_root, "audio");
        Directory.CreateDirectory(dir);
        foreach (string name in new[] { "a.mp3", "a.ogg", "a.WAV", "b.Ogg", "c.txt" })
            File.WriteAllText(Path.Combine(dir, name), "not audio, just some text that is long enough to look at");
        var unused = new List<string>();
        var files = AudioFile.List(dir, unused);
        Check(string.Join(",", files.OrderBy(f => f.Key).Select(f => Path.GetFileName(f.Value))) == "a.WAV,b.Ogg" && unused.Count == 2, "one file is chosen for each name");
        Check(!AudioFile.IsCompressed(files["a"]) && AudioFile.IsCompressed(files["b"]), "compressed formats");
        Check(AudioFile.List(Path.Combine(_root, "none")).Count == 0, "missing folder");
        foreach (string name in new[] { "a.WAV", "a.ogg", "a.mp3" })
            Check(Error(() => AudioFile.Read(Path.Combine(dir, name))) is InvalidDataException, "a broken file is reported: " + name);
        File.WriteAllBytes(Path.Combine(dir, "cut.ogg"), File.ReadAllBytes(Path.Combine(_sample, "music/lsa_night.ogg")).Take(20000).ToArray());
        var cut = AudioFile.Read(Path.Combine(dir, "cut.ogg"));
        Check(cut.Seconds > 1 && cut.Seconds < 8, "a file that ends early plays up to there: " + cut.Seconds);
    }

    private static int Peak(WavFile wav) =>
        Enumerable.Range(0, wav.Pcm16.Length / 2).Max(i => Math.Abs((int)BitConverter.ToInt16(wav.Pcm16, i * 2)));

    private static Exception Error(Action action)
    {
        try
        {
            action();
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    /// <summary>書いた大きさのとおりに区切りをたどれて、名前から音まで番号がつながっていること。</summary>
    private static void CheckBank()
    {
        var builder = new BankBuilder("test_bank");
        var night = AudioFile.Read(Path.Combine(_sample, "music/lsa_night.ogg"));
        var smile = AudioFile.Read(Path.Combine(_sample, "voices/lsa_media_smile.mp3"));
        builder.Add(new BankBuilder.Entry { EventName = "Music_LSA_night", Bus = "Music", Loop = true, StopBusFirst = true, Wav = night });
        builder.Add(new BankBuilder.Entry { EventName = "Voice_LSA_smile", Bus = "SFX", Wav = smile });
        byte[] bank = builder.Build();

        var chunks = new Dictionary<string, (int At, int Size)>();
        int at = 0;
        for (; at + 8 <= bank.Length; at += 8 + BitConverter.ToInt32(bank, at + 4))
            chunks[Encoding.ASCII.GetString(bank, at, 4)] = (at + 8, BitConverter.ToInt32(bank, at + 4));
        Check(at == bank.Length && string.Join(",", chunks.Keys) == "BKHD,DIDX,DATA,HIRC", "chunks fill the bank");
        Check(BitConverter.ToUInt32(bank, chunks["BKHD"].At) == 140 && chunks["DATA"].At % 16 == 0, "bank version and alignment");

        var media = new Dictionary<uint, int>();
        for (int i = 0; i < chunks["DIDX"].Size; i += 12)
        {
            int entry = chunks["DIDX"].At + i, start = chunks["DATA"].At + BitConverter.ToInt32(bank, entry + 4), size = BitConverter.ToInt32(bank, entry + 8);
            media[BitConverter.ToUInt32(bank, entry)] = size;
            Check(start % 16 == 0 && Encoding.ASCII.GetString(bank, start, 4) == "RIFF" && BitConverter.ToInt32(bank, start + 4) == size - 8, "media starts where the index says");
        }
        Check(media.Count == 2 && media.Values.Sum() > night.Pcm16.Length + smile.Pcm16.Length, "both sounds are in the bank");

        var objects = new Dictionary<uint, (byte Type, int At)>();
        at = chunks["HIRC"].At + 4;
        for (int i = 0; i < BitConverter.ToInt32(bank, chunks["HIRC"].At); i++, at += 5 + BitConverter.ToInt32(bank, at + 1))
            objects[BitConverter.ToUInt32(bank, at + 5)] = (bank[at], at + 5);
        Check(at == bank.Length && objects.Count == 7, "objects fill their chunk");
        foreach (var (name, actions) in new[] { ("Music_LSA_night", 2), ("Voice_LSA_smile", 1) })
        {
            var ev = objects[BankBuilder.Hash(name)];
            Check(ev.Type == 4 && bank[ev.At + 4] == actions, "event " + name);
            var play = objects[BitConverter.ToUInt32(bank, ev.At + 5 + 4 * (actions - 1))];
            var sound = objects[BitConverter.ToUInt32(bank, play.At + 6)];
            Check(play.Type == 3 && sound.Type == 2 && media.ContainsKey(BitConverter.ToUInt32(bank, sound.At + 9)), "event plays its own sound: " + name);
        }
    }

    // ---- 音の読み込み ----

    /// <summary>裏で読み込んだ音が鳴ること、置き場所が違う音を取り違えないこと、使わない音を手放すこと。</summary>
    private static void CheckSoundLoader()
    {
        // 名前をつなげると同じになる組を、長さの違う音で置く
        string dir = Path.Combine(_root, "sounds");
        foreach (var (path, sample) in new[]
        {
            ("sounds/voice_hello.ogg", "music/lsa_night.ogg"), ("voices/hello.mp3", "voices/lsa_media_smile.mp3"),
            ("sounds/video_hello.ogg", "music/lsa_night.ogg"), ("videos/hello.mp3", "voices/lsa_media_smile.mp3"),
            ("videos/hello.mp4", "videos/lsa_movie.mp4"), ("music/theme.ogg", "music/lsa_night.ogg"), ("voices/笑い声.mp3", "voices/lsa_media_smile.mp3"),
        })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(dir, path)));
            File.Copy(Path.Combine(_sample, sample), Path.Combine(dir, path));
        }
        int night = AudioFile.Read(Path.Combine(_sample, "music/lsa_night.ogg")).Pcm16.Length;
        ScenarioAudio.Configure(dir);
        Voices.Configure(dir);
        Videos.Configure(dir);
        ScenarioAudio.OnSceneLoaded();
        RunFrames(() => AkSoundEngine.Banks.Count == 2);
        Check(AkSoundEngine.Banks.Count == 2, "sound effects are loaded at the start");

        Voices.OnLine("hello");
        RunFrames(() => AkSoundEngine.Posted.Count == 1);
        Check(AkSoundEngine.Posted.Count == 1 && PostedBank().Length < night / 2, "a voice is not mistaken for a sound effect");
        var panel = new Mortal.Core.CgVideoPanel();
        var video = Videos.TryOpen(panel, "hello", 0.5f);
        RunFrames(() => !video.MoveNext() || panel._videoPlayer.isPlaying);
        Check(AkSoundEngine.Posted.Count == 2 && PostedBank().Length < night / 2, "the sound of a video is not mistaken for a sound effect");
        panel._videoPlayer.Finish();
        Check(RunFrames(() => !video.MoveNext()) && !panel._videoPlayer.isPlaying && AkSoundEngine.Stopped.SequenceEqual(new[] { 2u }), "a video ends together with its sound");

        Voices.SetNext("笑い声");
        Voices.OnLine("hello");
        Check(AkSoundEngine.Stopped.Last() == 1 && RunFrames(() => AkSoundEngine.Posted.Count == 3) && AkSoundEngine.Posted.Last() == "Voice_LSA_笑い声", "a voice can be chosen for the next line");
        Voices.SetNext("笑い声");
        Voices.Stop();
        Voices.OnLine("no_voice");
        Check(AkSoundEngine.Stopped.Last() == 3 && AkSoundEngine.Posted.Count == 3, "a choice for the next line does not outlive the scene");

        Mortal.Core.SoundManager.Instance._currentMusic = "LSA_theme";
        RunFrames(() => AkSoundEngine.Posted.Count == 4);
        Check(AkSoundEngine.Posted.Last() == "Music_LSA_theme" && PostedBank().Length > night, "music starts as soon as it is ready");

        // 上限を、曲 2 つ分より少なくする。曲を次々に使い、読み込みがすぐに済んだとき
        SoundLoader.KeepBytes = night * 3 / 2;
        var songs = "abc".Select(c => new SoundFile { Path = Path.Combine(dir, "music/theme.ogg"), EventName = "Music_LSA_" + c, Bus = "Music" }).ToList();
        songs.ForEach(s => SoundLoader.Use(s));
        RunFrames(() => songs.All(IsLoaded));
        Check(songs.All(IsLoaded), "songs are kept right after they are loaded");
        RunFrames(200);
        Check(!songs.Any(IsLoaded) && AkSoundEngine.Banks.Values.Count(b => b.Length > night) == 3, "songs over the limit are unloaded, but not the one that is playing or the sound effects");
        Check(!SoundLoader.Use(songs[0]) && RunFrames(() => SoundLoader.Use(songs[0])), "an unloaded song can be used again");

        // 別の窓に切り替えている間は、コマが進まず時間だけが過ぎる。鳴らしているものだけで上限を超えていても、手放さない
        SoundLoader.KeepBytes = night / 2;
        UnityEngine.Time.unscaledDeltaTime = 60f;
        RunFrames(1);
        UnityEngine.Time.unscaledDeltaTime = 0.05f;
        RunFrames(5);
        Check(AkSoundEngine.Posted.Count == 4 && AkSoundEngine.Banks.ContainsKey(BankBuilder.Hash("LoMScenarioAddon_Music_LSA_theme")), "music keeps playing after a long pause");
        Check(Plugin.Log.Errors.Count == 0, string.Join(" / ", Plugin.Log.Errors));
    }

    private static bool IsLoaded(SoundFile file) => AkSoundEngine.Banks.ContainsKey(BankBuilder.Hash("LoMScenarioAddon_" + file.EventName));

    /// <summary>最後に鳴らした音が入っている SoundBank。イベントは SoundBank の最後にある。</summary>
    private static byte[] PostedBank() =>
        AkSoundEngine.Banks.Values.Single(b => b.AsSpan(b.Length - 24).IndexOf(BitConverter.GetBytes(BankBuilder.Hash(AkSoundEngine.Posted.Last()))) >= 0);

    private static void RunFrames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            ScenarioAudio.Tick();
            Voices.Tick();
        }
    }

    /// <summary>done が true を返すまでコマを進める。5秒待っても返らなければ false。</summary>
    private static bool RunFrames(Func<bool> done)
    {
        for (int i = 0; i < 5000; i++)
        {
            RunFrames(1);
            if (done())
                return true;
            System.Threading.Thread.Sleep(1);
        }
        return false;
    }

    // ---- 動画 ----

    private static void CheckMp4()
    {
        var info = Mp4Info.Read(Path.Combine(_sample, "videos/lsa_movie.mp4"));
        Check(info.VideoCodec == "avc1" && info.Width == 640 && info.Height == 360 && Math.Abs(info.Seconds - 3) < 0.05 && !info.HasAudio, "sample video");
        string path = Path.Combine(_root, "x.mp4");
        byte[] hevc = Mp4("hvc1", audio: true);
        File.WriteAllBytes(path, hevc);
        info = Mp4Info.Read(path);
        Check(info.VideoCodec == "hvc1" && info.Width == 320 && info.Height == 180 && info.Seconds == 2.5 && info.HasAudio, "another format with sound");
        foreach (var broken in new[] { hevc.Take(hevc.Length - 10).ToArray(), hevc.Take(20).ToArray(), Encoding.ASCII.GetBytes("this is not a video"), new byte[0] })
        {
            File.WriteAllBytes(path, broken);
            Check(Error(() => Mp4Info.Read(path)) is InvalidDataException, "a broken video is reported");
        }
    }

    private static byte[] Mp4(string codec, bool audio)
    {
        byte[] video = Box("trak", Box("mdia", Join(Box("hdlr", Join(U32(0, 0), Ascii("vide"), new byte[13])),
            Box("minf", Box("stbl", Box("stsd", Join(U32(0, 1), Box(codec, Join(new byte[24], U16(320, 180), new byte[50])))))))));
        byte[] sound = Box("trak", Box("mdia", Join(Box("hdlr", Join(U32(0, 0), Ascii("soun"), new byte[13])), Box("minf", Box("stbl", Box("stsd", Join(U32(0, 1), Box("mp4a", new byte[28]))))))));
        return Join(Box("ftyp", Join(Ascii("isom"), U32(0), Ascii("isom"))), Box("mdat", new byte[40]),
            Box("moov", Join(Box("mvhd", Join(U32(0, 0, 0, 1000, 2500), new byte[80])), video, audio ? sound : new byte[0])));
    }

    private static byte[] Box(string type, byte[] body) => Join(U32((uint)body.Length + 8), Ascii(type), body);
    private static byte[] Join(params byte[][] parts) => parts.SelectMany(p => p).ToArray();
    private static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);
    private static byte[] U32(params uint[] values) => values.SelectMany(v => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v }).ToArray();
    private static byte[] U16(params ushort[] values) => values.SelectMany(v => new[] { (byte)(v >> 8), (byte)v }).ToArray();

    // ---- 検査ツール ----

    private static Report Validate(string name, string json, Dictionary<string, object> files, Reference reference = null)
    {
        string dir = Path.Combine(_root, name);
        files = new Dictionary<string, object>(files) { ["scenario.json"] = json };
        if (!files.ContainsKey("text.ja.csv"))
            files["text.ja.csv"] = "x,y\n";
        foreach (var file in files)
        {
            string path = Path.Combine(dir, file.Key);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, file.Value as byte[] ?? Encoding.UTF8.GetBytes((string)file.Value));
        }
        var report = new Report();
        new Validator(dir, report, reference).Run();
        return report;
    }

    private static string Messages(Report report)
    {
        var old = Console.Out;
        var writer = new StringWriter();
        Console.SetOut(writer);
        try
        {
            report.Print(true);
        }
        finally
        {
            Console.SetOut(old);
        }
        return writer.ToString();
    }

    private static byte[] Sample(string path) => File.ReadAllBytes(Path.Combine(_sample, path));

    private const string AllScreens = @"{ ""version"": ""1.2"", ""line_mark"": ""my_mark"",
        ""title_screen"": { ""update"": ""a/b"", ""partners"": [ { ""id"": ""my_still"" }, { ""id"": ""my_moving"" } ] },
        ""map_points"": [ { ""id"": ""my_inn"", ""x"": 1, ""y"": 2, ""image"": ""my_dot"" } ] }";

    private static Dictionary<string, object> AllFiles() => new Dictionary<string, object>
    {
        ["text.ja.csv"] = "Story/my_line,x\nMap/my_inn,x\n",
        ["story/my_s.lua"] = "say(luamanager.GetStoryText(\"my_line\"))\nlsa.voice(\"my_inline\")\nsay(\"x\")\nrunwait(cgvideopanel.Open(\"my_movie\", 0.5))\n" +
                             "runwait(mainui.ShowMap(\"my_inn\", \"my_inn\"))\nlsa.set_title_partner(\"my_still\")\nlsa.set_title_partner(\"my_moving\")\n" +
                             "characters.LoadCharacterPortrait(\"brother3\", \"my_grin\")\nluamanager.PlayMusic(\"my_song\")\n" +
                             "runwait(mainui.ShowBigPicture(\"my_mark\", 1))\nrunwait(mainui.HideBigPicture())\n",
        ["music/my_song.ogg"] = Sample("music/lsa_night.ogg"),
        ["voices/my_line.ogg"] = Sample("voices/lsa_media_hello.ogg"),
        ["voices/my_inline.mp3"] = Sample("voices/lsa_media_smile.mp3"),
        ["videos/my_movie.mp4"] = Mp4("avc1", audio: true),
        ["videos/my_movie.mp3"] = Sample("voices/lsa_media_smile.mp3"),
        ["title/my_still.png"] = Sample("title/lsa_test_0.png"),
        ["title/my_moving_0.png"] = Sample("title/lsa_test_0.png"),
        ["title/my_moving_1.png"] = Sample("title/lsa_test_1.png"),
        ["pictures/my_mark.png"] = Sample("pictures/lsa_line_mark.png"),
        ["pictures/my_dot.png"] = Sample("pictures/lsa_line_mark.png"),
        ["portraits/brother3/my_grin.png"] = Sample("title/lsa_test_0.png"),
    };

    private static void CheckValidator()
    {
        var report = Validate("screens", AllScreens, AllFiles());
        string text = Messages(report);
        Check(report.Count(Level.Error) == 0 && report.Count(Level.Warning) == 0, "correct screens are accepted:\n" + text);
        Check(!text.Contains("使われていない") && !text.Contains("呼ばれていない (公式") && !text.Contains("選ばれていない"), "nothing is reported as unused:\n" + text);
        Check(text.Contains("music/my_song.ogg: 2ch 44100Hz 8.0秒") && text.Contains("使うときだけ読み込む) (ループ位置あり)"), "compressed music:\n" + text);

        // 1 か所ずつ壊して、それぞれの言い方で知らせること
        foreach (var (expected, level, change) in new (string, Level, Action<Dictionary<string, object>>)[]
        {
            ("声 voices/my_inline (wav・ogg・mp3) が無い", Level.Warning, f => f.Remove("voices/my_inline.mp3")),
            ("動画 'my_movie' はこのシナリオに無い", Level.Warning, f => f.Remove("videos/my_movie.mp4")),
            ("videos/my_movie: 同じ名前の動画 videos/my_movie.mp4 が無いので使われない", Level.Warning, f => f.Remove("videos/my_movie.mp4")),
            ("動画に入っている音は鳴らない", Level.Warning, f => f.Remove("videos/my_movie.mp3")),
            ("映像の形式が H.264 ではない (hvc1)", Level.Warning, f => f["videos/my_movie.mp4"] = Mp4("hvc1", audio: false)),
            ("videos/my_movie.mp4: 読めない", Level.Error, f => f["videos/my_movie.mp4"] = "x"),
            ("music/my_song.ogg: 読めない: not an Ogg Vorbis file", Level.Error, f => f["music/my_song.ogg"] = "x"),
            ("曲 'my_song' はこのシナリオに無い", Level.Warning, f => f.Remove("music/my_song.ogg")),
            ("music/my_song.ogg: my_song.wav と名前が同じなので使われない", Level.Warning, f => f["music/my_song.wav"] = Sample("sounds/lsa_chime.wav")),
            ("sounds/my_x.flac: この形式は読まれない (wav・ogg・mp3 だけ)", Level.Warning, f => f["sounds/my_x.flac"] = "x"),
            ("sounds/My X.wav: ファイル名は英小文字で始まり", Level.Error, f => f["sounds/My X.wav"] = Sample("sounds/lsa_chime.wav")),
            ("voices/my_other: このシナリオの台詞のキーにも lsa.voice にも無い", Level.Info, f => f["voices/my_other.ogg"] = Sample("voices/lsa_media_hello.ogg")),
            ("絵 title/my_still.png (動かすなら title/my_still_0.png から) が無い", Level.Warning, f => f.Remove("title/my_still.png")),
            ("title/my_moving_3.png: どこからも使われていない", Level.Info, f => f["title/my_moving_3.png"] = Sample("title/lsa_test_0.png")),
            ("title/my_still.png: PNG として読めない", Level.Error, f => f["title/my_still.png"] = "x"),
            ("line_mark: pictures/my_mark.png が無い", Level.Warning, f => f.Remove("pictures/my_mark.png")),
            ("map_points.my_inn: pictures/my_dot.png が無い", Level.Warning, f => f.Remove("pictures/my_dot.png")),
            ("テキスト 'Map/my_inn' が無い", Level.Info, f => f["text.ja.csv"] = "Story/my_line,x\n"),
            ("portraits/my_x.png: 公式キャラの ID のフォルダに入れる", Level.Warning, f => f["portraits/my_x.png"] = Sample("title/lsa_test_0.png")),
            ("portraits/brother3/my_sad.png: どのシナリオからも呼ばれていない", Level.Info, f => f["portraits/brother3/my_sad.png"] = Sample("title/lsa_test_0.png")),
            ("地図の地点 (scenario.json の map_points) 'my_inm' はこのシナリオに無い", Level.Warning, f => f["story/my_s.lua"] += "runwait(mainui.ShowMap(\"Home\", \"my_inm\"))\n"),
            ("ShowBigPicture に渡す値が足りない", Level.Error, f => f["story/my_s.lua"] = ((string)f["story/my_s.lua"]).Replace("(\"my_mark\", 1)", "(\"my_mark\")")),
            ("'my_nobody' は scenario.json の title_screen の partners に無い", Level.Warning, f => f["story/my_s.lua"] += "lsa.set_title_partner(\"my_nobody\")\n"),
        })
        {
            var files = AllFiles();
            change(files);
            report = Validate("broken-" + _checks, AllScreens, files);
            text = Messages(report);
            Check(text.Contains(expected) && report.Count(level) >= 1 && (level == Level.Info) == (report.Count(Level.Error) + report.Count(Level.Warning) == 0), $"reported: {expected}\n{text}");
        }

        report = Validate("own-portrait", @"{ ""version"": ""test"", ""characters"": [ { ""id"": ""my_c"" } ], ""title_screen"": { ""update"": ""a/b"" }, ""map_points"": [ { ""id"": ""my_far"", ""x"": 2000, ""y"": 0 } ] }",
            new Dictionary<string, object> { ["portraits/my_c/smile.png"] = Sample("title/lsa_test_0.png") });
        text = Messages(report);
        Check(text.Contains("追加キャラの表情は characters/my_c/portraits に置く"), "own characters have another folder");
        Check(text.Contains("version が数字で始まっていない") && text.Contains("map_points.my_far: (2000, 0) は地図の外"), "version and map range:\n" + text);
    }

    private static void CheckReference()
    {
        string dir = Path.Combine(_root, "reference");
        Directory.CreateDirectory(Path.Combine(dir, ReferenceFiles.StoryFolder));
        File.WriteAllText(Path.Combine(dir, ReferenceFiles.NamesFile), "character,brother3,,\nportrait,brother3/normal,,\nportrait,brother3/my_grin,,\nmap_point,Home,,\nvideo,event_001,,\nmusic,m,,\n");
        File.WriteAllText(Path.Combine(dir, ReferenceFiles.StoryFolder, "S1.lua"), "say(luamanager.GetStoryText(\"D_S1_001\"))\n");
        var reference = Reference.Load(dir);
        var files = AllFiles();
        files["voices/D_S1_001.ogg"] = Sample("voices/lsa_media_hello.ogg");
        files["voices/D_S1_002.ogg"] = Sample("voices/lsa_media_hello.ogg");
        files["story/my_s.lua"] += "characters.LoadCharacterPortrait(\"brother3\", \"normal\")\ncharacters.GetPortrait(\"brother3\", \"my_sad\")\n" +
                                   "runwait(cgvideopanel.Open(\"event_001\", 0))\nrunwait(cgvideopanel.Open(\"event_009\", 0))\nrunwait(mainui.ShowMap(\"Home\", \"Hume\"))\n";
        var report = Validate("reference-scenario", AllScreens, files, reference);
        string text = Messages(report);
        Check(text.Contains("voices/D_S1_002: ") && !text.Contains("voices/D_S1_001: "), "voices for official lines are looked up:\n" + text);
        Check(text.Contains("公式キャラ 'brother3' に表情 'my_sad' は無い") && !text.Contains("表情 'normal'") && text.Contains("公式の同じ名前の表情を差し替える"), "official expressions");
        Check(text.Contains("動画 'event_009' は本編にも無い") && !text.Contains("event_001") && text.Contains("'Hume' は本編にも無い") && !text.Contains("'Home'"), "official videos and map points");
        Check(report.Count(Level.Error) == 0 && report.Count(Level.Warning) == 4, "only the mistakes are reported:\n" + text);
    }

    private static void Check(bool condition, string name)
    {
        if (!condition)
            throw new Exception("FAILED: " + name);
        _checks++;
    }
}
