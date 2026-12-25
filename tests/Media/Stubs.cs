// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Video;

#pragma warning disable CS0649 // 値はリフレクションで入れるか、既定のまま使う

// ScenarioAudio.cs・SoundLoader.cs・Voices.cs・Videos.cs を、ゲームなしで動かすための代わりの部品
internal enum AKRESULT { AK_Success, AK_Fail, AK_BankAlreadyLoaded }

internal static class AkSoundEngine
{
    /// <summary>読み込んである SoundBank。番号 → 中身。</summary>
    internal static readonly Dictionary<uint, byte[]> Banks = new Dictionary<uint, byte[]>();
    internal static readonly List<string> Posted = new List<string>();
    internal static readonly List<uint> Stopped = new List<uint>();

    internal static bool IsInitialized() => true;

    internal static AKRESULT LoadBankMemoryCopy(IntPtr memory, uint size, out uint id)
    {
        var bank = new byte[size];
        Marshal.Copy(memory, bank, 0, bank.Length);
        id = BitConverter.ToUInt32(bank, 12); // BKHD の中の 2 番目の値
        return Banks.TryAdd(id, bank) ? AKRESULT.AK_Success : AKRESULT.AK_BankAlreadyLoaded;
    }

    internal static AKRESULT UnloadBank(uint id, IntPtr memory) => Banks.Remove(id) ? AKRESULT.AK_Success : AKRESULT.AK_Fail;

    internal static uint PostEvent(string name, GameObject source)
    {
        Posted.Add(name);
        return (uint)Posted.Count;
    }

    internal static void StopPlayingID(uint id, int fadeMs) => Stopped.Add(id);
}

namespace LoMScenarioAddon
{
    internal static class Plugin
    {
        internal static readonly TestLog Log = new TestLog();
    }

    internal sealed class TestLog
    {
        internal readonly List<string> Errors = new List<string>();
        internal void LogDebug(string message) { }
        internal void LogInfo(string message) { }
        internal void LogWarning(string message) { }
        internal void LogError(string message) => Errors.Add(message);
    }
}

namespace HarmonyLib
{
    internal static class AccessTools
    {
        internal static FieldInfo Field(Type type, string name) =>
            type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            ?? (type.BaseType != null ? Field(type.BaseType, name) : null);
    }
}

namespace Mortal.Core
{
    internal sealed class SoundManager
    {
        internal static SoundManager Instance = new SoundManager();
        internal readonly GameObject gameObject = new GameObject();
        internal string _currentMusic, _currentEnvSound;
    }

    internal class CollectionData<T>
    {
        internal List<T> List = new List<T>();
    }

    internal abstract class KeyedData : ScriptableObject
    {
        internal string _key;
    }

    internal sealed class MusicData : KeyedData { }
    internal sealed class SoundData : KeyedData { }
    internal sealed class EnvSoundData : KeyedData { }
    internal sealed class MusicDataCollection : CollectionData<MusicData> { }
    internal sealed class SoundDataCollection : CollectionData<SoundData> { }
    internal sealed class EnvSoundDataCollection : CollectionData<EnvSoundData> { }

    internal sealed class CgVideoPanel
    {
        internal readonly CanvasGroup _canvasGroup = new CanvasGroup();
        internal readonly VideoPlayer _videoPlayer = new VideoPlayer();
    }
}

namespace DG.Tweening
{
    internal static class Tweens
    {
        internal static CanvasGroup DOFade(this CanvasGroup group, float alpha, float seconds)
        {
            group.alpha = alpha;
            return group;
        }

        internal static object WaitForCompletion(this CanvasGroup group) => null;
    }
}

namespace UnityEngine
{
    internal static class Time
    {
        internal static float unscaledDeltaTime = 0.05f, timeScale = 1f;
    }

    internal static class Mathf
    {
        internal static float Min(float a, float b) => Math.Min(a, b);
    }

    internal enum HideFlags { None, DontUnloadUnusedAsset }

    internal abstract class ScriptableObject
    {
        internal string name;
        internal HideFlags hideFlags;
        internal static T CreateInstance<T>() where T : ScriptableObject => Activator.CreateInstance<T>();
    }

    internal static class Resources
    {
        internal static readonly List<object> Objects = new List<object>();
        internal static T[] FindObjectsOfTypeAll<T>() => Objects.OfType<T>().ToArray();
    }

    internal sealed class GameObject
    {
        internal void SetActive(bool active) { }
    }

    internal sealed class CanvasGroup
    {
        internal float alpha;
    }
}

namespace UnityEngine.Video
{
    internal enum VideoSource { VideoClip, Url }
    internal enum VideoAudioOutputMode { None }

    internal sealed class VideoPlayer
    {
        internal delegate void EventHandler(VideoPlayer source);
        internal delegate void ErrorEventHandler(VideoPlayer source, string message);
        internal event EventHandler loopPointReached;
        internal event ErrorEventHandler errorReceived;

        internal readonly GameObject gameObject = new GameObject();
        internal object clip;
        internal VideoSource source;
        internal string url;
        internal VideoAudioOutputMode audioOutputMode;
        internal bool isPrepared, isPlaying;
        internal double time;

        internal void Prepare() => isPrepared = true;
        internal void Play() => isPlaying = true;
        internal void Stop() => isPlaying = false;
        internal void Finish() => loopPointReached?.Invoke(this);
        internal void Fail(string message) => errorReceived?.Invoke(this, message);
    }
}
