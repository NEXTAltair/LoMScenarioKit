// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System.Linq;
using LoMScenarioAddon.Shared;
using Mortal.Core;
using UnityEngine;

namespace LoMScenarioAddon
{
    /// <summary>
    /// 雑物・貴重品。本編の一覧 (ItemDatabase) に足す。
    /// 入手・所持品の画面・入手の表示 (mainui.DisplayItemMessage)・セーブ (ID) は本編の処理。
    /// </summary>
    internal static class Items
    {
        /// <summary>セーブの読み込みより前 (起動時の登録) に呼ぶ。同じ ID があれば何もしない。</summary>
        internal static void Register()
        {
            var db = Resources.FindObjectsOfTypeAll<ItemDatabase>().FirstOrDefault();
            if (db == null || Plugin.Manifest == null)
                return;
            foreach (var def in Plugin.Manifest.Items)
            {
                var collection = def.Special ? db.Special : db.Miscs;
                if (collection.Get(def.Id) != null)
                    continue;
                var source = def.Base != null ? collection.Get(def.Base) : null;
                if (def.Base != null && source == null)
                {
                    Plugin.Log.LogError($"item '{def.Id}': base {def.Kind} '{def.Base}' not found, skipped");
                    continue;
                }
                var item = def.Special ? (ItemData)ScriptableObject.CreateInstance<SpecialItem>() : ScriptableObject.CreateInstance<Misc>();
                item.name = def.TextPrefix + def.Id;
                item.hideFlags = HideFlags.DontUnloadUnusedAsset;
                CharacterRegistry.SetField(item, "_devNote", "LoMScenarioAddon");
                CharacterRegistry.SetField(item, "_id", def.Id);
                CharacterRegistry.SetField(item, "_image", Plugin.Content.GetItemImage(def.Id) ?? (source != null ? source.Image : null));
                CharacterRegistry.SetField(item, "_cost", def.Cost ?? (source != null ? source.Cost : 0));
                CharacterRegistry.SetField(item, "_applyMissionStat", new PlayerMissionStat[0]);
                collection.List.Add(item);
                Plugin.Log.LogInfo($"item '{def.Id}' registered ({def.Kind}, cost={item.Cost}, image={item.Image != null})");
            }
        }
    }
}
