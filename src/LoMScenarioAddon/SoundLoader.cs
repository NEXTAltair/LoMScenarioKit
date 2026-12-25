// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using LoMScenarioAddon.Audio;
using UnityEngine;

namespace LoMScenarioAddon
{
    /// <summary>鳴らす音 1 つ分。音源のファイルと、Wwise での鳴らし方。</summary>
    internal sealed class SoundFile
    {
        public string Path;
        /// <summary>
        /// 鳴らすときに Wwise へ投げるイベント名。SoundBank の中でもこの名前を使うので、音ごとに変える。
        /// ファイル名は置き場所が違えば重なるので、先頭 (Music_LSA_・Voice_LSA_ など) を置き場所ごとに分ける。
        /// </summary>
        public string EventName;
        public string Bus;
        public bool Loop;
        public bool StopBusFirst;
        /// <summary>一度読み込んだら手放さない (いつ鳴るか分からない効果音)。</summary>
        public bool Keep;
        /// <summary>SoundLoader が読み込みを終えたときに呼ぶ。</summary>
        public Action Loaded;

        /// <summary>ファイルを読んで PCM にする。長い曲では秒単位の時間がかかる。</summary>
        public BankBuilder.Entry Read() => new BankBuilder.Entry
        {
            EventName = EventName, Bus = Bus, Loop = Loop, StopBusFirst = StopBusFirst, Wav = AudioFile.Read(Path),
        };
    }

    /// <summary>
    /// 圧縮音源・台詞の声・動画の音を、必要になってから裏で展開し、1 つずつ SoundBank にして読み込む。
    /// 展開した音は 1 分あたり約 10MB あるので、合計が KeepBytes を超えたら、しばらく使っていないものから手放す。
    /// </summary>
    internal static class SoundLoader
    {
        // 定数にしていないのは、テストで小さくするため
        internal static long KeepBytes = 128L << 20;
        // 鳴り終わりのフェードの間に手放さないための余裕
        private const float KeepSeconds = 3f;

        private sealed class Slot
        {
            public SoundFile File;
            public Task<byte[]> Work; // 読み込みが済めば null
            public uint BankId;
            public int Size;
            public double LastUsed; // _clock の値
        }

        private static readonly Dictionary<string, Slot> _slots = new Dictionary<string, Slot>();
        private static readonly HashSet<string> _failed = new HashSet<string>();
        // 使っていない時間を測る時計。場面の読み込みや別の窓への切り替えでコマが進まない間は、
        // 鳴らしている音も Use を呼べないので、1 コマ分しか進めない
        private static double _clock;

        /// <summary>
        /// この音を使う (これから使う) ことを知らせる。鳴らしている間は毎フレーム呼ぶ。
        /// まだ読み込んでいなければ裏で始める。もう鳴らせるなら true。
        /// </summary>
        internal static bool Use(SoundFile file)
        {
            if (!_slots.TryGetValue(file.EventName, out var slot))
            {
                if (_failed.Contains(file.EventName))
                    return false;
                _slots[file.EventName] = slot = new Slot { File = file, Work = Task.Run(() => Build(file)) };
            }
            slot.LastUsed = _clock;
            return slot.Work == null;
        }

        /// <summary>読み込めない音か (待っても鳴らない)。</summary>
        internal static bool HasFailed(SoundFile file) => _failed.Contains(file.EventName);

        /// <summary>毎フレーム呼ぶ。裏で用意できた SoundBank を 1 つ読み込み、使わなくなったものを手放す。</summary>
        internal static void Tick()
        {
            if (_slots.Count == 0 || !AkSoundEngine.IsInitialized())
                return;
            _clock += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Slot ready = null;
            foreach (var slot in _slots.Values)
            {
                if (slot.Work != null && slot.Work.IsCompleted)
                {
                    ready = slot;
                    break;
                }
            }
            if (ready != null)
                Load(ready);
            FreeUnused();
        }

        private static byte[] Build(SoundFile file)
        {
            var builder = new BankBuilder("LoMScenarioAddon_" + file.EventName);
            builder.Add(file.Read());
            return builder.Build();
        }

        private static void Load(Slot slot)
        {
            var work = slot.Work;
            slot.Work = null;
            string name = System.IO.Path.GetFileName(slot.File.Path);
            string error = work.IsFaulted ? work.Exception.GetBaseException().Message : LoadBank(work.Result, out slot.BankId);
            if (error != null)
            {
                Plugin.Log.LogError($"audio: {name}: {error}");
                _slots.Remove(slot.File.EventName);
                _failed.Add(slot.File.EventName);
                return;
            }
            slot.Size = work.Result.Length;
            slot.LastUsed = _clock;
            Plugin.Log.LogDebug($"audio: {name} loaded ({slot.Size / 1024} KB)");
            slot.File.Loaded?.Invoke();
        }

        private static void FreeUnused()
        {
            while (true)
            {
                long total = 0;
                Slot oldest = null;
                foreach (var slot in _slots.Values)
                {
                    if (slot.Work != null || slot.File.Keep)
                        continue;
                    total += slot.Size;
                    if (oldest == null || slot.LastUsed < oldest.LastUsed)
                        oldest = slot;
                }
                if (total <= KeepBytes || _clock - oldest.LastUsed < KeepSeconds)
                    return;
                // LoadBankMemoryCopy で読み込んだものは、番地の代わりに 0 を渡す決まり
                AkSoundEngine.UnloadBank(oldest.BankId, IntPtr.Zero);
                _slots.Remove(oldest.File.EventName);
                Plugin.Log.LogDebug($"audio: {System.IO.Path.GetFileName(oldest.File.Path)} unloaded");
            }
        }

        /// <summary>SoundBank を読み込む。失敗したら理由を返す。</summary>
        internal static string LoadBank(byte[] bank, out uint bankId)
        {
            var handle = GCHandle.Alloc(bank, GCHandleType.Pinned);
            try
            {
                // Copy なので、呼んだ後は手元の配列を離してよい
                var result = AkSoundEngine.LoadBankMemoryCopy(handle.AddrOfPinnedObject(), (uint)bank.Length, out bankId);
                return result == AKRESULT.AK_Success || result == AKRESULT.AK_BankAlreadyLoaded
                    ? null
                    : $"Wwise refused the sound bank: {result}";
            }
            finally
            {
                handle.Free();
            }
        }
    }
}
