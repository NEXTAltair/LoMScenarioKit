// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.Reflection;
using LoMScenarioAddon.Shared;
using Mortal.Core;
using UnityEngine;

// DuelEvents.cs が使うプラグインのほかの部分の代わり。どれも画像や音などゲームの中でしか動かないもの。
namespace LoMScenarioAddon
{
    internal static class Plugin
    {
        internal static readonly TestLog Log = new TestLog();
        internal static readonly ScenarioManifest Manifest = null;
        internal static readonly TestContent Content = null;
    }

    internal sealed class TestLog
    {
        internal readonly List<string> Errors = new List<string>();
        internal void LogInfo(string message) { }
        internal void LogError(string message) => Errors.Add(message);
    }

    internal sealed class TestContent
    {
        internal (Sprite Icon, Sprite Avatar) GetCharacterImages(string id) => default;
    }

    internal static class CharacterRegistry
    {
        internal static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(target, value);
    }

    internal static class StoryPictures
    {
        internal static string Address(string name) => null;
    }

    internal static class ScenarioAudio
    {
        internal static MusicData FindMusic(string name) => null;
        internal static SoundData FindSound(string name) => null;
    }

    internal static class PositionEvents
    {
        internal static FlagData FindFlagPublic(string name) => null;

        internal static StatValueReference Value(object value, string where, List<string> errors)
        {
            var reference = new StatValueReference();
            CharacterRegistry.SetField(reference, "_checkType", StatCheckType.常數);
            if (value is double number)
                CharacterRegistry.SetField(reference, "_constant", (int)number);
            else
                errors.Add($"{where}: not a number");
            return reference;
        }
    }
}
