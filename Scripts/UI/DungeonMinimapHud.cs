using System;
using System.Collections.Generic;
using EmberDown.Autoloads;
using EmberDown.Dungeon;
using Godot;

namespace EmberDown.UI;

/// <summary>
/// 极简《以撒的结合》风格小地图 HUD：
/// - 默认紧凑缩于右上角（零视觉干扰），实时显示当前房、已清房、相邻已探明房型微标；
/// - 按 Tab 键平滑展开全图面板，点击任意已清空房间即可 1 秒余烬瞬移（彻底根治回溯跑图枯燥感！）。
/// </summary>
public partial class DungeonMinimapHud : CanvasLayer
{
    public event Action<Vector2I> RequestFastTravel;

    private DungeonFloorData _floor;
    private Vector2I _currentPos;
    private bool _combatLocked;
    private bool _expanded;

    private PanelContainer _miniPanel;
    private Control _miniCanvas;
    private Label _miniHint;

    private Control _expandOverlay;
    private Control _expandCanvas;
    private Label _expandTitle;
    private Label _expandStatus;

    private float _pulse;

    public override void _Ready()
    {
        Layer = 25;
        BuildMiniWidget();
        BuildExpandedOverlay();
    }

    public void Bind(DungeonFloorData floor, Vector2I startPos)
    {
        _floor = floor;
        _currentPos = startPos;
        if (_miniHint != null && _floor != null)
            _miniHint.Text = $"{_floor.ActNumber}-{_floor.SubFloor} · Tab地图";
        if (_expandTitle != null && _floor != null)
            _expandTitle.Text = $"{_floor.ActTitle}  ({_floor.SubFloor}/{FloorBlueprint.Act1TotalFloors})";
        RefreshVisuals();
    }

    public void UpdateState(Vector2I currentPos, bool combatLocked)
    {
        _currentPos = currentPos;
        _combatLocked = combatLocked;
        if (combatLocked && _expanded)
            SetExpanded(false);
        RefreshVisuals();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_floor == null) return;
        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.Tab)
            {
                SetExpanded(!_expanded);
                AudioManager.Instance?.PlaySfx("ui_hover", 0.05f, -10f);
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode == Key.Escape && _expanded)
            {
                SetExpanded(false);
                GetViewport().SetInputAsHandled();
            }
        }
    }

    private void SetExpanded(bool expanded)
    {
        _expanded = expanded;
        if (_expandOverlay != null)
            _expandOverlay.Visible = expanded;
        RefreshVisuals();
    }

    private void BuildMiniWidget()
    {
        _miniPanel = new PanelContainer
        {
            Position = new Vector2(544, 34),
            Size = new Vector2(88, 92)
        };
        _miniPanel.AddThemeStyleboxOverride(
            "panel",
            GothicUiTheme.PanelObsidianFrame(new Color("#70604c", 0.65f), padX: 4, padY: 4, bgAlpha: 0.76f));
        AddChild(_miniPanel);

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 2);
        _miniPanel.AddChild(col);

        _miniCanvas = new Control
        {
            CustomMinimumSize = new Vector2(78, 70),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        _miniCanvas.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                SetExpanded(!_expanded);
        };
        col.AddChild(_miniCanvas);

        _miniHint = new Label
        {
            Text = "Tab 地图",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        GothicUiTheme.StyleCinemaLabel(_miniHint, 8, new Color("#b8b0c2", 0.86f), glyphSpacing: 1);
        col.AddChild(_miniHint);
    }

    private void BuildExpandedOverlay()
    {
        _expandOverlay = new ColorRect
        {
            Color = new Color(0.02f, 0.024f, 0.052f, 0.78f),
            Visible = false
        };
        _expandOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_expandOverlay);

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _expandOverlay.AddChild(center);

        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(332, 276),
            TextureFilter = CanvasItem.TextureFilterEnum.Linear
        };
        card.AddThemeStyleboxOverride("panel", GothicUiTheme.PanelModalVeil(18, 14));
        center.AddChild(card);

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 6);
        card.AddChild(col);

        var header = new HBoxContainer();
        col.AddChild(header);

        _expandTitle = new Label { Text = "1-1 · 血月墓缘  (1/5)", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        GothicUiTheme.StyleCinemaLabel(_expandTitle, 12, new Color("#f6d294"), glyphSpacing: 2);
        header.AddChild(_expandTitle);

        var closeBtn = GothicUiTheme.CreateGothicButton("关闭", 9, accentEmber: false, glyphSpacing: 2);
        closeBtn.CustomMinimumSize = new Vector2(46, 21);
        closeBtn.Pressed += () => SetExpanded(false);
        header.AddChild(closeBtn);

        col.AddChild(GothicUiTheme.CreateCenterDivider(260f, 8f));

        _expandCanvas = new Control { CustomMinimumSize = new Vector2(286, 196) };
        col.AddChild(_expandCanvas);

        _expandStatus = new Label
        {
            Text = "点击任意已清空房间可 1 秒余烬传送  ·  按 Tab 关闭",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        GothicUiTheme.StyleCinemaLabel(_expandStatus, 9, new Color("#aca4b6"), glyphSpacing: 0);
        col.AddChild(_expandStatus);
    }

    private void RefreshVisuals()
    {
        if (_floor == null) return;
        RebuildGrid(_miniCanvas, cellW: 13f, cellH: 11f, gap: 3f, interactive: false);
        if (_expanded)
        {
            RebuildGrid(_expandCanvas, cellW: 48f, cellH: 32f, gap: 8f, interactive: true);
            _expandStatus.Text = _combatLocked
                ? "战斗进行中，清剿当前房间后方可使用余烬传送"
                : "点击任意已清空房间可 1 秒余烬传送  ·  按 Tab 关闭";
        }
    }

    private void RebuildGrid(Control container, float cellW, float cellH, float gap, bool interactive)
    {
        foreach (Node child in container.GetChildren())
            child.QueueFree();

        float totalW = 5 * cellW + 4 * gap;
        float totalH = 5 * cellH + 4 * gap;
        float ox = (container.CustomMinimumSize.X - totalW) * 0.5f;
        float oy = (container.CustomMinimumSize.Y - totalH) * 0.5f;

        // 先画连通走廊小细线
        foreach (var room in _floor.Rooms.Values)
        {
            if (!room.Discovered) continue;
            float cx = ox + room.GridPos.X * (cellW + gap) + cellW * 0.5f;
            float cy = oy + room.GridPos.Y * (cellH + gap) + cellH * 0.5f;

            if ((room.Doors & DoorDirection.East) != 0)
            {
                var east = _floor.GetRoom(room.GridPos + Vector2I.Right);
                if (east != null && east.Discovered)
                {
                    container.AddChild(new ColorRect
                    {
                        Position = new Vector2(cx + cellW * 0.5f - 1f, cy - 1.5f),
                        Size = new Vector2(gap + 2f, 3f),
                        Color = new Color("#5d4f7a", 0.85f),
                        MouseFilter = Control.MouseFilterEnum.Ignore
                    });
                }
            }
            if ((room.Doors & DoorDirection.South) != 0)
            {
                var south = _floor.GetRoom(room.GridPos + Vector2I.Down);
                if (south != null && south.Discovered)
                {
                    container.AddChild(new ColorRect
                    {
                        Position = new Vector2(cx - 1.5f, cy + cellH * 0.5f - 1f),
                        Size = new Vector2(3f, gap + 2f),
                        Color = new Color("#5d4f7a", 0.85f),
                        MouseFilter = Control.MouseFilterEnum.Ignore
                    });
                }
            }
        }

        // 再画房间方块
        foreach (var room in _floor.Rooms.Values)
        {
            if (!room.Discovered) continue;
            float rx = ox + room.GridPos.X * (cellW + gap);
            float ry = oy + room.GridPos.Y * (cellH + gap);

            bool isCurrent = room.GridPos == _currentPos;
            Color theme = RoomNodeData.GetThemeColor(room.Type);
            Color bg = isCurrent
                ? new Color("#ff7e29", 0.92f)
                : (room.Cleared
                    ? new Color(theme.R * 0.34f, theme.G * 0.34f, theme.B * 0.38f, 0.92f)
                    : new Color(0.11f, 0.09f, 0.16f, 0.88f));
            Color border = isCurrent
                ? Colors.White
                : (room.Type != RoomType.Combat && room.Type != RoomType.Start
                    ? new Color(theme, 0.90f)
                    : new Color("#6f628a", 0.75f));

            if (interactive)
            {
                bool canTeleport = !_combatLocked && !isCurrent && room.Cleared;
                var btn = new Button
                {
                    Position = new Vector2(rx, ry),
                    Size = new Vector2(cellW, cellH),
                    FocusMode = Control.FocusModeEnum.None,
                    MouseDefaultCursorShape = canTeleport ? Control.CursorShape.PointingHand : Control.CursorShape.Arrow,
                    TextureFilter = CanvasItem.TextureFilterEnum.Linear
                };
                var sb = new StyleBoxFlat
                {
                    BgColor = bg,
                    BorderColor = border,
                    BorderWidthLeft = isCurrent ? 2 : 1,
                    BorderWidthRight = isCurrent ? 2 : 1,
                    BorderWidthTop = isCurrent ? 2 : 1,
                    BorderWidthBottom = isCurrent ? 2 : 1,
                    CornerRadiusTopLeft = 0,
                    CornerRadiusTopRight = 0,
                    CornerRadiusBottomLeft = 0,
                    CornerRadiusBottomRight = 0
                };
                var hoverSb = (StyleBoxFlat)sb.Duplicate();
                if (canTeleport)
                    hoverSb.BorderColor = new Color("#f6d294");
                btn.AddThemeStyleboxOverride("normal", sb);
                btn.AddThemeStyleboxOverride("hover", hoverSb);
                btn.AddThemeStyleboxOverride("pressed", hoverSb);

                string shortName = room.Type == RoomType.Combat ? (room.Cleared ? "已清" : "战斗") : room.DisplayName[..Math.Min(2, room.DisplayName.Length)];
                btn.Text = isCurrent ? "当前" : shortName;
                var serif = GothicUiTheme.GetSerifMenuFont(extraGlyphSpacing: 1);
                if (serif != null) btn.AddThemeFontOverride("font", serif);
                btn.AddThemeFontSizeOverride("font_size", 9);
                btn.AddThemeColorOverride("font_color", isCurrent ? Colors.White : (room.Cleared ? theme : GothicUiTheme.TextMuted));
                btn.AddThemeConstantOverride("outline_size", 0);

                Vector2I target = room.GridPos;
                btn.Pressed += () =>
                {
                    if (canTeleport)
                    {
                        SetExpanded(false);
                        RequestFastTravel?.Invoke(target);
                    }
                };
                container.AddChild(btn);
            }
            else
            {
                var panel = new Panel
                {
                    Position = new Vector2(rx, ry),
                    Size = new Vector2(cellW, cellH),
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                var sb = new StyleBoxFlat
                {
                    BgColor = bg,
                    BorderColor = border,
                    BorderWidthLeft = 1,
                    BorderWidthRight = 1,
                    BorderWidthTop = 1,
                    BorderWidthBottom = 1,
                    CornerRadiusTopLeft = 0,
                    CornerRadiusTopRight = 0,
                    CornerRadiusBottomLeft = 0,
                    CornerRadiusBottomRight = 0
                };
                panel.AddThemeStyleboxOverride("panel", sb);
                container.AddChild(panel);

                string glyph = RoomNodeData.GetMapGlyph(room.Type);
                if (!string.IsNullOrEmpty(glyph) && !isCurrent)
                {
                    var dot = new ColorRect
                    {
                        Position = new Vector2(rx + cellW * 0.5f - 2f, ry + cellH * 0.5f - 2f),
                        Size = new Vector2(4f, 4f),
                        Color = theme,
                        MouseFilter = Control.MouseFilterEnum.Ignore
                    };
                    container.AddChild(dot);
                }
            }
        }
    }

    public override void _Process(double delta)
    {
        _pulse += (float)delta;
    }
}
