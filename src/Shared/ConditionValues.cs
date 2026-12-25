// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System.Linq;

namespace LoMScenarioAddon.Shared
{
    /// <summary>条件の値に書ける種類。プラグインの組み立てと検査ツールの両方で使う。</summary>
    internal static class ConditionValues
    {
        /// <summary>ID を1つ渡す種類。Lua の lsa.&lt;種類&gt;(ID) でも読める。</summary>
        internal static readonly string[] ById =
        {
            "flag", "affinity", "stat", "misc", "special", "book", "book_level", "talent",
            "development", "development_level", "achievement", "condition",
        };

        internal static readonly string[] Kinds =
        {
            "flag", "affinity", "stat", "time", "random", "misc", "special", "book", "book_level", "talent",
            "development", "development_level", "achievement", "condition",
        };

        internal static readonly string[] Operators = { "=", "!=", "<", "<=", ">", ">=" };

        /// <summary>決闘のイベント (duels[].events) の条件だけで使える種類。値は "now"。</summary>
        internal const string DuelRound = "round";
        /// <summary>同じく決闘だけの種類。値は "player" か "enemy"。</summary>
        internal static readonly string[] DuelBySide = { "health", "health_value", "stamina", "poison", "paralysis" };
        /// <summary>同じく決闘だけの種類。値は効果キー。</summary>
        internal static readonly string[] DuelByEffect = { "player_effect", "enemy_effect" };
        /// <summary>同じく決闘だけの種類。値は ActionsFor(種類) のどれか。</summary>
        internal static readonly string[] DuelByAction = { "player_action", "enemy_action", "player_hit", "enemy_hit" };
        internal static readonly string[] DuelActions = { "talk", "attack", "weapon", "block", "ultimate" };
        internal static readonly string[] DuelKinds = new[] { DuelRound }.Concat(DuelBySide).Concat(DuelByEffect).Concat(DuelByAction).ToArray();

        /// <summary>行動の種類 (player_action など) に書ける行動。防御は相手に当たる行動ではないので、「当たったか」には書けない。</summary>
        internal static string[] ActionsFor(string kind) => IsHit(kind) ? DuelActions.Where(a => a != "block").ToArray() : DuelActions;

        internal static bool IsHit(string kind) => kind == "player_hit" || kind == "enemy_hit";
    }
}
