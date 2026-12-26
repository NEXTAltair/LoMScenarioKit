// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LoMScenarioAddon.Shared;
using Mortal.Core;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace LoMScenarioAddon
{
    /// <summary>
    /// タイトル画面。主人公の隣に追加のキャラを出し、左下にシナリオの名前と版、新しい版の案内を出す。
    /// 隣のキャラの番号は本編がセーブに持っているので、本編や他の MOD の処理には割り込まず、番号を見て自前の絵を出し入れする。
    /// </summary>
    internal sealed class TitleScreen : MonoBehaviour
    {
        private sealed class Partner
        {
            public TitlePartnerDef Def;
            public GameObject View;
            public Image Image;
            public List<Sprite> Frames;
        }

        // 新しい版は、ゲームを起動するごとに 1 度だけ調べる
        private static bool _asked;
        private static string _newVersion;

        private readonly List<Partner> _partners = new List<Partner>();
        private GameObject _player;
        private bool _playerHidden;
        private readonly List<Text> _texts = new List<Text>();
        private Text _version;

        /// <summary>タイトル画面に入ったとき。</summary>
        internal static void OnTitleScene(bool checkUpdate)
        {
            var def = Plugin.Manifest.TitleScreen;
            var manager = TitleManager.Instance;
            if (def == null || manager == null)
                return;
            var neighbour = Field(manager, "_titleBrother1").transform;
            var view = new GameObject("LoMScenarioAddon_TitleScreen").AddComponent<TitleScreen>();
            view.transform.SetParent(manager.transform, false);
            view._player = Field(manager, "_titlePlayer");
            view.AddPartners(def, neighbour);
            var version = neighbour.parent.GetComponentInChildren<AppVersionText>();
            if (version != null)
                view.StartCoroutine(view.ShowLabel(def, version.GetComponent<Text>(), checkUpdate));
        }

        private static GameObject Field(TitleManager manager, string name) =>
            (GameObject)AccessTools.Field(typeof(TitleManager), name).GetValue(manager);

        /// <summary>Lua の lsa.set_title_partner("ID")。セーブに残り、次にタイトル画面へ戻ったときから出る。</summary>
        internal static void SetPartner(string id)
        {
            var def = Plugin.Manifest.TitleScreen?.Partners.FirstOrDefault(p => p.Id == id);
            if (def != null)
                SaveSystem.Instance.SetTitlePartner(def.Index);
            else
                Plugin.Log.LogError($"lsa.set_title_partner: '{id}' is not in \"title_screen\".\"partners\" of scenario.json");
        }

        private void AddPartners(TitleScreenDef def, Transform neighbour)
        {
            foreach (var partner in def.Partners)
            {
                var frames = Plugin.Content.GetTitleFrames(partner.Id);
                if (frames.Count == 0)
                    continue;
                var image = new GameObject("LoMScenarioAddon_" + partner.Id, typeof(RectTransform)).AddComponent<Image>();
                image.gameObject.SetActive(false);
                image.transform.SetParent(neighbour.parent, false);
                // 公式のキャラと同じ重なり順にする (光とボタンはこの上に描かれる)
                image.transform.SetSiblingIndex(neighbour.GetSiblingIndex() + 1);
                image.sprite = frames[0];
                image.preserveAspect = true;
                image.raycastTarget = false;
                image.rectTransform.anchoredPosition = new Vector2(partner.X, partner.Y);
                image.rectTransform.sizeDelta = new Vector2(partner.Size, partner.Size);
                _partners.Add(new Partner { Def = partner, View = image.gameObject, Image = image, Frames = frames });
            }
        }

        private void Update()
        {
            if (_partners.Count == 0)
                return;
            int current = SaveSystem.Instance.TitlePartner;
            bool hidePlayer = false;
            foreach (var partner in _partners)
            {
                bool show = partner.Def.Index == current;
                if (partner.View.activeSelf != show)
                    partner.View.SetActive(show);
                if (!show)
                    continue;
                hidePlayer = partner.Def.HidePlayer;
                partner.Image.sprite = partner.Frames[(int)(Time.unscaledTime * partner.Def.Fps) % partner.Frames.Count];
            }
            if (_playerHidden == hidePlayer)
                return;
            _playerHidden = hidePlayer;
            _player.SetActive(!hidePlayer);
        }

        // 本編の版の文字には、他の MOD が後から自分の版を書き足す。その長さに合わせて右へずらす
        private void LateUpdate()
        {
            foreach (var text in _texts)
                text.rectTransform.anchoredPosition = new Vector2(
                    _version.rectTransform.anchoredPosition.x + _version.preferredWidth + _version.fontSize, text.rectTransform.anchoredPosition.y);
        }

        /// <summary>左下の版の表示の右に、同じ字体で出す。すぐ上は、日本語化 MOD の「更新」ボタンが使う。</summary>
        private IEnumerator ShowLabel(TitleScreenDef def, Text version, bool checkUpdate)
        {
            _version = version;
            float y = version.rectTransform.anchoredPosition.y;
            string name = $"{Plugin.Manifest.Title ?? Plugin.Manifest.Id} {Plugin.Manifest.Version}".Trim();
            if (def.Label && name.Length > 0)
            {
                AddText(version, name, y);
                y += version.rectTransform.rect.height;
            }
            if (def.Update == null || !checkUpdate)
                yield break;
            if (!_asked)
            {
                yield return AskNewVersion(def.Update);
                _asked = true; // 返事の前にタイトル画面を離れたら、次に戻ったときに調べ直す
            }
            if (_newVersion == null)
                yield break;
            var notice = AddText(version, UpdateMessage(_newVersion), y);
            notice.raycastTarget = true;
            var button = notice.gameObject.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None }; // 本編のボタンの間のキー移動に入れない
            button.onClick.AddListener(() => Application.OpenURL($"https://github.com/{def.Update}/releases/latest"));
        }

        private Text AddText(Text version, string content, float y)
        {
            var text = new GameObject("LoMScenarioAddon_Text", typeof(RectTransform)).AddComponent<Text>();
            text.transform.SetParent(version.transform.parent, false);
            text.transform.SetSiblingIndex(version.transform.GetSiblingIndex() + 1);
            text.font = version.font;
            text.fontSize = version.fontSize;
            text.color = version.color;
            text.alignment = version.alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = content;
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(0, y); // 横の位置は LateUpdate で決める
            // 押せる範囲が文字の外へ広がらないよう、文字の幅に合わせる
            rect.sizeDelta = new Vector2(text.preferredWidth, version.rectTransform.rect.height);
            _texts.Add(text);
            return text;
        }

        /// <summary>GitHub の公開リリースのうち最新のものを調べる。通信できなければ何も出さない。</summary>
        private static IEnumerator AskNewVersion(string repository)
        {
            using (var request = UnityWebRequest.Get($"https://api.github.com/repos/{repository}/releases/latest"))
            {
                request.timeout = 10;
                request.SetRequestHeader("Accept", "application/vnd.github+json");
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Plugin.Log.LogInfo($"update check: {repository}: {request.error}");
                    yield break;
                }
                try
                {
                    var release = MiniJson.Parse(request.downloadHandler.text) as Dictionary<string, object>;
                    string tag = release != null && release.TryGetValue("tag_name", out var value) ? value as string : null;
                    if (VersionText.IsNewer(tag, Plugin.Manifest.Version))
                        _newVersion = tag;
                    Plugin.Log.LogInfo($"update check: latest release of {repository} is {tag ?? "(none)"}, this is {Plugin.Manifest.Version}");
                }
                catch (FormatException ex)
                {
                    Plugin.Log.LogInfo($"update check: {repository}: {ex.Message}");
                }
            }
        }

        private static string UpdateMessage(string version)
        {
            switch (Plugin.Content.CurrentLanguage)
            {
                case "zh-CN": return $"有新版本 {version} (点击打开)";
                case "zh-TW": return $"有新版本 {version} (點擊開啟)";
                case "ko": return $"새 버전 {version} 이(가) 있습니다 (클릭하면 열립니다)";
                case "en": return $"New version {version} is available (click to open)";
                default: return $"新しい版 {version} があります (押すと開きます)";
            }
        }
    }
}
