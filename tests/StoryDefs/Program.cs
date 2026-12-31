// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LoMScenarioAddon;
using LoMScenarioAddon.Shared;
using LoMScenarioTool;
using MoonSharp.Interpreter;

internal static class Program
{
    private static int _checks;
    private static string _root;

    private static void Main()
    {
        _root = Path.Combine(Path.GetTempPath(), "lom-story-defs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        try
        {
            CheckAnchors();
            CheckPatchedFlow();
            CheckPatchedScripts();
            CheckIncludes();
            CheckManifest();
            CheckWhenShapes();
            CheckDice();
            CheckDuels();
            CheckGrowth();
            CheckValidator();
            CheckReference();
            Console.WriteLine($"Story definition checks passed: {_checks}");
        }
        finally
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    // ---- 目印と差し込み ----

    private const string Official =
        "log(\"start\")\n" +
        "local menu = {}\n" +
        "menu[1] = \"a\"\n" +
        "log(\"same\")\n" +
        "log(\"same\")\n" +
        "log(\"end \" .. #menu)\n";

    private static ScriptInsertion Insert(string at, string code, PatchPlace where = PatchPlace.Before, int? nth = null, int lines = 1, string condition = null, string once = null) =>
        new ScriptInsertion { Name = "patch 'x'", At = at, Code = code, Where = where, Nth = nth, Lines = lines, Condition = condition, OnceFlag = once };

    private static List<string> Errors(params ScriptInsertion[] insertions)
    {
        var errors = new List<string>();
        ScriptPatcher.Apply(Official, insertions, errors);
        return errors;
    }

    private static void CheckAnchors()
    {
        Check(ScriptPatcher.Apply(Official, new ScriptInsertion[0], new List<string>()) == Official, "script without patches is unchanged");
        Check(ScriptPatcher.Apply(Official.Replace("\n", "\r\n"), new ScriptInsertion[0], new List<string>()) == Official, "line endings are normalised");
        Check(Errors(Insert("no such line", "x()")).Single().Contains("was not found"), "missing anchor is reported");
        Check(Errors(Insert("log(\"same\")", "x()")).Single().Contains("matches 2 lines (4, 5)"), "ambiguous anchor lists the lines");
        Check(Errors(Insert("log(\"same\")", "x()", nth: 3)).Single().Contains("only 2 line(s)"), "nth past the last match is reported");
        Check(Errors(Insert("log(\"same\")", "x()", nth: 2)).Count == 0, "nth picks one of the matches");
        Check(Errors(Insert("local menu", "x()", PatchPlace.Replace, condition: "c")).Single().Contains("local"), "conditional replace of a local line is rejected");
        Check(Errors(Insert("log(\"end", "x()", PatchPlace.Replace, lines: 9)).Single().Contains("run past the end"), "replace past the end is rejected");
        Check(Errors(Insert("local menu", "x()", PatchPlace.Replace, lines: 2), Insert("menu[1]", "y()", PatchPlace.Replace)).Single().Contains("overlap"), "overlapping replaces are rejected");
        // 差し込んだ Lua に含まれる文字列は、他の差し込みの目印にならない
        Check(Errors(Insert("local menu", "log(\"end\")"), Insert("log(\"end", "y()")).Count == 0, "anchors are searched in the original script only");
    }

    /// <summary>差し込んだ本文を実際に流し、log に渡った文字列を返す。</summary>
    private static string Run(string source, IEnumerable<ScriptInsertion> insertions, bool condition = true)
    {
        var errors = new List<string>();
        string patched = ScriptPatcher.Apply(source, insertions, errors);
        Check(errors.Count == 0, "patches apply without errors: " + string.Join(" / ", errors));
        var script = new Script(CoreModules.Preset_SoftSandbox);
        var output = new List<string>();
        script.Globals["log"] = (Action<string>)output.Add;
        var checkpoint = new Table(script);
        checkpoint["Condition"] = (Func<string, bool>)(name => { output.Add("?" + name); return condition; });
        script.Globals["checkpointmanager"] = checkpoint;
        var stat = new Table(script);
        stat["SetFlag"] = (Action<string, int>)((name, value) => output.Add(name + "=" + value));
        script.Globals["statmodifymanager"] = stat;
        var lua = new Table(script);
        lua["SetNextScript"] = (Action<string>)(name => output.Add("next " + name));
        lua["Init"] = (Action)(() => output.Add("init"));
        script.Globals["luamanager"] = lua;
        script.DoString(patched);
        return string.Join("|", output);
    }

    private static void CheckPatchedFlow()
    {
        Check(Run(Official, new[] { Insert("log(\"end", "menu[#menu + 1] = \"b\"") }) == "start|same|same|end 2", "inserted code sees the script's locals");
        Check(Run(Official, new[] { Insert("log(\"start\")", "log(\"after\")", PatchPlace.After) }) == "start|after|same|same|end 1", "after");
        Check(Run(Official, new[] { Insert("menu[1]", "menu = { 1, 2, 3 }", PatchPlace.Replace) }) == "start|same|same|end 3", "replace");
        Check(Run(Official, new[] { Insert("local menu", "local menu = { 1, 2 }", PatchPlace.Replace, lines: 2) }) == "start|same|same|end 2", "replaced local stays visible");
        var conditional = Insert("log(\"start\")", "log(\"new\")", PatchPlace.Replace, condition: "c", once: "f");
        Check(Run(Official, new[] { conditional }) == "?c|f=1|new|same|same|end 1", "conditional replace runs the new code and sets the flag");
        Check(Run(Official, new[] { conditional }, condition: false) == "?c|start|same|same|end 1", "conditional replace keeps the original otherwise");
        Check(Run(Official, new[] { Insert("log(\"end", "log(\"1\")"), Insert("log(\"end", "log(\"2\")") }) == "start|same|same|1|2|end 1", "patches at one line keep their order");

        var jump = ScriptInsertion.From(new PatchDef { Id = "j", At = "log(\"end", Story = "lsa_x", When = new Dictionary<string, object>() }, null);
        Check(Run(Official, new[] { jump }) == "start|same|same|?lsa_patch_j|next lsa_x|init", "story patch leaves the official script");
        Check(Run(Official, new[] { jump }, condition: false) == "start|same|same|?lsa_patch_j|end 1", "story patch is skipped when its condition fails");
        var replacedByStory = ScriptInsertion.From(new PatchDef { Id = "r", At = "log(\"start\")", Where = PatchPlace.Replace, Story = "lsa_x" }, null);
        Check(Run(Official, new[] { replacedByStory }) == "next lsa_x|init", "story patch can replace a line without a condition");
    }

    /// <summary>ゲームの中で、シナリオを始めるときの組み立て。</summary>
    private static void CheckPatchedScripts()
    {
        Plugin.Manifest = Load(@"{ ""id"": ""x"", ""patches"": [
            { ""id"": ""reply"", ""script"": ""replaced"", ""at"": ""やあ。"", ""where"": ""after"", ""code"": ""reply"" },
            { ""id"": ""broken"", ""script"": ""replaced"", ""at"": ""またね。"", ""code"": ""broken"" },
            { ""id"": ""official"", ""script"": ""official"", ""at"": ""やあ。"", ""where"": ""after"", ""code"": ""reply"" } ] }", out _);
        Plugin.Content = new ScenarioContent();
        Plugin.Content.PatchCodes["reply"] = "say(\"元気？\")";
        Plugin.Content.PatchCodes["broken"] = "say(";
        const string script = "say(\"やあ。\")\nsay(\"またね。\")";

        // 公式シナリオを同名の story/ で置き換えていて、その台詞の文を目印にした差し込み
        Plugin.Content.Stories["replaced"] = script;
        Check(StoryPatches.TryGetPatchedScript("replaced", out var code) && Said(code) == "やあ。|元気？|またね。", "a line of a replaced script can be the anchor");
        Check(!code.Contains("say(\""), "every line of a replaced script is keyed for read tracking");
        Check(Plugin.Log.Errors.Count == 1 && Plugin.Log.Errors[0].Contains("'broken'"), "only the patch that does not compile is dropped: " + string.Join(" / ", Plugin.Log.Errors));

        UnityEngine.Resources.Texts[StoryPatches.OfficialFolder + "/official"] = script;
        Check(StoryPatches.TryGetPatchedScript("official", out code) && Said(code) == "やあ。|元気？|またね。", "an official script is patched");
        Check(code.Contains("say(\"やあ。\")") && !code.Contains("元気？"), "only the inserted lines of an official script are keyed");
        Check(!StoryPatches.TryGetPatchedScript("other", out _), "a script without patches is left to the game");

        // if の行と end の行を別々に差し替える組は、片方だけでは構文エラーになる
        CheckRecovery("alone", "二つ目|四つ目");
        CheckRecovery("with a broken insertion", "二つ目|四つ目", ("broken", "三つ目", "before", "say("));
        CheckRecovery("with a broken replacement", "二つ目|四つ目", ("broken", "四つ目", "replace", "say("));
        CheckRecovery("with two broken replacements", "二つ目|四つ目", ("broken1", "二つ目", "replace", "say("), ("broken2", "四つ目", "replace", "if"));
        CheckRecovery("with a broken and a correct replacement", "二つ目|よっつめ",
            ("broken", "三つ目", "after", "end"), ("last", "四つ目", "replace", "say(\"よっつめ\")"));
    }

    /// <summary>1 行目と 3 行目を if true then と end に差し替える組が、壊れた差し込みと一緒でも残ること。</summary>
    private static void CheckRecovery(string name, string expected, params (string Id, string At, string Where, string Code)[] others)
    {
        var patches = new[] { ("open", "一つ目", "replace", "if true then"), ("close", "三つ目", "replace", "end") }.Concat(others).ToList();
        Plugin.Manifest = Load($"{{ \"id\": \"x\", \"patches\": [{string.Join(", ", patches.Select(p =>
            $"{{ \"id\": \"{p.Item1}\", \"script\": \"pair\", \"at\": \"{p.Item2}\", \"where\": \"{p.Item3}\", \"code\": \"{p.Item1}\" }}"))}] }}", out _);
        Plugin.Content = new ScenarioContent();
        foreach (var p in patches)
            Plugin.Content.PatchCodes[p.Item1] = p.Item4;
        UnityEngine.Resources.Texts[StoryPatches.OfficialFolder + "/pair"] = "say(\"一つ目\")\nsay(\"二つ目\")\nsay(\"三つ目\")\nsay(\"四つ目\")";
        Plugin.Log.Errors.Clear();
        StoryPatches.TryGetPatchedScript("pair", out var code);
        string said = Said(code);
        var broken = others.Where(p => p.Id.StartsWith("broken", StringComparison.Ordinal)).Select(p => p.Id).ToList();
        Check(said == expected && Plugin.Log.Errors.Count == broken.Count && broken.All(id => Plugin.Log.Errors.Any(e => e.Contains($"'{id}'"))),
            $"replacements that need each other are kept {name}: {said} / {string.Join(" / ", Plugin.Log.Errors)}");
    }

    /// <summary>シナリオを流し、画面に出る台詞を返す。</summary>
    private static string Said(string code)
    {
        var script = new Script(CoreModules.Preset_SoftSandbox);
        var output = new List<string>();
        script.Globals["say"] = (Action<string>)output.Add;
        var lua = new Table(script);
        lua["GetStoryText"] = (Func<string, string>)(key => Plugin.Content.Texts["Story/" + key]);
        script.Globals["luamanager"] = lua;
        script.DoString(code);
        return string.Join("|", output);
    }

    private static void CheckIncludes()
    {
        var files = new Dictionary<string, string> { ["a"] = "A\n--@include b\n", ["b"] = "B", ["loop"] = "--@include loop" };
        string Expand(string code, List<string> errors) => ScriptIncludes.Expand(code, n => files.TryGetValue(n, out var body) ? body : null, errors);
        var none = new List<string>();
        Check(Expand("x\r\n  --@include a\r\ny", none) == "x\r\nA\nB\n\r\ny" && none.Count == 0, "includes expand recursively");
        Check(Expand("say(\"--@include a\")", none) == "say(\"--@include a\")", "only a line that starts with the directive is expanded");
        var errors = new List<string>();
        Expand("--@include loop\n--@include missing", errors);
        Check(errors.Count == 2 && errors[0].Contains("circular") && errors[1].Contains("lib/missing.lua not found"), "circular and missing includes are reported");
    }

    // ---- scenario.json ----

    private static ScenarioManifest Load(string json, out List<string> warnings)
    {
        string path = Path.Combine(_root, "manifest.json");
        File.WriteAllText(path, json);
        warnings = new List<string>();
        return ScenarioManifest.Load(path, warnings);
    }

    private static void CheckManifest()
    {
        var m = Load(@"{ ""id"": ""x"",
            ""patches"": [
                { ""id"": ""p1"", ""script"": ""s"", ""at"": ""a"", ""code"": ""c"", ""once"": true, ""when"": { ""items"": [ { ""left"": 1, ""op"": ""="", ""right"": 1 } ] } },
                { ""id"": ""p1"", ""script"": ""s"", ""at"": ""a"", ""code"": ""c"" },
                { ""id"": ""p2"", ""script"": ""s"", ""at"": ""a"" },
                { ""id"": ""p3"", ""script"": ""s"", ""at"": ""a"", ""code"": ""c"", ""story"": ""d"" },
                { ""id"": ""p4"", ""script"": ""s"", ""at"": ""a"", ""code"": ""c"", ""where"": ""inside"" },
                { ""id"": ""p5"", ""script"": ""s"", ""at"": ""a"", ""code"": ""c"", ""lines"": 2 },
                { ""id"": ""p6"", ""script"": ""s"", ""at"": ""a"", ""code"": ""c"", ""where"": ""replace"", ""lines"": 2, ""nth"": 3 } ],
            ""switches"": { ""s1"": { ""cases"": [ { ""when"": {} }, { ""when"": {}, ""result"": 7 } ], ""else"": 0 }, ""s2"": { ""cases"": [] } },
            ""dice"": [ { ""id"": ""d1"", ""adds"": [ { ""stat"": ""mental"", ""rate"": -0.5 }, { ""foo"": 1 } ], ""results"": [ "">=80"", ""<80"" ] },
                        { ""id"": ""d2"", ""results"": [ "">=80"" ] }, { ""id"": ""d3"", ""results"": [ "">=80"", ""low"" ] },
                        { ""id"": ""d4"", ""results"": [ "">=80"", "">=60"", "">=40"", "">=20"", ""<20"" ] } ],
            ""items"": [ { ""id"": ""i1"", ""kind"": ""special"" }, { ""id"": ""i2"", ""cost"": 5 }, { ""id"": ""i3"", ""kind"": ""book"" } ],
            ""missions"": [ { ""id"": ""m1"", ""story"": ""s"", ""from"": [2, 1, 1] }, { ""id"": ""m2"", ""story"": ""s"", ""from"": [2, 13, 1] }, { ""id"": ""p1"", ""story"": ""s"" } ],
            ""achievements"": [ ""a1"", ""a1"", ""A2"" ] }", out var warnings);
        Check(string.Join(",", m.Patches.Select(p => p.Id)) == "p1,p6", "invalid patches are dropped");
        Check(m.Patches[1].Where == PatchPlace.Replace && m.Patches[1].Lines == 2 && m.Patches[1].Nth == 3, "patch options are read");
        var full = m.Patches[0].FullCondition();
        Check(((List<object>)full["items"]).Count == 2 && m.Patches[0].OnceFlag == "lsa_done_p1", "once and when are combined");
        Check(m.Switches.Count == 1 && m.Switches[0].Cases[0].Result == 1 && m.Switches[0].Cases[1].Result == 7 && m.Switches[0].Else == 0, "switches");
        Check(m.Dice.Count == 1 && m.Dice[0].Adds.Count == 1 && m.Dice[0].Adds[0].Rate == -0.5, "dice");
        Check(m.Items.Count == 2 && m.Items[0].Special && !m.Items[1].Special && m.Items[1].Cost == 5, "items");
        Check(m.Missions.Count == 1 && m.Missions[0].From[0] == 2 && m.Missions[0].To == null, "missions");
        Check(m.Achievements.Count == 1, "achievements");
        Check(warnings.Count == 15, "each rejected entry has a warning: " + warnings.Count);

        m = Load(@"{ ""books"": [ { ""id"": ""b"", ""base"": ""2001"", ""levels"": [
            { ""points"": 1 },
            { ""requires"": { ""items"": [
                { ""left"": { ""stat"": ""mental"" }, ""op"": "">="", ""right"": 5 },
                { ""logic"": ""OR"", ""items"": [ { ""left"": { ""misc"": ""1"" }, ""op"": "">"", ""right"": 0 }, { ""left"": { ""book"": ""2"" }, ""op"": "">"", ""right"": 0 } ] } ] } },
            { ""requires"": { ""logic"": ""OR"", ""items"": [ { ""left"": { ""talent"": ""1"" }, ""op"": "">"", ""right"": 0 }, { ""left"": { ""special"": ""2"" }, ""op"": "">"", ""right"": 0 } ] } },
            { ""requires"": { ""items"": [ { ""left"": { ""flag"": ""1"" }, ""op"": "">"", ""right"": 0 }, { ""logic"": ""AND"", ""items"": [] } ] } } ] } ] }", out warnings);
        var levels = m.Books[0].Levels;
        Check(levels[0].Requires.Count == 0, "no requirements");
        Check(string.Join(",", levels[1].Requires.Select(g => g.Count)) == "1,2", "AND with an OR group");
        Check(string.Join(",", levels[2].Requires.Select(g => g.Count)) == "2", "OR becomes one group");
        Check(levels[3].Requires.Count == 0 && warnings.Count == 2, "unsupported requirements are reported");
    }

    /// <summary>when の書き間違いは条件なし (null) と区別がつかないので、その項目ごと飛ばして知らせる。</summary>
    private static void CheckWhenShapes()
    {
        // # のところに when を書く。書かないときは空
        var sections = new (string Name, string Json, string Where, Func<ScenarioManifest, bool> Read)[]
        {
            ("events", @"""events"": [ { ""id"": ""e1"", ""position"": ""p"", ""story"": ""s""# } ]", "event 'e1'",
                m => m.Events.Any(e => e.When == null)),
            ("visits", @"""visits"": [ { ""id"": ""v1"", ""position"": ""p"", ""story"": ""s""# } ]", "visit 'v1'",
                m => m.Visits.Any(v => v.When == null)),
            ("patches", @"""patches"": [ { ""id"": ""p1"", ""script"": ""s"", ""at"": ""a"", ""code"": ""c""# } ]", "patch 'p1'",
                m => m.Patches.Any(p => p.When == null)),
            ("missions", @"""missions"": [ { ""id"": ""m1"", ""story"": ""s""# } ]", "mission 'm1'",
                m => m.Missions.Any(x => x.When == null)),
            ("battle_skills", @"""battle_skills"": [ { ""id"": ""k1"", ""base"": ""girl4""# } ]", "battle skill 'k1'",
                m => m.BattleSkills.Any(k => k.When == null)),
            ("developments.from", @"""developments"": [ { ""id"": ""d1"", ""base"": ""Melee_10"", ""points"": [1], ""from"": [ { ""id"": ""Melee_01""# } ] } ]", "development 'd1': from 'Melee_01'",
                m => m.Developments.Single().From.Any(f => f.When == null)),
        };
        foreach (var (name, json, where, read) in sections)
        {
            foreach (var bad in new[] { @"""lsa_met = 1""", @"[ { ""left"": 1, ""op"": ""="", ""right"": 1 } ]", "1" })
            {
                var broken = Load("{ " + json.Replace("#", @", ""when"": " + bad) + " }", out var problems);
                Check(problems.Count == 1 && problems[0].StartsWith(where + ": 'when' must be an object", StringComparison.Ordinal),
                    $"{name}: a when written as {bad} is reported: " + string.Join("\n", problems));
                Check(!read(broken), $"{name}: a when written as {bad} does not work unconditionally");
            }
            var omitted = Load("{ " + json.Replace("#", "") + " }", out var none);
            Check(none.Count == 0 && read(omitted), $"{name}: without when it has no condition: " + string.Join("\n", none));
        }

        // 同じ項目の正しい from はつながる
        var m2 = Load(@"{ ""developments"": [ { ""id"": ""d1"", ""base"": ""Melee_10"", ""points"": [1],
            ""from"": [ { ""id"": ""Melee_01"", ""when"": ""x"" }, { ""id"": ""Melee_02"" } ] } ] }", out var warnings);
        Check(warnings.Count == 1 && m2.Developments.Single().From.Single().Id == "Melee_02", "only the broken from is dropped");
    }

    private static void CheckDice()
    {
        var dice = new DiceDef { Id = "d" };
        dice.Results.AddRange(new[] { ">=80", ">=40", "<40" }.Select(DiceRange.Parse));
        Check(new[] { 120, 80, 79, 40, 39, -5 }.Select(dice.Resolve).SequenceEqual(new[] { 1, 1, 2, 2, 3, 3 }), "dice results are checked from the top");
        Check(DiceRange.Parse(" <= 20 ").Label == "<=20" && DiceRange.Parse("20") == null && DiceRange.Parse(null) == null, "dice ranges");
        Check(new[] { "=5", "!=5", "<5", "<=5", ">5", ">=5" }.Select(r => DiceRange.Parse(r).Contains(5)).SequenceEqual(new[] { true, false, false, true, false, true }), "dice operators");
    }

    // ---- 検査ツール ----

    private static Report Validate(string name, string json, Dictionary<string, string> files, Reference reference = null)
    {
        string dir = Path.Combine(_root, name);
        files = new Dictionary<string, string>(files) { ["scenario.json"] = json };
        if (!files.ContainsKey("text.ja.csv"))
            files["text.ja.csv"] = "x,y\n";
        foreach (var file in files)
        {
            string path = Path.Combine(dir, file.Key);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, file.Value);
        }
        var report = new Report();
        new Validator(dir, report, reference).Run();
        return report;
    }

    private static string Messages(Report report)
    {
        var old = Console.Out;
        var writer = new StringWriter();
        Console.SetOut(writer);
        try
        {
            report.Print(true);
        }
        finally
        {
            Console.SetOut(old);
        }
        return writer.ToString();
    }

    private static void CheckValidator()
    {
        var report = Validate("conditions", @"{ ""conditions"": {
            ""ok"": { ""items"": [ { ""left"": { ""time"": ""now"" }, ""op"": "">="", ""right"": { ""time"": [1, 4, 1] } }, { ""logic"": ""OR"", ""items"": [ { ""left"": { ""condition"": ""a"" }, ""op"": ""="", ""right"": 1 } ] } ] },
            ""a"": { ""items"": [ { ""left"": { ""condition"": ""b"" }, ""op"": ""="", ""right"": 1 } ] },
            ""b"": { ""items"": [ { ""left"": { ""condition"": ""a"" }, ""op"": ""="", ""right"": 1 } ] },
            ""bad"": { ""logic"": ""XOR"", ""items"": [ { ""left"": 1, ""op"": ""=="", ""right"": { ""tiem"": 1 } }, { ""left"": 1 } ] },
            ""empty"": { } },
            ""visits"": [ { ""id"": ""v1"", ""position"": ""Mall"", ""story"": ""s"", ""when"": { ""items"": [ { ""left"": { ""condition"": ""ok"" }, ""op"": ""="", ""right"": 1 } ] } },
                          { ""id"": ""v2"", ""position"": ""Mall"", ""story"": ""s"", ""when"": { ""items"": [ { ""left"": { ""condition"": ""C_001"" }, ""op"": ""="", ""right"": 1 } ] } } ] }",
            new Dictionary<string, string> { ["story/s.lua"] = "" });
        string text = Messages(report);
        Check(report.Count(Level.Error) == 8, "condition mistakes are errors:\n" + text);
        Check(text.Contains("visits.v2.when: 条件 'C_001'") && !text.Contains("visits.v1"), "visits cannot use the game's conditions");
        Check(!text.Contains("conditions.ok"), "a correct condition is not reported");
        Check(text.Contains("conditions.a: 条件が自分自身を参照している") && text.Contains("conditions.b: 条件が自分自身を参照している"), "circular conditions are found");

        report = Validate("lua", @"{ ""characters"": [], ""dice"": [ { ""id"": ""my_roll"", ""results"": [ "">=80"", ""<=70"" ] } ], ""items"": [ { ""id"": ""my_item"", ""kind"": ""special"" } ] }",
            new Dictionary<string, string>
            {
                ["story/my_a.lua"] = "--@include my_lib\n--@include my_none\nlocal r = lsa.dice(\"my_roll\", { \"a\" })\nlsa.misc(\"my_item\")\nlsa.foo(\"x\")\nmainui.DisplayItemMessage(\"special\", \"add\", \"my_item\")",
                ["lib/my_lib.lua"] = "local x = 1",
                ["lib/my_unused.lua"] = "local x = 1",
            });
        text = Messages(report);
        Check(text.Contains("lib/my_none.lua not found"), "missing include");
        Check(text.Contains("結果は 2 個だが、選択肢が 1 個ある"), "dice option count");
        Check(text.Contains("'my_item' は貴重品 (special)として定義してあるが、雑物として使っている"), "item kind");
        Check(text.Contains("lsa.foo という関数は無い"), "unknown lsa function");
        Check(text.Contains("合計が 71〜79 の間 (9 通り) のときの範囲が results に無い"), "dice range gap:\n" + text);
        Check(text.Contains("lib/my_unused.lua") && !text.Contains("lib/my_lib.lua: どの"), "unused library");
        Check(text.Contains("テキスト 'Special/Title/my_item' が無い") && text.Contains("items/my_item.png: 見つからない"), "item texts and picture");
    }

    // ---- 決闘 ----

    private static void CheckDuels()
    {
        var m = Load(@"{ ""characters"": [ { ""id"": ""my_a"" } ], ""duels"": [
            { ""id"": ""my_own"", ""character"": ""my_a"", ""background"": ""camp"", ""keep_events"": true },
            { ""id"": ""my_official"", ""enemy"": ""Enemy_1"" }, { ""id"": ""my_nobody"" }, { ""id"": ""my_typo"", ""character"": ""my_b"", ""enemy"": ""Enemy_1"" },
            { ""id"": ""my_events"", ""template"": ""0001"", ""events"": [
                { ""at"": ""start"", ""do"": [ { ""say"": ""enemy"", ""text"": ""x"" }, { ""image"": ""p"" }, { ""health"": ""player"", ""percent"": -10 }, { ""idle"": 2 } ] },
                { ""at"": ""result"", ""once"": false, ""when"": { ""items"": [] }, ""do"": [ { ""effect"": ""E"", ""to"": ""enemy"", ""remove"": true }, { ""force"": ""enemy"", ""action"": ""none"" }, { ""end"": ""win"" } ] } ] } ] }", out var warnings);
        Check(string.Join(",", m.Duels.Select(d => d.Id)) == "my_own,my_official,my_events" && warnings.Count == 2, "duels need a character or an official enemy: " + string.Join(" / ", warnings));
        Check(m.Duels[0].Background == "camp" && m.Duels[0].KeepEvents && m.Duels[1].Character == null && !m.Duels[1].KeepEvents, "duel fields");
        var start = m.Duels[2].Events[0];
        Check(start.Once && start.When == null && start.Steps[1].Value == 2 && start.Steps[1].Fade == 0.5 && start.Steps[2].Mode == "percent" && start.Steps[2].Value == -10 && start.Steps[3].Value == 2, "event defaults and numbers");
        var result = m.Duels[2].Events[1];
        Check(!result.Once && result.When != null && result.Steps[0].Remove && result.Steps[0].Side == "enemy" && result.Steps[2].Target == "win", "event options");

        var mistakes = new[]
        {
            @"{ ""at"": ""later"", ""do"": [ { ""wait"": 1 } ] }", @"{ ""at"": ""round"" }", @"{ ""at"": ""round"", ""when"": 1, ""do"": [ { ""wait"": 1 } ] }",
        }.Concat(new[]
        {
            @"{ ""dance"": ""enemy"" }", @"{ ""say"": ""enemy"" }", @"{ ""say"": ""enemy"", ""text"": ""x"", ""key"": ""y"" }", @"{ ""say"": ""my_a"", ""text"": ""x"", ""side"": ""left"" }",
            @"{ ""effect"": ""E"" }", @"{ ""health"": ""all"", ""add"": 1 }", @"{ ""health"": ""enemy"" }", @"{ ""health"": ""enemy"", ""add"": 1, ""percent"": 1 }", @"{ ""flag"": ""F"", ""set"": ""1"" }",
            @"{ ""force"": ""enemy"", ""action"": ""run"" }", @"{ ""idle"": 0 }", @"{ ""image"": ""p"", ""seconds"": 0 }", @"{ ""end"": ""draw"" }", @"{ ""wait"": 1, ""text"": ""x"" }",
        }.Select(step => $@"{{ ""at"": ""round"", ""do"": [ {{ ""wait"": 1 }}, {step} ] }}"));
        foreach (var mistake in mistakes)
        {
            m = Load($@"{{ ""duels"": [ {{ ""id"": ""my_d"", ""template"": ""0001"", ""events"": [ {mistake}, {{ ""at"": ""start"", ""do"": [ {{ ""wait"": 1 }} ] }} ] }} ] }}", out warnings);
            Check(m.Duels[0].Events.Count == 1 && warnings.Count == 1 && warnings[0].StartsWith("duel 'my_d': events[0]"), "only the wrong event is skipped: " + mistake + " " + string.Join(" / ", warnings));
        }

        string dir = Path.Combine(_root, "duel-reference");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, ReferenceFiles.DuelNamesFile), "duel,0001,,\nenemy,Enemy_1,,\nduel_background,back_1,,\neffect,E1,,\neffect,L1_1,,\neffect_unit,U1,,\nduel_character,sir1,,\n");
        var files = new Dictionary<string, string> { ["story/my_after.lua"] = "say(\"x\")", ["pictures/my_p.png"] = "", ["backgrounds/my_bg.png"] = "" };
        const string valid = @"{ ""flags"": [ { ""id"": ""my_f"" } ], ""conditions"": { ""my_c"": { ""items"": [ { ""left"": { ""flag"": ""my_f"" }, ""op"": ""="", ""right"": 1 } ] } },
            ""duels"": [ { ""id"": ""my_d"", ""template"": ""0001"", ""enemy"": ""Enemy_1"", ""background"": ""back_1"", ""events"": [
                { ""at"": ""result"", ""when"": { ""items"": [ { ""left"": { ""enemy_hit"": ""attack"" }, ""op"": ""="", ""right"": 1 }, { ""left"": { ""player_effect"": ""E1"" }, ""op"": "">"", ""right"": { ""condition"": ""my_c"" } } ] },
                  ""do"": [ { ""say"": ""sir1"", ""text"": ""x"" }, { ""effect"": ""E1"", ""to"": ""enemy"" }, { ""image"": ""my_p"" }, { ""flag"": ""my_f"", ""add"": 1 }, { ""story"": ""my_after"" }, { ""end"": ""win"" } ] } ] },
              { ""id"": ""my_e"", ""template"": ""0001"", ""background"": ""my_bg"" } ] }";
        var report = Validate("duel-valid", valid, files, Reference.Load(dir));
        string text = Messages(report);
        Check(!text.Contains("duels.") && !text.Contains("呼ばれていない") && !text.Contains("どこからも使われていない"), "a correct duel is not reported:\n" + text);

        report = Validate("duel-wrong", @"{ ""characters"": [ { ""id"": ""my_a"" } ], ""conditions"": { ""my_c"": { ""items"": [ { ""left"": { ""round"": ""now"" }, ""op"": ""="", ""right"": 1 } ] } },
            ""talents"": [ { ""id"": ""my_t"", ""base"": ""0019"", ""effect"": ""L1"" } ],
            ""duels"": [ { ""id"": ""my_d"", ""template"": ""0002"", ""enemy"": ""Enemy_2"", ""background"": ""back_2"", ""events"": [
                { ""at"": ""action"", ""when"": { ""items"": [ { ""left"": { ""enemy_hit"": ""attack"" }, ""op"": ""="", ""right"": 1 }, { ""left"": { ""health"": ""all"" }, ""op"": ""="", ""right"": 1 }, { ""left"": { ""condition"": ""C_001"" }, ""op"": ""="", ""right"": 1 } ] },
                  ""do"": [ { ""end"": ""win"" }, { ""say"": ""my_a"", ""text"": ""x"" }, { ""say"": ""sir2"", ""text"": ""x"" }, { ""effect"": ""E2"", ""to"": ""enemy"" }, { ""image"": ""my_none"" }, { ""story"": ""my_none"" } ] },
                { ""at"": ""round"", ""when"": { ""items"": [ { ""left"": { ""player_action"": ""attack"" }, ""op"": ""="", ""right"": 1 } ] }, ""do"": [ { ""wait"": 1 } ] } ] } ] }",
            new Dictionary<string, string>(), Reference.Load(dir));
        text = Messages(report);
        foreach (var expected in new[]
        {
            "'0002' は本編にも無い", "'Enemy_2' は本編にも無い", "'back_2' は本編にも無い", "'E2' は本編にも無い", "'sir2' は本編にも無い",
            "events[0].when.items[0].left: enemy_hit は、at が \"action\"", "events[1].when.items[0].left: player_action は、at が \"round\"", "health は \"player\" か \"enemy\"",
            "条件 'C_001' が scenario.json の conditions に無い", "conditions.my_c.items[0].left: round は決闘のイベント", "do[0]: end で決闘が終わる",
            "characters/my_a/icon.png が無い", "pictures/my_none.png が無い", "シナリオ 'my_none'",
        })
            Check(text.Contains(expected), $"duel mistake is reported: {expected}\n{text}");
        Check(!text.Contains("効果 (scenario.json の effects) 'L1'"), "a talent that shows its level refers to <effect>_1");
    }

    // ---- 開発項目と集団戦の技能 ----

    private static void CheckGrowth()
    {
        var m = Load(@"{ ""developments"": [
                { ""id"": ""d1"", ""base"": ""Melee_10"", ""points"": [10, 20, 30], ""cost"": 5, ""sect_level"": 9,
                  ""effects"": { ""attack"": 30, ""battle_poison"": [1, 2, 9], ""block"": [1, 2], ""speed"": 1, ""health"": -5 },
                  ""from"": [ { ""id"": ""Melee_01"", ""level"": 5 }, { ""level"": 1 } ], ""gives"": [ { ""id"": ""4101"" }, { ""id"": ""4102"", ""count"": 3 } ] },
                { ""id"": ""d2"", ""base"": ""Medi_01"", ""points"": [1] },
                { ""id"": ""d3"", ""base"": ""d1"", ""points"": [1] },
                { ""id"": ""d4"", ""base"": ""Melee_10"", ""points"": [] },
                { ""id"": ""d5"", ""base"": ""Melee_10"", ""points"": [1, ""2""] },
                { ""id"": ""d6"", ""base"": ""Melee_10"", ""points"": [1, 0] } ],
            ""battle_skills"": [
                { ""id"": ""s1"", ""base"": ""girl4"", ""cooldown"": 2.5, ""count"": 99, ""set"": { ""_damage"": 7 } },
                { ""id"": ""s2"", ""base"": ""girl4"" }, { ""id"": ""s3"" } ] }", out var warnings);
        Check(string.Join(",", m.Developments.Select(d => d.Id)) == "d1,d2" && string.Join(",", m.BattleSkills.Select(s => s.Id)) == "s1,s2", "invalid developments and skills are dropped");
        var first = m.Developments[0];
        Check(first.Points.SequenceEqual(new[] { 10, 20, 30 }) && first.Cost == 5 && first.SectLevel == 5, "development numbers");
        Check(string.Join(",", first.Effects.Keys) == "attack,battle_poison" && first.Effects["attack"].SequenceEqual(new[] { 30.0 }), "unknown effects, wrong level counts and negative values are dropped");
        Check(first.Effects["battle_poison"].SequenceEqual(new[] { 1.0, 2.0, 6.0 }), "values over the game's tables are lowered");
        Check(first.From.Count == 1 && first.From[0].Level == 5 && first.Gives["4101"] == 1 && first.Gives["4102"] == 3, "where it comes from and what it gives");
        var second = m.Developments[1];
        Check(second.Effects == null && second.Gives == null && second.Cost == null && second.SectLevel == null, "omitted parts follow the base");
        Check(m.BattleSkills[0].Cooldown == 2.5 && m.BattleSkills[0].Count == 20 && m.BattleSkills[1].Cooldown == null && m.BattleSkills[1].Count == null, "skill numbers");
        Check(warnings.Count == 10, "each mistake has a warning: " + string.Join("\n", warnings));

        // 公式の項目の中身が分かれば、base に無い数値や、届かないレベルまで確かめられる
        string dir = Path.Combine(_root, "reference-growth");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, ReferenceFiles.NamesFile), string.Join("\n",
            @"development,Melee_01,,""{ """"points"""": [1, 2], """"effects"""": { """"battle_damage"""": [1, 2] } }""",
            @"development,Melee_30,,""{ """"points"""": [1, 2], """"effects"""": { """"attack"""": [1, 2] } }""",
            @"development,Ball_01,,""{ """"points"""": [1, 2], """"effects"""": { } }""",
            @"development,Medi_01,,""{ """"points"""": [15], """"effects"""": { } }""",
            @"battle_skill,girl4,,""{ """"cooldown"""": 8, """"count"""": 1, """"set"""": { """"_damage"""": 10 } }""",
            @"battle_skill,girl9,,", "misc,4101,,"));
        var files = new Dictionary<string, string>
        {
            ["story/my_a.lua"] = "luamanager.SwapUpgradeItem(\"my_lua\", 2)\nluamanager.SetPlayerBattleSkill(\"my_learned\", 1)\nlsa.development_level(\"my_ok\")\nmainui.DisplayMessage(\"M_Add_Misc_my_pill\")",
            ["text.ja.csv"] = string.Join("\n", new[] { "my_ok", "my_lua" }.SelectMany(id => new[] { $"Equip/Name/{id},a", $"Equip/Desc/{id},a" })
                .Concat(new[] { "my_learned", "my_when" }.SelectMany(id => new[] { $"BattleSkill/Name/{id},a", $"BattleSkill/Desc/{id},a" }))
                .Concat(new[] { "Misc/Title/my_pill,a", "Misc/Name/my_pill,a", "Misc/Desc/my_pill,a" })),
        };
        const string valid = @"{ ""items"": [ { ""id"": ""my_pill"", ""base"": ""4101"" } ],
            ""conditions"": { ""my_c"": { ""items"": [ { ""left"": { ""development"": ""my_ok"" }, ""op"": ""="", ""right"": 1 } ] } },
            ""developments"": [
                { ""id"": ""my_ok"", ""base"": ""Melee_01"", ""points"": [1, 2, 3], ""effects"": { ""battle_damage"": 50, ""attack"": 10 }, ""gives"": [ { ""id"": ""my_pill"" } ],
                  ""from"": [ { ""id"": ""Melee_01"", ""level"": 2 }, { ""id"": ""my_lua"", ""level"": 1, ""when"": { ""items"": [ { ""left"": { ""condition"": ""my_c"" }, ""op"": ""="", ""right"": 0 } ] } } ] },
                { ""id"": ""my_lua"", ""base"": ""Melee_30"", ""points"": [1] } ],
            ""battle_skills"": [ { ""id"": ""my_learned"", ""base"": ""girl4"", ""set"": { ""_damage"": 20 } },
                { ""id"": ""my_when"", ""base"": ""girl9"", ""set"": { ""_anything"": 1 }, ""when"": { ""items"": [ { ""left"": { ""development_level"": ""my_ok"" }, ""op"": "">="", ""right"": 2 } ] } } ] }";
        var report = Validate("growth-valid", valid, files, Reference.Load(dir));
        string text = Messages(report);
        Check(report.Count(Level.Error) == 0 && report.Count(Level.Warning) == 0, "correct developments and skills are accepted:\n" + text);

        report = Validate("growth-wrong", @"{ ""developments"": [
                { ""id"": ""my_kind"", ""base"": ""Melee_01"", ""points"": [1], ""effects"": { ""battle_range"": 0 }, ""from"": [ { ""id"": ""Ball_01"" }, { ""id"": ""my_kind"" }, { ""id"": ""Melee_01"", ""level"": 3 } ] },
                { ""id"": ""my_base"", ""base"": ""Melee_30"", ""points"": [1], ""effects"": { ""battle_damage"": 1 }, ""gives"": [ { ""id"": ""my_none"" } ] },
                { ""id"": ""my_pill"", ""base"": ""Medi_01"", ""points"": [1], ""effects"": { ""attack"": 1 }, ""from"": [ { ""id"": ""Medi_01"", ""level"": 1 }, { ""id"": ""my_pill"" } ] },
                { ""id"": ""my_when"", ""base"": ""Melee_01"", ""points"": [1], ""from"": [ { ""id"": ""my_base"", ""level"": 2, ""when"": { ""items"": [ { ""left"": { ""condition"": ""C_001"" }, ""op"": ""="", ""right"": 1 } ] } } ] } ],
            ""battle_skills"": [ { ""id"": ""my_skill"", ""base"": ""girl4"", ""set"": { ""_damge"": 1 } }, { ""id"": ""girl9"", ""base"": ""girl5"", ""when"": { } } ] }",
            new Dictionary<string, string> { ["story/my_a.lua"] = "luamanager.SwapUpgradeItem(\"my_kind\")\nluamanager.SetBattleSkillActive(\"my_skil\", 1)", ["developments/other.png"] = "" }, Reference.Load(dir));
        text = Messages(report);
        Check(text.Contains("developments.my_kind.effects.battle_range: 武器そのものの数値で、武器の項目には無い (使えるのは 拋射)") && text.Contains("0 だと、どの敵にも当たらない"), "effects of another kind of weapon:\n" + text);
        Check(text.Contains("from[0]: 'Ball_01' は拋射で、base の 'Melee_01' (武器) と種類が違う") && text.Contains("from[1]: 自分自身からは進めない")
              && text.Contains("from[2]: 'Melee_01' のレベルは 2 までなので、level 3 には届かない"), "impossible sources:\n" + text);
        Check(text.Contains("base の 'Melee_30' にこの数値が無い") && text.Contains("雑物 (scenario.json の items) 'my_none'"), "what the base does not have:\n" + text);
        Check(text.Contains("developments.my_base: 手に入れる方法が無い") && !text.Contains("developments.my_kind: 手に入れる方法が無い"), "unreachable developments");
        Check(text.Contains("developments.my_pill.from[0]: 'Medi_01' は煉丹の項目で、最大のレベルになると 0 に戻る") && text.Contains("developments.my_pill.effects: 煉丹の項目は"), "medicines go back to level 0:\n" + text);
        Check(text.Contains("from[0]: 'my_base' のレベルは 1 までなので") && text.Contains("条件 'C_001' が scenario.json の conditions に無い"), "own sources and their conditions");
        Check(text.Contains("'_damge' という値は無い (あるのは _damage)") && text.Contains("battle_skills.my_skill: 覚える方法が無い") && text.Contains("本編に同じ ID の技能がある")
              && text.Contains("base の技能 'girl5' は本編にも無い"), "skill mistakes:\n" + text);
        Check(text.Contains("SwapUpgradeItem の 2 番目に") && text.Contains("集団戦の技能 (scenario.json の battle_skills) 'my_skil'"), "Lua calls");
        Check(text.Contains("developments/other.png: どこからも使われていない"), "unused pictures");
        Check(text.Contains("テキスト 'Equip/Name/my_kind' が無い") && text.Contains("テキスト 'BattleSkill/Desc/my_skill' が無い"), "missing texts");
    }

    private static void CheckReference()
    {
        string dir = Path.Combine(_root, "reference");
        Directory.CreateDirectory(Path.Combine(dir, ReferenceFiles.StoryFolder));
        File.WriteAllText(Path.Combine(dir, ReferenceFiles.StoryFolder, "official_001.lua"), "local a = 1\nif a == 1 then\n\ta = 2\nend\n");
        File.WriteAllText(Path.Combine(dir, ReferenceFiles.NamesFile), "flag,F1,\"名前, その2\",\nmisc,0001,,\n");
        Check(Reference.Load(Path.Combine(_root, "none")) == null, "no reference");
        var reference = Reference.Load(dir);
        Check(reference.Has("flag", "F1") && !reference.Has("flag", "F2") && reference.Knows("misc") && !reference.Knows("talent"), "reference names");

        const string json = @"{ ""patches"": [
            { ""id"": ""my_ok"", ""script"": ""official_001"", ""at"": ""a = 2"", ""code"": ""my_code"" },
            { ""id"": ""my_if"", ""script"": ""official_001"", ""at"": ""if a == 1 then"", ""where"": ""replace"", ""code"": ""my_if"" } ] }";
        var files = new Dictionary<string, string> { ["patches/my_code.lua"] = "statmodifymanager.SetFlag(\"F1\", 1)", ["patches/my_if.lua"] = "if a ~= 1 then" };
        var report = Validate("patched", json, files, reference);
        Check(report.Count(Level.Error) == 0 && report.Count(Level.Warning) == 0, "code that completes an official block is accepted:\n" + Messages(report));
        report = Validate("unchecked", json, files);
        Check(report.Count(Level.Error) == 0 && report.Count(Level.Warning) == 1, "without the reference the same code is only a warning:\n" + Messages(report));

        report = Validate("wrong", @"{ ""patches"": [
            { ""id"": ""my_anchor"", ""script"": ""official_001"", ""at"": ""a = 9"", ""code"": ""my_code"" },
            { ""id"": ""my_script"", ""script"": ""official_999"", ""at"": ""a"", ""code"": ""my_code"" },
            { ""id"": ""my_file"", ""script"": ""official_001"", ""at"": ""a = 2"", ""code"": ""my_missing"" },
            { ""id"": ""my_syntax"", ""script"": ""official_001"", ""at"": ""a = 2"", ""code"": ""my_syntax"" } ] }",
            new Dictionary<string, string> { ["patches/my_code.lua"] = "statmodifymanager.SetFlag(\"F2\", 1)", ["patches/my_syntax.lua"] = "if then" }, reference);
        string text = Messages(report);
        Check(text.Contains("'a = 9' was not found") && text.Contains("'official_999' が本編に無い") && text.Contains("patches/my_missing.lua が無い")
              && text.Contains("差し込んだ後の Lua に構文エラーがある"), "patch mistakes are errors:\n" + text);
        Check(text.Contains("フラグ 'F2' は本編にも無い"), "official names are checked with the reference");
    }

    private static void Check(bool condition, string name)
    {
        if (!condition)
            throw new Exception("FAILED: " + name);
        _checks++;
    }
}
