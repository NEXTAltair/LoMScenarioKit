// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.Reflection;
using LoMScenarioAddon.Shared;

// StoryPatches.cs と StoryTextKeys.cs を、ゲームなしで動かすための代わりの部品
namespace LoMScenarioAddon
{
    internal static class Plugin
    {
        internal static readonly TestLog Log = new TestLog();
        internal static ScenarioManifest Manifest;
        internal static ScenarioContent Content;
    }

    internal sealed class TestLog
    {
        internal readonly List<string> Errors = new List<string>();
        internal bool IsDebugEnabled => false;
        internal void LogDebug(string message) { }
        internal void LogInfo(string message) { }
        internal void LogWarning(string message) { }
        internal void LogError(string message) => Errors.Add(message);
    }

    internal sealed class ScenarioContent
    {
        internal readonly Dictionary<string, string> Stories = new Dictionary<string, string>();
        internal readonly Dictionary<string, string> PatchCodes = new Dictionary<string, string>();
        internal readonly Dictionary<string, string> Texts = new Dictionary<string, string>();

        internal bool TryGetStory(string name, out string code) => Stories.TryGetValue(name, out code);
        internal bool HasStory(string name) => Stories.ContainsKey(name);
        internal bool TryGetPatchCode(string name, out string code) => PatchCodes.TryGetValue(name, out code);
        internal void AddRuntimeText(string key, string text) => Texts[key] = text;
    }

    internal static class Endings
    {
        internal const string HookScript = "official_ending";
        internal static ScriptInsertion CreateHook() => throw new NotSupportedException();
    }

    internal static class AssistantCompatibility
    {
        internal static Type FindLoadedType(string name) => null;
    }
}

namespace HarmonyLib
{
    internal static class AccessTools
    {
        internal static FieldInfo Field(Type type, string name) => throw new NotSupportedException();
    }
}

namespace UnityEngine
{
    internal sealed class TextAsset
    {
        internal string text;
    }

    internal static class Resources
    {
        /// <summary>公式シナリオの代わり。場所 → 本文。</summary>
        internal static readonly Dictionary<string, string> Texts = new Dictionary<string, string>();

        internal static T Load<T>(string path) where T : class => Texts.TryGetValue(path, out var text) ? new TextAsset { text = text } as T : null;
    }
}
