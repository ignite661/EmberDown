using System.Collections.Generic;
using Godot;

namespace EmberDown.Data;

public sealed class DungeonEventOptionDef
{
    public string Label { get; init; }
    public string CostHint { get; init; }
    public Color AccentColor { get; init; }
}

public sealed class DungeonEventDef
{
    public string Id { get; init; }
    public string Title { get; init; }
    public string Subtitle { get; init; }
    public string Glyph { get; init; }
    public Color BannerColor { get; init; }
    public string Narrative { get; init; }
    public List<DungeonEventOptionDef> Options { get; init; } = new();
}

/// <summary>
/// Act I · 血月地狱 5 个碎片化《神曲》暗黑奇遇事件（当前以占位符徽记呈现，后续可无缝挂载 flat-color-v3 插画）。
/// </summary>
public static class DungeonEventCatalog
{
    public static readonly List<DungeonEventDef> Act1Events = new()
    {
        new DungeonEventDef
        {
            Id = "blood_confessional",
            Title = "血月忏悔室",
            Subtitle = "残破的木格后传来极轻的呼吸声",
            Glyph = "忏",
            BannerColor = new Color("#c084fc"),
            Narrative = "“向下方坠落之人，皆须留下一点温热。”\n石格子缝隙里渗出暗红微光，似有旧物沉睡在祷告垫下。",
            Options = new List<DungeonEventOptionDef>
            {
                new() { Label = "割掌滴血", CostHint = "-1 HP → 获得 1 件随机遗物（可能含诅咒）", AccentColor = new Color("#ff4d6d") },
                new() { Label = "投币祈祷", CostHint = "-8 G → 回复 2 HP 并补满弹药", AccentColor = new Color("#ffd166") },
                new() { Label = "缄默离开", CostHint = "无事发生，转身离去", AccentColor = new Color("#9b91b0") }
            }
        },
        new DungeonEventDef
        {
            Id = "nameless_pilgrim",
            Title = "无名巡礼者的遗骸",
            Subtitle = "他死在距离石门仅三步的地方",
            Glyph = "骸",
            BannerColor = new Color("#f4a261"),
            Narrative = "披风早已烧作冷灰，唯独怀里死死护着一只刻有圣痕的铁匣。\n指骨缝间还卡着几枚滚烫的金币。",
            Options = new List<DungeonEventOptionDef>
            {
                new() { Label = "撬开铁匣", CostHint = "最大生命 -1 → 立刻开启 3 选 1 遗物", AccentColor = new Color("#ff7e29") },
                new() { Label = "翻找行囊", CostHint = "+10 G 与弹药补满（50% 遭余烬反噬 -1 HP）", AccentColor = new Color("#ffd166") },
                new() { Label = "低头默哀", CostHint = "心境平复，回复 1 HP", AccentColor = new Color("#7ee787") }
            }
        },
        new DungeonEventDef
        {
            Id = "scale_of_greed",
            Title = "贪婪之秤",
            Subtitle = "黑铁天平在无风的墓室里自行晃动",
            Glyph = "秤",
            BannerColor = new Color("#f9c74f"),
            Narrative = "左盘堆着锈蚀的银币，右盘盛着尚未凝固的暗血。\n秤杆刻着一行细字：轻者上浮，重者坠渊。",
            Options = new List<DungeonEventOptionDef>
            {
                new() { Label = "掷金豪赌", CostHint = "-8 G → 70% 赢回 22 G / 30% 一无所获", AccentColor = new Color("#ffd166") },
                new() { Label = "以血换金", CostHint = "-1 HP → 立刻获得 14 G", AccentColor = new Color("#ff4d6d") },
                new() { Label = "掀翻离开", CostHint = "不受诱惑，继续前行", AccentColor = new Color("#9b91b0") }
            }
        },
        new DungeonEventDef
        {
            Id = "dying_candelabra",
            Title = "将熄的圣烛台",
            Subtitle = "七枝烛台只余最后一缕苍白冷焰",
            Glyph = "烛",
            BannerColor = new Color("#68c2ff"),
            Narrative = "那火焰不灼人，反而像极了高天之上遗落的月光。\n将武器凑近时，枪身发出低沉愉悦的共鸣。",
            Options = new List<DungeonEventOptionDef>
            {
                new() { Label = "冷焰淬武", CostHint = "免费将当前手持主/副武器强化 +1 级！", AccentColor = new Color("#68c2ff") },
                new() { Label = "吞下圣火", CostHint = "-10 G → 最大生命 +1 并恢复至满血", AccentColor = new Color("#7ee787") },
                new() { Label = "留予后来者", CostHint = "离开（额外拾得 4 G）", AccentColor = new Color("#c8bddc") }
            }
        },
        new DungeonEventDef
        {
            Id = "inverted_mirror",
            Title = "倒悬的炼狱镜",
            Subtitle = "镜中的你没有面甲，正在缓慢微笑",
            Glyph = "镜",
            BannerColor = new Color("#ff5c8a"),
            Narrative = "银水般的镜面映不出墓室，只映出一座纯白刺眼的云端圣堂。\n伸手触碰，冰冷的契约气息扑面而来。",
            Options = new List<DungeonEventOptionDef>
            {
                new() { Label = "接受镜中契约", CostHint = "获得 1 件高危【诅咒遗物】并附赠 +8 G", AccentColor = new Color("#ff2244") },
                new() { Label = "击碎镜面", CostHint = "-1 HP → 从碎银中夺取 1 件普通/稀有遗物", AccentColor = new Color("#c084fc") },
                new() { Label = "避开视线", CostHint = "不沾因果，直接离开", AccentColor = new Color("#9b91b0") }
            }
        }
    };

    public static DungeonEventDef GetById(string id)
    {
        foreach (var e in Act1Events)
            if (e.Id == id) return e;
        return Act1Events[0];
    }

    public static DungeonEventDef PickBySeed(int seed)
    {
        int idx = System.Math.Abs(seed) % Act1Events.Count;
        return Act1Events[idx];
    }
}
