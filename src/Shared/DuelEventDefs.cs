// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.Linq;

namespace LoMScenarioAddon.Shared
{
    /// <summary>決闘の途中で起きること。At の時点ごとに When を確かめ、成り立てば Steps を上から順に行う。</summary>
    internal sealed class DuelEventDef
    {
        /// <summary>決闘の開始 / ターンの開始 / 両者の行動が決まって結果が出る前 / 行動の結果が出たあと。</summary>
        public static readonly string[] Moments = { "start", "round", "action", "result" };

        public string At;
        /// <summary>条件。null なら無条件。ふつうの条件の値に加えて、決闘の中だけの値 (ConditionValues.Duel*) も使える。</summary>
        public Dictionary<string, object> When;
        /// <summary>既定 true。1 回の決闘で 1 度だけ行う。false なら条件が成り立つたびに行う。</summary>
        public bool Once = true;
        public readonly List<DuelStepDef> Steps = new List<DuelStepDef>();
    }

    /// <summary>決闘のイベントで行うこと 1 つ分。</summary>
    internal sealed class DuelStepDef
    {
        /// <summary>種類 → 一緒に書ける項目。</summary>
        public static readonly Dictionary<string, string[]> Options = new Dictionary<string, string[]>
        {
            { "say", new[] { "text", "key", "think", "side" } },
            { "effect", new[] { "to", "remove" } },
            { "health", new[] { "add", "percent" } },
            { "stamina", new[] { "add", "percent" } },
            { "poison", new[] { "add", "percent" } },
            { "paralysis", new[] { "add", "percent" } },
            { "flag", new[] { "set", "add" } },
            { "force", new[] { "action" } },
            { "idle", new string[0] },
            { "image", new[] { "seconds", "fade" } },
            { "sound", new string[0] },
            { "music", new string[0] },
            { "story", new string[0] },
            { "wait", new string[0] },
            { "end", new string[0] },
        };

        public static readonly string[] Sides = { "player", "enemy" };
        /// <summary>force で固定できる行動。none で固定をやめる。</summary>
        public static readonly string[] ForcedActions = ConditionValues.DuelActions.Concat(new[] { "attack_or_weapon", "none" }).ToArray();

        public string Kind;
        /// <summary>種類に続けて書いた値。相手 (player / enemy)、名前、効果キー、勝敗のどれか。</summary>
        public string Target;
        /// <summary>say の本文。</summary>
        public string Text;
        /// <summary>say の本文を text.&lt;言語&gt;.csv の CombatTalking/&lt;Key&gt; から取るときのキー。</summary>
        public string Key;
        /// <summary>say を心の声にする。</summary>
        public bool Think;
        /// <summary>say: 第三者が話すときに立つ側。effect: 効果を付ける相手。</summary>
        public string Side;
        /// <summary>effect を付けるのではなく外す。</summary>
        public bool Remove;
        /// <summary>force で固定する行動。</summary>
        public string Action;
        /// <summary>数値を書く項目の値。</summary>
        public double Value;
        /// <summary>Value を書いた項目の名前 (add / percent / set)。</summary>
        public string Mode;
        /// <summary>image が現れるとき・消えるときにかける秒数。</summary>
        public double Fade;
    }

    internal sealed partial class ScenarioManifest
    {
        /// <summary>決闘のイベント。1 か所でも書き間違いがあれば、そのイベントは飛ばす (途中まで行うと話の筋が壊れるため)。</summary>
        private static void LoadDuelEvents(Dictionary<string, object> obj, DuelDef duel, List<string> warnings)
        {
            int index = -1;
            foreach (var item in GetList(obj, "events"))
            {
                string where = $"duel '{duel.Id}': events[{++index}]";
                var eo = item as Dictionary<string, object> ?? new Dictionary<string, object>();
                var ev = new DuelEventDef { At = GetString(eo, "at"), When = GetObject(eo, "when"), Once = GetBool(eo, "once", true) };
                var steps = GetList(eo, "do").ToList();
                var errors = new List<string>();
                if (!DuelEventDef.Moments.Contains(ev.At))
                    errors.Add($"'at' must be one of {string.Join(" / ", DuelEventDef.Moments)}");
                if (eo.ContainsKey("when") && ev.When == null)
                    errors.Add("'when' must be an object");
                if (steps.Count == 0)
                    errors.Add("'do' must be a non-empty array");
                for (int i = 0; i < steps.Count; i++)
                {
                    string error = ReadDuelStep(steps[i] as Dictionary<string, object> ?? new Dictionary<string, object>(), out var step);
                    if (error != null)
                        errors.Add($"do[{i}] {error}");
                    ev.Steps.Add(step);
                }
                if (errors.Count == 0)
                    duel.Events.Add(ev);
                else
                    warnings.AddRange(errors.Select(e => $"{where}: {e} (the event is skipped)"));
            }
        }

        /// <summary>1 つ分を読む。書き間違いがあれば、その理由を返す。</summary>
        private static string ReadDuelStep(Dictionary<string, object> obj, out DuelStepDef step)
        {
            step = null;
            string kind = obj.Keys.FirstOrDefault(DuelStepDef.Options.ContainsKey);
            if (kind == null)
                return $"needs one of {string.Join(" / ", DuelStepDef.Options.Keys)}";
            string[] options = DuelStepDef.Options[kind];
            string stray = obj.Keys.FirstOrDefault(k => k != kind && !options.Contains(k));
            if (stray != null)
                return $"'{stray}' cannot be used with '{kind}'";

            step = new DuelStepDef
            {
                Kind = kind,
                Target = GetString(obj, kind),
                Text = GetString(obj, "text"),
                Key = GetString(obj, "key"),
                Think = GetBool(obj, "think", false),
                Side = GetString(obj, "side") ?? GetString(obj, "to"),
                Remove = GetBool(obj, "remove", false),
                Action = GetString(obj, "action"),
            };
            if (kind == "idle" || kind == "wait")
                return obj[kind] is double n && (step.Value = n) > 0 ? null : $"'{kind}' must be a number above 0";
            if (string.IsNullOrEmpty(step.Target))
                return $"'{kind}' must be a string";

            switch (kind)
            {
                case "say":
                    if (string.IsNullOrEmpty(step.Text) == string.IsNullOrEmpty(step.Key))
                        return "'say' needs either 'text' or 'key'";
                    return step.Side == null || DuelStepDef.Sides.Contains(step.Side) ? null : "'side' must be player or enemy";
                case "effect":
                    return DuelStepDef.Sides.Contains(step.Side) ? null : "'effect' needs 'to' (player or enemy)";
                case "image":
                    step.Value = GetDouble(obj, "seconds", 2);
                    step.Fade = GetDouble(obj, "fade", 0.5);
                    return step.Value > 0 && step.Fade >= 0 ? null : "'seconds' must be above 0 and 'fade' must not be negative";
                case "end":
                    return step.Target == "win" || step.Target == "lose" ? null : "'end' must be win or lose";
                case "force":
                case "health":
                case "stamina":
                case "poison":
                case "paralysis":
                    if (!DuelStepDef.Sides.Contains(step.Target))
                        return $"'{kind}' must be player or enemy";
                    if (kind == "force")
                        return DuelStepDef.ForcedActions.Contains(step.Action) ? null : $"'action' must be one of {string.Join(" / ", DuelStepDef.ForcedActions)}";
                    goto case "flag";
                case "flag":
                    // options に挙げた項目のうち、ちょうど 1 つに数値が書いてあること
                    var written = options.Where(obj.ContainsKey).ToList();
                    if (written.Count != 1 || !(obj[written[0]] is double value))
                        return $"'{kind}' needs a number in either '{options[0]}' or '{options[1]}'";
                    step.Mode = written[0];
                    step.Value = value;
                    return null;
                default:
                    return null;
            }
        }

        private static double GetDouble(Dictionary<string, object> obj, string key, double fallback)
        {
            return obj.TryGetValue(key, out var v) && v is double d ? d : fallback;
        }
    }
}
