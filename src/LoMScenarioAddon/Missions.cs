// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LoMScenarioAddon.Shared;
using Mortal.Core;
using Mortal.Story;

namespace LoMScenarioAddon
{
    /// <summary>
    /// 自動イベント。シナリオが終わって自由行動へ移るとき、日付と条件がそろっていれば、自由行動の代わりにシナリオを始める。
    /// 本編の任務の一覧には足さない。本編は「本筋の任務が始まった」と判定した時点で次のシナリオ名を書き換えて任務を先へ進めるため、
    /// 同じ場面切り替えで別のシナリオを始めると本筋のシナリオが失われる。
    /// </summary>
    internal static class Missions
    {
        private static readonly Dictionary<string, ConditionResultItem> _conditions = new Dictionary<string, ConditionResultItem>();

        /// <summary>
        /// 本編がここを呼ぶのは、シナリオの終わり (LuaManager.ChangeScene の "Free") で、始まる任務が無かったときだけ。
        /// ChangeScene 自体には割り込まない (LoMアシスタントの随時セーブと同じ場所になり、競合の警告が出る)。
        /// </summary>
        [HarmonyPrefix]
        [HarmonyPatch(typeof(SceneController), nameof(SceneController.LoadFree))]
        private static bool LoadFreePrefix(SceneController __instance)
        {
            // 本筋の任務がこれから自由行動の場所で始まるときは、そちらを先に進める
            if (Plugin.Manifest == null || Plugin.Manifest.Missions.Count == 0 || MissionManagerData.Instance.MainMissionStart)
                return true;
            var player = PlayerStatManagerData.Instance;
            var mission = Plugin.Manifest.Missions.FirstOrDefault(m => IsReady(m, player.GameTime.ConvertToRounds()));
            if (mission == null)
                return true;
            PositionEvents.SetFlagState(mission.OnceFlag, 1);
            player.SetStoryScript(mission.Story);
            Plugin.Log.LogInfo($"mission '{mission.Id}' started: {mission.Story} ({player.GameTime.Year}/{player.GameTime.Month}/{(int)player.GameTime.Stage})");
            __instance.LoadStory();
            return false;
        }

        private static bool IsReady(MissionDef mission, int now)
        {
            if (PositionEvents.GetFlagState(mission.OnceFlag) != 0
                || (mission.From != null && now < Rounds(mission.From)) || (mission.To != null && now > Rounds(mission.To)))
                return false;
            if (!Plugin.Content.HasStory(mission.Story))
            {
                Plugin.Log.LogError($"mission '{mission.Id}': scenario/story/{mission.Story}.lua not found");
                return false;
            }
            if (mission.When == null)
                return true;
            if (!_conditions.TryGetValue(mission.Id, out var condition))
            {
                var errors = new List<string>();
                condition = PositionEvents.BuildCondition(mission.When, $"mission '{mission.Id}'.when", errors);
                if (errors.Count > 0)
                {
                    foreach (var e in errors)
                        Plugin.Log.LogError(e);
                    Plugin.Log.LogError($"mission '{mission.Id}' is disabled");
                    condition = null;
                }
                _conditions[mission.Id] = condition;
            }
            return condition != null && condition.Check();
        }

        private static int Rounds(int[] date)
        {
            return new GameTime(date[0], date[1], (MonthStageType)date[2]).ConvertToRounds();
        }
    }
}
