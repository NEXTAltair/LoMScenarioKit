// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.Mono;
using HarmonyLib;
using LoMScenarioAddon.Shared;
using LoMScenarioAddon.Logging;
using Mortal.Core;
using Mortal.Story;
using UnityEngine;

namespace LoMScenarioAddon
{
    /// <summary>
    /// scenario/ フォルダのシナリオを本体に差し込む。キャラ定義は scenario.json から読む。
    /// </summary>
    [BepInPlugin("lom.scenarioaddon", "LoMScenarioAddon", "2.5.04")]
    [BepInDependency("LOMAssistant", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        internal static BufferedFileLog Log;
        internal static ScenarioContent Content;
        internal static ScenarioManifest Manifest;

        private ConfigEntry<KeyCode> _testStoryKey;
        private ConfigEntry<string> _testStoryName;
        private ConfigEntry<KeyCode> _toggleActiveKey;
        private ConfigEntry<string> _language;
        private static ConfigEntry<bool> _exportReference;
        private static ConfigEntry<bool> _captureEffects;
        private static Plugin _instance;
        private ConfigEntry<bool> _exportDuelReference;
        private ConfigEntry<bool> _checkUpdate;
        private float _nextPoll;
        private readonly Dictionary<string, (int Value, bool Active)> _last = new Dictionary<string, (int, bool)>();

        private void Awake()
        {
            _instance = this;
            Log = LogSettings.Open("Addon", Logger);
            // 試作・確認用のキー。F キーは日本語化 MOD (ルビ F5〜F7、フォント F7〜F12) と Binarizer (F1〜F6)、
            // Ctrl は会話スキップが使うので避ける。配布時に誤爆しないよう既定は無効 (None)。
            _testStoryKey = Config.Bind("Debug", "TestStoryKey", KeyCode.None, "自由行動の画面で押すと TestStoryName のシナリオを始める (例: Home)");
            _testStoryName = Config.Bind("Debug", "TestStoryName", "lsa_test_meet", "TestStoryKey で始めるシナリオ (scenario/story/<名前>.lua)");
            _language = Config.Bind("Text", "Language", "auto",
                "テキストの言語 (text.<言語>.csv)。auto なら日本語化 MOD があれば ja、無ければゲームの言語 (zh-TW / zh-CN / ko)");
            _toggleActiveKey = Config.Bind("Debug", "ToggleActiveKey", KeyCode.None, "追加キャラ全員の「出会い済み」(Active) を切り替える (例: End)");

            _exportReference = Config.Bind("Debug", "ExportReference", false,
                "true にすると、次に会話の画面へ入ったときに公式シナリオの本文と公式の名前の一覧を BepInEx/LoMScenarioAddon/reference へ書き出す (書き出すと false に戻る)。" +
                "ゲームの著作物なので再配布しない");
            _exportDuelReference = Config.Bind("Debug", "ExportDuelReference", false,
                "true にすると、次に決闘の画面へ入ったときに公式の決闘・敵・背景・効果の名前の一覧を同じフォルダへ書き出す (書き出すと false に戻る)");

            _captureEffects = Config.Bind("Debug", "CaptureEffects", false,
                "true にすると、次に会話の画面へ入ったときに本編の演出 (VFX) をコマ画像にして BepInEx/LoMScenarioAddon/reference/effects へ書き出す (始めると false に戻る)。" +
                "数分かかるので、終わったとログに出るまで会話を進めない。制作エディターのプレビューが使う。ゲームの著作物なので再配布しない");

            _checkUpdate = Config.Bind("Title", "CheckUpdate", true,
                "タイトル画面で、シナリオの新しい版が出ているかを GitHub に問い合わせる。シナリオの作者が問い合わせ先を書いているときだけ動く。false にすると通信しない");

            string scenarioDir = Path.Combine(Path.GetDirectoryName(Info.Location), "scenario");
            Manifest = LoadManifest(scenarioDir);
            Endings.RegisterConditions(Manifest);
            StoryPatches.RegisterConditions(Manifest);
            CharacterRegistry.Configure(Manifest);
            Content = ScenarioContent.Load(scenarioDir, Manifest.DefaultLanguage, _language.Value);
            ScenarioAudio.Configure(scenarioDir);
            Voices.Configure(scenarioDir);
            Videos.Configure(scenarioDir);
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) =>
            {
                ScenarioAudio.OnSceneLoaded();
                Voices.Stop();
                Videos.StopSound();
                if (scene.name == "Title")
                    Guard("title_screen", () => TitleScreen.OnTitleScene(_checkUpdate.Value));
                if (scene.name == "Story")
                    Guard("map_points", MapPoints.OnStoryScene);
                if (scene.name == "Combat")
                {
                    if (_exportDuelReference.Value)
                    {
                        _exportDuelReference.Value = false;
                        ReferenceExport.RunDuels();
                    }
                    Effects.Inject();
                    Duels.Inject();
                }
            };
            var harmony = Harmony.CreateAndPatchAll(typeof(Patches), "lom.scenarioaddon");
            harmony.PatchAll(typeof(Visits));
            harmony.PatchAll(typeof(Missions));
            harmony.PatchAll(typeof(Books));
            harmony.PatchAll(typeof(Developments));
            harmony.PatchAll(typeof(BattleSkills));
            Patches.PatchBinarizerStoryRedirect(harmony);
            AssistantCompatibility.Patch(harmony);
            Log.LogInfo($"loaded scenario '{Manifest.Title ?? Manifest.Id ?? "(untitled)"}' with {Manifest.Characters.Count} character(s). " +
                        $"{_testStoryKey.Value} = test story (free mode), {_toggleActiveKey.Value} = toggle active");
        }

        /// <summary>無くても遊べる画面や音の処理。ゲームの更新などで失敗しても、話や他の MOD の処理は止めない。</summary>
        internal static void Guard(string feature, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Log.LogError($"{feature}: {ex}");
            }
        }

        /// <summary>会話の画面に入ったとき。設定されていれば公式データを一度だけ書き出す。</summary>
        internal static void OnStoryScene(CheckPointManager checkpoints)
        {
            if (_captureEffects.Value && _instance != null)
            {
                _captureEffects.Value = false;
                EffectCapture.Start(_instance);
            }
            if (checkpoints == null || !_exportReference.Value)
                return;
            _exportReference.Value = false;
            ReferenceExport.Run(checkpoints);
        }

        private static ScenarioManifest LoadManifest(string scenarioDir)
        {
            string path = Path.Combine(scenarioDir, ScenarioManifest.FileName);
            if (!File.Exists(path))
            {
                Log.LogWarning($"{path} not found");
                return new ScenarioManifest();
            }
            try
            {
                var warnings = new List<string>();
                var manifest = ScenarioManifest.Load(path, warnings);
                foreach (var w in warnings)
                    Log.LogWarning(w);
                return manifest;
            }
            catch (Exception ex)
            {
                Log.LogError($"failed to read scenario.json: {ex.Message}");
                return new ScenarioManifest();
            }
        }

        private void Update()
        {
            ScenarioAudio.Tick();
            Voices.Tick();
            if (Time.unscaledTime >= _nextPoll)
            {
                _nextPoll = Time.unscaledTime + 1f;
                if (!CharacterRegistry.Registered)
                    CharacterRegistry.TryRegister();
                else
                    ReportChanges();
            }

            if (!CharacterRegistry.Registered)
                return;
            if (HotkeyDown(_testStoryKey.Value))
                StartTestStory();
            if (HotkeyDown(_toggleActiveKey.Value))
            {
                foreach (var pair in CharacterRegistry.Stats)
                {
                    pair.Value.SetActive(!pair.Value.Active);
                    Log.LogInfo($"direct SetActive {pair.Key} -> {pair.Value.Active} (reopen the status panel to refresh)");
                }
            }
        }

        private static bool HotkeyDown(KeyCode key) => key != KeyCode.None && Input.GetKeyDown(key)
            && AssistantCompatibility.CanUseHotkey(key);

        private void ReportChanges()
        {
            if (!Log.IsDebugEnabled)
                return;
            foreach (var pair in CharacterRegistry.Stats)
            {
                var now = (pair.Value.Value, pair.Value.Active);
                if (_last.TryGetValue(pair.Key, out var prev) && prev == now)
                    continue;
                string before = _last.ContainsKey(pair.Key) ? prev.Value.ToString() : "-";
                Log.LogDebug($"{pair.Key}: value {before} -> {now.Value}, active={now.Active}");
                _last[pair.Key] = now;
            }
        }

        private void OnApplicationQuit() => Log?.Dispose();

        private void OnDestroy() => Log?.Dispose();

        /// <summary>
        /// 本編の場所イベントと同じく、次のシナリオ名を設定してストーリー画面へ移る。
        /// </summary>
        private void StartTestStory()
        {
            string story = _testStoryName.Value;
            if (LuaManager.Instance != null)
            {
                Log.LogWarning("test story: already in a story scene (use it from free mode)");
                return;
            }
            var controller = SceneController.Instance;
            if (controller == null || controller.IsPrepare || controller.IsLoading)
            {
                Log.LogWarning("test story: scene controller busy or missing");
                return;
            }
            // 本編のシナリオ名 (エンディング分岐の確認用の ch8_6_3_2 など) も指定できる
            if (!Content.HasStory(story))
                Log.LogInfo($"test story: {story} is not in scenario/story, running it as a game script");
            PlayerStatManagerData.Instance.SetStoryScript(story);
            controller.LoadStory();
            Log.LogInfo($"test story: {story} requested");
        }
    }
}
