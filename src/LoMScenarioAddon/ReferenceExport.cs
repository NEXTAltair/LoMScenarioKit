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
using Mortal.Combat;
using Mortal.Core;
using Mortal.Story;
using OBB.Framework.Data;
using OBB.Framework.Extensions;
using UnityEngine;
using UnityEngine.AddressableAssets;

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

                Plugin.Log.LogInfo($"reference: {scripts.Length} scripts written to {storyDir}");
                WriteNames(dir, ReferenceFiles.NamesFile, Names(checkpoints));
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"reference: export to {dir} failed: {ex}");
            }
        }

        /// <summary>決闘の画面で呼ぶ (決闘の設定・敵・効果は、この画面にしか無い)。自前の決闘と効果を足す前に呼ぶこと。</summary>
        internal static void RunDuels()
        {
            string dir = ReferenceFiles.Folder(Paths.BepInExRootPath);
            try
            {
                Directory.CreateDirectory(dir);
                WriteNames(dir, ReferenceFiles.DuelNamesFile, DuelNames());
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"reference: export to {dir} failed: {ex}");
            }
        }

        private static void WriteNames(string dir, string file, Table names)
        {
            var rows = names.Rows.Where(r => !IsOwn(r[1])).ToList();
            // 表計算ソフトで開いたときに文字化けしないよう、名前の一覧には BOM を付ける
            File.WriteAllLines(Path.Combine(dir, file), rows.Select(r => string.Join(",", r.Select(Quote).ToArray())).ToArray(), new UTF8Encoding(true));
            File.WriteAllText(Path.Combine(dir, "readme.txt"), Notice, new UTF8Encoding(true));
            Plugin.Log.LogInfo($"reference: {rows.Count} names written to {Path.Combine(dir, file)}");
        }

        /// <summary>種類, ID, 今の言語での名前, 覚え書き。</summary>
        private sealed class Table
        {
            public readonly List<string[]> Rows = new List<string[]>();

            public void Add<T>(string kind, IEnumerable<T> list, Func<T, string> id, Func<T, string> nameKey, Func<T, string> note = null) where T : UnityEngine.Object
            {
                foreach (var x in list ?? Enumerable.Empty<T>())
                    if (x != null)
                        Rows.Add(new[] { kind, id(x), nameKey != null ? Text(nameKey(x)) : "", note != null ? note(x) : Note(x) });
            }
        }

        private static Table DuelNames()
        {
            // 前に決闘をしていれば、一覧に自前のものも入っている
            var levels = Resources.FindObjectsOfTypeAll<CombatLevelConfig>().SelectMany(c => c.List)
                .Where(x => x != null && !Plugin.Manifest.Duels.Any(d => d.LevelName == x.name)).ToList();
            var effects = ((CombatStateEffectScriptable[])AccessTools.Field(typeof(CombatStateEffectDatabase), "_items")
                .GetValue(Resources.FindObjectsOfTypeAll<CombatStateEffectDatabase>().First()))
                .Where(x => x != null && !Plugin.Manifest.Effects.Any(e => e.Key == x.Key)).ToList();
            var table = new Table();
            table.Add("duel", levels, x => x.name.Substring("CL_".Length), x => x.EnemyStat != null ? x.EnemyStat.GetNameKey() : "", x => $"{x.Desc} ({(x.EnemyStat != null ? x.EnemyStat.name : "")})");
            table.Add("enemy", levels.Select(x => x.EnemyStat).Distinct(), x => x.name, x => x.GetNameKey(), x => "体力 " + x.DefaultHealth);
            table.Add("duel_character", Resources.FindObjectsOfTypeAll<CombatStat>().Where(x => x.HeadImage != null).GroupBy(x => x.Name).Select(g => g.First()), x => x.Name, x => x.GetNameKey(), x => "");
            table.Add("duel_background", levels.Select(x => x.BackImage).Distinct(), x => x.name, null, x => "");
            table.Add("effect", effects, x => x.Key, x => "CombatSkill/Name/" + x.Key, x => (string)AccessTools.Field(typeof(CombatStateEffectScriptable), "_desc").GetValue(x));
            table.Add("effect_unit", effects.SelectMany(x => x.Units).Distinct(), x => x.name, null, FieldSetter.Describe);
            return table;
        }

        private static Table Names(CheckPointManager checkpoints)
        {
            var player = PlayerStatManagerData.Instance;
            var items = ItemDatabase.Instance;
            var library = LibrarySystem.Instance;
            var table = new Table();
            table.Add("stat", player.Stats.List, x => x.StatType.GetStringValue(), x => "PlayerStat/" + x.StatType.GetStringValue());
            table.Add("affinity", player.Relationships.List, x => x.Type.GetStringValue(), x => "Character/" + x.Type.GetStringValue());
            table.Add("talent", player.Talents.List, x => x.Id, x => x.GetIdKey());
            table.Add("book", items.Books.List, x => x.Id, x => x.GetNameKey());
            table.Add("misc", items.Miscs.List, x => x.Id, x => x.GetNameKey());
            table.Add("special", items.Special.List, x => x.Id, x => x.GetNameKey());
            table.Add("development", PositionEvents.Developments(player), x => x.Key, x => x.GetNameKey(), Developments.Describe);
            table.Add("battle_skill", BattleSkills.Official(player).List, x => x.Key, x => x.GetNameKey(), BattleSkills.Describe);
            table.Add("flag", MissionManagerData.Instance.FlagsCollection.SelectMany(c => c.List), x => x.name, null);
            table.Add("achievement", library.Achievement.List, x => x.name, x => x.GetTitleKey());
            table.Add("ending", library.EndGame.List, x => x.name, x => x.GetTitleKey());
            table.Add("death", library.Dead.List, x => x.name, x => x.GetTitleKey());
            table.Add("cg", library.EndCg.List, x => x.name, x => x.GetDescKey());
            table.Add("condition", Config<ConditionResultConfig>(checkpoints, "_condition").List, x => x.name, null);
            table.Add("switch", Config<SwitchResultConfig[]>(checkpoints, "_switchList").SelectMany(c => c.List), x => x.name, null);
            table.Add("dice", Config<DiceResultConfig>(checkpoints, "_dice").List, x => x.name, x => "DiceHeader/" + x.name);
            table.Add("position", Config<PositionResultConfig>(checkpoints, "_position").List, x => x.name, null);
            var characters = Resources.FindObjectsOfTypeAll<StoryCharacterConfig>().SelectMany(c => c.List).ToList();
            table.Add("character", characters, x => x.Id, x => x.NameKey);
            foreach (var x in characters.Where(x => x != null && !IsOwn(x.Id)))
                foreach (var item in (x.PortraitResourceList ?? new StoryCharaterImageItem[0]).Where(i => i.Mapping != null && !OfficialPortraits.IsOwn(i)))
                    table.Rows.Add(new[] { "portrait", x.Id + "/" + item.Mapping.Value, "", "" });
            table.Add("music", Resources.FindObjectsOfTypeAll<MusicDataCollection>().SelectMany(c => c.List).Where(x => x?.Key != null && !ScenarioAudio.IsOwn(x.Key)), x => x.name, null);
            table.Add("sound", Resources.FindObjectsOfTypeAll<SoundDataCollection>().SelectMany(c => c.List).Where(x => x?.Key != null && !ScenarioAudio.IsOwn(x.Key)), x => x.name, null);
            table.Add("env", Resources.FindObjectsOfTypeAll<EnvSoundDataCollection>().SelectMany(c => c.List).Where(x => x?.Key != null && !ScenarioAudio.IsOwn(x.Key)), x => x.name, null);
            foreach (var key in Addressables.ResourceLocators.SelectMany(l => l.Keys).OfType<string>().Where(k => k.StartsWith("video_", StringComparison.Ordinal)).Distinct())
                table.Rows.Add(new[] { "video", key.Substring("video_".Length), "", "" });
            foreach (var point in MapPoints.OfficialPoints())
                table.Rows.Add(new[] { "map_point", point.Name, "", $"x {point.Transform.anchoredPosition.x:0.#} y {point.Transform.anchoredPosition.y:0.#}" });
            return table;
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
                || m.Items.Any(i => i.Id == id) || m.Developments.Any(d => d.Id == id) || m.BattleSkills.Any(s => s.Id == id)
                || m.Dice.Any(d => d.Id == id) || m.Endings.Any(e => e.Id == id)
                || m.Achievements.Contains(id) || m.Deaths.Contains(id) || m.Cgs.Contains(id);
        }

        private static string Quote(string value)
        {
            value = (value ?? "").Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
            return value.IndexOfAny(new[] { ',', '"' }) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
        }
    }
}
