// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using LoMScenarioAddon.Shared;
using MoonSharp.Interpreter;
using UnityEngine;

namespace LoMScenarioAddon
{
    /// <summary>
    /// 公式シナリオへの差し込み (scenario.json の patches と endings)。
    /// シナリオを始めるたびに公式の本文とこちらの Lua を読み直して組み立てるので、patches/ の書き換えは次に流したときから効く。
    /// 差し込みの1つが失敗しても、残りの差し込みと公式シナリオはそのまま流す。
    /// </summary>
    internal static class StoryPatches
    {
        /// <summary>公式シナリオの本文の場所 (Resources のパス)。</summary>
        internal const string OfficialFolder = "Story/ChineseTraditional";

        /// <summary>条件付きの差し込みを、名前付きの条件として登録する (差し込んだ Lua から判定するため)。</summary>
        internal static void RegisterConditions(ScenarioManifest manifest)
        {
            foreach (var patch in manifest.Patches.Where(p => p.HasCondition))
                manifest.Conditions[patch.ConditionName] = patch.FullCondition();
        }

        /// <summary>差し込みのあるシナリオか (本文は読まない)。</summary>
        internal static bool IsTarget(string script)
        {
            return Plugin.Manifest != null
                && (Plugin.Manifest.Patches.Any(p => p.Script == script) || (script == Endings.HookScript && Plugin.Manifest.Endings.Count > 0));
        }

        /// <summary>差し込みのあるシナリオなら、差し込んだ本文を返す。</summary>
        internal static bool TryGetPatchedScript(string name, out string code)
        {
            code = null;
            if (!IsTarget(name))
                return false;
            // 公式シナリオを scenario/story の同名ファイルで置き換えていれば、それに差し込む
            bool replaced = Plugin.Content.TryGetStory(name, out var source);
            if (!replaced)
                source = LoadOfficialScript(name);
            if (source == null)
            {
                Plugin.Log.LogError($"script '{name}' could not be read, its patches are ignored");
                return false;
            }

            var insertions = new List<ScriptInsertion>();
            if (name == Endings.HookScript && Plugin.Manifest.Endings.Count > 0)
                insertions.Add(Endings.CreateHook());
            foreach (var patch in Plugin.Manifest.Patches.Where(p => p.Script == name))
            {
                string body = null;
                if (patch.Code != null && !Plugin.Content.TryGetPatchCode(patch.Code, out body))
                {
                    Plugin.Log.LogError($"patch '{patch.Id}': scenario/patches/{patch.Code}.lua not found, skipped");
                    continue;
                }
                if (patch.Story != null && !Plugin.Content.HasStory(patch.Story))
                {
                    Plugin.Log.LogError($"patch '{patch.Id}': scenario/story/{patch.Story}.lua not found, skipped");
                    continue;
                }
                if (body != null)
                    body = StoryTextKeys.Convert("patch_" + patch.Code, body, Plugin.Content);
                insertions.Add(ScriptInsertion.From(patch, body));
            }
            code = Build(name, source, insertions);
            // 目印は書かれたままの本文から探すので、台詞の変換は差し込んだ後に行う
            if (replaced)
                code = StoryTextKeys.Convert(name, code, Plugin.Content);
            return true;
        }

        private static string Build(string name, string source, List<ScriptInsertion> insertions)
        {
            var errors = new List<string>();
            string patched = ScriptPatcher.Apply(source, insertions, errors);
            foreach (var e in errors)
                Plugin.Log.LogError($"{name}: {e}");
            if (SyntaxError(patched, name) == null)
            {
                Plugin.Log.LogInfo($"{name}: {insertions.Count - errors.Count} patch(es) applied");
                return patched;
            }

            // 構文エラーの本文を流すと画面が止まったままになるので、原因の差し込みだけを外す
            var good = new HashSet<ScriptInsertion>();
            string With(params ScriptInsertion[] more) =>
                ScriptPatcher.Apply(source, insertions.Where(i => good.Contains(i) || more.Contains(i)), new List<string>());
            bool Fits(params ScriptInsertion[] more) => SyntaxError(With(more), name) == null;

            // 条件の無い置き換えには、if の行と end の行を別々に差し替えるように、そろって初めて正しくなる組がある。
            // 1つずつでは通らないものは、まとめて入れてみて、だめなら1つか2つ外してみる
            var open = insertions.Where(i => i.Where == PatchPlace.Replace && i.Condition == null).ToList();
            foreach (var insertion in open)
                if (Fits(insertion))
                    good.Add(insertion);
            var rest = open.Where(i => !good.Contains(i)).ToList();
            var choices = new ScriptInsertion[] { null }.Concat(rest).ToList();
            good.UnionWith((from a in choices from b in choices select rest.Where(i => i != a && i != b).ToArray()).FirstOrDefault(Fits) ?? new ScriptInsertion[0]);

            // それ以外はそれだけで閉じた Lua になるので、1つずつ確かめればよい
            foreach (var insertion in insertions.Except(open))
                if (Fits(insertion))
                    good.Add(insertion);
            foreach (var insertion in insertions.Where(i => !good.Contains(i)))
                Plugin.Log.LogError($"{name}: {insertion.Name} is skipped, the script does not compile with it: {SyntaxError(With(insertion), name)}");
            return With();
        }

        /// <summary>構文エラーの内容。無ければ null。</summary>
        private static string SyntaxError(string code, string name)
        {
            try
            {
                new Script(CoreModules.None).LoadString(code, null, name);
                return null;
            }
            catch (InterpreterException ex)
            {
                return ex.DecoratedMessage;
            }
        }

        /// <summary>本編のシナリオ本文。Binarizer 系で外部ファイルに差し替えられていれば、そちらを使う。</summary>
        internal static string LoadOfficialScript(string name)
        {
            try
            {
                var type = AssistantCompatibility.FindLoadedType("Mortal.HookCustomStory");
                var map = type != null ? AccessTools.Field(type, "mapStory")?.GetValue(null) as Dictionary<string, string> : null;
                if (map != null && map.TryGetValue(name, out var path) && File.Exists(path))
                    return File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"Binarizer story map could not be read: {ex.Message}");
            }
            var asset = Resources.Load<TextAsset>(OfficialFolder + "/" + name);
            return asset != null ? asset.text : null;
        }
    }
}
