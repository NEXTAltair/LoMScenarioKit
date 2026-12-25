// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.Linq;
using Mortal.Core;

namespace LoMScenarioAddon
{
    /// <summary>
    /// 公式キャラの表情。portraits/&lt;公式キャラの ID&gt;/&lt;表情&gt;.png を、そのキャラの表情の一覧に足す。
    /// 同じ名前の表情が公式にあれば差し替える。読み込みと表示は本編に任せる。
    /// </summary>
    internal static class OfficialPortraits
    {
        private const string AddressPrefix = "LoMScenarioAddon/portraits/";
        private static readonly HashSet<string> _registered = new HashSet<string>();

        /// <summary>会話の画面にキャラを出すたびに呼ぶ。足し終えていれば何もしない。</summary>
        internal static void Extend(StoryCharacterData data)
        {
            var moods = string.IsNullOrEmpty(data.Id) ? null : Plugin.Content?.GetOfficialPortraits(data.Id);
            if (moods == null || moods.Count == 0)
                return;
            var items = (data.PortraitResourceList ?? new StoryCharaterImageItem[0]).ToList();
            if (items.Any(IsOwn))
                return;
            var names = new List<string>();
            foreach (var pair in moods)
            {
                string address = $"{AddressPrefix}{data.Id}/{pair.Key}";
                if (_registered.Add(address))
                    ScenarioSprites.Register(address, pair.Value);
                var item = items.FirstOrDefault(i => i.Mapping != null && i.Mapping.Value == pair.Key);
                names.Add(item == null ? pair.Key : pair.Key + " (replaces the official one)");
                if (item == null)
                {
                    item = new StoryCharaterImageItem();
                    CharacterRegistry.SetField(item, "_mapping", StoryCharacters.CreateMapping(pair.Key));
                    items.Add(item);
                }
                CharacterRegistry.SetField(item, "_addressKey", address);
            }
            CharacterRegistry.SetField(data, "_portraitResourceList", items.ToArray());
            Plugin.Log.LogInfo($"portraits: {data.Id} + [{string.Join(", ", names)}]");
        }

        /// <summary>自前の絵を指す項目か。</summary>
        internal static bool IsOwn(StoryCharaterImageItem item) => item.AddressKey != null && item.AddressKey.StartsWith(AddressPrefix, StringComparison.Ordinal);
    }
}
