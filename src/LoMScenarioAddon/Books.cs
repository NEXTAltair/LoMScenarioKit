// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System.Collections.Generic;
using System.Linq;
using LoMScenarioAddon.Shared;
using Mortal.Core;
using OBB.Framework.Extensions;
using OBB.Framework.Utils;
using UnityEngine;

namespace LoMScenarioAddon
{
    /// <summary>
    /// 秘笈。本編の秘笈を複製して書籍の一覧 (ItemDatabase.Books) に足す。
    /// 入手 (Lua の AddBook)・所持品と修練の画面・レベルアップ・セーブ (ID) は本編の処理。
    /// 秘笈はレベルと修練の進み具合を自分の中に持つので、本編の秘笈と共有せず必ず複製する。
    /// レベルごとのデータは scenario.json から組み立てる (複製元のデータは複製元の天賦まで付いてくるので使わない)。
    /// </summary>
    internal static class Books
    {
        /// <summary>セーブの読み込みより前 (起動時の登録) に呼ぶ。同じ ID があれば何もしない。</summary>
        internal static void Register(PlayerStatManagerData player)
        {
            var db = Resources.FindObjectsOfTypeAll<ItemDatabase>().FirstOrDefault();
            if (db == null || db.Books == null || player == null || Plugin.Manifest == null)
                return;
            // 修練の条件には、後ろに書いた秘笈も使える。全部を一覧に足してからレベルを組み立て、組み立てられなかったものは最後に外す
            var added = new List<BookDef>();
            foreach (var def in Plugin.Manifest.Books)
                if (Try(def, () => Add(db, def)))
                    added.Add(def);
            var failed = new List<Book>();
            foreach (var def in added)
            {
                var book = (Book)db.Books.Get(def.Id);
                if (!Try(def, () => Build(book, def, player)))
                    failed.Add(book);
            }
            foreach (var book in failed)
                db.Books.List.Remove(book);
        }

        /// <summary>1冊の失敗で、ほかの秘笈の登録を止めない。</summary>
        private static bool Try(BookDef def, System.Func<bool> step)
        {
            try
            {
                return step();
            }
            catch (System.Exception ex)
            {
                Plugin.Log.LogError($"book '{def.Id}' failed: {ex}");
                return false;
            }
        }

        private static bool Add(ItemDatabase db, BookDef def)
        {
            if (db.Books.Get(def.Id) != null)
                return false;
            var baseBook = db.Books.Get(def.Base) as Book;
            if (baseBook == null)
            {
                Plugin.Log.LogError($"book '{def.Id}': base book '{def.Base}' not found");
                return false;
            }
            var book = Object.Instantiate(baseBook);
            book.name = "Book_" + def.Id;
            book.hideFlags = HideFlags.DontUnloadUnusedAsset;
            CharacterRegistry.SetField(book, "_devNote", "LoMScenarioAddon");
            CharacterRegistry.SetField(book, "_id", def.Id);
            db.Books.List.Add(book);
            return true;
        }

        private static bool Build(Book book, BookDef def, PlayerStatManagerData player)
        {
            var errors = new List<string>();
            var levels = def.Levels.Select((lv, i) => BuildLevel(def, i, lv, player, errors)).ToArray();
            if (errors.Count > 0)
            {
                foreach (var e in errors)
                    Plugin.Log.LogError(e);
                Plugin.Log.LogError($"book '{def.Id}' is disabled");
                return false;
            }

            var image = Plugin.Content.GetBookImage(def.Id);
            if (image != null)
                CharacterRegistry.SetField(book, "_image", image);
            CharacterRegistry.SetField(book, "_currentCount", 0);
            CharacterRegistry.SetField(book, "_currentMartialLevel", 0);
            CharacterRegistry.SetField(book, "_currentLevelPoint", 0);
            CharacterRegistry.SetField(book, "_martialLevelData", levels);
            // 複製元に結び付いたもの (能力値加成、入手時の任務処理、分冊) は持ち込まない
            CharacterRegistry.SetField(book, "_relationStatConvert", new BookLevelStatConvertData[0]);
            CharacterRegistry.SetField(book, "_applyMissionStat", new PlayerMissionStat[0]);
            CharacterRegistry.SetField(book, "_partId", new string[0]);
            CharacterRegistry.SetField(book, "_completeId", string.Empty);
            if (def.Tier.HasValue)
                CharacterRegistry.SetField(book, "_martialLevel", def.Tier.Value);
            AddBonus(def, book, levels, player);
            Plugin.Log.LogInfo($"book '{def.Id}' registered from {def.Base} ({book.MartialType}, levels={levels.Length}, image={image != null})");
            return true;
        }

        // 秘笈の画面の「能力値加成」欄の行数 (本編の画面の枠)
        private const int MaxStatRows = 8;

        /// <summary>
        /// 能力値加成。本編と同じく、能力値の上乗せ一覧 (その能力値が参照する「〜加成_秘笈」) に変換データを足し、
        /// 秘笈の画面の欄にも同じデータを載せる。値の表は、レベル i/最大 の位置にちょうどその値が来る折れ線の曲線にする。
        /// </summary>
        private static void AddBonus(BookDef def, Book book, MartialLevelData[] levels, PlayerStatManagerData player)
        {
            if (def.Bonus.Count == 0)
                return;
            // 欄にはレベルアップで上がる能力値の種類も並ぶので、その分を差し引いた数までしか載せない
            int levelupRows = levels.SelectMany(l => l.LevelUpStat)
                .Where(m => m.Stat.StatType == MartialLevelupStatType.角色數值 && m.ModifyValue != 0)
                .Select(m => m.Stat.GetNameKey()).Distinct().Count();
            var converters = new List<BookLevelStatConvertData>();
            foreach (var pair in def.Bonus)
            {
                if (levelupRows + converters.Count >= MaxStatRows)
                {
                    Plugin.Log.LogWarning($"book '{def.Id}': bonus.{pair.Key} dropped (the book panel shows at most {MaxStatRows} stat rows)");
                    continue;
                }
                GameStat stat = EnumUtils.TryParseByStringValue<GameStatType>(pair.Key, out var type) ? player.Stats.Get(type) : null;
                var collections = stat != null
                    ? HarmonyLib.AccessTools.Field(typeof(GameStat), "_statAdditionData").GetValue(stat) as StatConvertCollectionData[]
                    : null;
                var collection = collections?.FirstOrDefault(c => c != null && c.name.EndsWith("_秘笈"));
                if (collection == null)
                {
                    Plugin.Log.LogError($"book '{def.Id}': stat '{pair.Key}' has no martial bonus list (e.g. m-sword, m-fist, m-projectile, dexterity, internal, stamina, life)");
                    continue;
                }

                var converter = ScriptableObject.CreateInstance<BookLevelStatConvertData>();
                converter.name = $"秘笈_{def.Id}_{pair.Key}";
                converter.hideFlags = HideFlags.DontUnloadUnusedAsset;
                CharacterRegistry.SetField(converter, "_book", book);
                CharacterRegistry.SetField(converter, "_relationStat", Reference(MartialLevelupStatType.角色數值, "_stat", stat));
                CharacterRegistry.SetField(converter, "_curve", TableCurve(0, pair.Value.Select(v => (double)v).ToList()));
                collection.List.Add(converter);
                converters.Add(converter);
            }
            CharacterRegistry.SetField(book, "_relationStatConvert", converters.ToArray());
            Plugin.Log.LogInfo($"book '{def.Id}': bonus [{string.Join(", ", def.Bonus.Select(p => p.Key + "=" + string.Join("/", p.Value)))}]");
        }

        /// <summary>(0, start) と (i/N, values[i-1]) を結ぶ折れ線。各点の傾きを前後の区間に合わせ、区間内も直線になるようにする。</summary>
        internal static AnimationCurve TableCurve(float start, IList<double> values)
        {
            int n = values.Count;
            var points = new List<Vector2> { new Vector2(0, start) };
            for (int i = 0; i < n; i++)
                points.Add(new Vector2((float)(i + 1) / n, (float)values[i]));
            var keys = new Keyframe[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                float inSlope = i > 0 ? Slope(points[i - 1], points[i]) : Slope(points[i], points[i + 1]);
                float outSlope = i < points.Count - 1 ? Slope(points[i], points[i + 1]) : inSlope;
                keys[i] = new Keyframe(points[i].x, points[i].y, inSlope, outSlope);
            }
            return new AnimationCurve(keys);
        }

        private static float Slope(Vector2 a, Vector2 b)
        {
            return (b.y - a.y) / (b.x - a.x);
        }

        private static MartialLevelData BuildLevel(BookDef def, int index, BookLevelDef lv, PlayerStatManagerData player, List<string> errors)
        {
            string at = $"book '{def.Id}'.levels[{index}]";
            var stats = new List<MartialModifyStat>();

            foreach (var pair in lv.Stats)
            {
                GameStat stat = EnumUtils.TryParseByStringValue<GameStatType>(pair.Key, out var type) ? player.Stats.Get(type) : null;
                if (stat == null)
                    errors.Add($"{at}: unknown stat '{pair.Key}' (e.g. m-sword, m-fist, dexterity, mental)");
                else
                    stats.Add(Modify(MartialLevelupStatType.角色數值, "_stat", stat, pair.Value));
            }
            foreach (var pair in lv.Talents)
            {
                var talent = player.Talents.Get(pair.Key);
                if (talent == null)
                    errors.Add($"{at}: unknown talent '{pair.Key}'");
                else
                    stats.Add(Modify(MartialLevelupStatType.天賦, "_talent", talent, pair.Value));
            }
            foreach (var pair in lv.Affinity)
            {
                var rel = EnumUtils.TryParseByStringValue<RelationshipStatType>(pair.Key, out var rtype) ? player.Relationships.Get(rtype) : null;
                if (rel == null)
                    errors.Add($"{at}: unknown character '{pair.Key}'");
                else
                    stats.Add(Modify(MartialLevelupStatType.好感度, "_relationship", rel, pair.Value));
            }

            var level = ScriptableObject.CreateInstance<MartialLevelData>();
            level.name = $"{def.Id}_{index + 1}";
            level.hideFlags = HideFlags.DontUnloadUnusedAsset;
            CharacterRegistry.SetField(level, "_points", lv.Points);
            // 条件が空なら常に修練できる
            var condition = ScriptableObject.CreateInstance<MartialLearnCondition>();
            condition.hideFlags = HideFlags.DontUnloadUnusedAsset;
            condition.List.AddRange(lv.Requires.Select(g => BuildRequirements(g, at, player, errors)));
            CharacterRegistry.SetField(level, "_condition", condition);
            CharacterRegistry.SetField(level, "_levelupStats", stats);
            CharacterRegistry.SetField(level, "_consumable", new List<MartialLearnConsumable>());
            return level;
        }

        private static MartialLearnCompareGroup BuildRequirements(List<RequirementDef> group, string at, PlayerStatManagerData player, List<string> errors)
        {
            var built = new MartialLearnCompareGroup();
            CharacterRegistry.SetField(built, "_devNote", "LoMScenarioAddon");
            CharacterRegistry.SetField(built, "_itemList", group.Select(r =>
            {
                var item = new MartialLearnCompareItem();
                EnumUtils.TryParseByStringValue<StatCompareType>(r.Op, out var op);
                CharacterRegistry.SetField(item, "_compareOp", op);
                CharacterRegistry.SetField(item, "_stat", RequiredStat(r, at, player, errors));
                CharacterRegistry.SetField(item, "_value", r.Value);
                return item;
            }).ToArray());
            return built;
        }

        private static MartialStatReference RequiredStat(RequirementDef r, string at, PlayerStatManagerData player, List<string> errors)
        {
            var items = Resources.FindObjectsOfTypeAll<ItemDatabase>().FirstOrDefault();
            MartialStatReference reference = null;
            switch (r.Kind)
            {
                case "stat":
                    if (EnumUtils.TryParseByStringValue<GameStatType>(r.Id, out var stat))
                        reference = Reference(MartialLevelupStatType.角色數值, "_stat", player.Stats.Get(stat));
                    break;
                case "affinity":
                    if (EnumUtils.TryParseByStringValue<RelationshipStatType>(r.Id, out var character))
                        reference = Reference(MartialLevelupStatType.好感度, "_relationship", player.Relationships.Get(character));
                    break;
                case "talent":
                    reference = Reference(MartialLevelupStatType.天賦, "_talent", player.Talents.Get(r.Id));
                    break;
                case "book":
                    reference = Reference(MartialLevelupStatType.書籍, "_book", items.Books.Get(r.Id) as Book);
                    break;
                case "misc":
                    reference = Reference(MartialLevelupStatType.雜物, "_misc", items.Miscs.Get(r.Id) as Misc);
                    break;
                case "special":
                    reference = Reference(MartialLevelupStatType.貴重品, "_specialItem", items.Special.Get(r.Id) as SpecialItem);
                    break;
            }
            if (reference == null)
                errors.Add($"{at}.requires: unknown {r.Kind} '{r.Id}'");
            return reference;
        }

        private static MartialStatReference Reference(MartialLevelupStatType type, string field, Object target)
        {
            if (target == null)
                return null;
            var reference = new MartialStatReference();
            CharacterRegistry.SetField(reference, "_type", type);
            CharacterRegistry.SetField(reference, field, target);
            return reference;
        }

        /// <summary>
        /// 修練画面の条件の文。本編は好感度の条件を判定できるが、画面に出す文を作らない (空の行になる)。
        /// 本編のテキスト表には好感度用の書式があるので、それで文を作る。
        /// </summary>
        [HarmonyLib.HarmonyPostfix]
        [HarmonyLib.HarmonyPatch(typeof(MartialPanel), "GetConditionText", typeof(MartialLearnCompareItem))]
        private static void ConditionTextPostfix(MartialLearnCompareItem item, ref string __result)
        {
            if (item.Stat.StatType != MartialLevelupStatType.好感度 || !string.IsNullOrEmpty(__result))
                return;
            var locale = LocalizationManager.Instance.LocaleResolver;
            __result = string.Format(locale.GetString("MartialCondition/Character"), locale.GetString(item.Stat.GetNameKey()), item.CompareOp.GetStringValue(),
                item.Value, item.Stat.GetValue(), locale.GetString(item.Check() ? "System/AchieveText" : "System/NotAchieveText"));
        }

        private static MartialModifyStat Modify(MartialLevelupStatType type, string field, Object target, int value)
        {
            var modify = new MartialModifyStat();
            CharacterRegistry.SetField(modify, "_stat", Reference(type, field, target));
            CharacterRegistry.SetField(modify, "_value", value);
            return modify;
        }
    }
}
