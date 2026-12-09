using System;
using EmberDown.UI;
using Godot;

namespace EmberDown.Dungeon;

/// <summary>
/// 2.5D 庭院四向实体哥特门（北拱门 / 东西侧门 / 南石阶入口）：
/// - 战斗中绝不弹出丑陋铁栏杆封路，仅让门洞被静谧暗雾轻掩；
/// - 清房后门楣符文按目标房型色彩点亮（金宝箱 / 暖橙篝火 / 幽蓝黑市 / 紫雾奇遇 / 血红 Boss），
///   走入发光门洞即可无缝推门切房！
/// </summary>
public partial class RoomDoor : Node2D
{
    public DoorDirection Direction { get; private set; }
    public RoomNodeData TargetRoom { get; private set; }
    public bool IsUnlocked { get; private set; }

    private ColorRect _portalGlow;
    private ColorRect _sealedMist;
    private Label _tagLabel;
    private Color _themeColor;
    private float _pulseTime;
    private Vector2 _triggerHalfSize;

    public void Initialize(DoorDirection direction, RoomNodeData targetRoom, Vector2 position)
    {
        Direction = direction;
        TargetRoom = targetRoom;
        Position = position;
        _themeColor = RoomNodeData.GetThemeColor(targetRoom.Type);

        BuildVisual();
        SetUnlocked(false);
    }

    private void BuildVisual()
    {
        bool isHorizontal = Direction is DoorDirection.North or DoorDirection.South;
        Color stoneDark = new("#181326");
        Color stoneEdge = new("#3c3154");
        Color trimCol = new(_themeColor.R, _themeColor.G, _themeColor.B, 0.85f);

        if (Direction == DoorDirection.North)
        {
            ZIndex = -13;
            _triggerHalfSize = new Vector2(28f, 16f);

            // 北墙高大哥特石拱门框
            AddChild(new ColorRect { Position = new Vector2(-30, -40), Size = new Vector2(60, 44), Color = stoneDark });
            AddChild(new ColorRect { Position = new Vector2(-32, -42), Size = new Vector2(64, 4), Color = stoneEdge });
            AddChild(new ColorRect { Position = new Vector2(-32, -38), Size = new Vector2(5, 42), Color = stoneEdge });
            AddChild(new ColorRect { Position = new Vector2(27, -38), Size = new Vector2(5, 42), Color = stoneEdge });

            // 门楣房型色彩铭条
            AddChild(new ColorRect { Position = new Vector2(-24, -40), Size = new Vector2(48, 3), Color = trimCol });

            // 门洞深邃通道底色
            AddChild(new ColorRect { Position = new Vector2(-23, -34), Size = new Vector2(46, 38), Color = new Color("#07050d") });

            _portalGlow = new ColorRect { Position = new Vector2(-22, -33), Size = new Vector2(44, 37), Color = new Color(_themeColor, 0.34f) };
            AddChild(_portalGlow);

            _sealedMist = new ColorRect { Position = new Vector2(-23, -34), Size = new Vector2(46, 38), Color = new Color("#120c20", 0.78f) };
            AddChild(_sealedMist);

            _tagLabel = MakeDoorTag(new Vector2(-46, -58), 92);
            AddChild(_tagLabel);
        }
        else if (Direction == DoorDirection.South)
        {
            ZIndex = 46;
            _triggerHalfSize = new Vector2(30f, 14f);

            // 南沿残破石阶入口（贴地不挡战斗视野！）
            AddChild(new ColorRect { Position = new Vector2(-30, -6), Size = new Vector2(60, 14), Color = stoneDark });
            AddChild(new ColorRect { Position = new Vector2(-28, -5), Size = new Vector2(56, 3), Color = stoneEdge });
            AddChild(new ColorRect { Position = new Vector2(-24, 0), Size = new Vector2(48, 3), Color = new Color("#29213b") });
            // 两侧低矮引导石柱
            AddChild(new ColorRect { Position = new Vector2(-33, -10), Size = new Vector2(6, 16), Color = stoneEdge });
            AddChild(new ColorRect { Position = new Vector2(27, -10), Size = new Vector2(6, 16), Color = stoneEdge });
            AddChild(new ColorRect { Position = new Vector2(-32, -11), Size = new Vector2(4, 3), Color = trimCol });
            AddChild(new ColorRect { Position = new Vector2(28, -11), Size = new Vector2(4, 3), Color = trimCol });

            _portalGlow = new ColorRect { Position = new Vector2(-22, -6), Size = new Vector2(44, 12), Color = new Color(_themeColor, 0.32f) };
            AddChild(_portalGlow);

            _sealedMist = new ColorRect { Position = new Vector2(-24, -6), Size = new Vector2(48, 12), Color = new Color("#0c0918", 0.72f) };
            AddChild(_sealedMist);

            _tagLabel = MakeDoorTag(new Vector2(-46, -24), 92);
            AddChild(_tagLabel);
        }
        else
        {
            // 东 / 西 庭院自然侧门拱口
            bool isLeft = Direction == DoorDirection.West;
            ZIndex = -11;
            _triggerHalfSize = new Vector2(18f, 34f);

            float sx = isLeft ? -10f : -12f;
            AddChild(new ColorRect { Position = new Vector2(sx, -34), Size = new Vector2(22, 68), Color = new Color("#07050d", 0.94f) });
            AddChild(new ColorRect { Position = new Vector2(sx - 2, -38), Size = new Vector2(26, 5), Color = stoneEdge });
            AddChild(new ColorRect { Position = new Vector2(sx - 2, 33), Size = new Vector2(26, 5), Color = stoneEdge });
            AddChild(new ColorRect { Position = new Vector2(isLeft ? 8 : -11, -34), Size = new Vector2(3, 68), Color = trimCol });

            _portalGlow = new ColorRect { Position = new Vector2(sx + 1, -32), Size = new Vector2(20, 64), Color = new Color(_themeColor, 0.30f) };
            AddChild(_portalGlow);

            _sealedMist = new ColorRect { Position = new Vector2(sx, -34), Size = new Vector2(22, 68), Color = new Color("#120c20", 0.80f) };
            AddChild(_sealedMist);

            _tagLabel = MakeDoorTag(new Vector2(isLeft ? 10 : -88, -10), 78);
            _tagLabel.HorizontalAlignment = isLeft ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            AddChild(_tagLabel);
        }

        string glyph = RoomNodeData.GetMapGlyph(TargetRoom.Type);
        string tagPrefix = string.IsNullOrEmpty(glyph) ? "" : $"{glyph} ";
        string clearedSuffix = TargetRoom.Cleared && TargetRoom.IsHostileRoom ? " ✓" : "";
        _tagLabel.Text = $"{tagPrefix}{TargetRoom.DisplayName}{clearedSuffix}";
    }

    private Label MakeDoorTag(Vector2 pos, float width)
    {
        var lbl = new Label
        {
            Position = pos,
            Size = new Vector2(width, 16),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleLabel(lbl, 9, _themeColor, 2);
        return lbl;
    }

    public void SetUnlocked(bool unlocked)
    {
        IsUnlocked = unlocked;
        if (_portalGlow != null) _portalGlow.Visible = unlocked;
        if (_sealedMist != null) _sealedMist.Visible = !unlocked;
        if (_tagLabel != null) _tagLabel.Visible = unlocked;
    }

    public bool IsPlayerInsideTrigger(Vector2 playerPos)
    {
        if (!IsUnlocked) return false;
        Vector2 d = playerPos - GlobalPosition;
        return MathF.Abs(d.X) <= _triggerHalfSize.X && MathF.Abs(d.Y) <= _triggerHalfSize.Y;
    }

    public override void _Process(double delta)
    {
        if (!IsUnlocked || _portalGlow == null)
            return;

        _pulseTime += (float)delta;
        float a = 0.24f + 0.14f * MathF.Sin(_pulseTime * 3.4f);
        _portalGlow.Color = new Color(_themeColor.R, _themeColor.G, _themeColor.B, a);
    }
}
