// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System.Collections.Generic;
using System.Linq;
using LoMScenarioAddon.Shared;

namespace LoMScenarioTool
{
    /// <summary>開発項目と集団戦の技能の検査。</summary>
    internal sealed partial class Validator
    {
        // Lua で持たせたり覚えさせたりしている ID
        private readonly HashSet<string> _swapped = new HashSet<string>();
        private readonly HashSet<string> _learned = new HashSet<string>();

        // DevelopmentDef.Kinds の順。画面に出る種類の名前
        private static readonly string[] KindNames = { "毒術", "煉丹", "平射", "拋射", "陷阱", "武器", "防具" };

        private static string KindName(string kind) => KindNames[System.Array.IndexOf(DevelopmentDef.Kinds, kind)];

        /// <summary>Lua の中での使われ方も見るので、CheckLua の後に呼ぶ。</summary>
        private void CheckGrowth()
        {
            foreach (var d in _m.Developments)
                CheckDevelopment(d);
            foreach (var s in _m.BattleSkills)
                CheckBattleSkill(s);
        }

        private void CheckDevelopment(DevelopmentDef def)
        {
            string where = "developments." + def.Id;
            string kind = DevelopmentDef.KindOf(def.Base);
            RequireText(where, "Equip/Name/" + def.Id);
            RequireText(where, "Equip/Desc/" + def.Id);
            CheckPng($"developments/{def.Id}.png", 520, 520, false);
            Unknown(where, "base の開発項目", def.Base, "development");

            var official = _reference?.Detail("development", def.Base)?["effects"] as Dictionary<string, object>;
            foreach (var pair in def.Effects ?? new Dictionary<string, List<double>>())
            {
                string at = $"{where}.effects.{pair.Key}";
                var kinds = DevelopmentEffect.Find(pair.Key).Kinds;
                if (kinds != null && !kinds.Contains(kind))
                    _r.Error(at, $"武器そのものの数値で、{KindName(kind)}の項目には無い (使えるのは {string.Join("・", kinds.Select(KindName))})");
                else if (kinds != null && official != null && !official.ContainsKey(pair.Key))
                    _r.Error(at, $"base の '{def.Base}' にこの数値が無いので使えない (base を別の項目にする)");
                if (pair.Key == "battle_range" && pair.Value.Contains(0))
                    _r.Warn(at, "0 だと、どの敵にも当たらない");
            }
            if (kind == "Medi" && def.Effects?.Count > 0)
                _r.Warn(where + ".effects", "煉丹の項目は最大のレベルになると 0 に戻るので、上がった数値も元に戻る");

            for (int i = 0; i < def.From.Count; i++)
                CheckSource($"{where}.from[{i}]", def, kind, def.From[i]);
            if (def.From.Count == 0 && !_swapped.Contains(def.Id))
                _r.Warn(where, "手に入れる方法が無い (from に、もとになる項目を書く。または Lua の luamanager.SwapUpgradeItem で持たせる)");
            foreach (var item in def.Gives?.Keys ?? Enumerable.Empty<string>())
                CheckItemId(where + ".gives", item, false);
        }

        private void CheckSource(string where, DevelopmentDef def, string kind, DevelopmentSource from)
        {
            CheckCondition(where + ".when", from.When);
            RequireOwnConditions(where + ".when", from.When, "開発の画面");
            var own = _m.Developments.FirstOrDefault(d => d.Id == from.Id);
            string sourceKind = DevelopmentDef.KindOf(own != null ? own.Base : from.Id);
            int? levels = own != null ? own.Points.Count : (_reference?.Detail("development", from.Id)?["points"] as List<object>)?.Count;
            if (own == null)
                Unknown(where, "もとの開発項目", from.Id, "development");
            if (own == def)
                _r.Error(where, "自分自身からは進めない");
            else if (sourceKind != null && sourceKind != kind)
                _r.Error(where, $"'{from.Id}' は{KindName(sourceKind)}で、base の '{def.Base}' ({KindName(kind)}) と種類が違う (同じ種類の中でしか進めない)");
            else if (from.Level > levels)
                _r.Error(where, $"'{from.Id}' のレベルは {levels} までなので、level {from.Level} には届かない");
            else if (sourceKind == "Medi" && from.Level > 0 && from.Level == levels)
                _r.Error(where, $"'{from.Id}' は煉丹の項目で、最大のレベルになると 0 に戻る。level {from.Level} のままにはならない");
        }

        private void CheckBattleSkill(BattleSkillDef def)
        {
            string where = "battle_skills." + def.Id;
            RequireText(where, "BattleSkill/Name/" + def.Id);
            RequireText(where, "BattleSkill/Desc/" + def.Id);
            CheckPng($"battle_skills/{def.Id}.png", 66, 172, false);
            Unknown(where, "base の技能", def.Base, "battle_skill");
            if (_reference != null && _reference.Has("battle_skill", def.Id))
                _r.Error(where, "本編に同じ ID の技能がある (別の ID にする)");
            CheckCondition(where + ".when", def.When);
            RequireOwnConditions(where + ".when", def.When, "集団戦の準備の画面");
            if (def.When == null && !_learned.Contains(def.Id))
                _r.Warn(where, "覚える方法が無い (when に条件を書く。または Lua の luamanager.SetPlayerBattleSkill で選んだ状態にする)");
            if (_reference?.Detail("battle_skill", def.Base)?["set"] is Dictionary<string, object> fields)
                foreach (var name in def.Set.Keys.Where(n => !fields.ContainsKey(n)))
                    _r.Error(where + ".set", $"'{def.Base}' に '{name}' という値は無い (あるのは {string.Join(" ", fields.Keys)})");
        }

        private void SkillCall(string where, string id)
        {
            _learned.Add(id);
            if (!_m.BattleSkills.Any(s => s.Id == id))
                Unknown(where, "集団戦の技能 (scenario.json の battle_skills)", id, "battle_skill");
        }
    }
}
