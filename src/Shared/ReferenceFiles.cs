// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System.IO;

namespace LoMScenarioAddon.Shared
{
    /// <summary>手元に書き出した公式データ (プラグインの設定 ExportReference) の置き場所。プラグインが書き、検査ツールが読む。</summary>
    internal static class ReferenceFiles
    {
        /// <summary>公式の名前の一覧。1行に「種類,ID,名前,開発者の覚え書き」。</summary>
        public const string NamesFile = "names.csv";
        /// <summary>決闘の画面にしか無い公式の名前の一覧。書き方は NamesFile と同じ。</summary>
        public const string DuelNamesFile = "names_duel.csv";
        /// <summary>公式シナリオの本文 (&lt;名前&gt;.lua) を入れるフォルダ。</summary>
        public const string StoryFolder = "story";

        public static string Folder(string bepInEx) => Path.Combine(Path.Combine(bepInEx, "LoMScenarioAddon"), "reference");
    }
}
