// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using HarmonyLib;
using LoMScenarioAddon.Shared;
using Mortal.Core;
using Mortal.Story;
using OBB.Framework.Data;
using OBB.Framework.Extensions;
using UnityEngine;

namespace LoMScenarioAddon
{
    /// <summary>
    /// 設定 ExportReference: 公式シナリオの本文と公式の名前の一覧を手元に書き出す。
    /// 差し込みの目印や ID を調べるためのもので、検査ツールもこれを読んで目印と公式の名前を確かめる。
    /// 中身はゲームの著作物なので、scenario フォルダ (配布するもの) の外に置く。
    /// </summary>
    internal static class ReferenceExport
    {
        private const string Notice =
            "このフォルダの中身は、ゲーム「活俠傳」から LoMScenarioAddon が書き出したものです。\r\n" +
            "ゲームの著作物なので、自分のシナリオを作るための資料としてだけ使い、配布物に入れたり公開したりしないでください。\r\n" +
            "消しても構いません。ゲームが更新されたら、書き出し直してください。\r\n";

        /// <summary>会話の画面で呼ぶ (分岐やサイコロの一覧は、この画面にしか無い)。</summary>
        internal static void Run(CheckPointManager checkpoints)
        {
            string dir = ReferenceFiles.Folder(Paths.BepInExRootPath);
            try
            {
                string storyDir = Path.Combine(dir, ReferenceFiles.StoryFolder);
                if (Directory.Exists(storyDir))
                    Directory.Delete(storyDir, true);
                Directory.CreateDirectory(storyDir);
                var scripts = Resources.LoadAll<TextAsset>(StoryPatches.OfficialFolder);
                foreach (var script in scripts)
                    File.WriteAllText(Path.Combine(storyDir, script.name + ".lua"), script.text, new UTF8Encoding(false));

                var rows = Names(checkpoints).Where(r => !IsOwn(r[1])).ToList();
                // 表計算ソフトで開いたときに文字化けしないよう、名前の一覧には BOM を付ける
                File.WriteAllLines(Path.Combine(dir, ReferenceFiles.NamesFile), rows.Select(r => string.Join(",", r.Select(Quote).ToArray())).ToArray(), new UTF8Encoding(true));
                File.WriteAllText(Path.Combine(dir, "readme.txt"), Notice, new UTF8Encoding(true));
                Plugin.Log.LogInfo($"reference: {scripts.Length} scripts and {rows.Count} names written to {dir}");
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"reference: export to {dir} failed: {ex}");
            }
        }

        /// <summary>種類, ID, 今の言語での名前, 開発者の覚え書き。</summary>
        private static IEnumerable<string[]> Names(CheckPointManager checkpoints)
        {
            var player = PlayerStatManagerData.Instance;
            var items = ItemDatabase.Instance;
            var library = LibrarySystem.Instance;
            var rows = new List<string[]>();
            void Add<T>(string kind, IEnumerable<T> list, Func<T, string> id, Func<T, string> nameKey) where T : UnityEngine.Object
            {
                foreach (var x in list ?? Enumerable.Empty<T>())
                    if (x != null)
                        rows.Add(new[] { kind, id(x), nameKey != null ? Text(nameKey(x)) : "", Note(x) });
            }

            Add("stat", player.Stats.List, x => x.StatType.GetStringValue(), x => "PlayerStat/" + x.StatType.GetStringValue());
            Add("affinity", player.Relationships.List, x => x.Type.GetStringValue(), x => "Character/" + x.Type.GetStringValue());
            Add("talent", player.Talents.List, x => x.Id, x => x.GetIdKey());
            Add("book", items.Books.List, x => x.Id, x => x.GetNameKey());
            Add("misc", items.Miscs.List, x => x.Id, x => x.GetNameKey());
            Add("special", items.Special.List, x => x.Id, x => x.GetNameKey());
            Add("development", PositionEvents.Developments(player), x => x.Key, x => "Equip/Name/" + x.Key);
            Add("flag", MissionManagerData.Instance.FlagsCollection.SelectMany(c => c.List), x => x.name, null);
            Add("achievement", library.Achievement.List, x => x.name, x => x.GetTitleKey());
            Add("ending", library.EndGame.List, x => x.name, x => x.GetTitleKey());
            Add("death", library.Dead.List, x => x.name, x => x.GetTitleKey());
            Add("cg", library.EndCg.List, x => x.name, x => x.GetDescKey());
            Add("condition", Config<ConditionResultConfig>(checkpoints, "_condition").List, x => x.name, null);
            Add("switch", Config<SwitchResultConfig[]>(checkpoints, "_switchList").SelectMany(c => c.List), x => x.name, null);
            Add("dice", Config<DiceResultConfig>(checkpoints, "_dice").List, x => x.name, x => "DiceHeader/" + x.name);
            Add("position", Config<PositionResultConfig>(checkpoints, "_position").List, x => x.name, null);
            Add("character", Resources.FindObjectsOfTypeAll<StoryCharacterConfig>().SelectMany(c => c.List), x => x.Id, x => x.NameKey);
            Add("music", Resources.FindObjectsOfTypeAll<MusicDataCollection>().SelectMany(c => c.List).Where(x => !ScenarioAudio.IsOwn(x.Key)), x => x.name, null);
            Add("sound", Resources.FindObjectsOfTypeAll<SoundDataCollection>().SelectMany(c => c.List).Where(x => !ScenarioAudio.IsOwn(x.Key)), x => x.name, null);
            Add("env", Resources.FindObjectsOfTypeAll<EnvSoundDataCollection>().SelectMany(c => c.List).Where(x => !ScenarioAudio.IsOwn(x.Key)), x => x.name, null);
            return rows;
        }

        private static T Config<T>(CheckPointManager checkpoints, string field) where T : class
        {
            return (T)AccessTools.Field(typeof(CheckPointManager), field).GetValue(checkpoints);
        }

        private static string Text(string key)
        {
            return LocalizationManager.Instance.LocaleResolver.GetString(key) ?? "";
        }

        private static string Note(UnityEngine.Object data)
        {
            // 覚え書きの項目は本編のデータの種類ごとにあったりなかったりする
            var field = AccessTools.GetDeclaredFields(data.GetType()).Concat(AccessTools.GetDeclaredFields(data.GetType().BaseType)).FirstOrDefault(f => f.Name == "_devNote");
            return field?.GetValue(data) as string ?? "";
        }

        private static bool IsOwn(string id)
        {
            var m = Plugin.Manifest;
            return id.StartsWith("lsa_done_", StringComparison.Ordinal) || m.Duels.Any(d => d.WonFlag == id)
                || m.Characters.Any(c => c.Id == id) || m.Flags.Any(f => f.Id == id) || m.Talents.Any(t => t.Id == id) || m.Books.Any(b => b.Id == id)
                || m.Items.Any(i => i.Id == id) || m.Dice.Any(d => d.Id == id) || m.Endings.Any(e => e.Id == id)
                || m.Achievements.Contains(id) || m.Deaths.Contains(id) || m.Cgs.Contains(id);
        }

        private static string Quote(string value)
        {
            value = (value ?? "").Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
            return value.IndexOfAny(new[] { ',', '"' }) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
        }
    }
}
