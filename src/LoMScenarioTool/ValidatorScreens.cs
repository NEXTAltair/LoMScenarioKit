// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using LoMScenarioAddon.Audio;
using LoMScenarioAddon.Shared;

namespace LoMScenarioTool
{
    /// <summary>画面と音の検査: 音源・声・動画・公式キャラの表情・タイトル画面・台詞の印・地図の地点。</summary>
    internal sealed partial class Validator
    {
        private readonly HashSet<string> _calledVoices = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _calledPartners = new HashSet<string>(StringComparer.Ordinal);

        private string FilePath(string relative) => Path.Combine(_dir, relative.Replace('/', Path.DirectorySeparatorChar));

        /// <summary>名前に当たる音源 (wav・ogg・mp3 のどれか) があるか。</summary>
        private bool HasAudio(string folder, string name) =>
            name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && AudioFile.Extensions.Any(e => File.Exists(FilePath($"{folder}/{name}{e}")));

        private void AudioCall(string where, string folder, string kind, string name)
        {
            if (!HasAudio(folder, name))
                Unknown(where, kind, name, folder == "sounds" ? "sound" : folder);
        }

        // ---- 音源のファイル ----

        private void CheckAudio()
        {
            foreach (var folder in new[] { "music", "sounds", "env", "voices", "videos" })
            {
                foreach (var path in Files(folder, "*.*").Where(p => !AudioFile.IsAudio(p) && !Packer.IsJunk(Path.GetFileName(p))
                                                                     && !(folder == "videos" && p.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))))
                    _r.Warn($"{folder}/{Path.GetFileName(path)}", $"この形式は読まれない ({(folder == "videos" ? "mp4・" : "")}wav・ogg・mp3 だけ)");
                var unused = new List<string>();
                var files = AudioFile.List(Path.Combine(_dir, folder), unused);
                foreach (var path in unused)
                    _r.Warn($"{folder}/{Path.GetFileName(path)}", $"{Path.GetFileName(files[Path.GetFileNameWithoutExtension(path)])} と名前が同じなので使われない");
                foreach (var pair in files)
                    CheckAudioFile(folder, pair.Key, pair.Value);
            }
            if (AudioBytes > 200L * 1024 * 1024)
                _r.Warn("", $"起動中ずっとメモリに載る音 (wav と、sounds の全部) の合計が {AudioBytes / 1024 / 1024}MB。曲と環境音は ogg か mp3 にすると、鳴らすときだけ読み込まれる");
            CheckVoices();
        }

        private void CheckAudioFile(string folder, string name, string path)
        {
            string rel = $"{folder}/{Path.GetFileName(path)}";
            if ((folder == "music" || folder == "sounds" || folder == "env") && !ScenarioManifest.IdPattern.IsMatch(name))
            {
                _r.Error(rel, "ファイル名は英小文字で始まり、英小文字・数字・_ だけにする (読み込まれない)");
                return;
            }
            try
            {
                var wav = AudioFile.Read(path);
                bool always = folder == "sounds" || ((folder == "music" || folder == "env") && !AudioFile.IsCompressed(path));
                if (always)
                    AudioBytes += wav.Pcm16.Length;
                _r.Info(rel, $"{wav.Channels}ch {wav.SampleRate}Hz {wav.Seconds:F1}秒 → 展開後 {wav.Pcm16.Length / 1024.0 / 1024:F1}MB" +
                             (always ? "" : " (使うときだけ読み込む)") + (wav.SampleChunk != null ? " (ループ位置あり)" : ""));
            }
            catch (Exception ex)
            {
                _r.Error(rel, "読めない: " + ex.Message);
            }
        }

        // ---- 声 ----

        private void CheckVoices()
        {
            foreach (string name in AudioFile.List(Path.Combine(_dir, "voices")).Keys)
            {
                if (_calledVoices.Contains(name) || HasText("Story/" + name))
                    continue;
                if (_reference == null || !_reference.Knows("story"))
                    _r.Info("voices/" + name, "このシナリオの台詞のキーにも lsa.voice にも無い。本編の台詞のキーとして扱う (確かめられない)");
                else if (!_reference.HasLine(name))
                    _r.Warn("voices/" + name, "このシナリオの台詞のキーにも lsa.voice にも、本編の台詞のキーにも無い (鳴らない)");
            }
        }

        private void VoiceCall(string where, string name)
        {
            _calledVoices.Add(name);
            if (!HasAudio("voices", name))
                _r.Warn(where, $"声 voices/{name} (wav・ogg・mp3) が無い");
        }

        // ---- 動画 ----

        private void CheckVideos()
        {
            foreach (var path in Files("videos", "*.mp4"))
            {
                string rel = "videos/" + Path.GetFileName(path), name = Path.GetFileNameWithoutExtension(path);
                try
                {
                    var info = Mp4Info.Read(path);
                    bool h264 = info.VideoCodec == "avc1" || info.VideoCodec == "avc3";
                    _r.Info(rel, $"{info.Width}x{info.Height} {info.Seconds:F1}秒 {(h264 ? "H.264" : info.VideoCodec)}");
                    if (!h264)
                        _r.Warn(rel, $"映像の形式が H.264 ではない ({info.VideoCodec})。再生できない PC がある");
                    if (info.HasAudio && !HasAudio("videos", name))
                        _r.Warn(rel, $"動画に入っている音は鳴らない。音を videos/{name} の wav・ogg・mp3 として並べて置く");
                }
                catch (Exception ex)
                {
                    _r.Error(rel, "読めない: " + ex.Message);
                }
                if (!_usedFiles.Contains(path))
                    _r.Info(rel, "どこからも使われていない");
            }
            foreach (string name in AudioFile.List(Path.Combine(_dir, "videos")).Keys.Where(n => !File.Exists(FilePath($"videos/{n}.mp4"))))
                _r.Warn("videos/" + name, $"同じ名前の動画 videos/{name}.mp4 が無いので使われない");
        }

        private void VideoCall(string where, string name)
        {
            string path = FilePath($"videos/{name}.mp4");
            if (File.Exists(path))
                _usedFiles.Add(path);
            else
                Unknown(where, "動画", name, "video");
        }

        // ---- 公式キャラの表情 ----

        private string OfficialPortrait(string character, string mood) => FilePath($"portraits/{character}/{mood}.png");

        private void PortraitCall(string where, string character, string mood)
        {
            if (File.Exists(OfficialPortrait(character, mood)))
                _usedFiles.Add(OfficialPortrait(character, mood));
            else if (_reference != null && _reference.Knows("portrait") && _reference.Has("character", character) && !_reference.Has("portrait", character + "/" + mood))
                _r.Warn(where, $"公式キャラ '{character}' に表情 '{mood}' は無い (足すなら portraits/{character}/{mood}.png)");
        }

        private void CheckOfficialPortraits()
        {
            string root = Path.Combine(_dir, "portraits");
            if (!Directory.Exists(root))
                return;
            foreach (var path in Directory.GetFiles(root, "*.png"))
                _r.Warn("portraits/" + Path.GetFileName(path), "公式キャラの ID のフォルダに入れる (portraits/<ID>/<表情>.png)");
            foreach (var dir in Directory.GetDirectories(root).OrderBy(d => d, StringComparer.Ordinal))
            {
                string id = Path.GetFileName(dir), where = "portraits/" + id;
                if (IsOwnCharacter(id))
                {
                    _r.Warn(where, $"追加キャラの表情は characters/{id}/portraits に置く (ここにあるものは使われない)");
                    continue;
                }
                Unknown(where, "公式キャラ", id, "character");
                foreach (var path in Directory.GetFiles(dir, "*.png").OrderBy(p => p, StringComparer.Ordinal))
                {
                    string mood = Path.GetFileNameWithoutExtension(path), rel = $"{where}/{mood}.png";
                    if (PngSize(path) == null)
                        _r.Error(rel, "PNG として読めない");
                    else if (_reference != null && _reference.Has("portrait", id + "/" + mood))
                        _r.Info(rel, "公式の同じ名前の表情を差し替える");
                    else if (!_usedFiles.Contains(path))
                        _r.Info(rel, "どのシナリオからも呼ばれていない (公式の表情の差し替えなら問題ない)");
                }
            }
        }

        // ---- タイトル画面・台詞の印・地図 ----

        private void CheckScreens()
        {
            CheckVideos();
            CheckOfficialPortraits();
            CheckTitleScreen();
            if (_m.LineMark != null && !UsePicture("pictures", _m.LineMark))
                _r.Warn("line_mark", $"pictures/{_m.LineMark}.png が無い");
            foreach (var point in _m.MapPoints)
            {
                string where = "map_points." + point.Id;
                RequireText(where, "Map/" + point.Id, false);
                if (point.Image != null && !UsePicture("pictures", point.Image))
                    _r.Warn(where, $"pictures/{point.Image}.png が無い (公式の地点と同じ印で出る)");
                if (Math.Abs(point.X) > 960 || Math.Abs(point.Y) > 540)
                    _r.Warn(where, $"({point.X}, {point.Y}) は地図の外 (x は -960〜960、y は -540〜540)");
            }
        }

        private void CheckTitleScreen()
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var title = _m.TitleScreen;
            if (title?.Update != null && !VersionText.IsNewer("999999", _m.Version))
                _r.Warn("title_screen", "update があるのに version が数字で始まっていないので、新しい版を見分けられない (例: \"1.2.0\")");
            foreach (var partner in title?.Partners ?? new List<TitlePartnerDef>())
            {
                string where = "title_screen.partners." + partner.Id;
                var frames = File.Exists(FilePath($"title/{partner.Id}.png"))
                    ? new List<string> { $"title/{partner.Id}.png" }
                    : Enumerable.Range(0, 1000).Select(i => $"title/{partner.Id}_{i}.png").TakeWhile(f => File.Exists(FilePath(f))).ToList();
                if (frames.Count == 0)
                    _r.Warn(where, $"絵 title/{partner.Id}.png (動かすなら title/{partner.Id}_0.png から) が無い");
                foreach (var frame in frames)
                {
                    used.Add(FilePath(frame));
                    if (PngSize(FilePath(frame)) == null)
                        _r.Error(frame, "PNG として読めない");
                }
                if (!_calledPartners.Contains(partner.Id))
                    _r.Info(where, $"どの Lua の lsa.set_title_partner(\"{partner.Id}\") からも選ばれていない");
            }
            foreach (var path in Files("title", "*.png").Where(p => !used.Contains(p)))
                _r.Info("title/" + Path.GetFileName(path), "どこからも使われていない (続き番号の絵は _0 から抜けなく並べる)");
        }

        private void PartnerCall(string where, string id)
        {
            _calledPartners.Add(id);
            if (_m.TitleScreen == null || _m.TitleScreen.Partners.All(p => p.Id != id))
                _r.Warn(where, $"'{id}' は scenario.json の title_screen の partners に無い");
        }

        private void MapCall(string where, string point)
        {
            if (point == null || _m.MapPoints.Any(p => p.Id == point))
                return;
            Unknown(where, "地図の地点 (scenario.json の map_points)", point, "map_point");
        }
    }
}
