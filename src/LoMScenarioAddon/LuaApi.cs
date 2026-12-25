// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.Linq;
using LoMScenarioAddon.Shared;
using MoonSharp.Interpreter;
using Mortal.Core;

namespace LoMScenarioAddon
{
    /// <summary>
    /// Lua から使う自前の関数 (表 lsa)。
    ///   lsa.affinity("brother4") など: 条件の値と同じものを数で返す (種類は ConditionValues.ById)
    ///   lsa.time(): 年, 月, 旬
    ///   lsa.dice("判定ID", { "選択肢", ... }): サイコロ判定の画面を出し、何番目の結果かを返す
    ///   lsa.voice("名前"): 次の台詞で voices/&lt;名前&gt; を鳴らす
    ///   lsa.set_title_partner("ID"): タイトル画面で主人公の隣に出すキャラを決める
    /// </summary>
    internal static class LuaApi
    {
        // 待ち合わせ (runwait) は Lua のコルーチンの中でしか使えないので、画面を出す部分は Lua で書く。手順は公式シナリオと同じ。
        private const string Prelude = @"
function lsa.dice(name, options)
	local labels, sides = lsa._dice(name, options)
	if labels == nil then return 1 end
	setmenudialog(menudialogs.Dice)
	local first = math.random(0, sides)
	dicemenudialog.SetRandom(sides, first)
	local result = checkpointmanager.Dice(name, first)
	dicemenudialog.Setup(result.ResultCount, result.Result, result.Header, result.Additions)
	runwait(dicemenudialog.ExecuteRoll(labels, 1, name))
	return dicemenudialog.ResultSelection
end
";

        private static readonly Dictionary<string, StatValueReference> _values = new Dictionary<string, StatValueReference>();

        /// <summary>シナリオを始める直前に呼ぶ。同じ Lua 環境には一度だけ入れる。</summary>
        internal static void Install(Fungus.LuaEnvironment environment)
        {
            environment.InitEnvironment();
            var script = environment.Interpreter;
            if (script == null || script.Globals.Get("lsa").Type == DataType.Table)
                return;
            var lsa = new Table(script);
            foreach (string kind in ConditionValues.ById)
            {
                string captured = kind;
                lsa[kind] = DynValue.NewCallback((context, args) => DynValue.NewNumber(Read(captured, Text(args, 0))), "lsa." + kind);
            }
            lsa["time"] = DynValue.NewCallback((context, args) =>
            {
                var time = PlayerStatManagerData.Instance.GameTime;
                return DynValue.NewTuple(DynValue.NewNumber(time.Year), DynValue.NewNumber(time.Month), DynValue.NewNumber((int)time.Stage));
            }, "lsa.time");
            lsa["voice"] = DynValue.NewCallback((context, args) =>
            {
                Voices.SetNext(Text(args, 0));
                return DynValue.Void;
            }, "lsa.voice");
            lsa["set_title_partner"] = DynValue.NewCallback((context, args) =>
            {
                TitleScreen.SetPartner(Text(args, 0));
                return DynValue.Void;
            }, "lsa.set_title_partner");
            lsa["_dice"] = DynValue.NewCallback((context, args) => PrepareDice(context.GetScript(), Text(args, 0), args.Count > 1 ? args[1].Table : null), "lsa._dice");
            script.Globals["lsa"] = lsa;
            script.DoString(Prelude, null, "lsa");
        }

        private static string Text(CallbackArguments args, int index)
        {
            return args.Count > index ? args[index].CastToString() : null;
        }

        /// <summary>条件の値と同じものを読む。名前の間違いはログに出し、0 を返す (シナリオは止めない)。</summary>
        private static int Read(string kind, string id)
        {
            string key = kind + "/" + id;
            if (!_values.TryGetValue(key, out var reference))
            {
                var errors = new List<string>();
                reference = PositionEvents.Value(new Dictionary<string, object> { [kind] = id }, $"lsa.{kind}", errors);
                foreach (var e in errors)
                    Plugin.Log.LogError(e);
                _values[key] = reference;
            }
            return reference != null ? reference.GetValue() : 0;
        }

        /// <summary>選択肢を、公式と同じ「テキストキー|範囲」の並びにする。判定が無ければ nil。</summary>
        private static DynValue PrepareDice(Script script, string name, Table options)
        {
            var def = Plugin.Manifest?.Dice.FirstOrDefault(d => d.Id == name);
            if (def == null)
            {
                Plugin.Log.LogError($"lsa.dice: '{name}' is not in \"dice\" of scenario.json, 1 is returned");
                return DynValue.NewNil();
            }
            var texts = options != null ? options.Values.Select(v => v.CastToString() ?? "").ToList() : new List<string>();
            if (texts.Count != def.Results.Count)
                Plugin.Log.LogError($"lsa.dice: '{name}' has {def.Results.Count} results but {texts.Count} options were given");
            var labels = new Table(script);
            for (int i = 0; i < def.Results.Count; i++)
            {
                string text = i < texts.Count ? texts[i] : "";
                labels.Append(DynValue.NewString(TextKey(name, text) + "|" + def.Results[i].Label));
            }
            return DynValue.NewTuple(DynValue.NewTable(labels), DynValue.NewNumber(def.Sides));
        }

        // text.<言語>.csv に Story/<text> があればキーとして扱う。無ければ本文そのものを登録してキーを付ける
        private static string TextKey(string name, string text)
        {
            if (Plugin.Content.TryGetText("Story/" + text, out _))
                return text;
            return StoryTextKeys.Register("dice_" + name, text, Plugin.Content);
        }
    }
}
