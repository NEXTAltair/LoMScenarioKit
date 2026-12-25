// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using LoMScenarioAddon.Audio;
using LoMScenarioAddon.Shared;
using Mortal.Core;
using UnityEngine;

namespace LoMScenarioAddon
{
    /// <summary>
    /// BGM・効果音・環境音の追加。
    /// scenario/music|sounds|env/*.(wav|ogg|mp3) から Wwise の SoundBank をその場で組み立てて読み込み、
    /// 本編の名前→キー表 (MusicData / SoundData / EnvSoundData) に足す。
    /// 鳴らすのは本編と同じ Wwise なので、音量スライダー・フェード・曲の切替・StopMusic はすべて本編どおり効く。
    /// Lua: luamanager.PlayMusic("&lt;ファイル名&gt;") / PlaySound / PlayEnvSound。
    ///
    /// wav は最初にまとめて読み込む。ogg と mp3 は展開に時間がかかるので裏で行う (SoundLoader)。
    /// 効果音は最初に全部、曲と環境音はシナリオに名前が出てきたときか、本編が鳴らそうとしたときに用意する。
    /// </summary>
    internal static class ScenarioAudio
    {
        private const string BankName = "LoMScenarioAddon";
        private const string KeyPrefix = "LSA_";

        private sealed class Kind
        {
            public string Folder;
            public string EventPrefix; // 本編の SoundManager が付ける接頭辞
            public string Bus;
            public bool Loop;
            public bool StopBusFirst;
            /// <summary>本編が今鳴らしている (鳴らそうとした) ものの名前が入るフィールド。効果音には無い。</summary>
            public FieldInfo Current;
            public readonly Dictionary<string, SoundFile> Files = new Dictionary<string, SoundFile>();

            private string _lastKey;
            private SoundFile _lastFile;

            /// <summary>今鳴らしているのが、裏で読み込む自前の音ならそれを返す。</summary>
            public SoundFile CurrentFile(SoundManager manager)
            {
                string key = Current?.GetValue(manager) as string;
                if (key != _lastKey)
                {
                    _lastKey = key;
                    _lastFile = key != null && IsOwn(key) && Files.TryGetValue(key.Substring(KeyPrefix.Length), out var file)
                                && AudioFile.IsCompressed(file.Path) ? file : null;
                }
                return _lastFile;
            }
        }

        // 本編の Music_* / Env_* イベントは「同じバスを止めてから再生」、Sound_* は再生だけ
        private static readonly Kind Music = new Kind
        {
            Folder = "music", EventPrefix = "Music_", Bus = "Music", Loop = true, StopBusFirst = true,
            Current = AccessTools.Field(typeof(SoundManager), "_currentMusic"),
        };
        private static readonly Kind Sounds = new Kind { Folder = "sounds", EventPrefix = "Sound_", Bus = "SFX" };
        private static readonly Kind Env = new Kind
        {
            Folder = "env", EventPrefix = "Env_", Bus = "Env", Loop = true, StopBusFirst = true,
            Current = AccessTools.Field(typeof(SoundManager), "_currentEnvSound"),
        };
        private static readonly Kind[] _watched = { Music, Env };

        private static readonly Regex PlayCall =
            new Regex(@"\bPlay(Music|EnvSound)\s*\(\s*[""']([^""'\n]+)[""']", RegexOptions.Compiled);

        private static bool _prepared;
        private static readonly Dictionary<string, ScriptableObject> _data = new Dictionary<string, ScriptableObject>();

        internal static void Configure(string scenarioDir)
        {
            foreach (var kind in new[] { Music, Sounds, Env })
            {
                foreach (var pair in ListFiles(scenarioDir, kind.Folder))
                {
                    string name = pair.Key;
                    if (!ScenarioManifest.IdPattern.IsMatch(name))
                    {
                        Plugin.Log.LogWarning($"audio: '{kind.Folder}/{Path.GetFileName(pair.Value)}' skipped (file names must be lower-case letters, digits and _)");
                        continue;
                    }
                    var file = new SoundFile
                    {
                        Path = pair.Value, EventName = kind.EventPrefix + KeyPrefix + name,
                        Bus = kind.Bus, Loop = kind.Loop, StopBusFirst = kind.StopBusFirst, Keep = kind == Sounds,
                    };
                    if (_watched.Contains(kind))
                        file.Loaded = () => PlayIfCurrent(kind, file);
                    kind.Files.Add(name, file);
                }
            }
        }

        /// <summary>フォルダの音源を、名前 → ファイルで返す。</summary>
        internal static Dictionary<string, string> ListFiles(string scenarioDir, string folder)
        {
            var unused = new List<string>();
            var files = AudioFile.List(Path.Combine(scenarioDir, folder), unused);
            foreach (var path in unused)
                Plugin.Log.LogWarning($"audio: '{folder}/{Path.GetFileName(path)}' is not used ('{Path.GetFileName(files[Path.GetFileNameWithoutExtension(path)])}' has the same name)");
            return files;
        }

        /// <summary>本編の名前→キー表に足した自前の音か (キーで見分ける)。</summary>
        internal static bool IsOwn(string key) => key.StartsWith(KeyPrefix, StringComparison.Ordinal);

        internal static bool HasAny => Music.Files.Count + Sounds.Files.Count + Env.Files.Count > 0;

        /// <summary>場面の読み込みごと。初回に SoundBank を読み込み、名前→キー表に自前の音を足す (足してあれば何もしない)。</summary>
        internal static void OnSceneLoaded()
        {
            if (!HasAny || !AkSoundEngine.IsInitialized())
                return;
            if (!_prepared)
            {
                _prepared = true;
                LoadWaves();
                foreach (var file in Sounds.Files.Values.Where(f => AudioFile.IsCompressed(f.Path)))
                    SoundLoader.Use(file);
                Plugin.Log.LogInfo($"audio: music [{string.Join(", ", Music.Files.Keys)}], sounds [{string.Join(", ", Sounds.Files.Keys)}], env [{string.Join(", ", Env.Files.Keys)}]");
            }
            Register<MusicDataCollection, MusicData>(Music);
            Register<SoundDataCollection, SoundData>(Sounds);
            Register<EnvSoundDataCollection, EnvSoundData>(Env);
        }

        /// <summary>毎フレーム呼ぶ。本編が鳴らそうとしている曲・環境音がまだ読み込まれていなければ、裏で始める。</summary>
        internal static void Tick()
        {
            SoundLoader.Tick();
            var manager = SoundManager.Instance;
            if (manager == null)
                return;
            foreach (var kind in _watched)
            {
                var file = kind.CurrentFile(manager);
                if (file != null)
                    SoundLoader.Use(file);
            }
        }

        // 本編は、読み込みが終わる前にイベントを投げ終えている (その音は鳴っていない)。まだその曲のままなら、もう一度投げる
        private static void PlayIfCurrent(Kind kind, SoundFile file)
        {
            var manager = SoundManager.Instance;
            if (manager != null && kind.CurrentFile(manager) == file)
                AkSoundEngine.PostEvent(file.EventName, manager.gameObject);
        }

        /// <summary>シナリオに名前が出てくる曲と環境音を、鳴らす前に裏で読み込んでおく。</summary>
        internal static void Prefetch(string code)
        {
            foreach (Match m in PlayCall.Matches(code))
                Prefetch(m.Groups[1].Value == "Music" ? Music : Env, m.Groups[2].Value);
        }

        private static void Prefetch(Kind kind, string name)
        {
            if (kind.Files.TryGetValue(name, out var file) && AudioFile.IsCompressed(file.Path))
                SoundLoader.Use(file);
        }

        private static void LoadWaves()
        {
            var builder = new BankBuilder(BankName);
            var added = new List<(Kind Kind, string Name)>();
            foreach (var kind in new[] { Music, Sounds, Env })
            {
                foreach (var pair in kind.Files.Where(p => !AudioFile.IsCompressed(p.Value.Path)).ToList())
                {
                    try
                    {
                        var entry = pair.Value.Read();
                        builder.Add(entry);
                        added.Add((kind, pair.Key));
                        Plugin.Log.LogInfo($"audio: {kind.Folder}/{pair.Key}.wav ({entry.Wav.Channels}ch {entry.Wav.SampleRate}Hz {entry.Wav.Seconds:F1}s{(entry.Wav.SampleChunk != null ? ", loop points" : "")})");
                    }
                    catch (Exception ex)
                    {
                        Plugin.Log.LogError($"audio: {kind.Folder}/{pair.Key}.wav: {ex.Message}");
                        kind.Files.Remove(pair.Key);
                    }
                }
            }
            if (added.Count == 0)
                return;
            string error;
            try
            {
                byte[] bank = builder.Build();
                error = SoundLoader.LoadBank(bank, out uint bankId);
                if (error == null)
                    Plugin.Log.LogInfo($"audio: sound bank loaded ({bank.Length / 1024} KB, id={bankId})");
            }
            catch (Exception ex)
            {
                error = $"failed to build the sound bank: {ex}";
            }
            if (error == null)
                return;
            Plugin.Log.LogError("audio: " + error);
            foreach (var (kind, name) in added)
                kind.Files.Remove(name);
        }

        private static void Register<TCollection, TData>(Kind kind)
            where TCollection : CollectionData<TData>
            where TData : ScriptableObject
        {
            if (kind.Files.Count == 0)
                return;
            foreach (var collection in Resources.FindObjectsOfTypeAll<TCollection>())
            {
                if (collection.List == null)
                    continue;
                foreach (var name in kind.Files.Keys)
                {
                    if (collection.List.Any(x => x != null && x.name == name))
                        continue;
                    collection.List.Add(GetData<TData>(kind, name));
                }
            }
        }

        private static TData GetData<TData>(Kind kind, string name) where TData : ScriptableObject
        {
            string id = kind.Folder + "/" + name;
            if (_data.TryGetValue(id, out var existing))
                return (TData)existing;
            var data = ScriptableObject.CreateInstance<TData>();
            data.name = name;
            data.hideFlags = HideFlags.DontUnloadUnusedAsset;
            // 本編の SoundManager が "Music_" + key のイベントを投げる
            AccessTools.Field(typeof(TData), "_key").SetValue(data, KeyPrefix + name);
            _data[id] = data;
            return data;
        }

        /// <summary>決闘で使う曲・効果音を名前で探す (自前 → 本編の順)。本編のものは、決闘の画面に読み込まれているものだけ見つかる。</summary>
        internal static MusicData FindMusic(string name)
        {
            Prefetch(Music, name);
            return Find<MusicData>(Music, name);
        }

        internal static SoundData FindSound(string name) => Find<SoundData>(Sounds, name);

        private static TData Find<TData>(Kind kind, string name) where TData : ScriptableObject
        {
            // 本編の一覧 (MusicDataCollection など) は会話の画面にしか無いので、読み込まれているデータそのものから探す
            return _prepared && kind.Files.ContainsKey(name)
                ? GetData<TData>(kind, name)
                : Resources.FindObjectsOfTypeAll<TData>().FirstOrDefault(d => d.name == name);
        }
    }
}
