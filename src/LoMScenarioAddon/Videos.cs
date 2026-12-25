// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using DG.Tweening;
using HarmonyLib;
using Mortal.Core;
using UnityEngine;
using UnityEngine.Video;

namespace LoMScenarioAddon
{
    /// <summary>
    /// 自前の動画。videos/&lt;名前&gt;.mp4 があれば、Lua の runwait(cgvideopanel.Open("名前", フェード秒数)) で本編の動画と同じ画面に流す。
    /// ゲームは Unity の音を切ってあり、動画に入っている音は鳴らない。同じ名前の音源 (wav・ogg・mp3) を並べて置けば一緒に鳴らす。
    /// 本編の CgVideoPanel.Open は、再生の終わりの合図が来るまで待ち続ける。再生できない動画で話が止まらないよう、自前の動画だけ別の手順で流す。
    /// </summary>
    internal static class Videos
    {
        private const float PrepareSeconds = 15f;
        private const float StallSeconds = 10f;

        private sealed class Video
        {
            public string Path;
            public SoundFile Sound;
        }

        private static readonly Regex OpenCall = new Regex(@"\bcgvideopanel\.Open\s*\(\s*[""']([^""'\n]+)[""']", RegexOptions.Compiled);

        private static readonly Dictionary<string, Video> _videos = new Dictionary<string, Video>();
        private static uint _playing;

        internal static void Configure(string scenarioDir)
        {
            string dir = Path.Combine(scenarioDir, "videos");
            if (!Directory.Exists(dir))
                return;
            var sounds = ScenarioAudio.ListFiles(scenarioDir, "videos");
            foreach (var path in Directory.GetFiles(dir, "*.mp4"))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                _videos[name] = new Video
                {
                    Path = path,
                    Sound = sounds.TryGetValue(name, out var sound)
                        ? new SoundFile { Path = sound, EventName = "Video_LSA_" + name, Bus = "SFX" }
                        : null,
                };
            }
            if (_videos.Count > 0)
                Plugin.Log.LogInfo($"videos: [{string.Join(", ", _videos.Keys)}]");
        }

        /// <summary>シナリオに名前が出てくる動画の音を、流す前に裏で読み込んでおく。</summary>
        internal static void Prefetch(string code)
        {
            foreach (Match m in OpenCall.Matches(code))
            {
                if (_videos.TryGetValue(m.Groups[1].Value, out var video) && video.Sound != null)
                    SoundLoader.Use(video.Sound);
            }
        }

        /// <summary>自前の動画なら、本編の処理の代わりに実行するコルーチンを返す。無ければ null。</summary>
        internal static IEnumerator TryOpen(CgVideoPanel panel, string key, float fadeDuration)
        {
            return key != null && _videos.TryGetValue(key, out var video) ? Open(panel, key, video, fadeDuration) : null;
        }

        private static IEnumerator Open(CgVideoPanel panel, string key, Video video, float fadeDuration)
        {
            var group = (CanvasGroup)AccessTools.Field(typeof(CgVideoPanel), "_canvasGroup").GetValue(panel);
            var player = (VideoPlayer)AccessTools.Field(typeof(CgVideoPanel), "_videoPlayer").GetValue(panel);
            if (fadeDuration > 0f)
                yield return group.DOFade(1f, fadeDuration).WaitForCompletion();
            else
                group.alpha = 1f;

            bool ended = false;
            string error = null;
            VideoPlayer.EventHandler onEnd = source => ended = true;
            VideoPlayer.ErrorEventHandler onError = (source, message) => error = message;
            player.loopPointReached += onEnd;
            player.errorReceived += onError;
            var sourceBefore = player.source;
            var audioBefore = player.audioOutputMode;
            player.clip = null;
            player.source = VideoSource.Url;
            player.url = video.Path;
            player.audioOutputMode = VideoAudioOutputMode.None;
            player.gameObject.SetActive(true);
            player.Prepare();
            for (float waited = 0f; error == null && !player.isPrepared; waited += Elapsed())
            {
                if (waited > PrepareSeconds)
                    error = "it could not be prepared in time";
                yield return null;
            }

            if (error == null && video.Sound != null)
            {
                for (float waited = 0f; !SoundLoader.Use(video.Sound) && !SoundLoader.HasFailed(video.Sound) && waited < PrepareSeconds; waited += Elapsed())
                    yield return null;
                if (SoundLoader.Use(video.Sound))
                    _playing = AkSoundEngine.PostEvent(video.Sound.EventName, SoundManager.Instance.gameObject);
            }
            if (error == null)
                player.Play();

            double lastTime = -1;
            for (float still = 0f; error == null && !ended; still += Elapsed())
            {
                if (player.time != lastTime)
                    still = 0f;
                lastTime = player.time;
                if (still > StallSeconds)
                    error = "it stopped before the end";
                if (video.Sound != null)
                    SoundLoader.Use(video.Sound); // 鳴らしている間は手放さない
                yield return null;
            }

            if (error != null)
                Plugin.Log.LogError($"videos/{key}.mp4: {error}");
            StopSound();
            player.loopPointReached -= onEnd;
            player.errorReceived -= onError;
            player.Stop();
            player.gameObject.SetActive(false);
            player.url = "";
            player.source = sourceBefore;
            player.audioOutputMode = audioBefore;
            if (fadeDuration > 0f)
                yield return group.DOFade(0f, fadeDuration).WaitForCompletion();
            else
                group.alpha = 0f;
        }

        /// <summary>動画の音を止める。動画の途中でタイトル画面などへ移ると Open は最後まで進まないので、場面が変わったときにも呼ぶ。</summary>
        internal static void StopSound()
        {
            if (_playing != 0)
                AkSoundEngine.StopPlayingID(_playing, 300);
            _playing = 0;
        }

        // 待った時間。メニューを開いて止めている間 (timeScale 0) は数えず、処理が長く止まった直後のコマも 1 コマ分として数える
        private static float Elapsed() => Time.timeScale > 0f ? Mathf.Min(Time.unscaledDeltaTime, 0.1f) : 0f;
    }
}
