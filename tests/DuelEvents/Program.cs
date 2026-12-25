// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using LoMScenarioAddon;
using LoMScenarioAddon.Shared;
using Mortal.Combat;

/// <summary>使い方: DuelEvents &lt;ゲームのフォルダ&gt;</summary>
internal static class Program
{
    private static void Main(string[] args)
    {
        string managed = Path.Combine(args[0], "Mortal_Data", "Managed");
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            string path = Path.Combine(managed, name.Name + ".dll");
            return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
        };
        Checks.Run();
    }
}

internal static class Checks
{
    private static int _checks;
    private static readonly List<string> Done = new List<string>();

    internal static void Run()
    {
        CheckConditions();
        CheckSteps();
        Console.WriteLine($"Duel event checks passed: {_checks}");
    }

    // ---- 条件 ----

    private static void CheckConditions()
    {
        var manager = Manager(round: 3, player: Fighter(health: 30, stamina: 5), enemy: Fighter(health: 50, stamina: 20, effects: new[] { "B0019", "B0019" }));
        manager.PlayerAction.SetResult(CombatActionType.捅人, success: true, hit: false);
        manager.EnemyAction.SetResult(CombatActionType.絕招2, success: true, hit: true);

        Check(Holds(manager, @"{ ""round"": ""now"" }", "=", 3), "round");
        Check(Holds(manager, @"{ ""health"": ""enemy"" }", "=", 25), "health is a percentage");
        Check(Holds(manager, @"{ ""health_value"": ""enemy"" }", "=", 50) && Holds(manager, @"{ ""health_value"": ""player"" }", "=", 30), "health value of each side");
        Check(Holds(manager, @"{ ""stamina"": ""player"" }", "<", 10) && !Holds(manager, @"{ ""stamina"": ""enemy"" }", "<", 10), "stamina");
        Check(Holds(manager, @"{ ""poison"": ""enemy"" }", "=", 7) && Holds(manager, @"{ ""paralysis"": ""enemy"" }", "=", 8), "poison and paralysis");
        Check(Holds(manager, @"{ ""enemy_effect"": ""B0019"" }", "=", 2) && Holds(manager, @"{ ""player_effect"": ""B0019"" }", "=", 0), "effects are counted");
        Check(Holds(manager, @"{ ""player_action"": ""attack"" }", "=", 1) && Holds(manager, @"{ ""player_action"": ""weapon"" }", "=", 0), "chosen action");
        Check(Holds(manager, @"{ ""player_hit"": ""attack"" }", "=", 0) && Holds(manager, @"{ ""enemy_hit"": ""ultimate"" }", "=", 1), "hits");
        manager.PlayerAction.SetResult(CombatActionType.捅人, success: false, hit: false);
        Check(Holds(manager, @"{ ""player_action"": ""attack"" }", "=", 0), "an action that failed does not count");

        const string no = @"{ ""left"": { ""round"": ""now"" }, ""op"": "">"", ""right"": 5 }", yes = @"{ ""left"": { ""round"": ""now"" }, ""op"": ""<="", ""right"": 5 }";
        Check(!When($@"{{ ""items"": [ {yes}, {no} ] }}", out _)(manager), "AND is the default");
        Check(When($@"{{ ""logic"": ""OR"", ""items"": [ {yes}, {no} ] }}", out _)(manager), "OR");
        Check(!When($@"{{ ""items"": [ {yes}, {{ ""logic"": ""OR"", ""items"": [ {no}, {no} ] }} ] }}", out _)(manager), "nested conditions");

        foreach (var wrong in new[] { @"{ ""round"": 1 }", @"{ ""health"": ""someone"" }", @"{ ""enemy_action"": ""run"" }", @"{ ""enemy_hit"": ""block"" }", @"{ ""unknown"": ""x"" }" })
        {
            When($@"{{ ""items"": [ {{ ""left"": {wrong}, ""op"": ""="", ""right"": 1 }} ] }}", out var errors);
            Check(errors.Count == 1, "mistake is reported: " + wrong);
        }
    }

    private static bool Holds(CombatManager manager, string left, string op, int right)
    {
        var condition = When($@"{{ ""items"": [ {{ ""left"": {left}, ""op"": ""{op}"", ""right"": {right} }} ] }}", out var errors);
        Check(errors.Count == 0, "no mistakes: " + string.Join(" / ", errors));
        return condition(manager);
    }

    private static Func<CombatManager, bool> When(string json, out List<string> errors)
    {
        errors = new List<string>();
        return LoMScenarioAddon.DuelEvents.Condition((Dictionary<string, object>)MiniJson.Parse(json), "when", errors);
    }

    // ---- 行う順番 ----

    private static void CheckSteps()
    {
        var manager = Manager(1, Fighter(1, 1), Fighter(1, 1));
        Check(Play(Event(true, _ => true, _ => Step("a"), _ => Nested("b"), _ => Step("c")), manager) == "a b1 b2 c", "steps run in order, waiting for nested ones");

        var once = Event(true, _ => true, _ => Step("a"));
        Check(Play(once, manager) == "a" && Play(once, manager) == "", "once");
        var always = Event(false, _ => true, _ => Step("a"));
        Check(Play(always, manager) == "a" && Play(always, manager) == "a", "repeated");
        bool ready = false;
        var later = Event(true, _ => ready, _ => Step("a"));
        string before = Play(later, manager);
        ready = true;
        Check(before == "" && Play(later, manager) == "a", "an event whose condition was not met can still run later");

        Plugin.Log.Errors.Clear();
        Check(Play(Event(true, _ => true, _ => Step("a"), _ => Broken(), _ => Step("c")), manager) == "a", "an error ends only the event, without leaving the duel waiting");
        Check(Plugin.Log.Errors.Count == 1 && Plugin.Log.Errors[0].Contains("test event"), "the error is logged once");
        Check(Play(Event(true, _ => throw new InvalidOperationException("condition"), _ => Step("a")), manager) == "", "an error in the condition");
    }

    private static DuelEventAction Event(bool once, Func<CombatManager, bool> when, params Func<CombatManager, IEnumerator>[] steps)
    {
        var action = New<DuelEventAction>();
        action.Label = "test event";
        action.Once = once;
        action.When = when;
        action.Steps = steps.ToList();
        return action;
    }

    /// <summary>Unity のコルーチンと同じく、返ってきた IEnumerator を先に終わらせてから続きへ進む。</summary>
    private static string Play(DuelEventAction action, CombatManager manager)
    {
        Done.Clear();
        var stack = new Stack<IEnumerator>();
        stack.Push(action.Action(manager));
        while (stack.Count > 0)
        {
            if (!stack.Peek().MoveNext())
                stack.Pop();
            else if (stack.Peek().Current is IEnumerator nested)
                stack.Push(nested);
        }
        return string.Join(" ", Done);
    }

    private static IEnumerator Step(string name)
    {
        yield return null;
        Done.Add(name);
    }

    private static IEnumerator Nested(string name)
    {
        yield return Step(name + "1");
        yield return Step(name + "2");
    }

    private static IEnumerator Broken()
    {
        yield return Throwing();
        Done.Add("after the error");
    }

    private static IEnumerator Throwing()
    {
        yield return null;
        throw new InvalidOperationException("step");
    }

    // ---- Unity を起動せずに作る決闘の状態 ----

    private static CombatManager Manager(int round, CombatActionController player, CombatActionController enemy)
    {
        var rounds = New<CombatRound>();
        CharacterRegistry.SetField(rounds, "_value", round);
        var manager = New<CombatManager>();
        CharacterRegistry.SetField(manager, "_round", rounds);
        CharacterRegistry.SetField(manager, "_playerAction", player);
        CharacterRegistry.SetField(manager, "_enemyAction", enemy);
        return manager;
    }

    private static CombatActionController Fighter(int health, int stamina, params string[] effects)
    {
        var data = New<CombatStat>();
        data.CurrentHealth = health;
        data.CurrentStamina = stamina;
        data.CurrentPoisonValue = 7;
        data.CurrentParalyzedValue = 8;
        var stat = New<CombatStatController>();
        CharacterRegistry.SetField(stat, "_statData", data);
        stat.MaxHealth = new CombatStatItem(200);
        var controller = New<CombatActionController>();
        SetProperty(controller, nameof(CombatActionController.Stat), stat);
        CharacterRegistry.SetField(controller, "_effects", effects.Select(key =>
        {
            var definition = New<CombatStateEffectScriptable>();
            CharacterRegistry.SetField(definition, "_key", key);
            var effect = New<CombatStateEffect>();
            CharacterRegistry.SetField(effect, "_data", definition);
            return effect;
        }).ToList());
        return controller;
    }

    private static void SetResult(this CombatActionController controller, CombatActionType action, bool success, bool hit)
    {
        SetProperty(controller, nameof(CombatActionController.CurrentActionResult), new CombatActionResult { Action = action, IsSuccess = success, IsHit = hit });
    }

    private static void SetProperty(object target, string name, object value) =>
        target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public).SetValue(target, value);

    private static T New<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private static void Check(bool condition, string name)
    {
        if (!condition)
            throw new Exception("FAILED: " + name);
        _checks++;
    }
}
