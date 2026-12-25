// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NLayer;
using NVorbis;
using Mp3Huffman = NLayer.Decoder.Huffman;

namespace LoMScenarioAddon.Audio
{
    /// <summary>音源を拡張子で読み分け、16bit PCM にする。wav・ogg (Vorbis)・mp3。</summary>
    internal static class AudioFile
    {
        public static readonly string[] Extensions = { ".wav", ".ogg", ".mp3" };

        static AudioFile()
        {
            // NLayer は展開に使う表を、最初に使うときに作って全体で共有する。複数の mp3 を別々のスレッドで同時に展開し始めると、
            // 作りかけの表を読むことがあるので、先に全部作っておく。中身の無い入れ物からは何も読まれず、表だけができる
            var empty = new NLayer.Decoder.BitReservoir();
            for (int table = 0; table < 32; table++)
                Mp3Huffman.Decode(empty, table, out _, out _);
            for (int table = 32; table < 34; table++)
                Mp3Huffman.Decode(empty, table, out _, out _, out _, out _);
        }

        public static bool IsAudio(string path) =>
            Array.IndexOf(Extensions, Path.GetExtension(path).ToLowerInvariant()) >= 0;

        /// <summary>展開に時間がかかる形式か。</summary>
        public static bool IsCompressed(string path) => IsAudio(path) && !HasExtension(path, ".wav");

        /// <summary>
        /// フォルダの音源を、名前 (拡張子を除いたもの) → ファイルにして返す。
        /// 同じ名前が複数の形式であれば wav・ogg・mp3 の順で1つだけ選び、使わないものを unused に入れる。
        /// </summary>
        public static Dictionary<string, string> List(string dir, ICollection<string> unused = null)
        {
            var files = new Dictionary<string, string>(StringComparer.Ordinal);
            if (!Directory.Exists(dir))
                return files;
            foreach (var path in Directory.GetFiles(dir).Where(IsAudio)
                         .OrderBy(p => Path.GetFileNameWithoutExtension(p), StringComparer.Ordinal)
                         .ThenBy(p => Array.IndexOf(Extensions, Path.GetExtension(p).ToLowerInvariant())))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                if (files.ContainsKey(name))
                    unused?.Add(path);
                else
                    files.Add(name, path);
            }
            return files;
        }

        public static WavFile Read(string path)
        {
            if (HasExtension(path, ".ogg"))
                return ReadOgg(File.ReadAllBytes(path));
            if (HasExtension(path, ".mp3"))
                return ReadMp3(File.ReadAllBytes(path));
            return WavFile.Read(path);
        }

        private static bool HasExtension(string path, string extension) =>
            string.Equals(Path.GetExtension(path), extension, StringComparison.OrdinalIgnoreCase);

        private static WavFile ReadOgg(byte[] bytes)
        {
            VorbisReader reader;
            try
            {
                reader = new VorbisReader(new MemoryStream(bytes));
            }
            catch (ArgumentException)
            {
                throw new InvalidDataException("not an Ogg Vorbis file (Opus and FLAC in .ogg are not supported)");
            }
            using (reader)
            {
                WavFile.CheckFormat(reader.Channels, reader.SampleRate);
                var wav = new WavFile
                {
                    Channels = reader.Channels,
                    SampleRate = reader.SampleRate,
                    Pcm16 = ReadSamples(reader.ReadSamples, reader.TotalSamples * reader.Channels),
                };
                wav.SampleChunk = LoopFromTags(reader, wav);
                return wav;
            }
        }

        private static WavFile ReadMp3(byte[] bytes)
        {
            using (var reader = new MpegFile(new MemoryStream(bytes)))
            {
                WavFile.CheckFormat(reader.Channels, reader.SampleRate);
                return new WavFile
                {
                    Channels = reader.Channels,
                    SampleRate = reader.SampleRate,
                    // Length は float に直したときのバイト数
                    Pcm16 = ReadSamples(reader.ReadSamples, reader.Length / sizeof(float)),
                };
            }
        }

        /// <summary>最後まで読む。expected はファイルに書いてある長さで、実際と違うことがある。</summary>
        private static byte[] ReadSamples(Func<float[], int, int, int> read, long expected)
        {
            if (expected > int.MaxValue / 2)
                throw new InvalidDataException("too long");
            var pcm = new byte[Math.Max(0, expected) * 2];
            var buffer = new float[16384];
            int length = 0, count;
            while ((count = read(buffer, 0, buffer.Length)) > 0)
            {
                if (length + count * 2 > pcm.Length)
                    Array.Resize(ref pcm, Math.Max(length + count * 2, pcm.Length + pcm.Length / 2));
                for (int i = 0; i < count; i++)
                {
                    float sample = Math.Max(-1f, Math.Min(1f, buffer[i])) * 32767f;
                    int v = (int)(sample + (sample < 0 ? -0.5f : 0.5f));
                    pcm[length++] = (byte)v;
                    pcm[length++] = (byte)(v >> 8);
                }
            }
            if (length == 0)
                throw new InvalidDataException("no audio data");
            if (length != pcm.Length)
                Array.Resize(ref pcm, length);
            return pcm;
        }

        /// <summary>
        /// ogg のタグに LOOPSTART と LOOPLENGTH (または LOOPEND) があれば、wav の smpl チャンクと同じ形のループ位置にする。
        /// 単位はサンプル。イントロ付きの BGM の配布で広く使われている書き方。
        /// </summary>
        private static byte[] LoopFromTags(VorbisReader reader, WavFile wav)
        {
            if (!long.TryParse(reader.Tags.GetTagSingle("LOOPSTART"), out long start))
                return null;
            long end;
            if (long.TryParse(reader.Tags.GetTagSingle("LOOPLENGTH"), out long length))
                end = start + length;
            else if (!long.TryParse(reader.Tags.GetTagSingle("LOOPEND"), out end))
                return null;
            end = Math.Min(end, wav.Frames);
            return start >= 0 && end > start ? WavFile.LoopChunk(wav.SampleRate, (uint)start, (uint)end - 1) : null;
        }
    }
}
