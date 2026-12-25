// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System.IO;
using System.Linq;
using LoMScenarioAddon.Shared;

namespace LoMScenarioTool
{
    /// <summary>決闘と、その途中のイベントの検査。</summary>
    internal sealed partial class Validator
    {
        private void CheckDuels()
        {
            foreach (var d in _m.Duels)
            {
                string where = "duels." + d.Id;
                if (d.Character != null)
                    foreach (var kind in new[] { "normal", "attack", "hurt", "defence" })
                        if (!File.Exists(Path.Combine(Path.Combine(CharDir(d.Character), "combat"), kind + ".png")))
                            _r.Info(where, $"characters/{d.Character}/combat/{kind}.png が無い ({(kind == "normal" ? "avatar.png" : "normal.png か avatar.png")} で出る)");
                if (d.Template != null)
                    Unknown(where, "複製元の決闘 (template)", d.Template, "duel");
                if (d.Enemy != null)
                    Unknown(where, "敵 (enemy)", d.Enemy, "enemy");
                if (d.Background != null && !UsePicture("backgrounds", d.Background))
                    Unknown(where, "決闘の背景", d.Background, "duel_background");
                foreach (var t in d.Talents)
                    CheckValueId(where, "talent", t.Id);
                if (d.Music != null)
                    AudioCall(where, "music", "曲", d.Music);
                for (int i = 0; i < d.Events.Count; i++)
                    CheckDuelEvent($"{where}.events[{i}]", d.Events[i]);
            }
        }

        private void CheckDuelEvent(string where, DuelEventDef ev)
        {
            CheckCondition(where + ".when", ev.When, ev.At);
            RequireOwnConditions(where + ".when", ev.When, "決闘");
            for (int i = 0; i < ev.Steps.Count; i++)
            {
                var step = ev.Steps[i];
                string at = $"{where}.do[{i}]";
                switch (step.Kind)
                {
                    case "say":
                        CheckDuelSpeaker(at, step.Target);
                        if (step.Key != null && !HasText("CombatTalking/" + step.Key))
                            Unknown(at, "テキスト CombatTalking/", step.Key);
                        break;
                    case "effect":
                        CheckEffect(at, step.Target);
                        break;
                    case "flag":
                        CheckValueId(at, "flag", step.Target);
                        break;
                    case "image":
                        if (!UsePicture("pictures", step.Target))
                            _r.Error(at, $"絵 pictures/{step.Target}.png が無い");
                        break;
                    case "sound":
                        AudioCall(at, "sounds", "効果音", step.Target);
                        break;
                    case "music":
                        AudioCall(at, "music", "曲", step.Target);
                        break;
                    case "story":
                        StoryCall(at, where, step.Target, 0);
                        break;
                    case "end":
                        if (i < ev.Steps.Count - 1)
                            _r.Warn(at, "end で決闘が終わるので、この後に書いたことは行われない");
                        break;
                }
            }
        }

        private void CheckDuelSpeaker(string where, string speaker)
        {
            if (speaker == "narrator" || DuelStepDef.Sides.Contains(speaker))
                return;
            if (!IsOwnCharacter(speaker))
                Unknown(where, "話し手 (player / enemy / narrator / キャラの ID)", speaker, "duel_character");
            else if (!File.Exists(Path.Combine(CharDir(speaker), "icon.png")))
                _r.Error(where, $"characters/{speaker}/icon.png が無い (決闘の台詞に出す顔の絵)");
        }

        /// <param name="moment">決闘のイベントの at。決闘の条件でなければ null。</param>
        private void CheckDuelValue(string where, string kind, string arg, string moment)
        {
            if (moment == null)
                _r.Error(where, $"{kind} は決闘のイベント (duels の events) の条件でだけ使える");
            else if (kind == ConditionValues.DuelRound)
            {
                if (arg != "now")
                    _r.Error(where, $"{kind} は \"now\" にする");
            }
            else if (ConditionValues.DuelBySide.Contains(kind))
            {
                if (!DuelStepDef.Sides.Contains(arg))
                    _r.Error(where, $"{kind} は \"player\" か \"enemy\" にする");
            }
            else if (ConditionValues.DuelByEffect.Contains(kind))
            {
                if (arg == null)
                    _r.Error(where, $"{kind} の値は効果キーの文字列にする");
                else
                    CheckEffect(where, arg);
            }
            else if (!ConditionValues.ActionsFor(kind).Contains(arg))
                _r.Error(where, $"{kind} は {string.Join(" ", ConditionValues.ActionsFor(kind))} のどれかにする");
            else if (moment != "result" && (moment != "action" || ConditionValues.IsHit(kind)))
                _r.Error(where, $"{kind} は、at が \"{moment}\" のイベントではまだ決まっていない ({(ConditionValues.IsHit(kind) ? "result" : "action か result")} にする)");
        }

        private bool EffectExists(string key) =>
            _m.Effects.Any(e => e.Key == key) || (_reference != null && _reference.Has("effect", key));

        private void CheckEffect(string where, string key)
        {
            if (!EffectExists(key))
                Unknown(where, "効果 (scenario.json の effects)", key, "effect");
        }

        /// <summary>自前の画像を使ったことにする。その名前の画像が無ければ false。</summary>
        private bool UsePicture(string folder, string name)
        {
            string path = Path.Combine(Path.Combine(_dir, folder), name + ".png");
            if (!File.Exists(path))
                return false;
            _usedFiles.Add(path);
            return true;
        }
    }
}
