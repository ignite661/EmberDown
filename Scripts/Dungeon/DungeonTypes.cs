using System;
using System.Collections.Generic;
using Godot;

namespace EmberDown.Dungeon;

/// <summary>
/// 以撒式网格地牢房间类型。
/// 每种房型在实体门楣与小地图上拥有独一无二的色彩和符号预告！
/// </summary>
public enum RoomType
{
    Start,      // 起始庭院（安全出生点）
    Combat,     // 普通清剿战斗房
    BloodTide,  // 血月潮汐限时割草房（Brotato 灵魂变体）
    Elite,      // 高危精英死斗房
    Treasure,   // 金色遗物宝箱房（每幕必刷 1 间）
    Campfire,   // 余烬篝火锻造房（每幕必刷 1 间）
    Shop,       // 黑市商人房（每幕必刷）
    Event,      // 暗黑碎片化奇遇祭坛 (?)
    Oracle,     // 《神曲》神谕圣堂（高回报标志奖励关！）
    Descent,    // 深渊守关与下潜传送门（历史兼容）
    Boss        // 关底 Boss 房（熔炉屠夫）
}

[Flags]
public enum DoorDirection
{
    None  = 0,
    North = 1 << 0,
    South = 1 << 1,
    East  = 1 << 2,
    West  = 1 << 3
}

public static class DoorDirectionExtensions
{
    public static Vector2I ToOffset(this DoorDirection dir) => dir switch
    {
        DoorDirection.North => new Vector2I(0, -1),
        DoorDirection.South => new Vector2I(0, 1),
        DoorDirection.East  => new Vector2I(1, 0),
        DoorDirection.West  => new Vector2I(-1, 0),
        _ => Vector2I.Zero
    };

    public static DoorDirection Opposite(this DoorDirection dir) => dir switch
    {
        DoorDirection.North => DoorDirection.South,
        DoorDirection.South => DoorDirection.North,
        DoorDirection.East  => DoorDirection.West,
        DoorDirection.West  => DoorDirection.East,
        _ => DoorDirection.None
    };

    public static readonly DoorDirection[] AllCardinals =
    {
        DoorDirection.North,
        DoorDirection.South,
        DoorDirection.East,
        DoorDirection.West
    };
}

/// <summary>
/// 单个网格房间的状态与元数据（跨房探索期间持久保留在 DungeonFloorData 中）。
/// </summary>
public sealed class RoomNodeData
{
    public Vector2I GridPos { get; init; }
    public RoomType Type { get; set; }
    public int DepthFromStart { get; set; }
    public DoorDirection Doors { get; set; } = DoorDirection.None;
    public int RoomSeed { get; init; }

    public bool Visited { get; set; }
    public bool Discovered { get; set; }
    public bool Cleared { get; set; }

    // 功能房单次交互状态（宝箱已开 / 篝火已用 / 奇遇已完成 / 商店已买清单 / 已摇出的遗物与商店货位缓存）
    public bool FeatureConsumed { get; set; }
    public bool EliteRewardClaimed { get; set; }
    public readonly HashSet<int> PurchasedShopIndices = new();
    public readonly List<string> CachedShopRelicIds = new();
    public string CachedEventId { get; set; }

    public bool IsHostileRoom =>
        Type is RoomType.Combat or RoomType.BloodTide or RoomType.Elite or RoomType.Descent or RoomType.Boss;

    public string DisplayName => Type switch
    {
        RoomType.Start     => "余烬入口",
        RoomType.Combat    => "血月庭院",
        RoomType.BloodTide => "血月潮汐",
        RoomType.Elite     => "猩红死斗",
        RoomType.Treasure  => "遗物圣坛",
        RoomType.Campfire  => "余烬篝火",
        RoomType.Shop      => "黑市地摊",
        RoomType.Event     => "暗黑祭坛",
        RoomType.Oracle    => "神谕圣堂",
        RoomType.Descent   => "深渊守关",
        RoomType.Boss      => "熔炉屠宰场",
        _ => "未知墓室"
    };

    public static string GetShortDescription(RoomType type) => type switch
    {
        RoomType.Start     => "踏入万魔殿的第一道试炼门槛",
        RoomType.Combat    => "肃清冥墓魔物，收割金币稳步发育",
        RoomType.BloodTide => "34 秒血月限时割草，高密掠金狂潮",
        RoomType.Elite     => "高危猩红精英小队 · 胜利必掉 3 选 1 质变遗物与血心",
        RoomType.Treasure  => "中期喘息圣棺 · 免费 3 选 1 核心质变遗物",
        RoomType.Campfire  => "余烬围炉 · 回复 3 点生命或铸魂解锁武器质变",
        RoomType.Shop      => "暗影黑市 · 消耗金币购入遗物、血瓶与弹药",
        RoomType.Event     => "《神曲》碎片奇遇 · 未知的抉择与代价",
        RoomType.Oracle    => "稀世神谕圣堂 · 巨额神谕恩赐（双遗物 / 双铸魂 / 终极血契）",
        RoomType.Boss      => "Act I 关底首领 · 熔炉屠夫镇守于此",
        _ => "前路未明之地"
    };

    public static Color GetThemeColor(RoomType type) => type switch
    {
        RoomType.Treasure  => new Color("#ffd166"), // 鎏金宝箱
        RoomType.Campfire  => new Color("#ff8a36"), // 暖橙篝火
        RoomType.Shop      => new Color("#68c2ff"), // 幽蓝提灯黑市
        RoomType.Event     => new Color("#c084fc"), // 诡异紫雾奇遇
        RoomType.Oracle    => new Color("#ffe08a"), // 圣金神谕恩赐
        RoomType.BloodTide => new Color("#ff5c8a"), // 血月潮汐
        RoomType.Elite     => new Color("#ff3b5c"), // 精英猩红
        RoomType.Descent   => new Color("#ff922b"), // 深渊下潜守关
        RoomType.Boss      => new Color("#ff2a44"), // 关底 Boss 炽红
        RoomType.Start     => new Color("#d8cce8"),
        _ => new Color("#b8a8cf")
    };

    public static string GetMapGlyph(RoomType type) => type switch
    {
        RoomType.Treasure  => "★",
        RoomType.Oracle    => "✦",
        RoomType.Campfire  => "炎",
        RoomType.Shop      => "商",
        RoomType.Event     => "?",
        RoomType.BloodTide => "潮",
        RoomType.Elite     => "精",
        RoomType.Descent   => "门",
        RoomType.Boss      => "王",
        RoomType.Start     => "起",
        _ => ""
    };
}

/// <summary>
/// 楼层蓝图配置（支持 Act I 1-1 -> 1-2 -> 1-3 -> 1-4 -> 1-5 五小层深潜递进）。
/// </summary>
public sealed class FloorBlueprint
{
    public const int Act1TotalFloors = 5;

    public int ActNumber { get; init; } = 1;
    public int SubFloor { get; init; } = 1;
    public string Title { get; init; } = "1-1 · 血月墓缘";
    public int TargetRooms { get; init; } = 6;
    public bool HasBoss { get; init; }
    public bool IncludeTreasure { get; init; } = true;
    public bool IncludeShop { get; init; } = true;
    public bool IncludeCampfire { get; init; }
    public bool IncludeBloodTide { get; init; }
    public bool IncludeElite { get; init; }
    public bool IncludeEvent { get; init; }
    public float EnemyHpScale { get; init; } = 1.0f;

    public static FloorBlueprint CreateAct1Floor(int subFloor) => subFloor switch
    {
        1 => new FloorBlueprint
        {
            ActNumber = 1, SubFloor = 1, Title = "1-1 · 血月墓缘",
            TargetRooms = 6, HasBoss = false,
            IncludeTreasure = true, IncludeShop = true, IncludeCampfire = false,
            IncludeBloodTide = false, IncludeElite = false, IncludeEvent = false,
            EnemyHpScale = 0.85f
        },
        2 => new FloorBlueprint
        {
            ActNumber = 1, SubFloor = 2, Title = "1-2 · 焦炭浅墓",
            TargetRooms = 7, HasBoss = false,
            IncludeTreasure = false, IncludeShop = false, IncludeCampfire = true,
            IncludeBloodTide = true, IncludeElite = false, IncludeEvent = true,
            EnemyHpScale = 1.00f
        },
        3 => new FloorBlueprint
        {
            ActNumber = 1, SubFloor = 3, Title = "1-3 · 猩红回廊",
            TargetRooms = 7, HasBoss = false,
            IncludeTreasure = true, IncludeShop = true, IncludeCampfire = false,
            IncludeBloodTide = false, IncludeElite = true, IncludeEvent = false,
            EnemyHpScale = 1.15f
        },
        4 => new FloorBlueprint
        {
            ActNumber = 1, SubFloor = 4, Title = "1-4 · 死寂冥穴",
            TargetRooms = 8, HasBoss = false,
            IncludeTreasure = false, IncludeShop = true, IncludeCampfire = true,
            IncludeBloodTide = true, IncludeElite = true, IncludeEvent = false,
            EnemyHpScale = 1.32f
        },
        _ => new FloorBlueprint
        {
            ActNumber = 1, SubFloor = 5, Title = "1-5 · 熔炉深渊",
            TargetRooms = 7, HasBoss = true,
            IncludeTreasure = true, IncludeShop = false, IncludeCampfire = true,
            IncludeBloodTide = false, IncludeElite = true, IncludeEvent = false,
            EnemyHpScale = 1.50f
        }
    };

    public static FloorBlueprint CreateAct1SingleFloor() => CreateAct1Floor(1);
}

/// <summary>
/// 整层地牢的连通图状态与本局 RunState 汇总。
/// </summary>
public sealed class DungeonFloorData
{
    public int ActNumber { get; init; } = 1;
    public int SubFloor { get; init; } = 1;
    public string ActTitle { get; init; } = "Act I · 血月地狱";
    public float FloorEnemyHpScale { get; set; } = 1.0f;
    public int Seed { get; init; }
    public Vector2I StartPos { get; init; } = new(2, 2);
    public Vector2I BossPos { get; set; }
    public Dictionary<Vector2I, RoomNodeData> Rooms { get; } = new();

    public int RunCoins { get; set; }
    public int ClearedCombatRooms { get; set; }
    public int TotalKills { get; set; }

    public RoomNodeData GetRoom(Vector2I pos) =>
        Rooms.TryGetValue(pos, out var room) ? room : null;

    public int CountClearedRooms()
    {
        int c = 0;
        foreach (var r in Rooms.Values)
            if (r.Cleared) c++;
        return c;
    }
}
