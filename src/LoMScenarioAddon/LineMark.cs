// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using Fungus;
using UnityEngine;
using UnityEngine.UI;

namespace LoMScenarioAddon
{
    /// <summary>
    /// このシナリオの台詞だと分かる印。line_mark の絵 (pictures/) を、台詞の箱の右上に出す。公式の台詞では消す。
    /// </summary>
    internal static class LineMark
    {
        private const string ObjectName = "LoMScenarioAddon_LineMark";

        /// <summary>台詞を出す直前。</summary>
        internal static void OnLine(string key)
        {
            string image = Plugin.Manifest?.LineMark;
            var dialog = image != null ? SayDialog.GetSayDialog() : null;
            if (dialog == null || dialog.StoryTextObject == null)
                return;
            bool own = Plugin.Content.TryGetText("Story/" + key, out _);
            var parent = dialog.StoryTextObject.transform.parent;
            var mark = parent.Find(ObjectName);
            if (mark == null && own)
                mark = Create(image, parent);
            if (mark != null)
                mark.gameObject.SetActive(own);
        }

        private static Transform Create(string name, Transform parent)
        {
            var sprite = Plugin.Content.GetPicture(name);
            if (sprite == null)
            {
                Plugin.Log.LogWarning($"line_mark: pictures/{name}.png not found");
                Plugin.Manifest.LineMark = null;
                return null;
            }
            var image = new GameObject(ObjectName, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.sprite = sprite;
            image.raycastTarget = false;
            // 右端は台詞の文字の右端にそろえる。箱のある台詞では箱の上の線に載せ、箱の無い画面中央の文では画面の内側に置く
            bool box = parent.name == "Background";
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(1f, box ? 0f : 1f);
            rect.anchoredPosition = new Vector2(-86f, box ? 6f : -40f);
            rect.sizeDelta = sprite.rect.size;
            return image.transform;
        }
    }
}
