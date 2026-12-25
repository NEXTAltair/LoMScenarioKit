// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LoMScenarioAddon.Shared;
using Mortal.Battle;
using Mortal.Core;
using UnityEngine;

namespace LoMScenarioAddon
{
    /// <summary>
    /// 集団戦の技能。本編の技能を複製して本編の一覧に足す。選ぶ画面・技能のボタン・使った後の待ち時間は本編の処理。
    /// 技の動きは本編の部品 (Prefab に付いた BattleSkillController) が行うので、部品ごと複製して数値だけを書き換える。
    /// </summary>
    internal static class BattleSkills
    {
        private static readonly SaveSlot[] Slots =
        {
            (GameSave s) => ref s.BattleSkill_1,
            (GameSave s) => ref s.BattleSkill_2,
            (GameSave s) => ref s.BattleSkill_3,
            (GameSave s) => ref s.BattleSkill_4,
        };

        internal static readonly HashSet<string> Added = new HashSet<string>();
        internal static PlayerStatManagerData Player;
        private static Transform _templates;

        // ---- 登録 ----

        /// <summary>セーブの読み込みより前 (起動時の登録) に呼ぶ。</summary>
        internal static void Register(PlayerStatManagerData player)
        {
            if (player == null || Plugin.Manifest == null || Plugin.Manifest.BattleSkills.Count == 0)
                return;
            Player = player;
            var skills = Official(player);
            foreach (var def in Plugin.Manifest.BattleSkills)
                Plugin.Guard($"battle skill '{def.Id}'", () => RegisterOne(skills, def));
        }

        /// <summary>本編の技能の一覧。</summary>
        internal static BattleSkillDataCollection Official(PlayerStatManagerData player)
        {
            return (BattleSkillDataCollection)AccessTools.Field(typeof(PlayerStatManagerData), "_battleSkills").GetValue(player);
        }

        private static void RegisterOne(BattleSkillDataCollection skills, BattleSkillDef def)
        {
            string where = $"battle skill '{def.Id}'";
            var errors = new List<string>();
            var source = skills.GetByKey(def.Base);
            if (source == null)
                errors.Add($"{where}: base skill '{def.Base}' not found");
            if (skills.GetByKey(def.Id) != null)
                errors.Add($"{where}: the game already has a skill with this id, use another one");
            var condition = def.When != null ? PositionEvents.BuildCondition(def.When, where + ".when", errors) : null;
            var prefab = source != null ? BuildPrefab(source, def, where + ".set", errors) : null;
            if (errors.Count > 0)
            {
                foreach (var e in errors)
                    Plugin.Log.LogError(e);
                Plugin.Log.LogError($"{where} is disabled");
                if (prefab != null)
                    UnityEngine.Object.Destroy(prefab);
                return;
            }

            var skill = UnityEngine.Object.Instantiate(source);
            skill.name = "BattleSkill_" + def.Id;
            skill.hideFlags = HideFlags.DontUnloadUnusedAsset;
            CharacterRegistry.SetField(skill, "_key", def.Id);
            CharacterRegistry.SetField(skill, "_prefab", prefab);
            CharacterRegistry.SetField(skill, "_enableCutInUI", true);
            CharacterRegistry.SetField(skill, "_condition", condition != null);
            CharacterRegistry.SetField(skill, "_conditionData", condition != null ? PositionEvents.ConditionData(condition) : null);
            if (def.Cooldown.HasValue)
                CharacterRegistry.SetField(skill, "_cooldownTime", (float)def.Cooldown.Value);
            if (def.Count.HasValue)
                CharacterRegistry.SetField(skill, "_count", def.Count.Value);
            var image = Plugin.Content.GetGrowthImage("battle_skills", def.Id);
            if (image != null)
                CharacterRegistry.SetField(skill, "_icon", image);
            skill.ResetData();
            skills.List.Add(skill);
            Added.Add(def.Id);
            Plugin.Log.LogInfo($"{where} registered from {def.Base} (cooldown={skill.CoolDownTime}, count={skill.Count}, image={image != null})");
        }

        /// <summary>技を使うたびに本編が複製する元。動いていない入れ物の中に置くので、ここにある間は動かず、画面にも出ない。</summary>
        private static GameObject BuildPrefab(BattleSkillData source, BattleSkillDef def, string where, List<string> errors)
        {
            if (_templates == null)
            {
                var holder = new GameObject("LoMScenarioAddon_BattleSkills");
                holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(holder);
                _templates = holder.transform;
            }
            var prefab = UnityEngine.Object.Instantiate(source.Prefab, _templates);
            prefab.name = "BattleSkill_" + def.Id;
            var controller = prefab.GetComponent<BattleSkillController>();
            // 画面いっぱいの演出 (大師兄の技だけが使う) は絵も文字も決まっているので、技能の絵と名前が出る小さいほうにする
            CharacterRegistry.SetField(controller, "_cutIn", false);
            FieldSetter.Apply(controller, def.Set, where, errors);
            return prefab;
        }

        // ---- セーブ (考え方は Developments.Marker を参照) ----

        [HarmonyPostfix]
        [HarmonyPatch(typeof(PlayerStatManagerData), nameof(PlayerStatManagerData.Save))]
        private static void SavePostfix(GameSave gameSave)
        {
            Plugin.Guard("battle_skills (save)", () => HideFromGame(gameSave));
        }

        /// <summary>選んである技能のうち足したものを、空きの形に書き換え、何番目に何を選んでいたかを目印に残す。</summary>
        internal static void HideFromGame(GameSave save)
        {
            for (int i = 0; i < Slots.Length; i++)
            {
                ref string key = ref Slots[i](save);
                if (key == null || !Added.Contains(key))
                    continue;
                save.BattleSkills.Add(new BattleSkillSave { Key = Developments.Marker + key, Level = i + 1, Active = true });
                key = "";
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(ItemDatabase), nameof(ItemDatabase.Load))]
        private static void LoadPostfix(GameSave gameSave)
        {
            Plugin.Guard("battle_skills (load)", () => Restore(gameSave));
        }

        internal static void Restore(GameSave save)
        {
            foreach (var mark in (save.BattleSkills ?? new List<BattleSkillSave>()).Where(s => s.Key.StartsWith(Developments.Marker, StringComparison.Ordinal)))
            {
                string key = mark.Key.Substring(Developments.Marker.Length);
                if (Added.Contains(key))
                    Player.SetPlayerBattleSkill(mark.Level, key);
            }
        }

        // ---- 公式の値の書き出し ----

        /// <summary>公式の技能を、scenario.json の battle_skills と同じ書き方で表す (設定 ExportReference)。</summary>
        internal static string Describe(BattleSkillData skill)
        {
            string cooldown = skill.CoolDownTime.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            var controller = skill.Prefab != null ? skill.Prefab.GetComponent<BattleSkillController>() : null;
            return $"{{ \"cooldown\": {cooldown}, \"count\": {skill.Count}, \"set\": {FieldSetter.Describe(controller ?? new object())} }}";
        }
    }
}
