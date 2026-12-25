// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using LoMScenarioAddon.Shared;
using MoonSharp.Interpreter;

namespace LoMScenarioTool
{
    /// <summary>条件・公式シナリオへの差し込み・分岐・サイコロ・持ち物・自動イベントの検査。</summary>
    internal sealed partial class Validator
    {
        // ---- 条件 ----

        private void CheckConditions()
        {
            foreach (var pair in _m.Conditions)
            {
                CheckCondition("conditions." + pair.Key, pair.Value);
                if (ReferredConditions(pair.Value).Contains(pair.Key))
                    _r.Error("conditions." + pair.Key, "条件が自分自身を参照している (常に不成立になる)");
                if (_reference != null && _reference.Has("condition", pair.Key))
                    _r.Warn("conditions." + pair.Key, "本編に同じ名前の条件があり、本編のものが使われる (別の名前にする)");
            }
            foreach (var e in _m.Events)
            {
                CheckCondition($"events.{e.Id}.when", e.When);
                for (int i = 0; i < e.Boosts.Count; i++)
                    CheckCondition($"events.{e.Id}.boosts[{i}].when", e.Boosts[i].When);
            }
            foreach (var v in _m.Visits)
            {
                CheckCondition($"visits.{v.Id}.when", v.When);
                RequireOwnConditions($"visits.{v.Id}.when", v.When, "訪問");
            }
            foreach (var e in _m.Endings)
                CheckCondition($"endings.{e.Id}.when", e.When);
        }

        private void RequireOwnConditions(string where, Dictionary<string, object> when, string place)
        {
            foreach (var name in ReferredConditions(when).Where(n => !_m.Conditions.ContainsKey(n)))
                _r.Error(where, $"条件 '{name}' が scenario.json の conditions に無い (本編の条件は会話の画面でしか読めないので、{place}では使えない)");
        }

        /// <summary>条件の書き方。null は「条件なし」。</summary>
        /// <param name="moment">決闘のイベントの at。決闘の条件でなければ null。</param>
        private void CheckCondition(string where, Dictionary<string, object> when, string moment = null)
        {
            if (when == null)
                return;
            if (when.TryGetValue("logic", out var logic)
                && !new[] { "AND", "OR" }.Contains(logic as string, StringComparer.OrdinalIgnoreCase))
                _r.Error(where, "logic は \"AND\" か \"OR\" にする");
            var items = when.TryGetValue("items", out var v) ? v as List<object> : null;
            if (items == null || items.Count == 0)
            {
                _r.Error(where, "items に条件が無い ([ ] の中に 1 つ以上書く)");
                return;
            }
            for (int i = 0; i < items.Count; i++)
            {
                string at = $"{where}.items[{i}]";
                var item = items[i] as Dictionary<string, object>;
                if (item != null && item.ContainsKey("items"))
                {
                    CheckCondition(at, item, moment);
                    continue;
                }
                if (item == null || !item.ContainsKey("left") || !item.ContainsKey("op") || !item.ContainsKey("right"))
                {
                    _r.Error(at, "left・op・right の 3 つを書く");
                    continue;
                }
                if (!ConditionValues.Operators.Contains(item["op"] as string))
                    _r.Error(at, $"op '{item["op"]}' は使えない ({string.Join(" ", ConditionValues.Operators)} のどれか)");
                CheckValue(at + ".left", item["left"], moment);
                CheckValue(at + ".right", item["right"], moment);
            }
        }

        private void CheckValue(string where, object value, string moment)
        {
            if (value is double)
                return;
            var obj = value as Dictionary<string, object>;
            string kind = obj != null && obj.Count == 1 ? obj.Keys.First() : null;
            if (ConditionValues.DuelKinds.Contains(kind))
            {
                CheckDuelValue(where, kind, obj[kind] as string, moment);
                return;
            }
            if (!ConditionValues.Kinds.Contains(kind))
            {
                var kinds = moment != null ? ConditionValues.Kinds.Concat(ConditionValues.DuelKinds) : ConditionValues.Kinds;
                _r.Error(where, $"数値か {{\"種類\": 値}} を書く (種類: {string.Join(" ", kinds)})");
                return;
            }
            if (kind == "time")
            {
                if (obj[kind] as string != "now" && !IsDate(obj[kind] as List<object>))
                    _r.Error(where, "time は \"now\" か [年, 月 (1〜12), 旬 (1〜3)] にする");
            }
            else if (kind == "random")
            {
                if (!(obj[kind] is List<object> range) || range.Count != 2 || !range.All(x => x is double))
                    _r.Error(where, "random は [最小, 最大] にする");
            }
            else if (obj[kind] is string id)
                CheckValueId(where, kind, id);
            else
                _r.Error(where, $"{kind} の値は ID の文字列にする");
        }

        private static bool IsDate(List<object> list)
        {
            var n = list != null ? list.OfType<double>().ToList() : new List<double>();
            return n.Count == 3 && list.Count == 3 && n[0] >= 1 && n[1] >= 1 && n[1] <= 12 && n[2] >= 1 && n[2] <= 3;
        }

        /// <summary>条件の値・修練の条件・サイコロの加算・lsa.&lt;種類&gt;() に渡す ID。</summary>
        private void CheckValueId(string where, string kind, string id)
        {
            switch (kind)
            {
                case "flag":
                    if (!IsOwnFlag(id))
                        Unknown(where, "フラグ", id, "flag");
                    break;
                case "affinity":
                    if (!IsOwnCharacter(id))
                        Unknown(where, "キャラ", id, "affinity");
                    break;
                case "stat":
                    Unknown(where, "能力値", id, "stat");
                    break;
                case "misc":
                    CheckItemId(where, id, false);
                    break;
                case "special":
                    CheckItemId(where, id, true);
                    break;
                case "book":
                case "book_level":
                    if (!_m.Books.Any(b => b.Id == id))
                        Unknown(where, "秘笈", id, "book");
                    break;
                case "talent":
                    if (!_m.Talents.Any(t => t.Id == id))
                        Unknown(where, "天賦", id, "talent");
                    break;
                case "development":
                case "development_level":
                    if (!_m.Developments.Any(d => d.Id == id))
                        Unknown(where, "開発項目", id, "development");
                    break;
                case "achievement":
                    if (!_m.Achievements.Contains(id))
                        Unknown(where, "風雲史 (scenario.json の achievements)", id, "achievement");
                    break;
                case "condition":
                    if (!_m.Conditions.ContainsKey(id))
                        Unknown(where, "条件 (scenario.json の conditions)", id, "condition");
                    break;
            }
        }

        private void CheckItemId(string where, string id, bool special)
        {
            string label = special ? "貴重品" : "雑物";
            var own = _m.Items.FirstOrDefault(i => i.Id == id);
            if (own == null)
                Unknown(where, $"{label} (scenario.json の items)", id, special ? "special" : "misc");
            else if (own.Special != special)
                _r.Error(where, $"'{id}' は{(own.Special ? "貴重品 (special)" : "雑物 (misc)")}として定義してあるが、{label}として使っている");
        }

        /// <summary>この条件が使っている名前付きの条件。別の条件をたどった先も含む。</summary>
        private HashSet<string> ReferredConditions(object when)
        {
            var found = new HashSet<string>();
            var rest = new Queue<string>(ConditionNames(when));
            while (rest.Count > 0)
            {
                string name = rest.Dequeue();
                if (found.Add(name) && _m.Conditions.TryGetValue(name, out var inner))
                    foreach (var n in ConditionNames(inner))
                        rest.Enqueue(n);
            }
            return found;
        }

        private static IEnumerable<string> ConditionNames(object node)
        {
            if (node is List<object> list)
                return list.SelectMany(ConditionNames);
            if (!(node is Dictionary<string, object> obj))
                return Enumerable.Empty<string>();
            return obj.TryGetValue("condition", out var name) && name is string s ? new[] { s } : obj.Values.SelectMany(ConditionNames);
        }

        // ---- 公式シナリオへの差し込み ----

        private void CheckPatches()
        {
            foreach (var p in _m.Patches)
            {
                string where = "patches." + p.Id;
                CheckCondition(where + ".when", p.When);
                if (p.Story != null)
                    RequireStory(where, p.Story);
                else if (!File.Exists(LuaPath("patches", p.Code)))
                    _r.Error(where, $"差し込む Lua patches/{p.Code}.lua が無い");
            }
            foreach (var group in _m.Patches.GroupBy(p => p.Script))
                CheckPatchedScript(group.Key, group.ToList());
            foreach (var name in Files("patches", "*.lua").Select(Path.GetFileNameWithoutExtension).Where(n => _m.Patches.All(p => p.Code != n)))
                _r.Info($"patches/{name}.lua", "scenario.json の patches のどれからも使われていない");
        }

        /// <summary>公式シナリオの本文が手元にあれば、実際に差し込んで目印と構文を確かめる。</summary>
        private void CheckPatchedScript(string script, List<PatchDef> patches)
        {
            string where = "patches (" + script + ")";
            string source = PatchSource(script);
            if (source == null)
            {
                if (_reference != null && _reference.Knows("story"))
                    _r.Error(where, $"差し込む先のシナリオ '{script}' が本編に無い");
                else
                    _r.Info(where, "公式シナリオの本文が手元に無いので、目印の行は確かめていない (設定 ExportReference で書き出すと確かめられる)");
                return;
            }
            var insertions = new List<ScriptInsertion>();
            foreach (var p in patches)
            {
                string code = p.Code != null ? ReadLua("patches", p.Code) : null;
                if (p.Code == null || code != null)
                    insertions.Add(ScriptInsertion.From(p, code));
            }
            var errors = new List<string>();
            string patched = ScriptPatcher.Apply(source, insertions, errors);
            foreach (var e in errors)
                _r.Error(where, e);
            string syntax = SyntaxError(patched, script);
            if (syntax != null)
                _r.Error(where, "差し込んだ後の Lua に構文エラーがある: " + syntax);
        }

        /// <summary>差し込む相手の本文。同名の story/ があればそれが公式の代わりに流れるので、そちらに差し込む。</summary>
        private string PatchSource(string script) => ReadLua("story", script) ?? _reference?.Story(script);

        /// <summary>patches/ の Lua が単独では構文エラーになるとき、それを間違いと言ってよいか。</summary>
        private void ReportPatchSyntax(string where, string name, string error)
        {
            // 条件の無い replace は、公式の行とつながって初めて正しい Lua になる書き方 (if の行だけを差し替えるなど) ができる
            bool joined = _m.Patches.Any(p => p.Code == name && p.Where == PatchPlace.Replace && !p.HasCondition);
            if (!joined)
                _r.Error(where, "Lua の構文エラー: " + error);
            else if (_m.Patches.Any(p => p.Code == name && PatchSource(p.Script) == null))
                _r.Warn(where, "単独では構文エラーになる (公式の行とつながって正しくなる書き方なら問題ない。設定 ExportReference で公式シナリオを書き出すと確かめられる): " + error);
        }

        // ---- 分岐・サイコロ・持ち物・自動イベント・風雲史 ----

        private void CheckStoryDefs()
        {
            foreach (var s in _m.Switches)
                for (int i = 0; i < s.Cases.Count; i++)
                    CheckCondition($"switches.{s.Name}.cases[{i}].when", s.Cases[i].When);
            foreach (var d in _m.Dice)
                CheckDice(d);
            foreach (var item in _m.Items)
            {
                string where = "items." + item.Id;
                foreach (var part in new[] { "Title", "Name", "Desc" })
                    RequireText(where, $"{item.TextPrefix}/{part}/{item.Id}");
                CheckPng($"items/{item.Id}.png", 312, 300, item.Base == null);
                if (item.Base != null)
                    Unknown(where, "base の品", item.Base, item.Kind);
            }
            foreach (var m in _m.Missions)
            {
                string where = "missions." + m.Id;
                RequireStory(where, m.Story);
                CheckCondition(where + ".when", m.When);
                if (m.From != null && m.To != null && Rounds(m.From) > Rounds(m.To))
                    _r.Error(where, "from が to より後になっている");
            }
            foreach (var id in _m.Achievements)
            {
                RequireText("achievements." + id, "Library/Title/" + id);
                RequireText("achievements." + id, "Library/Desc/" + id);
                CheckPng($"achievements/{id}.png", 256, 256, true);
            }
        }

        private static int Rounds(int[] date) => (date[0] * 12 + date[1]) * 3 + date[2];

        private void CheckDice(DiceDef dice)
        {
            string where = "dice." + dice.Id;
            RequireText(where, "DiceHeader/" + dice.Id);
            for (int i = 0; i < dice.Adds.Count; i++)
            {
                CheckValueId($"{where}.adds[{i}]", dice.Adds[i].Kind, dice.Adds[i].Id);
                if (dice.Adds[i].Kind == "flag" && IsOwnFlag(dice.Adds[i].Id))
                    RequireText($"{where}.adds[{i}]", "Flag/Name/" + dice.Adds[i].Id); // 画面の内訳に出る名前
            }

            // 加算で合計は 0〜sides の外にも出るので、その分も広めに見る
            var totals = Enumerable.Range(-300, 601 + dice.Sides).ToList();
            var missed = totals.Where(t => !dice.Results.Any(r => r.Contains(t))).ToList();
            if (missed.Count > 0)
                _r.Warn(where, $"合計が {Describe(missed)} のときの範囲が results に無い (最後の結果 {dice.Results.Last().Label} になる)");
            for (int i = 0; i < dice.Results.Count; i++)
                if (totals.All(t => dice.Resolve(t) != i + 1))
                    _r.Warn(where, $"{i + 1} 番目の結果 {dice.Results[i].Label} には決してならない (上の範囲に含まれている)");
        }

        private static string Describe(List<int> values)
        {
            return values.Count == 1 ? values[0].ToString() : $"{values.First()}〜{values.Last()} の間 ({values.Count} 通り)";
        }

        // lsa.dice("ID", { "選択肢1", "選択肢2" })
        private static readonly Regex DicePattern = new Regex(@"\blsa\.dice\s*\(\s*(?:""([^""\n]*)""|'([^'\n]*)')\s*,\s*\{([^{}]*)\}\s*\)");

        private void CheckDiceCalls(string file, string code)
        {
            foreach (Match m in DicePattern.Matches(code))
            {
                string where = $"{file} {code.Take(m.Index).Count(c => c == '\n') + 1}行目";
                string id = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                var dice = _m.Dice.FirstOrDefault(d => d.Id == id);
                int options = Str.Matches(m.Groups[3].Value).Count;
                if (dice == null)
                    _r.Error(where, $"サイコロ判定 '{id}' が scenario.json の dice に無い");
                else if (options != dice.Results.Count)
                    _r.Error(where, $"サイコロ判定 '{id}' の結果は {dice.Results.Count} 個だが、選択肢が {options} 個ある");
            }
        }

        // ---- 秘笈の修練条件 ----

        private void CheckRequirements(BookDef book)
        {
            for (int i = 0; i < book.Levels.Count; i++)
                foreach (var r in book.Levels[i].Requires.SelectMany(g => g))
                    CheckValueId($"books.{book.Id}.levels[{i}].requires", r.Kind, r.Id);
        }

        // ---- Lua ファイル ----

        private string LuaPath(string folder, string name) => Path.Combine(Path.Combine(_dir, folder), name + ".lua");

        /// <summary>Lua を読み、--@include を展開する。ファイルが無ければ null。</summary>
        private string ReadLua(string folder, string name, List<string> errors = null)
        {
            string path = LuaPath(folder, name);
            return File.Exists(path)
                ? ScriptIncludes.Expand(File.ReadAllText(path, System.Text.Encoding.UTF8), lib => ReadLibrary(lib), errors ?? new List<string>())
                : null;
        }

        private string ReadLibrary(string name)
        {
            string path = LuaPath("lib", name);
            if (!File.Exists(path))
                return null;
            _usedFiles.Add(path);
            return File.ReadAllText(path, System.Text.Encoding.UTF8);
        }

        private static string SyntaxError(string code, string name)
        {
            try
            {
                new Script(CoreModules.None).LoadString(code, null, name);
                return null;
            }
            catch (SyntaxErrorException ex)
            {
                return ex.DecoratedMessage;
            }
        }
    }
}
