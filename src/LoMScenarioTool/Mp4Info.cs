// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace LoMScenarioTool
{
    /// <summary>mp4 の中身のうち、再生できるかどうかに関わるもの。</summary>
    internal sealed class Mp4Info
    {
        /// <summary>映像の形式の 4 文字 (H.264 なら avc1)。</summary>
        public string VideoCodec;
        public int Width;
        public int Height;
        public double Seconds;
        public bool HasAudio;

        // 中に別の箱が並んでいる箱
        private static readonly HashSet<string> Containers = new HashSet<string> { "moov", "trak", "mdia", "minf", "stbl" };

        public static Mp4Info Read(string path)
        {
            using (var reader = new BinaryReader(File.OpenRead(path)))
            {
                if (reader.BaseStream.Length < 12 || Fourcc(reader, 4) != "ftyp")
                    throw new InvalidDataException("mp4 ではない (拡張子だけ mp4 の別形式?)");
                var info = new Mp4Info();
                string track = null;
                Walk(reader, 0, reader.BaseStream.Length, info, ref track);
                if (info.VideoCodec == null)
                    throw new InvalidDataException("映像が見つからない (途中で切れたファイル?)");
                return info;
            }
        }

        private static void Walk(BinaryReader reader, long start, long end, Mp4Info info, ref string track)
        {
            for (long at = start; at + 8 <= end;)
            {
                long size = U32(reader, at);
                string type = Fourcc(reader, at + 4);
                long body = at + 8;
                if (size == 1)
                {
                    size = (U32(reader, at + 8) << 32) | U32(reader, at + 12);
                    body = at + 16;
                }
                else if (size == 0)
                    size = end - at;
                if (size < body - at || at + size > end)
                    throw new InvalidDataException("途中で切れているか、壊れている");
                if (Containers.Contains(type))
                    Walk(reader, body, at + size, info, ref track);
                else if (type == "mvhd")
                    info.Seconds = Duration(reader, body);
                else if (type == "hdlr")
                {
                    track = Fourcc(reader, body + 8);
                    info.HasAudio |= track == "soun";
                }
                else if (type == "stsd" && track == "vide" && info.VideoCodec == null)
                {
                    info.VideoCodec = Fourcc(reader, body + 12);
                    info.Width = (int)(U32(reader, body + 40) >> 16);
                    info.Height = (int)(U32(reader, body + 40) & 0xFFFF);
                }
                at += size;
            }
        }

        private static double Duration(BinaryReader reader, long body)
        {
            bool wide = U32(reader, body) >> 24 == 1;
            double scale = U32(reader, body + (wide ? 20 : 12));
            double length = wide ? U32(reader, body + 24) * 4294967296.0 + U32(reader, body + 28) : U32(reader, body + 16);
            return scale > 0 ? length / scale : 0;
        }

        private static long U32(BinaryReader reader, long at)
        {
            var b = Bytes(reader, at);
            return ((long)b[0] << 24) | ((long)b[1] << 16) | ((long)b[2] << 8) | b[3];
        }

        private static string Fourcc(BinaryReader reader, long at) => Encoding.ASCII.GetString(Bytes(reader, at));

        private static byte[] Bytes(BinaryReader reader, long at)
        {
            reader.BaseStream.Position = at;
            var bytes = reader.ReadBytes(4);
            if (bytes.Length < 4)
                throw new InvalidDataException("途中で切れているか、壊れている");
            return bytes;
        }
    }
}
