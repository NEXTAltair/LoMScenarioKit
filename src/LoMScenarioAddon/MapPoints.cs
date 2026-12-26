// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Lean.Localization;
using LoMScenarioAddon.Shared;
using Mortal.Story;
using UnityEngine;
using UnityEngine.UI;

namespace LoMScenarioAddon
{
    /// <summary>
    /// 地図の地点。Lua の mainui.ShowMap("出発", "到着") が名前で探す一覧に、map_points の地点を足す。
    /// 印と地名は公式の地点のものを複製し、位置・絵・文字だけを変える。
    /// </summary>
    internal static class MapPoints
    {
        // 印の形を借りる公式の地点 (江陵。都市の印)
        private const string TemplatePoint = "A";

        /// <summary>会話の画面に入ったとき。</summary>
        internal static void OnStoryScene()
        {
            var defs = Plugin.Manifest.MapPoints;
            var map = defs.Count > 0 ? Map() : null;
            if (map == null)
                return;
            var points = Points(map).ToList();
            var template = (points.FirstOrDefault(p => p.Name == TemplatePoint) ?? points.First()).Transform;
            foreach (var def in defs.Where(d => points.All(p => p.Name != d.Id)))
            {
                var dot = Object.Instantiate(template.gameObject, template.parent);
                dot.name = def.Id;
                dot.transform.SetSiblingIndex(template.GetSiblingIndex() + 1);
                var rect = (RectTransform)dot.transform;
                rect.anchoredPosition = new Vector2((float)def.X, (float)def.Y);
                SetImage(def, dot.GetComponent<Image>(), template.parent.localScale.x);
                AddName(def, template.parent);

                var point = new StoryMapPoint();
                CharacterRegistry.SetField(point, "_name", def.Id);
                CharacterRegistry.SetField(point, "_transform", rect);
                points.Add(point);
            }
            CharacterRegistry.SetField(map, "Points", points.ToArray());
            Plugin.Log.LogDebug($"map points: [{string.Join(", ", defs.Select(d => d.Id))}]");
        }

        /// <summary>地図の公式の地点。会話の画面でなければ空。</summary>
        internal static IEnumerable<StoryMapPoint> OfficialPoints()
        {
            var map = Map();
            return map != null ? Points(map).Where(p => Plugin.Manifest.MapPoints.All(d => d.Id != p.Name)) : Enumerable.Empty<StoryMapPoint>();
        }

        private static StoryMap Map() =>
            StoryMainUI.Instance != null ? (StoryMap)AccessTools.Field(typeof(StoryMainUI), "_map").GetValue(StoryMainUI.Instance) : null;

        private static StoryMapPoint[] Points(StoryMap map) =>
            (StoryMapPoint[])AccessTools.Field(typeof(StoryMap), "Points").GetValue(map);

        private static void SetImage(MapPointDef def, Image image, float mapScale)
        {
            if (def.Image == null || image == null)
                return;
            var sprite = Plugin.Content.GetPicture(def.Image);
            if (sprite == null)
            {
                Plugin.Log.LogWarning($"map point '{def.Id}': pictures/{def.Image}.png not found");
                return;
            }
            image.sprite = sprite;
            // 地図は拡大して表示されるので、画面で絵の元の大きさになるように縮めておく
            image.rectTransform.sizeDelta = sprite.rect.size / mapScale;
        }

        // 公式の地名は、幅を 1 文字分にして縦に並べた文字
        private static void AddName(MapPointDef def, Transform map)
        {
            var names = map.Find("[Name]");
            var template = names != null ? names.GetComponentInChildren<Text>() : null;
            if (template == null || !Plugin.Content.TryGetText("Map/" + def.Id, out var name))
                return;
            var label = Object.Instantiate(template, names);
            // 公式の地名には、地図を出すたびに訳を入れ直す部品が付いている。残すと複製元の地名に戻ってしまう
            foreach (var localized in label.GetComponents<LeanLocalizedBehaviour>())
                Object.DestroyImmediate(localized);
            label.name = def.Id;
            label.text = name;
            label.alignment = TextAnchor.LowerLeft;
            if (name.All(c => c < 0x1100)) // 英字は縦に並べず 1 行で書く (0x1100 からハングル・かな・漢字)
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = Vector2.zero;
            rect.sizeDelta = new Vector2(template.rectTransform.sizeDelta.x, 200f);
            // 点の真上に置くと、そこに立った主人公の絵に隠れるので、絵の幅の分だけ右へ寄せる
            rect.anchoredPosition = new Vector2((float)def.X + 18f, (float)def.Y);
        }
    }
}
