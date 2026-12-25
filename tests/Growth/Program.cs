// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text;
using LoMScenarioAddon;
using LoMScenarioAddon.Shared;
using Mortal.Battle;
using Mortal.Core;

/// <summary>使い方: Growth &lt;ゲームのフォルダ&gt;</summary>
internal static class Program
{
    private static void Main(string[] args)
    {
        var folders = new[] { Path.Combine(args[0], "Mortal_Data", "Managed"), Path.Combine(args[0], "BepInEx", "core") };
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            string path = folders.Select(f => Path.Combine(f, name.Name + ".dll")).FirstOrDefault(File.Exists);
            return path != null ? context.LoadFromAssemblyPath(path) : null;
        };
        Checks.Run(args[0]);
    }
}

internal static class Checks
{
    private static int _checks;

    internal static void Run(string gameDir)
    {
        CheckEffectTable(gameDir);
        CheckTotals();
        CheckWeapon();
        CheckDevelopmentSaves();
        CheckSkillSaves();
        Console.WriteLine($"Growth checks passed: {_checks}");
    }

    // ---- 効果の表 ----

    private static void CheckEffectTable(string gameDir)
    {
        var shown = Developments.Lines.SelectMany(l => l.Effects).Distinct().ToList();
        Check(shown.OrderBy(e => e).SequenceEqual(DevelopmentEffect.All.Select(e => e.Name).OrderBy(e => e)), "every effect of scenario.json has a line on the screen, and the other way round");
        // 画面に出す文は本編のもの。ゲームの更新で無くなると、キーがそのまま画面に出る
        byte[] assets = File.ReadAllBytes(Path.Combine(gameDir, "Mortal_Data", "sharedassets0.assets"));
        foreach (var line in Developments.Lines)
        {
            int at = assets.AsSpan().IndexOf(Encoding.UTF8.GetBytes($"UpgradeItemRelationDesc/{line.Key} = "));
            Check(at >= 0, "the game has the text " + line.Key);
            int end = assets.AsSpan(at).IndexOfAny((byte)'\r', (byte)'\n');
            string text = Encoding.UTF8.GetString(assets, at, end);
            Check(text.Contains("{" + (line.Effects.Length - 1) + ":") && !text.Contains("{" + line.Effects.Length + ":"), $"{line.Key} shows {line.Effects.Length} value(s): {text}");
        }
    }

    // ---- 効果の合計 ----

    /// <summary>決まった値を返す部品。本物は曲線 (AnimationCurve) から値を読むので、Unity の外では動かない。</summary>
    private sealed class Fixed : UpgradeItemStatConvertData
    {
        public float Value;
        public override float GetResult() => Value;
    }

    private static Fixed Value(float value)
    {
        var made = New<Fixed>();
        made.Value = value;
        return made;
    }

    private static void CheckTotals()
    {
        var player = Developments.Player = Player();
        var attack = Official("attack", 10);
        var damage = Official("battle_damage", 20);
        var other = Official("battle_damage", 30);
        var poison = Official("battle_poison", 5);
        var unrelated = Value(4);
        Check(Total(14, attack, unrelated) == 14, "without own items nothing changes");

        var sword = Add(player, "my_sword", UpgradeItemType.武器, "Melee_10", new Dictionary<string, float> { ["attack"] = 7, ["battle_damage"] = 35, ["battle_poison"] = 3 },
            new Dictionary<string, Fixed> { ["battle_damage"] = damage });
        Add(player, "my_robe", UpgradeItemType.防具, "Cloth_01", new Dictionary<string, float> { ["attack"] = 2 }, new Dictionary<string, Fixed>());
        Check(Total(10, attack) == 19 && Total(14, unrelated, attack) == 23, "shared effects are added to the list of the same effect");
        Check(Total(4, unrelated) == 4, "other lists stay as they are");
        Check(Total(5, poison) == 6, "the total stops where the game's tables end");
        sword.Values["battle_poison"] = Value(0);
        Check(Total(9, poison) == 9, "a total that own items do not touch is left alone");

        Check(Total(20, damage) == 20, "numbers of the weapon itself do not count while another weapon is used");
        player.SetCurrentUpgradeItem(UpgradeItemType.武器, "my_sword");
        Check(Total(20, damage) == 35, "while the own weapon is used, it takes the place of its base");
        Check(Total(30, other) == 30, "the list of another weapon");
        Clear();
    }

    private static float Total(float total, params UpgradeItemStatConvertData[] list) => Developments.Total(list.Cast<StatConvertData>().ToList(), total);

    private static Fixed Official(string effect, float value)
    {
        var made = Value(value);
        Developments.OfficialValues[made] = DevelopmentEffect.Find(effect);
        return made;
    }

    // ---- 集団戦の武器 ----

    private static void CheckWeapon()
    {
        var player = Developments.Player = Player();
        var knife = Add(player, "my_knife", UpgradeItemType.平射, "Knife_10", new Dictionary<string, float>(), new Dictionary<string, Fixed>());
        var items = new[] { Weapon(Weapons(player).Get("Knife_01")), Weapon(knife.Base) };
        Check(Developments.Weapon(UpgradeItemType.平射, items) == null, "the game's own weapon is left to the game");
        player.SetCurrentUpgradeItem(UpgradeItemType.平射, "my_knife");
        Check(Developments.Weapon(UpgradeItemType.平射, items) == items[1], "an own weapon uses the parts of its base");
        Check(Developments.Weapon(UpgradeItemType.拋射, items) == null, "weapons of another kind");
        Clear();
    }

    private static WeaponReferenceItem Weapon(UpgradeItemData item)
    {
        var weapon = new WeaponReferenceItem();
        CharacterRegistry.SetField(weapon, "_upgradeItemData", item);
        return weapon;
    }

    // ---- セーブ ----

    private static void CheckDevelopmentSaves()
    {
        var player = Developments.Player = Player();
        var sword = Add(player, "my_sword", UpgradeItemType.武器, "Melee_10", new Dictionary<string, float>(), new Dictionary<string, Fixed>(), levels: 5);
        var pill = Add(player, "my_pill", UpgradeItemType.煉丹, "Medi_01", new Dictionary<string, float>(), new Dictionary<string, Fixed>());
        sword.Base.Setup(1, 4, true);
        sword.Item.Setup(5, 0, true);

        var save = Save(player);
        Hide(save);
        Check(save.CurrentUpgradeWeapon4 == "Melee_01" && save.WeaponUpgradeItem.Count == Weapons(player).List.Count, "a save without own items in use is not touched");

        player.SetCurrentUpgradeItem(UpgradeItemType.武器, "my_sword");
        save = Save(player);
        Hide(save);
        var written = save.WeaponUpgradeItem.Single(r => r.Key == "Melee_10");
        Check(save.CurrentUpgradeWeapon4 == "Melee_10" && written.CurrentLevel == 3 && written.CurrentPoints == 0 && written.AlreadyDevelop, "the save shows the base, at the same level or its highest one");
        Check(save.CurrentUpgradePoison2 == "Medi_01", "the other kinds are not touched");

        // シナリオを外した本編が読む: 知らない ID は読み飛ばされ、複製元を持っている
        var without = Player();
        Load(without, save);
        Check(without.GetUpgradeItem(UpgradeItemType.武器).Key == "Melee_10" && without.GetUpgradeItem(UpgradeItemType.武器).CurrentLevel == 3, "the game alone can read it");

        // 同じシナリオで読む: 足した項目も複製元も、セーブしたときの値に戻る
        player.SetCurrentUpgradeItem(UpgradeItemType.武器, "Melee_01");
        sword.Item.Setup(-1, 0, false);
        Load(player, save);
        Check(sword.Base.CurrentLevel == 3, "before the restore the base has the written level");
        Restore(save);
        Check(player.GetUpgradeItem(UpgradeItemType.武器) == sword.Item && sword.Item.CurrentLevel == 5, "the own item is in use again");
        Check(sword.Base.CurrentLevel == 1 && sword.Base.CurrentPoints == 4 && sword.Base.AlreadyDevelop, "the base has its own values again");
        Check(player.GetUpgradeItem(UpgradeItemType.煉丹) == pill.Base, "the other kinds are not changed by the restore");

        sword.Base.Setup(2, 6, true);
        sword.Item.Setup(1, 0, true);
        var lower = Save(player);
        Hide(lower);
        written = lower.WeaponUpgradeItem.Single(r => r.Key == "Melee_10");
        Check(lower.CurrentUpgradeWeapon4 == "Melee_10" && written.CurrentLevel == 2 && written.CurrentPoints == 6, "a base that is already higher keeps its own level");
        Load(player, lower);
        Restore(lower);
        Check(sword.Item.CurrentLevel == 1 && sword.Base.CurrentLevel == 2 && sword.Base.CurrentPoints == 6, "and both come back as they were");

        CharacterRegistry.SetField(sword.Item, "_upgradeLevels", new UpgradeItemLevel[2]);
        Load(player, save);
        Restore(save);
        Check(sword.Item.CurrentLevel == 2, "a level that no longer exists is lowered to the highest one");

        // 煉丹は、最大のレベルになると 0 に戻る。最大のまま置かれると、もう作れない
        pill.Item.Setup(2, 0, true);
        player.SetCurrentUpgradeItem(UpgradeItemType.煉丹, "my_pill");
        CharacterRegistry.SetField(pill.Base, "_upgradeLevels", new UpgradeItemLevel[2]);
        var brewing = Save(player);
        Hide(brewing);
        Check(brewing.CurrentUpgradePoison2 == "Medi_01" && brewing.PoisonUpgradeItem.Single(r => r.Key == "Medi_01").CurrentLevel == 1, "an elixir is not left at its highest level for the game alone");
        CharacterRegistry.SetField(pill.Item, "_upgradeLevels", new UpgradeItemLevel[2]);
        Load(player, brewing);
        Restore(brewing);
        Check(pill.Item.CurrentLevel == 1, "nor when the scenario has fewer levels now");
        Clear();
        Restore(save);
        Check(player.GetUpgradeItem(UpgradeItemType.武器) == sword.Item, "marks of items that no longer exist are ignored");
    }

    private static void CheckSkillSaves()
    {
        var player = BattleSkills.Player = Player();
        BattleSkills.Added.Add("my_skill");
        player.ResetBattleSkills();
        player.SetPlayerBattleSkill(1, "girl4");
        player.SetPlayerBattleSkill(3, "my_skill");
        var save = new GameSave { BattleSkill_1 = player.BattleSkill_1, BattleSkill_2 = player.BattleSkill_2, BattleSkill_3 = player.BattleSkill_3, BattleSkill_4 = null };
        BattleSkills.HideFromGame(save);
        Check(save.BattleSkill_1 == "girl4" && save.BattleSkill_3 == "" && save.BattleSkill_4 == null, "own skills are written as an empty slot");
        player.ResetBattleSkills();
        player.SetPlayerBattleSkill(1, save.BattleSkill_1);
        BattleSkills.Restore(save);
        Check(player.BattleSkill_1 == "girl4" && player.BattleSkill_2 == "" && player.BattleSkill_3 == "my_skill", "own skills return to their slot");
        BattleSkills.Added.Clear();
        player.SetPlayerBattleSkill(3, "");
        BattleSkills.Restore(save);
        BattleSkills.Restore(new GameSave { BattleSkills = null });
        Check(player.BattleSkill_3 == "", "marks of skills that no longer exist are ignored");
    }

    // ---- Unity を起動せずに作る本編のデータ ----

    private static readonly (UpgradeItemType Type, string Slot, string Id)[] Defaults =
    {
        (UpgradeItemType.毒術, "_defaultUpgradePoison1", "Poison_01"), (UpgradeItemType.煉丹, "_defaultUpgradePoison2", "Medi_01"),
        (UpgradeItemType.平射, "_defaultUpgradeWeapon1", "Knife_01"), (UpgradeItemType.拋射, "_defaultUpgradeWeapon2", "Ball_01"),
        (UpgradeItemType.陷阱, "_defaultUpgradeWeapon3", "Trap_01"), (UpgradeItemType.武器, "_defaultUpgradeWeapon4", "Melee_01"),
        (UpgradeItemType.防具, "_defaultUpgradeWeapon5", "Cloth_01"),
    };

    private static PlayerStatManagerData Player()
    {
        var player = New<PlayerStatManagerData>();
        CharacterRegistry.SetField(player, "_poisonUpgradeItems", List());
        CharacterRegistry.SetField(player, "_weaponUpgradeItems", List());
        foreach (var (type, slot, id) in Defaults)
        {
            var item = Item(id, type, 3);
            Lists(player, type).List.Add(item);
            CharacterRegistry.SetField(player, slot, item);
            player.SetCurrentUpgradeItem(type, id);
        }
        Weapons(player).List.Add(Item("Melee_10", UpgradeItemType.武器, 3));
        Weapons(player).List.Add(Item("Knife_10", UpgradeItemType.平射, 3));
        return player;
    }

    private static UpgradeItemCollectionData List()
    {
        var list = New<UpgradeItemCollectionData>();
        CharacterRegistry.SetField(list, "_list", new List<UpgradeItemData>());
        return list;
    }

    private static UpgradeItemData Item(string id, UpgradeItemType type, int levels)
    {
        var item = New<UpgradeItemData>();
        CharacterRegistry.SetField(item, "_key", id);
        CharacterRegistry.SetField(item, "_itemType", type);
        CharacterRegistry.SetField(item, "_upgradeLevels", new UpgradeItemLevel[levels]);
        return item;
    }

    private static UpgradeItemCollectionData Weapons(PlayerStatManagerData player) => Lists(player, UpgradeItemType.武器);

    private static UpgradeItemCollectionData Lists(PlayerStatManagerData player, UpgradeItemType type) =>
        (UpgradeItemCollectionData)typeof(PlayerStatManagerData).GetField(type == UpgradeItemType.毒術 || type == UpgradeItemType.煉丹 ? "_poisonUpgradeItems" : "_weaponUpgradeItems",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(player);

    private static Developments.Own Add(PlayerStatManagerData player, string id, UpgradeItemType type, string source, Dictionary<string, float> values, Dictionary<string, Fixed> baseValues, int levels = 3)
    {
        var own = new Developments.Own
        {
            Def = new DevelopmentDef { Id = id, Base = source },
            Item = Item(id, type, levels),
            Base = Lists(player, type).Get(source),
            Values = values.ToDictionary(p => p.Key, p => (UpgradeItemStatConvertData)Value(p.Value)),
            BaseValues = baseValues.ToDictionary(p => p.Key, p => (UpgradeItemStatConvertData)p.Value),
        };
        Lists(player, type).List.Add(own.Item);
        Developments.Added.Add(own);
        return own;
    }

    private static void Clear()
    {
        Developments.Added.Clear();
        Developments.OfficialValues.Clear();
    }

    /// <summary>本編の Save のうち、開発項目の部分と同じ書き方をする (全体は、本編のデータをすべて用意しないと動かない)。</summary>
    private static GameSave Save(PlayerStatManagerData player)
    {
        string Current(UpgradeItemType type) => player.GetUpgradeItem(type).Key;
        List<UpgradeItemSave> Records(UpgradeItemType type) => Lists(player, type).List
            .Select(i => new UpgradeItemSave { Key = i.Key, CurrentLevel = i.CurrentLevel, CurrentPoints = i.CurrentPoints, AlreadyDevelop = i.AlreadyDevelop }).ToList();
        return new GameSave
        {
            CurrentUpgradePoison1 = Current(UpgradeItemType.毒術), CurrentUpgradePoison2 = Current(UpgradeItemType.煉丹),
            CurrentUpgradeWeapon1 = Current(UpgradeItemType.平射), CurrentUpgradeWeapon2 = Current(UpgradeItemType.拋射), CurrentUpgradeWeapon3 = Current(UpgradeItemType.陷阱),
            CurrentUpgradeWeapon4 = Current(UpgradeItemType.武器), CurrentUpgradeWeapon5 = Current(UpgradeItemType.防具),
            PoisonUpgradeItem = Records(UpgradeItemType.毒術), WeaponUpgradeItem = Records(UpgradeItemType.武器),
        };
    }

    private static void Load(PlayerStatManagerData player, GameSave save)
    {
        player.SetCurrentUpgradeItem(UpgradeItemType.煉丹, save.CurrentUpgradePoison2);
        player.SetCurrentUpgradeItem(UpgradeItemType.武器, save.CurrentUpgradeWeapon4);
        foreach (var record in save.PoisonUpgradeItem)
            Lists(player, UpgradeItemType.毒術).Set(record.Key, record.CurrentLevel, record.CurrentPoints, record.AlreadyDevelop);
        foreach (var record in save.WeaponUpgradeItem)
            Weapons(player).Set(record.Key, record.CurrentLevel, record.CurrentPoints, record.AlreadyDevelop);
    }

    private static void Hide(GameSave save) => Developments.Added.ForEach(own => Developments.HideFromGame(own, save));

    private static void Restore(GameSave save) => Developments.Added.ForEach(own => Developments.Restore(own, save));

    /// <summary>Unity の部品を通さずに作る。Unity は中身の無いものを null とみなすので、中身がある印だけ付ける。</summary>
    private static T New<T>()
    {
        var made = (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
        CharacterRegistry.SetField(made, "m_CachedPtr", new IntPtr(1));
        return made;
    }

    private static void Check(bool condition, string name)
    {
        if (!condition)
            throw new Exception("FAILED: " + name);
        _checks++;
    }
}
