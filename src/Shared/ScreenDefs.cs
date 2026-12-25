// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace LoMScenarioAddon.Shared
{
    /// <summary>
    /// タイトル画面で主人公の隣に出すキャラ。Lua: lsa.set_title_partner("ID")。
    /// 絵は title/&lt;ID&gt;.png、動かすなら title/&lt;ID&gt;_0.png から番号順。位置と大きさは 1920x1080 の画面の中央からの値。
    /// </summary>
    internal sealed class TitlePartnerDef
    {
        public string Id;
        public int X = 600;
        public int Y = -157;
        public int Size = 256;
        /// <summary>1 秒に何枚進めるか (絵が 2 枚以上のとき)。</summary>
        public double Fps = 8;
        /// <summary>主人公を隠す (主人公も描き込んだ絵のとき)。</summary>
        public bool HidePlayer;

        /// <summary>
        /// 本編がセーブに書く「隣のキャラ」の番号。本編は 1〜20 を使い、知らない番号なら誰も出さない。
        /// ID から決めるので、キャラを足したり並べ替えたりしても、前のセーブの番号がずれない。
        /// </summary>
        public int Index
        {
            get
            {
                uint hash = 2166136261;
                foreach (byte b in Encoding.UTF8.GetBytes(Id))
                    hash = (hash ^ b) * 16777619;
                return 1000 + (int)(hash % 1000000000);
            }
        }
    }

    internal sealed class TitleScreenDef
    {
        /// <summary>シナリオの名前と版を左下に出すか。</summary>
        public bool Label = true;
        /// <summary>新しい版を調べる GitHub のリポジトリ (所有者/名前)。null なら調べない。</summary>
        public string Update;
        public readonly List<TitlePartnerDef> Partners = new List<TitlePartnerDef>();
    }

    /// <summary>地図に足す地点。Lua: runwait(mainui.ShowMap("Home", "ID"))。地名は Map/&lt;ID&gt; (任意)。</summary>
    internal sealed class MapPointDef
    {
        public string Id;
        /// <summary>地図の絵 (1920x1080) の中央からの位置。公式の地点と同じ測り方。</summary>
        public double X;
        public double Y;
        /// <summary>印の絵 (pictures/&lt;名前&gt;.png)。省略すると公式の地点と同じ印。</summary>
        public string Image;
    }

    internal sealed partial class ScenarioManifest
    {
        /// <summary>null ならタイトル画面には何もしない。</summary>
        public TitleScreenDef TitleScreen;
        /// <summary>このシナリオの台詞を出している間、台詞の箱の右上に出す絵 (pictures/&lt;名前&gt;.png)。</summary>
        public string LineMark;
        public readonly List<MapPointDef> MapPoints = new List<MapPointDef>();

        private static readonly Regex RepositoryPattern = new Regex("^[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9._-]{1,100}$");

        /// <summary>タイトル画面・台詞の印・地図の地点の読み込み。</summary>
        private void LoadScreenDefs(Dictionary<string, object> root, List<string> warnings)
        {
            LineMark = GetString(root, "line_mark");
            if (GetObject(root, "title_screen") is Dictionary<string, object> title)
            {
                TitleScreen = new TitleScreenDef { Label = GetBool(title, "label", true), Update = GetString(title, "update") };
                if (TitleScreen.Update != null && !RepositoryPattern.IsMatch(TitleScreen.Update))
                {
                    warnings.Add($"title_screen: 'update' must be a GitHub repository such as \"owner/name\", ignored");
                    TitleScreen.Update = null;
                }
                foreach (var (obj, id) in Entries(title, "partners", warnings))
                {
                    var partner = new TitlePartnerDef { Id = id, HidePlayer = GetBool(obj, "hide_player", false) };
                    partner.X = GetInt(obj, "x", partner.X);
                    partner.Y = GetInt(obj, "y", partner.Y);
                    partner.Size = Clamp(GetInt(obj, "size", partner.Size), 16, 1080);
                    partner.Fps = Math.Max(0.1, Math.Min(60, GetDouble(obj, "fps", partner.Fps)));
                    TitleScreen.Partners.Add(partner);
                }
            }
            foreach (var (obj, id) in Entries(root, "map_points", warnings))
            {
                if (!(obj.TryGetValue("x", out var x) && x is double px && obj.TryGetValue("y", out var y) && y is double py))
                {
                    warnings.Add($"map_points '{id}' needs numbers 'x' and 'y', skipped");
                    continue;
                }
                MapPoints.Add(new MapPointDef { Id = id, X = px, Y = py, Image = GetString(obj, "image") });
            }
        }
    }

    /// <summary>版の比べ方。先頭の数字の並び (v1.10.2 なら 1, 10, 2) だけを見る。</summary>
    internal static class VersionText
    {
        private static readonly Regex Numbers = new Regex(@"^\D*(\d+(?:\.\d+)*)");

        /// <summary>candidate が current より新しいか。どちらかが数字で始まらなければ false。</summary>
        public static bool IsNewer(string candidate, string current)
        {
            var a = Parse(candidate);
            var b = Parse(current);
            if (a == null || b == null)
                return false;
            for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
            {
                long x = i < a.Length ? a[i] : 0, y = i < b.Length ? b[i] : 0;
                if (x != y)
                    return x > y;
            }
            return false;
        }

        private static long[] Parse(string version)
        {
            var match = Numbers.Match(version ?? "");
            return match.Success
                ? match.Groups[1].Value.Split('.').Select(n => long.TryParse(n, out long v) ? v : long.MaxValue).ToArray()
                : null;
        }
    }
}
