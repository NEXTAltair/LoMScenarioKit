// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.Linq;

namespace LoMScenarioAddon.Shared
{
    /// <summary>開発項目が上げられる数値 1 つ。</summary>
    internal sealed class DevelopmentEffect
    {
        public string Name;
        /// <summary>合計の上限。本編はこの段階までの表しか持たず、超えると集団戦が例外で止まるものがある。</summary>
        public double? Max;
        /// <summary>武器そのものの数値なら、その数値を持つ項目の種類 (公式の ID の先頭)。null なら、どの種類の項目でも上げられる。</summary>
        public string[] Kinds;

        public static readonly DevelopmentEffect[] All =
        {
            // 決闘
            new DevelopmentEffect { Name = "attack" },
            new DevelopmentEffect { Name = "attack_dice" },
            new DevelopmentEffect { Name = "weapon" },
            new DevelopmentEffect { Name = "weapon_dice" },
            new DevelopmentEffect { Name = "weapon_hit" },
            new DevelopmentEffect { Name = "poison" },
            new DevelopmentEffect { Name = "paralysis" },
            new DevelopmentEffect { Name = "poison_resist" },
            new DevelopmentEffect { Name = "paralysis_resist" },
            new DevelopmentEffect { Name = "block" },
            new DevelopmentEffect { Name = "health" },
            // 集団戦
            new DevelopmentEffect { Name = "battle_damage", Kinds = new[] { "Knife", "Ball", "Trap", "Melee" } },
            new DevelopmentEffect { Name = "battle_critical", Kinds = new[] { "Knife", "Ball", "Melee" }, Max = 1 },
            new DevelopmentEffect { Name = "battle_range", Kinds = new[] { "Ball" } },
            new DevelopmentEffect { Name = "battle_status", Kinds = new[] { "Knife", "Ball" }, Max = 2 },
            new DevelopmentEffect { Name = "battle_poison", Max = 6 },
            new DevelopmentEffect { Name = "battle_paralysis", Max = 6 },
            new DevelopmentEffect { Name = "battle_poison_resist", Max = 5 },
            new DevelopmentEffect { Name = "battle_paralysis_resist", Max = 5 },
            new DevelopmentEffect { Name = "battle_health" },
            new DevelopmentEffect { Name = "battle_defence", Max = 6 },
            new DevelopmentEffect { Name = "battle_dodge", Max = 5 },
            new DevelopmentEffect { Name = "battle_reflect", Max = 5 },
            new DevelopmentEffect { Name = "battle_regen" },
            new DevelopmentEffect { Name = "battle_speed" },
        };

        public static DevelopmentEffect Find(string name) => All.FirstOrDefault(e => e.Name == name);
    }

    /// <summary>この項目へ進める、もとの項目。</summary>
    internal sealed class DevelopmentSource
    {
        /// <summary>公式の項目か、developments で足した項目の ID。</summary>
        public string Id;
        /// <summary>もとの項目に要るレベル。</summary>
        public int Level;
        public Dictionary<string, object> When;
    }

    /// <summary>
    /// 開発項目 (毒術・煉丹・平射・拋射・陷阱・武器・防具)。公式の項目 Base を複製し、ID・絵・レベル・効果を差し替える。
    /// 種類と、集団戦での武器の部品は Base のもの。名前と説明は Equip/Name|Desc/&lt;ID&gt;、絵は developments/&lt;ID&gt;.png (520x520)。
    /// </summary>
    internal sealed class DevelopmentDef
    {
        /// <summary>公式の項目の種類 (ID の先頭)。毒術 Poison、煉丹 Medi、平射 Knife、拋射 Ball、陷阱 Trap、武器 Melee、防具 Cloth。</summary>
        public static readonly string[] Kinds = { "Poison", "Medi", "Knife", "Ball", "Trap", "Melee", "Cloth" };

        public string Id;
        public string Base;
        /// <summary>レベルごとに要る点数。数がレベルの最大になる。</summary>
        public readonly List<int> Points = new List<int>();
        /// <summary>1 点あたりの費用。省略すると Base のまま。</summary>
        public int? Cost;
        /// <summary>要る門派規模 (1〜5)。省略すると Base のまま。</summary>
        public int? SectLevel;
        /// <summary>
        /// 効果の名前 → 値。1 つだけなら最大レベルでの値で、そこまで一定の幅で増える。複数ならレベル 1〜最大の値の表。
        /// null なら Base の効果のまま。書いたときは、書いた効果だけを持つ。
        /// </summary>
        public Dictionary<string, List<double>> Effects;
        /// <summary>空なら開発の画面には出ない (Lua の luamanager.SwapUpgradeItem で持たせる)。</summary>
        public readonly List<DevelopmentSource> From = new List<DevelopmentSource>();
        /// <summary>レベルが最大になったときにもらえる雑物。null なら Base のまま。</summary>
        public Dictionary<string, int> Gives;

        /// <summary>公式の項目の ID から種類を読む (Melee_10 → Melee)。</summary>
        public static string KindOf(string officialId) => Kinds.FirstOrDefault(k => (officialId ?? "").StartsWith(k + "_", StringComparison.Ordinal));
    }

    /// <summary>
    /// 集団戦の技能。公式の技能 Base を複製し、ID・絵・数値を差し替える。動きは Base のもの。
    /// 名前と説明は BattleSkill/Name|Desc/&lt;ID&gt;、絵は battle_skills/&lt;ID&gt;.png (66x172)。
    /// </summary>
    internal sealed class BattleSkillDef
    {
        public string Id;
        public string Base;
        /// <summary>もう一度使えるまでの秒数。</summary>
        public double? Cooldown;
        /// <summary>続けて出す数。</summary>
        public int? Count;
        /// <summary>成り立つ間、集団戦の準備の画面で選べる。null なら Lua (luamanager.SetBattleSkillActive など) で覚えさせる。</summary>
        public Dictionary<string, object> When;
        /// <summary>技能の部品の値の上書き (部品のフィールド名 → 値)。</summary>
        public Dictionary<string, object> Set = new Dictionary<string, object>();
    }

    internal sealed partial class ScenarioManifest
    {
        public readonly List<DevelopmentDef> Developments = new List<DevelopmentDef>();
        public readonly List<BattleSkillDef> BattleSkills = new List<BattleSkillDef>();

        /// <summary>開発項目・集団戦の技能の読み込み。</summary>
        private void LoadGrowthDefs(Dictionary<string, object> root, List<string> warnings)
        {
            foreach (var (obj, id) in Entries(root, "developments", warnings))
            {
                string where = $"development '{id}'";
                var def = new DevelopmentDef { Id = id, Base = GetString(obj, "base") };
                var points = GetList(obj, "points").ToList();
                def.Points.AddRange(points.OfType<double>().Select(p => (int)Math.Round(p)));
                if (DevelopmentDef.KindOf(def.Base) == null || points.Count == 0 || def.Points.Count != points.Count || def.Points.Any(p => p < 1))
                {
                    warnings.Add($"{where} needs 'base' (an official development id such as Melee_10) and 'points' (one number of 1 or more per level), skipped");
                    continue;
                }
                if (obj.ContainsKey("cost"))
                    def.Cost = Math.Max(0, GetInt(obj, "cost", 0));
                if (obj.ContainsKey("sect_level"))
                    def.SectLevel = Clamp(GetInt(obj, "sect_level", 1), 1, 5);
                if (GetObject(obj, "effects") is Dictionary<string, object> effects)
                {
                    def.Effects = new Dictionary<string, List<double>>();
                    foreach (var pair in effects)
                        if (ParseEffect(pair.Key, pair.Value, def.Points.Count, $"{where}: effects.{pair.Key}", warnings) is List<double> values)
                            def.Effects[pair.Key] = values;
                }
                foreach (var item in GetList(obj, "from"))
                {
                    if (!(item is Dictionary<string, object> from) || string.IsNullOrEmpty(GetString(from, "id")))
                        warnings.Add($"{where}: from entries need 'id', skipped");
                    else if (TryGetWhen(from, $"{where}: from '{GetString(from, "id")}'", warnings, out var when))
                        def.From.Add(new DevelopmentSource { Id = GetString(from, "id"), Level = Math.Max(0, GetInt(from, "level", 0)), When = when });
                }
                if (obj.ContainsKey("gives"))
                {
                    def.Gives = new Dictionary<string, int>();
                    foreach (var item in GetList(obj, "gives"))
                    {
                        if (item is Dictionary<string, object> give && !string.IsNullOrEmpty(GetString(give, "id")))
                            def.Gives[GetString(give, "id")] = Math.Max(1, GetInt(give, "count", 1));
                        else
                            warnings.Add($"{where}: gives entries need 'id' (a misc item), skipped");
                    }
                }
                Developments.Add(def);
            }

            foreach (var (obj, id) in Entries(root, "battle_skills", warnings))
            {
                var skill = new BattleSkillDef { Id = id, Base = GetString(obj, "base"), Set = GetObject(obj, "set") ?? new Dictionary<string, object>() };
                if (string.IsNullOrEmpty(skill.Base))
                {
                    warnings.Add($"battle skill '{id}' needs 'base' (an official battle skill id such as girl4), skipped");
                    continue;
                }
                if (obj.ContainsKey("cooldown"))
                    skill.Cooldown = Math.Max(0, GetDouble(obj, "cooldown", 0));
                if (obj.ContainsKey("count"))
                    skill.Count = Clamp(GetInt(obj, "count", 1), 1, 20);
                if (!TryGetWhen(obj, $"battle skill '{id}'", warnings, out skill.When))
                    continue;
                BattleSkills.Add(skill);
            }
        }

        /// <summary>効果の値。数値 1 つか、レベルごとの数値の並び。間違っていれば null。</summary>
        private static List<double> ParseEffect(string name, object value, int levels, string where, List<string> warnings)
        {
            var effect = DevelopmentEffect.Find(name);
            if (effect == null)
            {
                warnings.Add($"{where}: unknown effect (one of {string.Join(" / ", DevelopmentEffect.All.Select(e => e.Name))}), skipped");
                return null;
            }
            var list = value as List<object> ?? new List<object> { value };
            var values = list.OfType<double>().ToList();
            if (values.Count != list.Count || values.Any(v => v < 0) || (value is List<object> && values.Count != levels))
            {
                warnings.Add($"{where}: must be a number of 0 or more, or an array with one number per level ({levels}), skipped");
                return null;
            }
            if (effect.Max.HasValue && values.Any(v => v > effect.Max))
            {
                warnings.Add($"{where}: the game supports up to {effect.Max}, larger values are lowered to it");
                values = values.Select(v => Math.Min(v, effect.Max.Value)).ToList();
            }
            return values;
        }
    }
}
