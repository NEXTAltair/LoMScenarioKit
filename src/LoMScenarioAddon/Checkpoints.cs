// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LoMScenarioAddon.Shared;
using Mortal.Core;
using Mortal.Story;
using OBB.Framework.Utils;
using UnityEngine;

namespace LoMScenarioAddon
{
    /// <summary>
    /// scenario.json の switches (番号を返す分岐) と dice (サイコロ判定)。
    /// 分岐は本編の checkpointmanager.Switch の前に調べる。サイコロは本編と同じデータを組み立てて本編の一覧に足し、判定と画面は本編に任せる。
    /// </summary>
    internal static class Checkpoints
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo SwitchListField = typeof(CheckPointManager).GetField("_switchList", Private);
        private static readonly FieldInfo DiceConfigField = typeof(CheckPointManager).GetField("_dice", Private);

        private static readonly Dictionary<string, ConditionResultItem[]> _switches = new Dictionary<string, ConditionResultItem[]>();
        private static readonly Dictionary<string, DiceResultData> _dice = new Dictionary<string, DiceResultData>();

        /// <summary>scenario.json の分岐なら結果を返す。false なら本編の処理に任せる。</summary>
        internal static bool TrySwitch(CheckPointManager manager, string name, out int result)
        {
            result = 0;
            var def = Plugin.Manifest?.Switches.FirstOrDefault(s => s.Name == name);
            if (def == null)
                return false;
            if (!_switches.TryGetValue(name, out var conditions))
                _switches[name] = conditions = BuildSwitch(def);
            for (int i = 0; conditions != null && i < conditions.Length; i++)
            {
                if (!conditions[i].Check())
                    continue;
                result = def.Cases[i].Result;
                return true;
            }
            if (conditions != null && def.Else.HasValue)
            {
                result = def.Else.Value;
                return true;
            }
            // どれも成立しない。公式の分岐なら公式の結果、自前の分岐なら公式の決まりと同じく「条件の数 + 1」
            var official = SwitchListField.GetValue(manager) as SwitchResultConfig[];
            if (official != null && official.Any(c => c != null && c.GetData(name) != null))
                return false;
            result = def.Cases.Count + 1;
            return true;
        }

        private static ConditionResultItem[] BuildSwitch(SwitchDef def)
        {
            var errors = new List<string>();
            var conditions = def.Cases.Select((c, i) => PositionEvents.BuildCondition(c.When, $"switch '{def.Name}'.cases[{i}].when", errors)).ToArray();
            if (errors.Count == 0)
                return conditions;
            foreach (var e in errors)
                Plugin.Log.LogError(e);
            Plugin.Log.LogError($"switch '{def.Name}' is disabled");
            return null;
        }

        /// <summary>サイコロ判定を本編の一覧に足す。本編に同名の判定があれば本編を優先する。</summary>
        internal static void EnsureDice(CheckPointManager manager, string name)
        {
            var def = Plugin.Manifest?.Dice.FirstOrDefault(d => d.Id == name);
            if (def == null || !(DiceConfigField.GetValue(manager) is DiceResultConfig config))
                return;
            if (!_dice.TryGetValue(name, out var data))
                _dice[name] = data = BuildDice(def);
            if (data == null || config.List.Contains(data))
                return;
            if (config.List.Any(x => x != null && x.name == name))
            {
                Plugin.Log.LogWarning($"dice '{name}' exists in the game, the game's one is used");
                _dice[name] = null;
                return;
            }
            config.List.Add(data);
        }

        private static DiceResultData BuildDice(DiceDef def)
        {
            var errors = new List<string>();
            var data = ScriptableObject.CreateInstance<DiceResultData>();
            // 見出しのテキストキーは DiceHeader/<name>
            data.name = def.Id;
            data.hideFlags = HideFlags.DontUnloadUnusedAsset;
            CharacterRegistry.SetField(data, "_devNote", "LoMScenarioAddon");
            CharacterRegistry.SetField(data, "_propertyItems", def.Adds.Select((a, i) => BuildAddition(a, $"dice '{def.Id}'.adds[{i}]", errors)).ToList());
            // 最後の範囲は「それ以外」なので、比べるのはその手前まで
            CharacterRegistry.SetField(data, "_resultItems", def.Results.Take(def.Results.Count - 1).Select(BuildRange).ToList());
            if (errors.Count == 0)
                return data;
            foreach (var e in errors)
                Plugin.Log.LogError(e);
            Plugin.Log.LogError($"dice '{def.Id}' is disabled (it always returns 1)");
            return null;
        }

        private static DicePropertyItem BuildAddition(DiceAddDef add, string where, List<string> errors)
        {
            var player = Resources.FindObjectsOfTypeAll<PlayerStatManagerData>().FirstOrDefault();
            var item = new DicePropertyItem();
            // 引き算は、本編と同じく「符号」と「倍率」に分けて持つ (画面の＋と－の印に使われる)
            CharacterRegistry.SetField(item, "_negative", add.Rate < 0);
            CharacterRegistry.SetField(item, "_rate", (float)Math.Abs(add.Rate));
            CharacterRegistry.SetField(item, "_autoHide", add.HideZero);
            bool found = false;
            switch (add.Kind)
            {
                case "stat":
                    found = player != null && EnumUtils.TryParseByStringValue<GameStatType>(add.Id, out var stat)
                        && Assign(item, DicePropertyType.數值, "_stat", player.Stats.Get(stat));
                    break;
                case "affinity":
                    found = player != null && EnumUtils.TryParseByStringValue<RelationshipStatType>(add.Id, out var character)
                        && Assign(item, DicePropertyType.好感度, "_relationship", player.Relationships.Get(character));
                    break;
                case "talent":
                    found = player != null && Assign(item, DicePropertyType.技能, "_talent", player.Talents.Get(add.Id));
                    break;
                case "flag":
                    found = Assign(item, DicePropertyType.旗標, "_flag", PositionEvents.FindFlagPublic(add.Id));
                    break;
            }
            if (!found)
                errors.Add($"{where}: unknown {add.Kind} '{add.Id}'");
            return item;
        }

        private static bool Assign(DicePropertyItem item, DicePropertyType type, string field, UnityEngine.Object target)
        {
            if (target == null)
                return false;
            CharacterRegistry.SetField(item, "_type", type);
            CharacterRegistry.SetField(item, field, target);
            return true;
        }

        private static DiceResultItem BuildRange(DiceRange range)
        {
            var compare = new ValueCompareItem();
            EnumUtils.TryParseByStringValue<StatCompareType>(range.Op, out var op);
            CharacterRegistry.SetField(compare, "_compareOp", op);
            CharacterRegistry.SetField(compare, "_value", range.Value);
            var item = new DiceResultItem();
            CharacterRegistry.SetField(item, "_logicOp", LogicOperatorType.AND);
            CharacterRegistry.SetField(item, "_items", new List<ValueCompareItem> { compare });
            return item;
        }
    }
}
