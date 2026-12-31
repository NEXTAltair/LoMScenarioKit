// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace LoMScenarioAddon.Shared
{
    internal enum PatchPlace { Before, After, Replace }

    /// <summary>
    /// 公式シナリオへの差し込み。Script の本文から At を含む行を探し、その前後に自作の Lua を入れるか、行を置き換える。
    /// </summary>
    internal sealed class PatchDef
    {
        public string Id;
        /// <summary>差し込む公式シナリオの名前 (例: food_menu_001)。</summary>
        public string Script;
        /// <summary>差し込む場所の目印。公式シナリオの1行に含まれる文字列。</summary>
        public string At;
        /// <summary>目印が複数の行にあるとき、上から何番目か (1〜)。省略すると、1行だけに一致しなければならない。</summary>
        public int? Nth;
        public PatchPlace Where = PatchPlace.Before;
        /// <summary>Replace で置き換える行数 (目印の行から数える)。</summary>
        public int Lines = 1;
        /// <summary>差し込む Lua (patches/&lt;名前&gt;.lua)。Story とはどちらか一方。</summary>
        public string Code;
        /// <summary>この場所から移るシナリオ (story/&lt;名前&gt;.lua)。公式シナリオの残りは流れない。</summary>
        public string Story;
        public Dictionary<string, object> When;
        /// <summary>既定 false。true なら一度きり (フラグ OnceFlag で管理)。</summary>
        public bool Once;

        public string OnceFlag => "lsa_done_" + Id;
        /// <summary>差し込んだ Lua の先頭で判定する条件名 (checkpointmanager.Condition)。When も Once も無ければ使わない。</summary>
        public string ConditionName => "lsa_patch_" + Id;
        public bool HasCondition => When != null || Once;

        /// <summary>When と「まだ起きていない」をまとめた条件。</summary>
        public Dictionary<string, object> FullCondition()
        {
            if (!Once)
                return When;
            var items = new List<object>
            {
                new Dictionary<string, object>
                {
                    ["left"] = new Dictionary<string, object> { ["flag"] = OnceFlag }, ["op"] = "=", ["right"] = 0d,
                },
            };
            if (When != null)
                items.Add(When);
            return new Dictionary<string, object> { ["items"] = items };
        }
    }

    internal sealed class SwitchCaseDef
    {
        public Dictionary<string, object> When;
        public int Result;
    }

    /// <summary>
    /// 番号を返す分岐。Lua: checkpointmanager.Switch("名前")。Cases を上から調べ、最初に成立したものの Result を返す。
    /// どれも成立しないとき: Else があればその値。無ければ、公式と同じ名前なら公式の結果、自前の名前なら Cases の数 + 1 (公式の決まりと同じ)。
    /// </summary>
    internal sealed class SwitchDef
    {
        public string Name;
        public readonly List<SwitchCaseDef> Cases = new List<SwitchCaseDef>();
        public int? Else;
    }

    /// <summary>サイコロ判定の加算。出目に「値 × Rate」を足す。</summary>
    internal sealed class DiceAddDef
    {
        /// <summary>stat / affinity / talent / flag</summary>
        public string Kind;
        public string Id;
        public double Rate = 1;
        /// <summary>true なら、値が 0 のときは画面の内訳に出さない。</summary>
        public bool HideZero;
    }

    /// <summary>サイコロ判定の結果の範囲 (例: "&lt;=20")。</summary>
    internal sealed class DiceRange
    {
        private static readonly Regex Pattern = new Regex(@"^\s*(=|!=|<=|>=|<|>)\s*(-?\d{1,6})\s*$");

        public string Op;
        public int Value;
        public string Label => Op + Value.ToString(CultureInfo.InvariantCulture);

        public static DiceRange Parse(string text)
        {
            var m = text != null ? Pattern.Match(text) : Match.Empty;
            return m.Success ? new DiceRange { Op = m.Groups[1].Value, Value = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) } : null;
        }

        public bool Contains(int total)
        {
            switch (Op)
            {
                case "=": return total == Value;
                case "!=": return total != Value;
                case "<": return total < Value;
                case "<=": return total <= Value;
                case ">": return total > Value;
                default: return total >= Value;
            }
        }
    }

    /// <summary>
    /// サイコロ判定。Lua: local r = lsa.dice("ID", { "選択肢1", "選択肢2" }) (r は Results の何番目か)。
    /// 見出しは DiceHeader/&lt;ID&gt;。
    /// </summary>
    internal sealed class DiceDef
    {
        /// <summary>結果の数の上限。本編の判定画面は 4 つまで (効果音も 4 種類) で作られている。</summary>
        public const int MaxResults = 4;

        public string Id;
        /// <summary>出目の最大 (0〜Sides)。公式の判定と同じ 99 が既定。</summary>
        public int Sides = 99;
        public readonly List<DiceAddDef> Adds = new List<DiceAddDef>();
        /// <summary>上から順に合計値と比べる。最後の1つは、それより上のどれにも入らないときの結果にもなる。</summary>
        public readonly List<DiceRange> Results = new List<DiceRange>();

        /// <summary>合計値がどの結果になるか (1〜)。公式の判定と同じ順序で調べる。</summary>
        public int Resolve(int total)
        {
            for (int i = 0; i < Results.Count - 1; i++)
                if (Results[i].Contains(total))
                    return i + 1;
            return Results.Count;
        }
    }

    /// <summary>秘笈の修練条件 1 つ。「種類 Kind の ID の値」を Value と比べる。</summary>
    internal sealed class RequirementDef
    {
        /// <summary>stat / affinity / talent / book / misc / special。本編の修練画面が表示できる種類。</summary>
        public static readonly string[] Kinds = { "stat", "affinity", "talent", "book", "misc", "special" };

        public string Kind;
        public string Id;
        public string Op;
        public int Value;
    }

    /// <summary>
    /// 雑物・貴重品。Lua: statmodifymanager.AddMisc / AddSpecial("ID", 数)。
    /// 名前などは Misc|Special/Title|Name|Desc/&lt;ID&gt;、絵は items/&lt;ID&gt;.png (312x300)。
    /// </summary>
    internal sealed class ItemDef
    {
        public string Id;
        /// <summary>true なら貴重品 (special)、false なら雑物 (misc)。</summary>
        public bool Special;
        /// <summary>絵と値段を借りる公式の品 (同じ種類の ID)。省略すると items/&lt;ID&gt;.png だけを使う。</summary>
        public string Base;
        public int? Cost;

        public string Kind => Special ? "special" : "misc";
        public string TextPrefix => Special ? "Special" : "Misc";
    }

    /// <summary>
    /// 自動イベント。自由行動へ移るとき、日付と条件がそろっていれば Story を始める。一度きり (フラグ OnceFlag で管理)。
    /// </summary>
    internal sealed class MissionDef
    {
        public string Id;
        public string Story;
        public Dictionary<string, object> When;
        /// <summary>[年, 月, 旬]。省略すると制限なし。</summary>
        public int[] From;
        public int[] To;

        public string OnceFlag => "lsa_done_" + Id;
    }

    internal sealed partial class ScenarioManifest
    {
        public readonly List<PatchDef> Patches = new List<PatchDef>();
        public readonly List<SwitchDef> Switches = new List<SwitchDef>();
        public readonly List<DiceDef> Dice = new List<DiceDef>();
        public readonly List<ItemDef> Items = new List<ItemDef>();
        public readonly List<MissionDef> Missions = new List<MissionDef>();
        /// <summary>風雲史の項目のキー。Lua: runwait(statmodifymanager.AddAchievementLib("&lt;キー&gt;"))。絵は achievements/&lt;キー&gt;.png。</summary>
        public readonly List<string> Achievements = new List<string>();

        /// <summary>差し込み・分岐・サイコロ・持ち物・自動イベントの読み込み。eventIds は1回きりのフラグ名を共有する ID。</summary>
        private void LoadStoryDefs(Dictionary<string, object> root, HashSet<string> eventIds, List<string> warnings)
        {
            foreach (var item in GetList(root, "patches"))
            {
                var obj = item as Dictionary<string, object>;
                string id = obj != null ? GetString(obj, "id") : null;
                if (id == null || !IdPattern.IsMatch(id) || !eventIds.Add(id))
                {
                    warnings.Add($"patch id '{id}' is invalid or duplicated (ids are shared with events and visits), skipped");
                    continue;
                }
                var patch = new PatchDef
                {
                    Id = id,
                    Script = GetString(obj, "script"),
                    At = GetString(obj, "at"),
                    Code = GetString(obj, "code"),
                    Story = GetString(obj, "story"),
                    Once = GetBool(obj, "once", false),
                    Lines = GetInt(obj, "lines", 1),
                    Nth = obj.ContainsKey("nth") ? GetInt(obj, "nth", 0) : (int?)null,
                };
                string place = GetString(obj, "where") ?? "before";
                if (string.IsNullOrEmpty(patch.Script) || string.IsNullOrEmpty(patch.At) || string.IsNullOrEmpty(patch.Code) == string.IsNullOrEmpty(patch.Story))
                {
                    warnings.Add($"patch '{id}' needs 'script', 'at' and either 'code' or 'story', skipped");
                    continue;
                }
                if (!Enum.TryParse(place, true, out patch.Where) || !Enum.IsDefined(typeof(PatchPlace), patch.Where))
                {
                    warnings.Add($"patch '{id}': 'where' must be before, after or replace, skipped");
                    continue;
                }
                if (patch.Lines < 1 || (patch.Lines > 1 && patch.Where != PatchPlace.Replace) || patch.Nth < 1)
                {
                    warnings.Add($"patch '{id}': 'nth' and 'lines' must be 1 or more ('lines' is for replace only), skipped");
                    continue;
                }
                if (!TryGetWhen(obj, $"patch '{id}'", warnings, out patch.When))
                    continue;
                Patches.Add(patch);
            }

            if (GetObject(root, "switches") is Dictionary<string, object> switches)
            {
                foreach (var pair in switches)
                {
                    var obj = pair.Value as Dictionary<string, object>;
                    var def = new SwitchDef { Name = pair.Key };
                    if (obj != null && obj.TryGetValue("else", out var other) && other is double od)
                        def.Else = (int)Math.Round(od);
                    int index = 0;
                    foreach (var c in obj != null ? GetList(obj, "cases") : Enumerable.Empty<object>())
                    {
                        index++;
                        if (c is Dictionary<string, object> co && GetObject(co, "when") is Dictionary<string, object> when)
                            def.Cases.Add(new SwitchCaseDef { When = when, Result = GetInt(co, "result", index) });
                        else
                            warnings.Add($"switch '{pair.Key}': cases[{index - 1}] needs 'when', skipped");
                    }
                    if (pair.Key.Length == 0 || def.Cases.Count == 0)
                    {
                        warnings.Add($"switch '{pair.Key}' needs a non-empty 'cases' array, skipped");
                        continue;
                    }
                    Switches.Add(def);
                }
            }

            foreach (var (obj, id) in Entries(root, "dice", warnings))
            {
                var dice = new DiceDef { Id = id, Sides = Clamp(GetInt(obj, "sides", 99), 1, 9999) };
                foreach (var a in GetList(obj, "adds"))
                {
                    var ao = a as Dictionary<string, object>;
                    string kind = ao != null ? new[] { "stat", "affinity", "talent", "flag" }.FirstOrDefault(k => GetString(ao, k) != null) : null;
                    if (kind == null)
                    {
                        warnings.Add($"dice '{id}': adds entries need one of stat / affinity / talent / flag, skipped");
                        continue;
                    }
                    dice.Adds.Add(new DiceAddDef
                    {
                        Kind = kind,
                        Id = GetString(ao, kind),
                        Rate = ao.TryGetValue("rate", out var rate) && rate is double rd ? rd : 1,
                        HideZero = GetBool(ao, "hide_zero", false),
                    });
                }
                var results = GetList(obj, "results").Select(r => DiceRange.Parse(r as string)).ToList();
                if (results.Count < 2 || results.Count > DiceDef.MaxResults || results.Contains(null))
                {
                    warnings.Add($"dice '{id}': 'results' must have 2 to {DiceDef.MaxResults} ranges such as \"<=20\", skipped");
                    continue;
                }
                dice.Results.AddRange(results);
                Dice.Add(dice);
            }

            foreach (var (obj, id) in Entries(root, "items", warnings))
            {
                string kind = GetString(obj, "kind") ?? "misc";
                if (kind != "misc" && kind != "special")
                {
                    warnings.Add($"item '{id}': 'kind' must be misc or special, skipped");
                    continue;
                }
                Items.Add(new ItemDef
                {
                    Id = id,
                    Special = kind == "special",
                    Base = GetString(obj, "base"),
                    Cost = obj.ContainsKey("cost") ? Math.Max(0, GetInt(obj, "cost", 0)) : (int?)null,
                });
            }

            foreach (var (obj, id) in Entries(root, "missions", warnings))
            {
                if (!eventIds.Add(id))
                {
                    warnings.Add($"mission id '{id}' is duplicated (ids are shared with events, visits and patches), skipped");
                    continue;
                }
                var mission = new MissionDef
                {
                    Id = id,
                    Story = GetString(obj, "story"),
                };
                if (string.IsNullOrEmpty(mission.Story) || !TryGetDate(obj, "from", out mission.From) || !TryGetDate(obj, "to", out mission.To))
                {
                    warnings.Add($"mission '{id}' needs 'story'; 'from' and 'to' must be [year, month(1-12), stage(1-3)], skipped");
                    continue;
                }
                if (!TryGetWhen(obj, $"mission '{id}'", warnings, out mission.When))
                    continue;
                Missions.Add(mission);
            }

            foreach (var item in GetList(root, "achievements"))
            {
                string id = item as string;
                if (id == null || !IdPattern.IsMatch(id) || Achievements.Contains(id))
                    warnings.Add($"achievements id '{id}' is invalid or duplicated, skipped");
                else
                    Achievements.Add(id);
            }
        }

        /// <summary>
        /// 秘笈の修練条件。書き方は when と同じだが、本編の修練画面に出せる形に限る:
        /// 左は RequirementDef.Kinds のどれか、右は数値、入れ子は AND の中の OR を 1 段だけ。
        /// </summary>
        private static void LoadRequirements(Dictionary<string, object> requires, List<List<RequirementDef>> groups, string where, List<string> warnings)
        {
            var items = requires != null ? GetList(requires, "items").Select(i => i as Dictionary<string, object>).ToList() : null;
            if (items == null || items.Count == 0 || items.Contains(null))
            {
                warnings.Add($"{where}: must be {{\"items\": [ ... ]}} with at least one comparison, ignored");
                return;
            }
            bool any = string.Equals(GetString(requires, "logic"), "OR", StringComparison.OrdinalIgnoreCase);
            var shared = new List<RequirementDef>();
            foreach (var item in items)
            {
                bool nested = item.ContainsKey("items");
                if (nested && (any || !string.Equals(GetString(item, "logic"), "OR", StringComparison.OrdinalIgnoreCase)))
                {
                    warnings.Add($"{where}: only an OR group inside AND can be nested, that group is ignored");
                    continue;
                }
                var group = any ? shared : new List<RequirementDef>();
                foreach (var entry in nested ? GetList(item, "items") : new object[] { item })
                {
                    var requirement = ParseRequirement(entry as Dictionary<string, object>);
                    if (requirement != null)
                        group.Add(requirement);
                    else
                        warnings.Add($"{where}: a comparison needs left (one of {string.Join(" / ", RequirementDef.Kinds)}), op and a number on the right, ignored");
                }
                if (!any && group.Count > 0)
                    groups.Add(group);
            }
            if (shared.Count > 0)
                groups.Add(shared);
        }

        private static RequirementDef ParseRequirement(Dictionary<string, object> item)
        {
            var left = item != null ? GetObject(item, "left") : null;
            string op = item != null ? GetString(item, "op") : null;
            if (left == null || left.Count != 1 || !ConditionValues.Operators.Contains(op) || !item.TryGetValue("right", out var right) || !(right is double value))
                return null;
            string kind = left.Keys.First();
            string id = GetString(left, kind);
            return id != null && RequirementDef.Kinds.Contains(kind)
                ? new RequirementDef { Kind = kind, Id = id, Op = op, Value = (int)Math.Round(value) }
                : null;
        }

        /// <summary>ID 付きの一覧を読む。ID が不正・重複のものは警告して飛ばす。</summary>
        private static IEnumerable<(Dictionary<string, object> Obj, string Id)> Entries(Dictionary<string, object> root, string section, List<string> warnings)
        {
            var ids = new HashSet<string>();
            foreach (var item in GetList(root, section))
            {
                var obj = item as Dictionary<string, object>;
                string id = obj != null ? GetString(obj, "id") : null;
                if (id == null || !IdPattern.IsMatch(id) || !ids.Add(id))
                    warnings.Add($"{section} id '{id}' is invalid or duplicated, skipped");
                else
                    yield return (obj, id);
            }
        }

        private static bool TryGetDate(Dictionary<string, object> obj, string key, out int[] date)
        {
            date = null;
            if (!obj.TryGetValue(key, out var v))
                return true;
            var values = v is List<object> list ? list.OfType<double>().Select(d => (int)d).ToArray() : new int[0];
            if (values.Length != 3 || values[0] < 1 || values[1] < 1 || values[1] > 12 || values[2] < 1 || values[2] > 3)
                return false;
            date = values;
            return true;
        }

        private static Dictionary<string, object> GetObject(Dictionary<string, object> obj, string key)
        {
            return obj.TryGetValue(key, out var v) ? v as Dictionary<string, object> : null;
        }

        /// <summary>
        /// when を読む。null は「条件なし」として働くので、書いてあるのにオブジェクトでなければ警告して false を返す (呼び出し側はその項目を飛ばす)。
        /// </summary>
        private static bool TryGetWhen(Dictionary<string, object> obj, string where, List<string> warnings, out Dictionary<string, object> when)
        {
            when = GetObject(obj, "when");
            if (when != null || !obj.ContainsKey("when"))
                return true;
            warnings.Add($"{where}: 'when' must be an object, skipped");
            return false;
        }

        private static bool GetBool(Dictionary<string, object> obj, string key, bool fallback)
        {
            return obj.TryGetValue(key, out var v) && v is bool b ? b : fallback;
        }
    }
}
