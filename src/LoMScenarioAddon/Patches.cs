// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System.Collections;
using System.Linq;
using HarmonyLib;
using Lean.Localization;
using Mortal.Core;
using LoMScenarioAddon.Shared;
using Mortal.Story;
using OBB.Framework.Extensions;
using UnityEngine;

namespace LoMScenarioAddon
{
    internal static class Patches
    {
        /// <summary>
        /// 公式の訳が無いキーだけ、シナリオのテキストで埋める。公式・日本語化MODの訳は上書きしない。
        /// </summary>
        [HarmonyPostfix]
        [HarmonyPatch(typeof(LeanLocalization), nameof(LeanLocalization.GetTranslationText))]
        private static void GetTranslationTextPostfix(string name, ref string __result)
        {
            if (!string.IsNullOrEmpty(__result) || name == null || Plugin.Content == null)
                return;
            if (Plugin.Content.TryGetText(name, out var text))
                __result = text;
        }

        private static readonly System.Reflection.FieldInfo LuaEnvironmentField =
            typeof(LuaManager).GetField("_luaEnvironment", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        private static bool _binarizerStoryRedirectPatched;

        /// <summary>
        /// ストーリー画面が開始するシナリオの読み込み。scenario/story/&lt;名前&gt;.lua があればそれを流す。
        /// 公式シナリオ名と同名なら公式を上書きすることになるので、追加シナリオは固有の名前を付けること。
        /// Binarizer 系プラグインも同じメソッドに割り込むので、先に動くよう優先度を上げる。
        /// </summary>
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        [HarmonyPatch(typeof(LuaManager), "ExecuteLuaScript")]
        private static bool ExecuteLuaScriptPrefix(LuaManager __instance, out StoryResolutionScope __state)
        {
            __state = _binarizerStoryRedirectPatched ? new StoryResolutionScope(__instance) : null;
            string name = __instance.ScriptName;
            var env = (Fungus.LuaEnvironment)LuaEnvironmentField.GetValue(__instance);
            LuaApi.Install(env);
            Plugin.Content?.ReloadTexts();
            Plugin.OnStoryScene(CheckPointManager.Instance);
            // 訪問シナリオから本来の行動へ: 差し替えたシナリオ名に戻して本編 (と Binarizer) に任せる
            if (name == Visits.DefaultActivityAlias)
            {
                if (string.IsNullOrEmpty(Visits.LastDefaultScript))
                {
                    Plugin.Log.LogError($"{Visits.DefaultActivityAlias}: no default activity recorded");
                    return true;
                }
                PlayerStatManagerData.Instance.SetStoryScript(Visits.LastDefaultScript);
                Plugin.Log.LogInfo($"story: back to default activity {Visits.LastDefaultScript}");
                return true;
            }
            bool isScenario = TryResolveStory(name, out var story, out var ev, out var code);
            __state?.Record(name, isScenario);
            if (!isScenario)
            {
                if (ev != null)
                    Plugin.Log.LogError($"event '{ev.Id}': scenario/story/{story}.lua not found");
                return true;
            }
            if (ev != null)
                PositionEvents.MarkStarted(ev);
            ScenarioAudio.Prefetch(code);
            Videos.Prefetch(code);
            var fn = env.LoadLuaFunction(code, name + ".LuaScript");
            env.RunLuaFunction(fn, runAsCoroutine: true);
            Plugin.Log.LogInfo(ev != null ? $"story: {story} started by event '{ev.Id}' ({name})" : $"story: {story} started from scenario/story");
            return false;
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(LuaManager), "ExecuteLuaScript")]
        private static void ExecuteLuaScriptFinalizer(StoryResolutionScope __state)
        {
            __state?.Dispose();
        }

        /// <summary>Lua の checkpointmanager.Condition(名前)。scenario.json の conditions にあればそれで判定する。</summary>
        [HarmonyPrefix]
        [HarmonyPatch(typeof(CheckPointManager), nameof(CheckPointManager.Condition))]
        private static bool ConditionPrefix(CheckPointManager __instance, string name, ref bool __result)
        {
            if (!ScenarioConditions.TryEvaluate(__instance, name, out var result))
                return true;
            __result = result;
            return false;
        }

        /// <summary>
        /// Lua の checkpointmanager.Switch(名前)。scenario.json の switches で成立したものがあれば、その番号を返す。
        /// 同じメソッドに割り込む MOD (Binarizer など) より後に動かし、こちらの結果を最後に残す。
        /// </summary>
        [HarmonyPrefix]
        [HarmonyPriority(Priority.Last)]
        [HarmonyPatch(typeof(CheckPointManager), nameof(CheckPointManager.Switch))]
        private static bool SwitchPrefix(CheckPointManager __instance, string name, ref int __result)
        {
            if (!Checkpoints.TrySwitch(__instance, name, out var result))
                return true;
            __result = result;
            return false;
        }

        /// <summary>サイコロ判定の直前に、scenario.json の dice を本編の一覧へ足す。</summary>
        [HarmonyPrefix]
        [HarmonyPatch(typeof(CheckPointManager), nameof(CheckPointManager.Dice))]
        private static void DicePrefix(CheckPointManager __instance, string name)
        {
            Checkpoints.EnsureDice(__instance, name);
        }

        /// <summary>台詞を出す直前に、本編と自前のシナリオが必ず呼ぶ。声と、このシナリオの台詞の印を合わせる。</summary>
        [HarmonyPostfix]
        [HarmonyPatch(typeof(LuaManager), nameof(LuaManager.GetStoryText))]
        private static void GetStoryTextPostfix(string key)
        {
            Plugin.Guard("voices", () => Voices.OnLine(key));
            Plugin.Guard("line_mark", () => LineMark.OnLine(key));
        }

        /// <summary>自前の動画 (videos/&lt;名前&gt;.mp4) なら、本編の代わりに流す。</summary>
        [HarmonyPrefix]
        [HarmonyPatch(typeof(CgVideoPanel), nameof(CgVideoPanel.Open))]
        private static bool CgVideoOpenPrefix(CgVideoPanel __instance, string key, float fadeDuration, ref IEnumerator __result)
        {
            var own = Videos.TryOpen(__instance, key, fadeDuration);
            if (own == null)
                return true;
            __result = own;
            return false;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Mortal.Combat.CombatEnemyController), nameof(Mortal.Combat.CombatEnemyController.SetData))]
        private static void CombatEnemySetDataPostfix(Mortal.Combat.CombatEnemyController __instance, ref IEnumerator __result)
        {
            __result = Duels.WrapEnemySetData(__instance, __result);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Mortal.Combat.CombatCharacterStatusUI), nameof(Mortal.Combat.CombatCharacterStatusUI.Setup))]
        private static void CombatStatusSetupPostfix(Mortal.Combat.CombatCharacterStatusUI __instance, Mortal.Combat.CombatActionController controller, ref IEnumerator __result)
        {
            __result = Duels.WrapStatusSetup(__instance, controller, __result);
        }

        /// <summary>
        /// 背景のキャッシュは言語変更時に消えるため、各読み込みの実行直前に自前画像を補充する。
        /// 表示と公式画像の読み込みは本編のコルーチンに任せる。
        /// </summary>
        [HarmonyPostfix]
        [HarmonyPatch(typeof(StoryViewImage), nameof(StoryViewImage.LoadAsset))]
        private static void StoryViewImageLoadAssetPostfix(StoryViewImage __instance, string name, ref IEnumerator __result)
        {
            __result = StoryBackgrounds.LoadAsset(__instance, name, __result);
        }

        /// <summary>自前のイベント画像だけ専用キーへ変換し、本編の表示処理を実行する。</summary>
        [HarmonyPrefix]
        [HarmonyPatch(typeof(StoryPicture), nameof(StoryPicture.Show))]
        private static void StoryPictureShowPrefix(ref string key)
        {
            StoryPictures.RedirectKey(ref key);
        }

        /// <summary>周回の引き継ぎ「繼承人際」の行を作る直前に、追加キャラの行を足す。</summary>
        [HarmonyPrefix]
        [HarmonyPatch(typeof(FateBonusPanel), "InitSocial")]
        private static void FateBonusInitSocialPrefix(FateBonusPanel __instance)
        {
            SocialInheritance.Extend(__instance);
        }

        /// <summary>汗青書などの件数 (全セーブ共通データ) を読み込む直前に、自前のエンディングカードを登録しておく。</summary>
        [HarmonyPrefix]
        [HarmonyPatch(typeof(LibrarySystem), nameof(LibrarySystem.Load))]
        private static void LibraryLoadPrefix(LibrarySystem __instance)
        {
            Endings.RegisterCards(__instance);
        }

        /// <summary>場所の抽選の直前に、その場所の候補一覧へ追加イベントを足す。</summary>
        [HarmonyPrefix]
        [HarmonyPatch(typeof(CheckPointManager), nameof(CheckPointManager.Position))]
        private static void PositionPrefix(CheckPointManager __instance, string name)
        {
            PositionEvents.EnsureInjected(__instance, name);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(CheckPointManager), nameof(CheckPointManager.Position))]
        private static void PositionPostfix(string name, string __result)
        {
            var ev = PositionEvents.MatchScript(__result);
            if (ev != null)
                Plugin.Log.LogInfo($"position {name}: event '{ev.Id}' was drawn");
        }

        /// <summary>
        /// シナリオ名を scenario/story の Lua に解決する。直接のシナリオ名 (TestStoryKey など) か、
        /// 場所イベントの候補名 (本編が「場所の接頭辞_候補名」にしたもの)。
        /// </summary>
        internal static bool TryResolveStory(string name, out string story, out EventDef ev, out string code)
        {
            story = name;
            ev = null;
            code = null;
            if (string.IsNullOrEmpty(name) || Plugin.Content == null)
                return false;
            // 公式シナリオへの差し込み (patches と endings)
            if (StoryPatches.TryGetPatchedScript(name, out code))
                return true;
            ev = PositionEvents.MatchScript(name);
            if (ev != null)
                story = ev.Story;
            if (!Plugin.Content.TryGetStory(story, out code))
                return false;
            code = StoryTextKeys.Convert(story, code, Plugin.Content);
            return true;
        }

        /// <summary>TryResolveStory が true を返すシナリオか (本文の読み込み・変換はしない)。</summary>
        private static bool IsScenarioScript(string name)
        {
            if (string.IsNullOrEmpty(name) || Plugin.Content == null)
                return false;
            if (StoryPatches.IsTarget(name))
                return true;
            var ev = PositionEvents.MatchScript(name);
            return Plugin.Content.HasStory(ev != null ? ev.Story : name);
        }

        /// <summary>
        /// Binarizer 系プラグインも ExecuteLuaScript に割り込み、前の割り込みが本来の処理を止めても自分の処理を行う。
        /// こちらのシナリオのときは Binarizer 側を飛ばす (同名シナリオの二重実行と「找不到劇情腳本」のログを防ぐ)。
        /// Binarizer が入っていない、または版が違って見つからない場合は何もしない。
        /// </summary>
        internal static void PatchBinarizerStoryRedirect(Harmony harmony)
        {
            var type = AssistantCompatibility.FindLoadedType("Mortal.HookCustomStory");
            var method = type != null ? AccessTools.Method(type, "LuaScriptRedirect") : null;
            if (method == null)
                return;
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(Patches), nameof(SkipBinarizerForOurStory)));
            _binarizerStoryRedirectPatched = true;
            Plugin.Log.LogInfo("Binarizer story redirect found; it is skipped for scenario stories");
        }

        // Binarizer の LuaScriptRedirect(ref LuaManager __instance) は静的メソッドなので、引数は位置 (__0) で受け取る。
        private static bool SkipBinarizerForOurStory(ref LuaManager __0)
        {
            return !StoryResolutionScope.IsScenario(__0, __0 != null ? __0.ScriptName : null, IsScenarioScript);
        }

        /// <summary>
        /// 会話シーンのキャラ定義の検索。追加キャラの ID なら自前の定義を返す (公式側の「未定義」エラーログも出さない)。
        /// </summary>
        [HarmonyPrefix]
        [HarmonyPatch(typeof(StoryCharacterConfig), nameof(StoryCharacterConfig.Get))]
        private static bool StoryCharacterConfigGetPrefix(string id, ref StoryCharacterData __result)
        {
            var data = StoryCharacters.Get(id);
            if (data == null)
                return true;
            __result = data;
            return false;
        }

        /// <summary>会話の画面にキャラを出す準備の直前。公式キャラなら、足した表情を一覧に入れる。</summary>
        [HarmonyPrefix]
        [HarmonyPatch(typeof(StoryCharacterController), nameof(StoryCharacterController.Setup))]
        private static void CharacterSetupPrefix(StoryCharacterData data)
        {
            if (data != null && !StoryCharacters.IsOurs(data))
                Plugin.Guard("portraits", () => OfficialPortraits.Extend(data));
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(StoryCharacterController), nameof(StoryCharacterController.LoadPortrait))]
        private static bool LoadPortraitPrefix(StoryCharacterController __instance, string key, ref IEnumerator __result)
        {
            if (!StoryCharacters.IsOurs(__instance.Data))
                return true;
            StoryCharacters.LoadPortrait(__instance, key);
            __result = StoryCharacters.Empty();
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(StoryCharacterController), nameof(StoryCharacterController.LoadPortraitSync))]
        private static bool LoadPortraitSyncPrefix(StoryCharacterController __instance, string key)
        {
            if (!StoryCharacters.IsOurs(__instance.Data))
                return true;
            StoryCharacters.LoadPortrait(__instance, key);
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(StoryCharacterController), nameof(StoryCharacterController.LoadPortraitAssetByAddressable))]
        private static bool LoadPortraitAssetByAddressablePrefix(StoryCharacterController __instance, StoryCharaterImageItem[] list, ref IEnumerator __result)
        {
            if (!StoryCharacters.IsOurs(__instance.Data))
                return true;
            foreach (var item in list)
                StoryCharacters.LoadPortrait(__instance, item.Mapping.Value);
            __result = StoryCharacters.Empty();
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Fungus.PortraitController), nameof(Fungus.PortraitController.Show), new[] { typeof(Fungus.PortraitOptions) })]
        private static void PortraitShowPrefix(Fungus.PortraitOptions options)
        {
            StoryCharacters.BeforeShow(options);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Fungus.PortraitController), "SetupPortrait")]
        private static void SetupPortraitPostfix(Fungus.PortraitOptions options)
        {
            StoryCharacters.AfterSetupPortrait(options);
        }

        /// <summary>
        /// 社交パネルの Awake がボタン一覧を集める前に、追加キャラのボタンを複製して差し込む。
        /// 並びは Content の GridLayoutGroup が自動で整える。
        /// </summary>
        [HarmonyPrefix]
        [HarmonyPatch(typeof(SocialStatPanel), "Awake")]
        private static void SocialStatPanelAwakePrefix(SocialStatPanel __instance)
        {
            if (!CharacterRegistry.TryRegister())
            {
                Plugin.Log.LogWarning("social panel: characters not registered yet, skip");
                return;
            }

            var buttons = __instance.GetComponentsInChildren<SocialCharacterButton>(true);
            // 複製元は公式の最後のボタン。追加キャラ同士で見た目の枠がそろう。
            var template = buttons.LastOrDefault(b => !CharacterRegistry.IsAdded(b.Data != null ? b.Data.Type.GetStringValue() : null));
            if (template == null)
            {
                Plugin.Log.LogWarning("social panel: no template button found");
                return;
            }

            int added = 0;
            foreach (var pair in CharacterRegistry.Stats)
            {
                var def = CharacterRegistry.GetDef(pair.Key);
                if (def == null || !def.SocialPanel || buttons.Any(b => b.Data == pair.Value))
                    continue;
                var clone = Object.Instantiate(template.gameObject, template.transform.parent);
                clone.name = "Character_" + pair.Key;
                clone.SetActive(true);
                CharacterRegistry.SetField(clone.GetComponent<SocialCharacterButton>(), "_data", pair.Value);
                added++;
            }
            if (added > 0)
                Plugin.Log.LogInfo($"social panel: added {added} button(s) after {template.name} (total={buttons.Length + added})");
        }
    }
}
