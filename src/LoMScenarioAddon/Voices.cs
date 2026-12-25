// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System.Collections.Generic;
using Mortal.Core;
using UnityEngine;

namespace LoMScenarioAddon
{
    /// <summary>
    /// 台詞の声。voices/&lt;台詞のキー&gt;.(wav|ogg|mp3) があれば、その台詞を出すときに鳴らし、次の台詞で止める。
    /// 本文を直接書いた台詞は、直前の lsa.voice("名前") で voices/&lt;名前&gt; を鳴らす。
    /// 本編の効果音と同じバスに流すので、効果音の音量に従う。
    /// </summary>
    internal static class Voices
    {
        private const int FadeMs = 100;
        // 本編の早送りの間の Time.timeScale。ゲーム全体の速さを変える MOD は、これより小さい値を使う
        private const float SkipTimeScale = 10f;

        private static readonly Dictionary<string, SoundFile> _files = new Dictionary<string, SoundFile>();
        private static string _next;
        private static SoundFile _current;
        private static uint _playing;

        internal static void Configure(string scenarioDir)
        {
            foreach (var pair in ScenarioAudio.ListFiles(scenarioDir, "voices"))
            {
                var file = new SoundFile { Path = pair.Value, EventName = "Voice_LSA_" + pair.Key, Bus = "SFX" };
                file.Loaded = () => Play(file);
                _files.Add(pair.Key, file);
            }
            if (_files.Count > 0)
                Plugin.Log.LogInfo($"voices: {_files.Count} file(s)");
        }

        /// <summary>次に出す台詞の声を決める。</summary>
        internal static void SetNext(string name)
        {
            if (name != null && _files.ContainsKey(name))
                _next = name;
            else
                Plugin.Log.LogError($"lsa.voice: 'voices/{name}' not found (.wav, .ogg or .mp3)");
        }

        /// <summary>台詞を出す直前。前の声を止め、この台詞の声があれば鳴らす。</summary>
        internal static void OnLine(string key)
        {
            string name = _next ?? key;
            Stop();
            if (name == null || Time.timeScale >= SkipTimeScale || !_files.TryGetValue(name, out var file))
                return;
            _current = file;
            if (SoundLoader.Use(file))
                Play(file);
        }

        // 読み込みが終わる前に次の台詞へ進んでいれば鳴らさない
        private static void Play(SoundFile file)
        {
            if (_current == file && _playing == 0 && SoundManager.Instance != null)
                _playing = AkSoundEngine.PostEvent(file.EventName, SoundManager.Instance.gameObject);
        }

        /// <summary>声を止め、次の台詞の指定も忘れる。場面が変わったときにも呼ぶ。</summary>
        internal static void Stop()
        {
            if (_playing != 0)
                AkSoundEngine.StopPlayingID(_playing, FadeMs);
            _playing = 0;
            _current = null;
            _next = null;
        }

        /// <summary>毎フレーム呼ぶ。鳴らしている声を手放されないようにする。</summary>
        internal static void Tick()
        {
            if (_current != null)
                SoundLoader.Use(_current);
        }
    }
}
