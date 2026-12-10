using System;
using System.Collections.Generic;
using Godot;

namespace EmberDown.Data;

[Flags]
public enum RelicTag
{
    None      = 0,
    Ballistic = 1 << 0,
    Headshot  = 1 << 1,
    Melee     = 1 << 2,
    Dodge     = 1 << 3,
    Reload    = 1 << 4,
    Curse     = 1 << 5,
    Defense   = 1 << 6,
    Utility   = 1 << 7
}

public enum RelicRarity
{
    Common,
    Rare,
    Cursed
}

public enum WeaponModId
{
    None = 0,
    M4PiercingEmber,
    M4ExplosiveMag,
    UspDoubleTap,
    UspSeekerShards,
    KnifeFlameWave,
    KnifeShadowLunge
}

public sealed class RelicDefinition
{
    public string Id { get; init; }
    public string DisplayName { get; init; }
    public string CategoryLabel { get; init; }
    public RelicTag Tags { get; init; }
    public RelicRarity Rarity { get; init; }
    public string Glyph { get; init; }
    public Color AccentColor { get; init; }
    public string Description { get; init; }
    public string FlavorQuote { get; init; }
    public int ShopPrice { get; init; } = 16;
}

public sealed class WeaponModDefinition
{
    public WeaponModId Id { get; init; }
    public string WeaponId { get; init; }
    public string DisplayName { get; init; }
    public string ShortTag { get; init; }
    public Color AccentColor { get; init; }
    public string Description { get; init; }
}

/// <summary>
/// 首批 12 件机制质变遗物 + 6 项篝火武器质变模组总目录（纯数据驱动，便于无限扩展）。
/// </summary>
public static class RelicCatalog
{
    public static readonly List<RelicDefinition> AllRelics = new()
    {
        new RelicDefinition
        {
            Id = "ember_scatter",
            DisplayName = "余烬散火膛",
            CategoryLabel = "弹道",
            Tags = RelicTag.Ballistic,
            Rarity = RelicRarity.Common,
            Glyph = "火",
            AccentColor = new Color("#ff7e29"),
            Description = "每开火第 3 枪，额外朝上下 ±14° 喷出 2 颗穿透火星弹（每颗 2 伤）。",
            FlavorQuote = "“炭火不曾熄灭，它只在枪膛深处等待吐息。”",
            ShopPrice = 15
        },
        new RelicDefinition
        {
            Id = "ricochet_nail",
            DisplayName = "跳弹圣钉",
            CategoryLabel = "弹道",
            Tags = RelicTag.Ballistic,
            Rarity = RelicRarity.Rare,
            Glyph = "钉",
            AccentColor = new Color("#ffd166"),
            Description = "枪械子弹命中敌人后，自动折射弹跳至附近另一目标 1 次（75% 伤害）。",
            FlavorQuote = "“每一枚赦免之钉，都执意寻找第二具罪骸。”",
            ShopPrice = 18
        },
        new RelicDefinition
        {
            Id = "bloodmoon_skullbox",
            DisplayName = "血月碎颅匣",
            CategoryLabel = "爆头",
            Tags = RelicTag.Headshot | RelicTag.Ballistic,
            Rarity = RelicRarity.Rare,
            Glyph = "颅",
            AccentColor = new Color("#ff3b5c"),
            Description = "枪械暴击/爆头时，以目标为中心引爆 58px 血焰爆破（4 范围伤 + 击退）。",
            FlavorQuote = "“在赤月凝视之下，碎裂声是最清脆的钟鸣。”",
            ShopPrice = 18
        },
        new RelicDefinition
        {
            Id = "azure_afterimage_mine",
            DisplayName = "幽蓝残影雷",
            CategoryLabel = "翻滚",
            Tags = RelicTag.Dodge,
            Rarity = RelicRarity.Common,
            Glyph = "雷",
            AccentColor = new Color("#68c2ff"),
            Description = "Shift 翻滚起跳点留下一枚残影雷，0.7s 后炸裂造成 6 点范围伤害与硬直。",
            FlavorQuote = "“你留下的从不是背影，而是追猎者的坟茔。”",
            ShopPrice = 15
        },
        new RelicDefinition
        {
            Id = "empty_flame_wave",
            DisplayName = "空仓炽焰浪",
            CategoryLabel = "换弹",
            Tags = RelicTag.Reload | RelicTag.Ballistic,
            Rarity = RelicRarity.Common,
            Glyph = "浪",
            AccentColor = new Color("#ff6b35"),
            Description = "打空弹匣最后一发时，朝前方喷出一道 120px 宽幅烈焰波（5 伤 + 强击退）。",
            FlavorQuote = "“弹尽并非绝境，而是余烬最狂暴的刹那。”",
            ShopPrice = 14
        },
        new RelicDefinition
        {
            Id = "bloodthirst_sheath",
            DisplayName = "嗜血军刀鞘",
            CategoryLabel = "快刀",
            Tags = RelicTag.Melee | RelicTag.Reload,
            Rarity = RelicRarity.Rare,
            Glyph = "鞘",
            AccentColor = new Color("#e63946"),
            Description = "K 匕首暴击斩杀敌人时，瞬填当前枪械弹匣并回复 1 HP（每房最多回血 2 次）。",
            FlavorQuote = "“鞘中仍温，那是前一位行者的体温。”",
            ShopPrice = 18
        },
        new RelicDefinition
        {
            Id = "snap_cold_edge",
            DisplayName = "急停冷锋",
            CategoryLabel = "断换",
            Tags = RelicTag.Melee | RelicTag.Headshot | RelicTag.Reload,
            Rarity = RelicRarity.Rare,
            Glyph = "锋",
            AccentColor = new Color("#8ecae6"),
            Description = "快刀打断换弹后的 2.2s 内，接下来的 3 发枪械射击必定暴击！",
            FlavorQuote = "“拔刃的刹那，时间与准星一同凝固。”",
            ShopPrice = 17
        },
        new RelicDefinition
        {
            Id = "ember_magnet_ring",
            DisplayName = "余烬磁环",
            CategoryLabel = "节奏",
            Tags = RelicTag.Utility | RelicTag.Dodge,
            Rarity = RelicRarity.Common,
            Glyph = "环",
            AccentColor = new Color("#f4a261"),
            Description = "击杀敌人有 25% 概率吸收炽热弹核：立即减少 0.6s 翻滚冷却并补 12 发备弹。",
            FlavorQuote = "“死者的火星，是生者永不枯竭的燃料。”",
            ShopPrice = 14
        },
        new RelicDefinition
        {
            Id = "furnace_blood_pact",
            DisplayName = "熔炉血契",
            CategoryLabel = "诅咒",
            Tags = RelicTag.Curse | RelicTag.Ballistic,
            Rarity = RelicRarity.Cursed,
            Glyph = "契",
            AccentColor = new Color("#d90429"),
            Description = "【诅咒】生命上限 -2（至少留 2），全枪械射速 +45%，子弹变大染红且获得 +1 穿透！",
            FlavorQuote = "“把心跳抵押给熔炉，它便赐你永不停歇的咆哮。”",
            ShopPrice = 16
        },
        new RelicDefinition
        {
            Id = "greed_chalice",
            DisplayName = "贪婪圣杯",
            CategoryLabel = "诅咒",
            Tags = RelicTag.Curse | RelicTag.Headshot | RelicTag.Utility,
            Rarity = RelicRarity.Cursed,
            Glyph = "杯",
            AccentColor = new Color("#f9c74f"),
            Description = "【诅咒】每持有 5 G 全武器暴击率 +6%（上限 +48%），但每次受伤会掉落 3 G。",
            FlavorQuote = "“满溢的金液映出最精准的杀意，却容不得半点失手。”",
            ShopPrice = 15
        },
        new RelicDefinition
        {
            Id = "charred_bone_charm",
            DisplayName = "焦骨护符",
            CategoryLabel = "防反",
            Tags = RelicTag.Defense,
            Rarity = RelicRarity.Rare,
            Glyph = "骨",
            AccentColor = new Color("#e9ecef"),
            Description = "每间战斗房免疫首次受击伤害，并释放 76px 焦骨震荡环击退周身敌人。",
            FlavorQuote = "“曾有先行者替你挡下第一记重锤，只余焦白指骨。”",
            ShopPrice = 19
        },
        new RelicDefinition
        {
            Id = "twin_trigger",
            DisplayName = "双子扳机",
            CategoryLabel = "切枪",
            Tags = RelicTag.Utility | RelicTag.Ballistic,
            Rarity = RelicRarity.Common,
            Glyph = "双",
            AccentColor = new Color("#c084fc"),
            Description = "切换主/副武器（Q/1/2）后 1.8s 内，射速与移速同时提升 35%（冷却 4s）。",
            FlavorQuote = "“左轮未冷，长枪已鸣——这便是行者的双生节拍。”",
            ShopPrice = 14
        }
    };

    public static readonly Dictionary<string, RelicDefinition> RelicMap = BuildRelicMap();

    public static readonly List<WeaponModDefinition> AllWeaponMods = new()
    {
        new WeaponModDefinition
        {
            Id = WeaponModId.M4PiercingEmber,
            WeaponId = "m4a1",
            DisplayName = "穿甲余烬弹",
            ShortTag = "M4A1 · 穿透",
            AccentColor = new Color("#ff5e3a"),
            Description = "步枪子弹化作炽红余烬穿甲弹，可额外穿透 1 名敌人并扩大命中体积。"
        },
        new WeaponModDefinition
        {
            Id = WeaponModId.M4ExplosiveMag,
            WeaponId = "m4a1",
            DisplayName = "爆裂榴弹匣",
            ShortTag = "M4A1 · 爆破",
            AccentColor = new Color("#ffaa2b"),
            Description = "每射出第 6 发步枪子弹附带微型榴弹爆破，对 56px 内敌人造成 4 点范围伤害。"
        },
        new WeaponModDefinition
        {
            Id = WeaponModId.UspDoubleTap,
            WeaponId = "pistol",
            DisplayName = "处决双连点",
            ShortTag = "USP-S · 连射",
            AccentColor = new Color("#7ee7ff"),
            Description = "每次扣动扳机极速射出 2 连发点射，中近距离爆发瞬间翻倍！"
        },
        new WeaponModDefinition
        {
            Id = WeaponModId.UspSeekerShards,
            WeaponId = "pistol",
            DisplayName = "碎颅追魂弹",
            ShortTag = "USP-S · 追魂",
            AccentColor = new Color("#c084fc"),
            Description = "手枪暴击/爆头命中后分裂出 2 颗自动追踪弹片，锁定周围敌人各造成 3 点伤害。"
        },
        new WeaponModDefinition
        {
            Id = WeaponModId.KnifeFlameWave,
            WeaponId = "knife",
            DisplayName = "炽焰剑气波",
            ShortTag = "M9 · 剑气",
            AccentColor = new Color("#ff7e29"),
            Description = "挥刀瞬间向前斩出一道 115px 穿透烈焰波（4 伤），大幅拓展近战收割射程。"
        },
        new WeaponModDefinition
        {
            Id = WeaponModId.KnifeShadowLunge,
            WeaponId = "knife",
            DisplayName = "瞬步背刺",
            ShortTag = "M9 · 爆发",
            AccentColor = new Color("#ffd166"),
            Description = "挥刀附带短距前冲突刺，同时将匕首暴击倍率跃升至 2.25×！"
        }
    };

    private static Dictionary<string, RelicDefinition> BuildRelicMap()
    {
        var map = new Dictionary<string, RelicDefinition>();
        foreach (var r in AllRelics)
            map[r.Id] = r;
        return map;
    }

    public static RelicDefinition GetRelic(string id) =>
        !string.IsNullOrEmpty(id) && RelicMap.TryGetValue(id, out var r) ? r : null;

    public static List<WeaponModDefinition> GetModsForWeapon(string weaponId)
    {
        var list = new List<WeaponModDefinition>();
        foreach (var m in AllWeaponMods)
            if (m.WeaponId == weaponId) list.Add(m);
        return list;
    }

    public static WeaponModDefinition GetWeaponMod(WeaponModId id)
    {
        foreach (var m in AllWeaponMods)
            if (m.Id == id) return m;
        return null;
    }
}
