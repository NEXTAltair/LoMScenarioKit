// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using LoMScenarioAddon.Shared;
using Mortal.Battle;
using Mortal.Core;
using UnityEngine;

namespace LoMScenarioAddon
{
    /// <summary>セーブの中の、ID を 1 つ覚えておく欄。</summary>
    internal delegate ref string SaveSlot(GameSave save);

    /// <summary>
    /// 錬丹房と鍛冶場の開発項目。本編の項目を複製して本編の一覧に足す。
    /// 開発と強化の画面・費用・持ち替え・レベルのセーブは本編の処理。
    /// 効果の合計は、本編の一覧に足すのではなく、合計を求めるところ (GetSummary) で加える。
    /// 集団戦の一覧は戦場の画面と一緒に読み込まれ、その読み込みの途中で使われるので、後から足しても間に合わない。
    /// </summary>
    internal static class Developments
    {
        /// <summary>
        /// セーブに書く目印。この後ろに ID が付く。本編の一覧に無い ID なので、本編は読み飛ばす。
        /// 足した項目や技能を使っている間のセーブは、本編のものを使っている形で書き、何を使っていたかを目印に残す。
        /// MOD やシナリオを外しても、本編が知らない ID を読んで止まらないようにするため。
        /// </summary>
        internal const string Marker = "LoMScenarioAddon:";

        internal sealed class Own
        {
            public DevelopmentDef Def;
            public UpgradeItemData Item;
            public UpgradeItemData Base;
            /// <summary>効果の名前 → 今のレベルでの値を返す部品。</summary>
            public Dictionary<string, UpgradeItemStatConvertData> Values;
            public Dictionary<string, UpgradeItemStatConvertData> BaseValues;
        }

        /// <summary>開発の画面の 1 行。本編の文 (UpgradeItemRelationDesc/&lt;Key&gt;) に、Effects の値をこの順に入れる。</summary>
        internal sealed class Line
        {
            public readonly string Key;
            public readonly string[] Effects;
            public bool Battle => Effects[0].StartsWith("battle_", StringComparison.Ordinal);

            public Line(string key, params string[] effects)
            {
                Key = key;
                Effects = effects;
            }
        }

        // 画面に出す順。値を 2 つ並べる行を、同じ効果の 1 つだけの行より先に書く
        internal static readonly Line[] Lines =
        {
            new Line("CombatAttack_001", "attack", "attack_dice"),
            new Line("CombatAttack_002", "attack"),
            new Line("CombatAttack_103", "weapon", "weapon_dice"),
            new Line("CombatAttack_101", "weapon"),
            new Line("CombatAttack_102", "weapon_hit"),
            new Line("CombatPoison_001", "poison"),
            new Line("CombatPoison_002", "paralysis"),
            new Line("CombatPoison_003", "poison_resist"),
            new Line("CombatPoison_004", "paralysis_resist"),
            new Line("CombatDefence_001", "block"),
            new Line("CombatDefence_002", "health"),
            new Line("BattleAttack_001", "battle_damage", "battle_critical"), // 武器
            new Line("BattleAttack_101", "battle_damage", "battle_critical"), // 平射
            new Line("BattleAttack_201", "battle_damage", "battle_critical"), // 拋射
            new Line("BattleAttack_301", "battle_damage"),                    // 陷阱
            new Line("BattleAttack_401", "battle_range"),
            new Line("BattleEffect_001", "battle_status"),
            new Line("BattlePoison_001", "battle_poison"),
            new Line("BattlePoison_002", "battle_paralysis"),
            new Line("BattlePoison_003", "battle_poison_resist"),
            new Line("BattlePoison_004", "battle_paralysis_resist"),
            new Line("BattleDefence_001", "battle_health"),
            new Line("BattleDefence_002", "battle_defence"),
            new Line("BattleDefence_003", "battle_regen"),
            new Line("BattleDefence_004", "battle_dodge"),
            new Line("BattleDefence_005", "battle_reflect"),
            new Line("CombatDefence_003", "battle_speed"),
        };

        private static readonly Dictionary<UpgradeItemType, SaveSlot> CurrentItems = new Dictionary<UpgradeItemType, SaveSlot>
        {
            [UpgradeItemType.毒術] = (GameSave s) => ref s.CurrentUpgradePoison1,
            [UpgradeItemType.煉丹] = (GameSave s) => ref s.CurrentUpgradePoison2,
            [UpgradeItemType.平射] = (GameSave s) => ref s.CurrentUpgradeWeapon1,
            [UpgradeItemType.拋射] = (GameSave s) => ref s.CurrentUpgradeWeapon2,
            [UpgradeItemType.陷阱] = (GameSave s) => ref s.CurrentUpgradeWeapon3,
            [UpgradeItemType.武器] = (GameSave s) => ref s.CurrentUpgradeWeapon4,
            [UpgradeItemType.防具] = (GameSave s) => ref s.CurrentUpgradeWeapon5,
        };

        internal static readonly List<Own> Added = new List<Own>();
        /// <summary>公式の項目の値を返す部品 → それが上げる効果。合計の一覧がどの効果のものかは、入っている部品で見分ける。</summary>
        internal static readonly Dictionary<StatConvertData, DevelopmentEffect> OfficialValues = new Dictionary<StatConvertData, DevelopmentEffect>();
        internal static PlayerStatManagerData Player;

        // ---- 登録 ----

        /// <summary>セーブの読み込みより前 (起動時の登録) に呼ぶ。</summary>
        internal static void Register(PlayerStatManagerData player)
        {
            if (player == null || Plugin.Manifest == null || Plugin.Manifest.Developments.Count == 0)
                return;
            Player = player;
            foreach (var item in PositionEvents.Developments(player))
                foreach (var pair in Effects(item))
                    OfficialValues[pair.Value] = DevelopmentEffect.Find(pair.Key);
            foreach (var def in Plugin.Manifest.Developments)
                Plugin.Guard($"development '{def.Id}'", () => RegisterOne(def));
            // 足した項目どうしもつなげるように、全部を足してからつなぐ
            foreach (var own in Added)
                Plugin.Guard($"development '{own.Def.Id}'.from", () => Connect(own));
        }

        private static void RegisterOne(DevelopmentDef def)
        {
            var list = PositionEvents.DevelopmentLists(Player).FirstOrDefault(c => c.Get(def.Base) != null);
            if (list == null)
            {
                Plugin.Log.LogError($"development '{def.Id}': base development '{def.Base}' not found");
                return;
            }
            var errors = new List<string>();
            var source = list.Get(def.Base);
            var item = UnityEngine.Object.Instantiate(source);
            var own = new Own { Def = def, Item = item, Base = source, BaseValues = Effects(source) };
            own.Values = BuildValues(own, errors);
            item.name = "UpgradeItem_" + def.Id;
            item.hideFlags = HideFlags.DontUnloadUnusedAsset;
            CharacterRegistry.SetField(item, "_key", def.Id);
            CharacterRegistry.SetField(item, "_note", "LoMScenarioAddon");
            CharacterRegistry.SetField(item, "_upgradeLevels", def.Points.Select(BuildLevel).ToArray());
            CharacterRegistry.SetField(item, "_combatRelationItem", BuildLines(own, source.CombatRelationItem, false));
            CharacterRegistry.SetField(item, "_battleRelationItem", BuildLines(own, source.BattleRelationItem, true));
            CharacterRegistry.SetField(item, "_evolutionItems", new UpgradeDevelopItem[0]);
            if (def.Cost.HasValue)
                CharacterRegistry.SetField(item, "_costMoney", def.Cost.Value);
            if (def.SectLevel.HasValue)
                CharacterRegistry.SetField(item, "_requiredSectlevel", def.SectLevel.Value);
            if (def.Gives != null)
                CharacterRegistry.SetField(item, "_itemModify", BuildGives(def, errors));
            var image = Plugin.Content.GetGrowthImage("developments", def.Id);
            if (image != null)
                CharacterRegistry.SetField(item, "_icon", image);
            item.Reset();
            if (errors.Count > 0)
            {
                foreach (var e in errors)
                    Plugin.Log.LogError(e);
                Plugin.Log.LogError($"development '{def.Id}' is disabled");
                return;
            }
            list.List.Add(item);
            Added.Add(own);
            Plugin.Log.LogInfo($"development '{def.Id}' registered from {def.Base} ({item.ItemType}, levels={item.LevelCounts}, effects=[{string.Join(", ", own.Values.Keys)}], image={image != null})");
        }

        /// <summary>項目が上げる効果と、その値を返す部品。一覧には他の MOD の項目も入っていることがあり、欄が空のことがある。</summary>
        private static Dictionary<string, UpgradeItemStatConvertData> Effects(UpgradeItemData item)
        {
            var found = new Dictionary<string, UpgradeItemStatConvertData>();
            foreach (var row in (item.CombatRelationItem ?? new UpgradeRelationItem[0]).Concat(item.BattleRelationItem ?? new UpgradeRelationItem[0]))
            {
                var values = Values(row) ?? new UpgradeItemStatConvertData[0];
                var effects = Lines.FirstOrDefault(l => l.Key == Key(row))?.Effects ?? new string[0];
                for (int i = 0; i < Math.Min(values.Length, effects.Length); i++)
                    found[effects[i]] = values[i];
            }
            return found;
        }

        private static Dictionary<string, UpgradeItemStatConvertData> BuildValues(Own own, List<string> errors)
        {
            var built = new Dictionary<string, UpgradeItemStatConvertData>();
            foreach (var pair in own.BaseValues)
            {
                if (own.Def.Effects == null)
                    built[pair.Key] = BuildValue(own.Item, pair.Key, Curve(pair.Value));
                else if (DevelopmentEffect.Find(pair.Key).Kinds != null)
                    built[pair.Key] = BuildValue(own.Item, pair.Key, Flat(Curve(pair.Value).Evaluate(0))); // 武器そのものの数値。書いていなければレベル 0 の値のまま
            }
            foreach (var pair in own.Def.Effects ?? new Dictionary<string, List<double>>())
            {
                float start = 0;
                if (DevelopmentEffect.Find(pair.Key).Kinds != null)
                {
                    if (!own.BaseValues.TryGetValue(pair.Key, out var original))
                    {
                        errors.Add($"development '{own.Def.Id}': base '{own.Def.Base}' has no {pair.Key}");
                        continue;
                    }
                    start = Curve(original).Evaluate(0);
                }
                built[pair.Key] = BuildValue(own.Item, pair.Key, Books.TableCurve(start, pair.Value));
            }
            return built;
        }

        private static UpgradeItemStatConvertData BuildValue(UpgradeItemData item, string name, AnimationCurve curve)
        {
            var value = ScriptableObject.CreateInstance<UpgradeItemStatConvertData>();
            value.name = $"{item.name}_{name}";
            value.hideFlags = HideFlags.DontUnloadUnusedAsset;
            CharacterRegistry.SetField(value, "_statData", item);
            CharacterRegistry.SetField(value, "_curve", curve);
            return value;
        }

        private static UpgradeRelationItem[] BuildLines(Own own, UpgradeRelationItem[] original, bool battle)
        {
            var built = new List<UpgradeRelationItem>();
            var shown = new HashSet<string>();
            void Add(string key, IEnumerable<string> effects)
            {
                var row = new UpgradeRelationItem();
                CharacterRegistry.SetField(row, "_descKey", key);
                CharacterRegistry.SetField(row, "_statConvert", effects
                    .Select(e => own.Values.TryGetValue(e, out var value) ? value : BuildValue(own.Item, e, Flat(0))).ToArray());
                built.Add(row);
                shown.UnionWith(effects);
            }

            // 武器そのものの数値の行は、武器の種類ごとに本編の文が違うので、複製元の行を使う
            foreach (var row in original)
            {
                var effects = own.BaseValues.Where(p => Values(row).Contains(p.Value)).Select(p => p.Key).ToList();
                if (effects.Count > 0 && (own.Def.Effects == null || effects.All(e => DevelopmentEffect.Find(e).Kinds != null)))
                    Add(Key(row), effects);
            }
            foreach (var line in Lines.Where(l => l.Battle == battle))
                if (own.Values.ContainsKey(line.Effects.Last()) && !line.Effects.Any(shown.Contains))
                    Add(line.Key, line.Effects);
            return built.ToArray();
        }

        private static UpgradeItemLevel BuildLevel(int points)
        {
            var level = new UpgradeItemLevel();
            CharacterRegistry.SetField(level, "_levelPoints", points);
            CharacterRegistry.SetField(level, "_flagModify", new FlagModifyStat[0]);
            CharacterRegistry.SetField(level, "_talents", new PlayerTalentData[0]);
            return level;
        }

        private static UpgradeItemModify[] BuildGives(DevelopmentDef def, List<string> errors)
        {
            var items = Resources.FindObjectsOfTypeAll<ItemDatabase>().FirstOrDefault();
            return def.Gives.Select(pair =>
            {
                var misc = items != null ? items.Miscs.Get(pair.Key) : null;
                if (misc == null)
                    errors.Add($"development '{def.Id}'.gives: unknown misc '{pair.Key}'");
                var give = new UpgradeItemModify();
                CharacterRegistry.SetField(give, "_item", misc);
                CharacterRegistry.SetField(give, "_count", pair.Value);
                return give;
            }).ToArray();
        }

        /// <summary>もとの項目から進めるようにし、もとの項目へ戻れるようにもする (本編の項目もすべて、もとの項目へ戻れる)。</summary>
        private static void Connect(Own own)
        {
            foreach (var from in own.Def.From)
            {
                string where = $"development '{own.Def.Id}'.from '{from.Id}'";
                var errors = new List<string>();
                var source = PositionEvents.Developments(Player).FirstOrDefault(x => x.Key == from.Id);
                if (source == null)
                    errors.Add($"{where}: unknown development");
                else if (source.ItemType != own.Item.ItemType)
                    errors.Add($"{where}: is {source.ItemType}, but base '{own.Def.Base}' is {own.Item.ItemType}");
                var conditions = from.When != null ? new[] { PositionEvents.BuildCondition(from.When, where + ".when", errors) } : new ConditionResultItem[0];
                if (errors.Count > 0)
                {
                    foreach (var e in errors)
                        Plugin.Log.LogError(e);
                    Plugin.Log.LogError($"{where} is ignored");
                    continue;
                }
                AddNext(source, own.Item, from.Level, conditions);
                AddNext(own.Item, source, 0, new ConditionResultItem[0]);
            }
        }

        private static void AddNext(UpgradeItemData item, UpgradeItemData next, int level, ConditionResultItem[] conditions)
        {
            var link = new UpgradeDevelopItem();
            CharacterRegistry.SetField(link, "_nextItem", next);
            CharacterRegistry.SetField(link, "_requiredLevel", level);
            CharacterRegistry.SetField(link, "_conditions", conditions);
            CharacterRegistry.SetField(item, "_evolutionItems", ((UpgradeDevelopItem[])NextItemsField.GetValue(item)).Concat(new[] { link }).ToArray());
        }

        private static readonly System.Reflection.FieldInfo CurveField = AccessTools.Field(typeof(UpgradeItemStatConvertData), "_curve");
        private static readonly System.Reflection.FieldInfo CostField = AccessTools.Field(typeof(UpgradeItemData), "_costMoney");
        private static readonly System.Reflection.FieldInfo NextItemsField = AccessTools.Field(typeof(UpgradeItemData), "_evolutionItems");
        private static readonly System.Reflection.FieldInfo LineKeyField = AccessTools.Field(typeof(UpgradeRelationItem), "_descKey");
        private static readonly System.Reflection.FieldInfo LineValuesField = AccessTools.Field(typeof(UpgradeRelationItem), "_statConvert");

        /// <summary>レベル 0 から最大までの値の曲線 (横は 0〜1)。</summary>
        private static AnimationCurve Curve(UpgradeItemStatConvertData value) => (AnimationCurve)CurveField.GetValue(value);

        private static AnimationCurve Flat(float value) => Books.TableCurve(value, new[] { (double)value });

        private static string Key(UpgradeRelationItem row) => (string)LineKeyField.GetValue(row);

        private static UpgradeItemStatConvertData[] Values(UpgradeRelationItem row) => (UpgradeItemStatConvertData[])LineValuesField.GetValue(row);

        // ---- 効果 ----

        private static bool IsCurrent(Own own) => Player.GetUpgradeItem(own.Item.ItemType)?.Key == own.Def.Id;

        [HarmonyPostfix]
        [HarmonyPatch(typeof(StatConvertCollectionData), nameof(StatConvertCollectionData.GetSummary))]
        private static void GetSummaryPostfix(StatConvertCollectionData __instance, ref float __result)
        {
            if (Added.Count > 0)
                __result = Total(__instance.List, __result);
        }

        /// <summary>本編が求めた合計に、足した項目の分を加える。効果の一覧の倍率はどれも 1 なので、そのまま足してよい。</summary>
        internal static float Total(List<StatConvertData> list, float total)
        {
            DevelopmentEffect effect = null;
            foreach (var value in list)
                if (OfficialValues.TryGetValue(value, out effect))
                    break;
            if (effect == null)
                return total;

            float added = 0;
            foreach (var own in Added)
            {
                if (!own.Values.TryGetValue(effect.Name, out var value))
                    continue;
                if (effect.Kinds == null)
                    added += value.GetResult();
                // 武器そのものの数値は武器ごとに一覧がある。この項目を持っている間は複製元の武器の一覧が使われるので、複製元の値と入れ替える
                else if (list.Contains(own.BaseValues[effect.Name]) && IsCurrent(own))
                    added += value.GetResult() - own.BaseValues[effect.Name].GetResult();
            }
            if (added == 0)
                return total;
            return effect.Max.HasValue ? Math.Min(total + added, (float)effect.Max.Value) : total + added;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(WeaponReferenceData), nameof(WeaponReferenceData.GetItem))]
        private static void GetWeaponPostfix(UpgradeItemType ____itemType, WeaponReferenceItem[] ____items, ref WeaponReferenceItem __result)
        {
            // 一覧に無い ID のとき、本編は何も返さない。代わりの武器を返す MOD があっても、こちらを優先する
            __result = Weapon(____itemType, ____items) ?? __result;
        }

        /// <summary>集団戦で持つ武器の部品。足した項目のものは一覧に無いので、複製元のものを使う。</summary>
        internal static WeaponReferenceItem Weapon(UpgradeItemType type, WeaponReferenceItem[] items)
        {
            var own = Added.FirstOrDefault(o => o.Item.ItemType == type && IsCurrent(o));
            return own != null ? items.FirstOrDefault(x => x.Key == own.Def.Base) : null;
        }

        // ---- セーブ ----

        [HarmonyPostfix]
        [HarmonyPatch(typeof(PlayerStatManagerData), nameof(PlayerStatManagerData.Save))]
        private static void SavePostfix(GameSave gameSave)
        {
            Plugin.Guard("developments (save)", () =>
            {
                foreach (var own in Added)
                    HideFromGame(own, gameSave);
            });
        }

        /// <summary>
        /// この項目を使っているなら、複製元を使っている形に書き換え、複製元の本当の値を目印に残す。
        /// 複製元のレベルは、この項目と同じところまで上げる。元から高ければそのままにする (シナリオを外したときに下がらないように)。
        /// </summary>
        internal static void HideFromGame(Own own, GameSave save)
        {
            ref string current = ref CurrentItems[own.Item.ItemType](save);
            if (current != own.Def.Id)
                return;
            var records = Records(own, save);
            var original = records.First(r => r.Key == own.Def.Base);
            records.Add(new UpgradeItemSave
            {
                Key = Marker + own.Def.Id,
                CurrentLevel = original.CurrentLevel,
                CurrentPoints = original.CurrentPoints,
                AlreadyDevelop = original.AlreadyDevelop,
            });
            int level = Math.Max(0, Math.Min(own.Item.CurrentLevel, HighestLevel(own.Base)));
            if (level > original.CurrentLevel)
            {
                original.CurrentLevel = level;
                original.CurrentPoints = 0;
            }
            original.AlreadyDevelop = true;
            current = own.Def.Base;
        }

        /// <summary>
        /// 本編の読み込みは、開発項目と技能 (PlayerStatManagerData)、任務、持ち物の順に続く。
        /// PlayerStatManagerData.Load には LoMアシスタントが割り込んでいるので、その少し後の、持ち物のところで元に戻す。
        /// </summary>
        [HarmonyPostfix]
        [HarmonyPatch(typeof(ItemDatabase), nameof(ItemDatabase.Load))]
        private static void LoadPostfix(GameSave gameSave)
        {
            Plugin.Guard("developments (load)", () =>
            {
                foreach (var own in Added)
                    Restore(own, gameSave);
            });
        }

        internal static void Restore(Own own, GameSave save)
        {
            // シナリオの更新でレベルの数が減っていると、本編は範囲の外を読んで止まる
            if (own.Item.CurrentLevel > HighestLevel(own.Item))
                own.Item.Setup(HighestLevel(own.Item), 0, own.Item.AlreadyDevelop);
            var original = Records(own, save).FirstOrDefault(r => r.Key == Marker + own.Def.Id);
            if (original == null)
                return;
            own.Base.Setup(original.CurrentLevel, original.CurrentPoints, original.AlreadyDevelop);
            Player.SetCurrentUpgradeItem(own.Item.ItemType, own.Def.Id);
        }

        /// <summary>
        /// セーブに書いてよい一番上のレベル。煉丹の項目は、最大のレベルになるとその場で 0 に戻る。
        /// 最大のまま読み込むと、本編は強化し終えた項目とみなして、もう作らせない。
        /// </summary>
        private static int HighestLevel(UpgradeItemData item) => item.LevelCounts - (item.ItemType == UpgradeItemType.煉丹 ? 1 : 0);

        private static List<UpgradeItemSave> Records(Own own, GameSave save)
        {
            return own.Item.ItemType == UpgradeItemType.毒術 || own.Item.ItemType == UpgradeItemType.煉丹 ? save.PoisonUpgradeItem : save.WeaponUpgradeItem;
        }

        // ---- 公式の値の書き出し ----

        /// <summary>公式の項目を、scenario.json の developments と同じ書き方で表す (設定 ExportReference)。効果はレベル 1 から最大までの値。</summary>
        internal static string Describe(UpgradeItemData item)
        {
            string Numbers(IEnumerable<float> values) => "[" + string.Join(", ", values.Select(v => v.ToString("0.##", CultureInfo.InvariantCulture)).ToArray()) + "]";
            var effects = Effects(item).Select(p => $"\"{p.Key}\": {Numbers(Enumerable.Range(1, item.LevelCounts).Select(level => Curve(p.Value).Evaluate((float)level / item.LevelCounts)))}");
            return $"{{ \"points\": {Numbers(item.UpgradeLevels.Select(l => (float)l.LevelPoints))}, \"cost\": {CostField.GetValue(item)}, \"sect_level\": {item.RequiredSectLevel}, " +
                   $"\"effects\": {{ {string.Join(", ", effects.ToArray())} }} }}";
        }
    }
}
