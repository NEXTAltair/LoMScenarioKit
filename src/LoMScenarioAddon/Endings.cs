// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System.Collections.Generic;
using System.Linq;
using LoMScenarioAddon.Shared;
using Mortal.Core;
using UnityEngine;

namespace LoMScenarioAddon
{
    /// <summary>
    /// エンディング。
    /// 選択: 本編のエンディング分岐シナリオ (ch8_6_3_2) を読み込むとき、ヒロインごとの分岐 (Switch) の直前に
    ///       「自前の条件が成立すれば自前のエンディングへ進む」判定を差し込む。成立しなければ本編のまま。
    ///       公式のルートフラグ (G11000〜) を立てないキャラなら、本編の判定は「どれでもない」に流れるだけなので、先に分岐すれば衝突しない。
    /// 表示: 自前のエンディングカード (LibraryItemData) を汗青書 (LibrarySystem.EndGame) に登録し、
    ///       Lua の endgamepanel.Open(ID) で本編と同じ画面・保存 (汗青書の件数、列伝スロット) を使う。
    /// </summary>
    internal static class Endings
    {
        // 本編のエンディング分岐。公式の更新で文面が変わって見つからなければ、差し込まずに警告だけ出す。
        internal const string HookScript = "ch8_6_3_2";
        private const string HookAnchor = "checkpointmanager.Switch(\"Ch_8_6_3_2_001\")";

        /// <summary>scenario.json の endings の条件を、名前付きの条件として登録する (Lua から判定するため)。</summary>
        internal static void RegisterConditions(ScenarioManifest manifest)
        {
            foreach (var ending in manifest.Endings)
            {
                if (manifest.Conditions.ContainsKey(ending.ConditionName))
                {
                    Plugin.Log.LogWarning($"condition '{ending.ConditionName}' is reserved for ending '{ending.Id}', the one in conditions is replaced");
                }
                manifest.Conditions[ending.ConditionName] = ending.When;
            }
        }

        /// <summary>
        /// 自前のカードを講經堂の一覧に登録する: エンディング (汗青書 EndGame)、死亡エンディング (奪命譜 Dead)、CG 画面 (結局CG EndCg)、風雲史 (Achievement)。
        /// 全セーブ共通のデータ (件数) が読み込まれる前に呼ぶ (LibrarySystem.Load の直前、または起動時)。同名があれば何もしない。
        /// </summary>
        internal static void RegisterCards(LibrarySystem library)
        {
            if (library == null || Plugin.Manifest == null || Plugin.Content == null)
                return;
            int added = 0;
            foreach (var ending in Plugin.Manifest.Endings)
                added += AddCard(library.EndGame, ending.Id, Plugin.Content.GetEndingPicture(ending.Id));
            foreach (var id in Plugin.Manifest.Deaths)
                added += AddCard(library.Dead, id, null);
            foreach (var id in Plugin.Manifest.Cgs)
                added += AddCard(library.EndCg, id, Plugin.Content.GetCgPicture(id));
            foreach (var id in Plugin.Manifest.Achievements)
                added += AddCard(library.Achievement, id, Plugin.Content.GetAchievementPicture(id));
            if (added > 0)
                Plugin.Log.LogInfo($"library cards registered: {added} (endgame={library.EndGame.List.Count}, dead={library.Dead.List.Count}, cg={library.EndCg.List.Count}, achievement={library.Achievement.List.Count})");
        }

        private static int AddCard(LibraryItemCollection collection, string id, Sprite picture)
        {
            if (collection == null || collection.List.Any(x => x != null && x.name == id))
                return 0;
            var card = ScriptableObject.CreateInstance<LibraryItemData>();
            card.name = id;
            card.hideFlags = HideFlags.DontUnloadUnusedAsset;
            CharacterRegistry.SetField(card, "_devNote", "LoMScenarioAddon");
            CharacterRegistry.SetField(card, "_picture", picture);
            // null だと周回特典の計算などで落ちるので空配列にする
            CharacterRegistry.SetField(card, "_awardStatItems", new LibraryAwardStatItem[0]);
            collection.List.Add(card);
            return 1;
        }

        /// <summary>本編のエンディング分岐に差し込む判定 (上から順に判定し、成立すればそちらへ進む)。</summary>
        internal static ScriptInsertion CreateHook()
        {
            var block = new List<string>();
            foreach (var ending in Plugin.Manifest.Endings)
            {
                block.Add($"if checkpointmanager.Condition(\"{ending.ConditionName}\") then");
                block.Add(ScriptInsertion.JumpTo(ending.Story));
                block.Add("end");
            }
            return new ScriptInsertion { Name = "endings", At = HookAnchor, Nth = 1, Code = string.Join("\n", block) };
        }
    }
}
