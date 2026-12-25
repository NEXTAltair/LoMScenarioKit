// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LoMScenarioAddon.Shared
{
    /// <summary>差し込み1件分。目印と場所、入れる Lua。</summary>
    internal sealed class ScriptInsertion
    {
        /// <summary>ログに出す名前。</summary>
        public string Name;
        public string At;
        public int? Nth;
        public PatchPlace Where = PatchPlace.Before;
        public int Lines = 1;
        public string Code;
        /// <summary>null でなければ、この条件が成り立つときだけ Code を実行する (checkpointmanager.Condition の名前)。</summary>
        public string Condition;
        /// <summary>null でなければ、Code の実行前にこのフラグを 1 にする。</summary>
        public string OnceFlag;

        /// <summary>自作シナリオへ移る Lua。公式シナリオの「次のシナリオへ」と同じ書き方だが、後ろに行が続いてもよいように return を囲む。</summary>
        public static string JumpTo(string story) => $"luamanager.SetNextScript(\"{story}\")\nluamanager.Init()\ndo return end";

        public static ScriptInsertion From(PatchDef def, string code) => new ScriptInsertion
        {
            Name = $"patch '{def.Id}'",
            At = def.At,
            Nth = def.Nth,
            Where = def.Where,
            Lines = def.Lines,
            Code = def.Story != null ? JumpTo(def.Story) : code,
            Condition = def.HasCondition ? def.ConditionName : null,
            OnceFlag = def.Once ? def.OnceFlag : null,
        };
    }

    /// <summary>公式シナリオの本文に差し込みを入れる。ゲームにも検査ツールにも依存しない文字列の処理だけ。</summary>
    internal static class ScriptPatcher
    {
        private static readonly Regex LocalLine = new Regex(@"^\s*local\b");

        /// <summary>
        /// 目印はすべて元の本文から探すので、差し込んだ Lua が他の差し込みの目印に影響しない。
        /// 入れられないものは errors に理由を積んで飛ばす。
        /// </summary>
        internal static string Apply(string source, IEnumerable<ScriptInsertion> insertions, List<string> errors)
        {
            var lines = source.Replace("\r\n", "\n").Split('\n');
            var before = new Dictionary<int, List<string>>();
            var after = new Dictionary<int, List<string>>();
            var replaced = new Dictionary<int, string>();
            foreach (var ins in insertions)
            {
                int at = FindAnchor(lines, ins.At, ins.Nth, out var error);
                if (at < 0)
                {
                    errors.Add($"{ins.Name}: {error}");
                    continue;
                }
                if (ins.Where != PatchPlace.Replace)
                {
                    var target = ins.Where == PatchPlace.Before ? before : after;
                    if (!target.TryGetValue(at, out var list))
                        target[at] = list = new List<string>();
                    list.Add(Wrap(ins, null));
                    continue;
                }

                var range = Enumerable.Range(at, ins.Lines).ToList();
                if (range.Last() >= lines.Length || range.Any(replaced.ContainsKey))
                {
                    errors.Add($"{ins.Name}: the lines to replace overlap another patch or run past the end of the script");
                    continue;
                }
                var original = range.Select(i => lines[i]).ToList();
                if (ins.Condition != null && original.Any(l => LocalLine.IsMatch(l)))
                {
                    // 元の行を else の中へ移すと、local がそこで切れて後ろの行から見えなくなる
                    errors.Add($"{ins.Name}: lines with 'local' cannot be replaced conditionally (use before / after, or drop 'when' and 'once')");
                    continue;
                }
                foreach (int i in range)
                    replaced[i] = null;
                replaced[at] = Wrap(ins, original);
            }

            var output = new List<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                if (before.TryGetValue(i, out var heads))
                    output.AddRange(heads);
                if (!replaced.TryGetValue(i, out var replacement))
                    output.Add(lines[i]);
                else if (replacement != null)
                    output.Add(replacement);
                if (after.TryGetValue(i, out var tails))
                    output.AddRange(tails);
            }
            return string.Join("\n", output.ToArray());
        }

        /// <summary>目印を含む行 (0始まり)。見つからない・1つに決まらないときは -1 と理由。</summary>
        internal static int FindAnchor(IList<string> lines, string at, int? nth, out string error)
        {
            var hits = Enumerable.Range(0, lines.Count).Where(i => lines[i].IndexOf(at, StringComparison.Ordinal) >= 0).ToList();
            error = null;
            if (hits.Count == 0)
                error = $"'{at}' was not found in the script (did the game update change it?)";
            else if (nth == null && hits.Count > 1)
                error = $"'{at}' matches {hits.Count} lines ({string.Join(", ", hits.Select(i => (i + 1).ToString()).ToArray())}); add \"nth\" or use a longer text";
            else if (nth > hits.Count)
                error = $"'{at}' matches only {hits.Count} line(s), nth={nth}";
            return error == null ? hits[(nth ?? 1) - 1] : -1;
        }

        private static string Wrap(ScriptInsertion ins, List<string> original)
        {
            var output = new List<string> { $"-- [LoMScenarioAddon] {ins.Name}" };
            if (ins.Condition != null)
            {
                output.Add($"if checkpointmanager.Condition(\"{ins.Condition}\") then");
                if (ins.OnceFlag != null)
                    output.Add($"statmodifymanager.SetFlag(\"{ins.OnceFlag}\", 1)");
                output.Add(ins.Code);
                if (original != null)
                {
                    output.Add("else");
                    output.AddRange(original);
                }
                output.Add("end");
            }
            else if (original != null)
            {
                // 条件の無い置き換えは囲まない。置き換えた local を後ろの公式の行から使えるようにするため
                output.Add(ins.Code);
            }
            else
            {
                output.Add("do");
                output.Add(ins.Code);
                output.Add("end");
            }
            return string.Join("\n", output.ToArray());
        }
    }

    /// <summary>--@include 名前 の行を lib/&lt;名前&gt;.lua の中身に置き換える。</summary>
    internal static class ScriptIncludes
    {
        private static readonly Regex Directive = new Regex(@"^[ \t]*--@include[ \t]+([^\r\n]*?)[ \t]*(?=\r?$)", RegexOptions.Multiline);

        /// <param name="load">名前から lib の本文を返す。無ければ null。</param>
        internal static string Expand(string code, Func<string, string> load, List<string> errors)
        {
            return Expand(code, load, errors, new List<string>());
        }

        private static string Expand(string code, Func<string, string> load, List<string> errors, List<string> stack)
        {
            if (code.IndexOf("--@include", StringComparison.Ordinal) < 0)
                return code;
            return Directive.Replace(code, m =>
            {
                string name = m.Groups[1].Value;
                if (stack.Contains(name))
                {
                    errors.Add($"--@include {name}: circular include ({string.Join(" -> ", stack.ToArray())} -> {name})");
                    return m.Value;
                }
                string body = ScenarioManifest.IdPattern.IsMatch(name) ? load(name) : null;
                if (body == null)
                {
                    errors.Add($"--@include {name}: lib/{name}.lua not found");
                    return m.Value;
                }
                stack.Add(name);
                string expanded = Expand(body, load, errors, stack);
                stack.RemoveAt(stack.Count - 1);
                return expanded;
            });
        }
    }
}
