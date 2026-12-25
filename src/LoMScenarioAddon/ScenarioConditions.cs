// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mortal.Core;
using Mortal.Story;

namespace LoMScenarioAddon
{
    /// <summary>
    /// scenario.json の conditions。Lua の checkpointmanager.Condition(名前) で判定できるようにする。
    /// 他の条件の値 ({"condition": "名前"}) としても使う。本編と同名の条件があれば本編を優先する。
    /// </summary>
    internal static class ScenarioConditions
    {
        private static readonly FieldInfo ConditionConfigField =
            typeof(CheckPointManager).GetField("_condition", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly Dictionary<string, ConditionResultItem> _built = new Dictionary<string, ConditionResultItem>();
        private static readonly HashSet<string> _skipped = new HashSet<string>();
        private static readonly List<string> _building = new List<string>();

        /// <summary>自前の条件なら判定して true を返す (result に結果)。そうでなければ false (本編の処理に任せる)。</summary>
        internal static bool TryEvaluate(CheckPointManager manager, string name, out bool result)
        {
            result = false;
            if (name == null || Plugin.Manifest == null || _skipped.Contains(name) || !Plugin.Manifest.Conditions.ContainsKey(name))
                return false;

            if (!_built.ContainsKey(name))
            {
                var config = ConditionConfigField.GetValue(manager) as ConditionResultConfig;
                if (config != null && config.List.Any(x => x != null && x.name == name))
                {
                    Plugin.Log.LogWarning($"condition '{name}' exists in the game, the game's one is used");
                    _skipped.Add(name);
                    return false;
                }
            }
            if (!TryGetOwn(name, out var condition))
                return false;
            result = condition != null && condition.Check();
            return true;
        }

        /// <summary>scenario.json の条件を組み立てる。その名前の条件が無ければ false。書き間違いがあれば condition は null (ログに理由を出す)。</summary>
        internal static bool TryGetOwn(string name, out ConditionResultItem condition)
        {
            condition = null;
            if (name == null || Plugin.Manifest == null || !Plugin.Manifest.Conditions.TryGetValue(name, out var when))
                return false;
            if (_built.TryGetValue(name, out condition))
                return true;
            if (_building.Contains(name))
            {
                // 条件どうしが互いを参照している。ここで止めないと組み立てが終わらない
                Plugin.Log.LogError($"condition '{name}' refers to itself ({string.Join(" -> ", _building)} -> {name})");
                return true;
            }

            var errors = new List<string>();
            _building.Add(name);
            try
            {
                condition = PositionEvents.BuildCondition(when, $"condition '{name}'", errors);
            }
            finally
            {
                _building.Remove(name);
            }
            if (errors.Count > 0)
            {
                foreach (var e in errors)
                    Plugin.Log.LogError(e);
                Plugin.Log.LogError($"condition '{name}' always returns false");
                condition = null;
            }
            _built[name] = condition;
            return true;
        }
    }
}
