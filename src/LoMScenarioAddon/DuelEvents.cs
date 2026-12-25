// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LoMScenarioAddon.Shared;
using Mortal.Combat;
using Mortal.Core;
using OBB.Framework.Utils;
using UnityEngine;

namespace LoMScenarioAddon
{
    /// <summary>
    /// 決闘の途中のイベント (duels[].events)。本編の決闘イベント (CombatEventData) の動作として自前のクラスを渡す。
    /// いつ動くかは本編の決闘の進行に従うので、本編のメソッドに割り込む必要はない。
    /// </summary>
    internal static class DuelEvents
    {
        private static readonly Dictionary<string, CombatCrazyMode> ForcedModes = new Dictionary<string, CombatCrazyMode>
        {
            { "none", CombatCrazyMode.None },
            { "talk", CombatCrazyMode.Talk },
            { "attack", CombatCrazyMode.Attack },
            { "weapon", CombatCrazyMode.Weapon },
            { "attack_or_weapon", CombatCrazyMode.AttackWeapon },
            { "block", CombatCrazyMode.Block },
            { "ultimate", CombatCrazyMode.Ultimate },
        };

        internal static CombatEventData Build(DuelDef duel)
        {
            var actions = DuelEventDef.Moments.ToDictionary(m => m, m => new List<CombatEventAction>());
            for (int i = 0; i < duel.Events.Count; i++)
            {
                var ev = duel.Events[i];
                string at = $"duel '{duel.Id}'.events[{i}]";
                var errors = new List<string>();
                var action = ScriptableObject.CreateInstance<DuelEventAction>();
                action.Label = at;
                action.Once = ev.Once;
                action.When = ev.When != null ? Condition(ev.When, at + ".when", errors) : _ => true;
                action.Steps = ev.Steps.Select((s, n) => Step(s, $"{at}.do[{n}]", errors)).ToList();
                if (errors.Count > 0)
                {
                    foreach (var e in errors)
                        Plugin.Log.LogError(e);
                    Plugin.Log.LogError($"{at} is disabled");
                    continue;
                }
                actions[ev.At].Add(action);
            }

            // 条件は動作の側で確かめるので、本編の条件の欄には常に成り立つものを入れる (空だと本編は不成立とみなす)
            var turn = ScriptableObject.CreateInstance<CombatEventConditionAction>();
            CharacterRegistry.SetField(turn, "_conditions", new List<CombatEventCondition> { ScriptableObject.CreateInstance<DuelEventCondition>() });
            CharacterRegistry.SetField(turn, "_actions", actions["round"]);
            CharacterRegistry.SetField(turn, "_afterActions", actions["action"]);
            CharacterRegistry.SetField(turn, "_afterResult", actions["result"]);
            var data = ScriptableObject.CreateInstance<CombatEventData>();
            data.name = "CombatEvent_" + duel.Id;
            CharacterRegistry.SetField(data, "_initAction", actions["start"]);
            CharacterRegistry.SetField(data, "_conditionAction", new List<CombatEventConditionAction> { turn });
            return data;
        }

        private static CombatActionController Who(CombatManager manager, string side)
        {
            return side == "player" ? manager.PlayerAction : manager.EnemyAction;
        }

        // ---------------------------------------------------------------- 行うこと

        private static Func<CombatManager, IEnumerator> Step(DuelStepDef s, string at, List<string> errors)
        {
            switch (s.Kind)
            {
                case "say":
                    return Say(s, at, errors);

                case "effect":
                    var effects = Resources.FindObjectsOfTypeAll<CombatStateEffectDatabase>().FirstOrDefault();
                    if (effects == null || effects.GetByKey(s.Target) == null)
                        errors.Add($"{at}: effect '{s.Target}' not found");
                    return m => s.Remove ? RemoveEffect(Who(m, s.Side), s.Target) : Who(m, s.Side).AddStateEffect(s.Target, 0);

                case "health":
                case "stamina":
                case "poison":
                case "paralysis":
                    return m => Change(m, s);

                case "flag":
                    var flag = PositionEvents.FindFlagPublic(s.Target);
                    if (flag == null)
                        errors.Add($"{at}: unknown flag '{s.Target}'");
                    return m => Now(() => flag.State = (int)Math.Round(s.Value) + (s.Mode == "add" ? flag.State : 0));

                case "force":
                    return m => Now(() => Who(m, s.Target).Stat.CrazyMode = ForcedModes[s.Action]);

                case "idle":
                    return m => Now(() => m.SetIdleRounds((int)Math.Round(s.Value)));

                case "image":
                    string picture = StoryPictures.Address(s.Target);
                    if (picture == null)
                        errors.Add($"{at}: pictures/{s.Target}.png not found");
                    return m => CombatOverlayImageController.Instance.Show(new[] { picture }, (float)s.Fade, 0f, (float)s.Value, (float)s.Fade, true, true);

                case "sound":
                    var sound = ScenarioAudio.FindSound(s.Target);
                    if (sound == null)
                        errors.Add($"{at}: sound '{s.Target}' not found (only the game's sounds that are loaded in the duel scene can be used)");
                    return m => Now(() => SoundManager.Instance.PlaySound(sound.Key));

                case "music":
                    var music = ScenarioAudio.FindMusic(s.Target);
                    if (music == null)
                        errors.Add($"{at}: music '{s.Target}' not found (only the game's music that is loaded in the duel scene can be used)");
                    return m => Now(() => SoundManager.Instance.PlayMusic(music.Key));

                case "story":
                    return m => Now(() => PlayerStatManagerData.Instance.SetStoryScript(s.Target));

                case "wait":
                    return m => Wait((float)s.Value);

                case "end":
                    return m => End(m, s.Target == "win");

                default:
                    errors.Add($"{at}: unknown step '{s.Kind}'");
                    return null;
            }
        }

        private static Func<CombatManager, IEnumerator> Say(DuelStepDef s, string at, List<string> errors)
        {
            string Text(CombatManager m) => s.Text ?? m.GetLocalizeString("CombatTalking/" + s.Key);
            if (s.Target == "narrator")
                return m => m.Narrative(Text(m));
            if (DuelStepDef.Sides.Contains(s.Target))
                return m => s.Think ? Who(m, s.Target).Think(Text(m)) : Who(m, s.Target).Say(Text(m));

            // 決闘をしていない第三者。公式のキャラは、決闘の敵としてのデータを持つ者だけ顔の絵がある
            var icon = Plugin.Manifest.Characters.Any(c => c.Id == s.Target)
                ? Plugin.Content.GetCharacterImages(s.Target).Icon
                : Resources.FindObjectsOfTypeAll<CombatStat>().FirstOrDefault(x => x.Name == s.Target && x.HeadImage != null)?.HeadImage;
            if (icon == null)
                errors.Add($"{at}: no face image for '{s.Target}' (icon.png of an added character, or an official character that appears in a duel)");
            if (s.Side == "enemy")
                return m => s.Think ? m.EnemyThink(s.Target, Text(m), icon) : m.EnemySay(s.Target, Text(m), icon);
            return m => s.Think ? m.FriendThink(s.Target, Text(m), icon) : m.FriendSay(s.Target, Text(m), icon);
        }

        private static IEnumerator RemoveEffect(CombatActionController who, string key)
        {
            // 重ねがけできる効果は同じキーのものが並ぶ
            for (int n = who.CountEffect(key); n > 0; n--)
                yield return who.InstantlyRemoveEffectByKey(key);
        }

        /// <summary>体力などの増減。画面に出す数字と揺れは、本編の決闘イベントと同じ。</summary>
        private static IEnumerator Change(CombatManager manager, DuelStepDef s)
        {
            var who = Who(manager, s.Target);
            int max = s.Kind == "health" ? who.Stat.MaxHealthValue
                : s.Kind == "stamina" ? who.Stat.MaxStamina.FinalValue
                : s.Kind == "poison" ? who.Stat.MaxPoisonValue : who.Stat.MaxParalyzedValue;
            int value = (int)Math.Round(s.Mode == "percent" ? max * s.Value / 100 : s.Value);
            if (value < 0)
                yield return who.Shake(0.1f);
            switch (s.Kind)
            {
                case "health":
                    yield return manager.DisplayHealth(value, who);
                    yield return who.ModifyHealth(value);
                    break;
                case "stamina":
                    yield return manager.DisplayStamina(value, who);
                    yield return who.ModifyStamina(value);
                    break;
                case "poison":
                    yield return who.ModifyPoisonValue(value);
                    break;
                default:
                    yield return who.ModifyParalyzedValue(value);
                    break;
            }
        }

        private static IEnumerator End(CombatManager manager, bool win)
        {
            // 勝敗のフラグを立てて場面を切り替える。切り替わるまで、決闘の続きを進めない
            yield return manager.GameOver(win);
            while (true)
                yield return null;
        }

        private static IEnumerator Wait(float seconds)
        {
            yield return new WaitForSeconds(seconds);
        }

        private static IEnumerator Now(Action action)
        {
            action();
            yield break;
        }

        // ---------------------------------------------------------------- 条件

        internal static Func<CombatManager, bool> Condition(Dictionary<string, object> when, string at, List<string> errors)
        {
            var items = when.TryGetValue("items", out var v) ? v as List<object> : null;
            if (items == null || items.Count == 0)
                errors.Add($"{at}: 'items' must be a non-empty array");
            string logic = when.TryGetValue("logic", out var l) ? l as string : "AND";
            bool any = string.Equals(logic, "OR", StringComparison.OrdinalIgnoreCase);
            if (!any && !string.Equals(logic, "AND", StringComparison.OrdinalIgnoreCase))
                errors.Add($"{at}: logic must be \"AND\" or \"OR\"");
            var parts = (items ?? new List<object>()).Select((item, i) => Comparison(item as Dictionary<string, object>, $"{at}.items[{i}]", errors)).ToList();
            return m => any ? parts.Any(p => p(m)) : parts.All(p => p(m));
        }

        private static Func<CombatManager, bool> Comparison(Dictionary<string, object> item, string at, List<string> errors)
        {
            if (item != null && item.ContainsKey("items"))
                return Condition(item, at, errors);
            if (item == null || !item.ContainsKey("left") || !item.ContainsKey("op") || !item.ContainsKey("right"))
            {
                errors.Add($"{at}: needs 'left', 'op' and 'right'");
                return null;
            }
            if (!EnumUtils.TryParseByStringValue<StatCompareType>(item["op"] as string, out var op))
                errors.Add($"{at}: op '{item["op"]}' must be one of {string.Join(" ", ConditionValues.Operators)}");
            var left = Value(item["left"], at + ".left", errors);
            var right = Value(item["right"], at + ".right", errors);
            return m => GameStatUtils.StatCompare(left(m), right(m), op);
        }

        /// <summary>決闘の中だけの値。それ以外は、ふつうの条件の値として読む。</summary>
        private static Func<CombatManager, int> Value(object value, string at, List<string> errors)
        {
            var obj = value as Dictionary<string, object>;
            string kind = obj != null && obj.Count == 1 ? obj.Keys.First() : null;
            string arg = kind != null ? obj[kind] as string : null;
            if (kind == ConditionValues.DuelRound)
            {
                if (arg != "now")
                    errors.Add($"{at}: {kind} must be \"now\"");
                return m => m.CurrentRounds;
            }
            if (ConditionValues.DuelBySide.Contains(kind))
            {
                if (!DuelStepDef.Sides.Contains(arg))
                    errors.Add($"{at}: {kind} must be player or enemy");
                return m => Current(Who(m, arg).Stat, kind);
            }
            if (ConditionValues.DuelByEffect.Contains(kind) || ConditionValues.DuelByAction.Contains(kind))
            {
                string side = kind.Substring(0, kind.IndexOf('_'));
                if (ConditionValues.DuelByEffect.Contains(kind))
                    return m => Who(m, side).CountEffect(arg);
                if (!ConditionValues.ActionsFor(kind).Contains(arg))
                    errors.Add($"{at}: {kind} must be one of {string.Join(" / ", ConditionValues.ActionsFor(kind))}");
                bool hit = ConditionValues.IsHit(kind);
                return m => Did(Who(m, side).CurrentActionResult, arg, hit) ? 1 : 0;
            }
            var reference = PositionEvents.Value(value, at, errors);
            return m => reference.GetValue();
        }

        private static int Current(CombatStatController stat, string kind)
        {
            switch (kind)
            {
                case "health": return Mathf.RoundToInt(stat.CurrentHealthPct);
                case "health_value": return stat.CurrentHealth;
                case "stamina": return stat.CurrentStamina;
                case "poison": return stat.Data.CurrentPoisonValue;
                default: return stat.Data.CurrentParalyzedValue;
            }
        }

        /// <summary>その行動が通ったか。hit なら、さらに相手に当たったか (当たりは結果が出るまで決まらない)。</summary>
        private static bool Did(CombatActionResult result, string action, bool hit)
        {
            if (result == null || !result.IsSuccess || (hit && !result.IsHit))
                return false;
            switch (action)
            {
                case "talk": return result.Action == CombatActionType.嘴砲;
                case "attack": return result.IsAttackAction();
                case "weapon": return result.IsWeaponAction();
                case "block": return result.Action == CombatActionType.備揍;
                default: return result.IsUltimateAction();
            }
        }
    }

    /// <summary>常に成り立つ条件。</summary>
    internal sealed class DuelEventCondition : CombatEventCondition
    {
        public override bool Check(CombatManager combatManager) => true;
    }

    /// <summary>イベント 1 件。決闘の画面を読み込むたびに作り直すので、済んだかどうかは決闘ごとに戻る。</summary>
    internal sealed class DuelEventAction : CombatEventAction
    {
        internal string Label;
        internal bool Once;
        internal Func<CombatManager, bool> When;
        internal List<Func<CombatManager, IEnumerator>> Steps;
        private bool _done;

        public override IEnumerator Action(CombatManager combatManager) => Guard(Run(combatManager));

        private IEnumerator Run(CombatManager manager)
        {
            if (_done || !When(manager))
                yield break;
            _done = Once;
            Plugin.Log.LogInfo($"{Label} started (round {manager.CurrentRounds})");
            foreach (var step in Steps)
                yield return step(manager);
        }

        /// <summary>途中で例外が出たら、そのイベントだけやめる。本編の進行はこの完了を待っているので、例外のまま止めると決闘が先へ進まなくなる。</summary>
        private IEnumerator Guard(IEnumerator routine)
        {
            // 中で待つ処理も自分で進める。Unity に任せると、その中の例外をここで受け取れない
            var running = new Stack<IEnumerator>();
            running.Push(routine);
            while (running.Count > 0)
            {
                object current;
                try
                {
                    if (!running.Peek().MoveNext())
                    {
                        running.Pop();
                        continue;
                    }
                    current = running.Peek().Current;
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogError($"{Label} was stopped by an error: {ex}");
                    yield break;
                }
                if (current is IEnumerator nested && !(current is CustomYieldInstruction))
                    running.Push(nested);
                else
                    yield return current;
            }
        }
    }
}
