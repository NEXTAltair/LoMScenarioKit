// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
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
    }
}
