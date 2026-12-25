// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.Reflection;
using LoMScenarioAddon.Shared;
using Mortal.Core;
using UnityEngine;

// Developments.cs と BattleSkills.cs が使うプラグインのほかの部分の代わり。どれも、ゲームの中でしか動かない登録の処理が使うもの。
namespace LoMScenarioAddon
{
    internal static class Plugin
    {
        internal static readonly TestLog Log = new TestLog();
        internal static readonly ScenarioManifest Manifest = null;
        internal static readonly TestContent Content = null;

        internal static void Guard(string feature, Action action) => action();
    }

    internal sealed class TestLog
    {
        internal void LogInfo(string message) { }
        internal void LogError(string message) => throw new Exception(message);
    }

    internal sealed class TestContent
    {
        internal Sprite GetGrowthImage(string folder, string id) => null;
    }

    internal static class CharacterRegistry
    {
        internal static void SetField(object target, string name, object value)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field == null)
                    continue;
                field.SetValue(target, value);
                return;
            }
            throw new MissingFieldException(target.GetType().Name, name);
        }
    }

    internal static class FieldSetter
    {
        internal static void Apply(object target, Dictionary<string, object> values, string where, List<string> errors) => throw new NotSupportedException();
        internal static string Describe(object target) => throw new NotSupportedException();
    }

    internal static class Books
    {
        internal static AnimationCurve TableCurve(float start, IList<double> values) => throw new NotSupportedException();
    }

    internal static class PositionEvents
    {
        internal static IEnumerable<UpgradeItemData> Developments(PlayerStatManagerData player) => throw new NotSupportedException();
        internal static IEnumerable<UpgradeItemCollectionData> DevelopmentLists(PlayerStatManagerData player) => throw new NotSupportedException();
        internal static ConditionResultItem BuildCondition(Dictionary<string, object> when, string where, List<string> errors) => throw new NotSupportedException();
        internal static ConditionResultData ConditionData(ConditionResultItem item) => throw new NotSupportedException();
    }
}
