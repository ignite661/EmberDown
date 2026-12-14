using System;
using EmberDown.Autoloads;
using EmberDown.Combat;
using EmberDown.Dungeon;
using EmberDown.Utils;
using Godot;

namespace EmberDown.UI;

/// <summary>
/// EmberDown 零 AI 味 · 古典墨染暂停界面（与主菜单设置抽屉完全同源）：
/// - ProcessMode = Always，暂停战斗树后依然流畅拖拽自定义锻铁音量轨与切换窗口/全屏
/// - 无圆角墨染羽化底幕 + 古铜雕花分割线 + 定制锻铁菱形音量滑块 + 精雕曜石铭牌按钮
/// </summary>
public partial class PauseOverlay : CanvasLayer
{
    private Control _backdrop;
    private Control _panelRoot;
    private Label _volPercentLabel;
    private Control _sliderHitArea;
    private ColorRect _sliderFill;
    private TextureRect _sliderKnob;
    private bool _draggingVolume;

    private Button _windowModeBtn;
    private Button _fullscreenModeBtn;
    private TextureRect _modeUnderline;

    private StageController _stage;
    private DungeonSessionController _dungeon;
    private int _stageNumber;
    private bool _isDungeonMode;
    private bool _isPaused;
    private bool _stageEnded;

    public override void _Ready()
    {
        Layer = 50;
        ProcessMode = ProcessModeEnum.Always;
        BuildUi();
    }

    public void Bind(StageController stage)
    {
        _stage = stage;
        _stageNumber = stage.Stage.StageNumber;
        stage.StageEnded += (_, _, _) =>
        {
            _stageEnded = true;
            SetPaused(false);
        };
    }

    public void BindDungeon(DungeonSessionController dungeon)
    {
        _dungeon = dungeon;
        _isDungeonMode = true;
        _stageNumber = 1;
        dungeon.RunEnded += (_, _, _) =>
        {
            _stageEnded = true;
            SetPaused(false);
        };
    }

    public override void _ExitTree()
    {
        if (GetTree() != null && GetTree().Paused)
            GetTree().Paused = false;
    }

    public override void _Input(InputEvent @event)
    {
        if (!_isPaused)
            return;

        if (@event is InputEventMouseMotion mm && _draggingVolume)
        {
            UpdateVolumeFromGlobalX(mm.Position.X);
        }
        else if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && !mb.Pressed && _draggingVolume)
        {
            _draggingVolume = false;
            AudioManager.Instance?.PlaySfx("ui_hover", 0.04f, -9f);
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_stageEnded) return;

        if (@event is InputEventKey fKey && fKey.Keycode == Key.F11 && fKey.Pressed && !fKey.Echo)
        {
            CallDeferred(MethodName.RefreshDisplayModeState);
            return;
        }

        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
        {
            // 若命运星图或功能弹窗正在打开，交由它们优先响应用于收起界面，不弹出暂停菜单
            if (!_isPaused && _dungeon != null && (_dungeon.IsStarMapOpen || _dungeon.IsModalOpen))
                return;

            SetPaused(!_isPaused);
            AudioManager.Instance?.PlaySfx("ui_click", 0.04f, -8f);
            GetViewport().SetInputAsHandled();
        }
    }

    private void SetPaused(bool paused)
    {
        _isPaused = paused;
        if (!paused)
            _draggingVolume = false;

        if (_backdrop != null)
            _backdrop.Visible = paused;

        if (paused)
        {
            SyncVolumeVisual(AudioManager.Instance?.MasterVolume ?? 0.85f);
            RefreshDisplayModeState();
        }

        if (GetTree() != null)
            GetTree().Paused = paused;
    }

    private void BuildUi()
    {
        _backdrop = new ColorRect
        {
            Color = new Color(0.02f, 0.024f, 0.052f, 0.78f),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_backdrop);

        // 居中无圆角古典墨染羽化暂停圣幕 (244x236)
        _panelRoot = new Control
        {
            Position = new Vector2((640f - 244f) * 0.5f, (360f - 236f) * 0.5f),
            Size = new Vector2(244f, 236f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _backdrop.AddChild(_panelRoot);

        var veilTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Title/settings_veil_panel.png");
        if (veilTex != null)
            _panelRoot.AddChild(GothicUiTheme.CreateSizedTextureRect(veilTex, Vector2.Zero, _panelRoot.Size));

        // 标题：暂 停
        var title = new Label
        {
            Text = "暂停",
            Position = new Vector2(22f, 16f),
            Size = new Vector2(200f, 22f),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(title, 15, new Color("#f5d79b"), glyphSpacing: 10);
        _panelRoot.AddChild(title);

        var divTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Gothic/ornament_divider_center.png");
        if (divTex != null)
            _panelRoot.AddChild(GothicUiTheme.CreateSizedTextureRect(divTex, new Vector2(32f, 38f), new Vector2(180f, 9f)));

        // ── 定制锻铁菱形主音量轨（彻底告别原生 HSlider！）──
        var volTitle = new Label
        {
            Text = "主音量",
            Position = new Vector2(24f, 52f),
            Size = new Vector2(76f, 14f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(volTitle, 9, new Color("#d8d0c6", 0.92f), glyphSpacing: 2);
        _panelRoot.AddChild(volTitle);

        float curVol = AudioManager.Instance?.MasterVolume ?? 0.85f;
        _volPercentLabel = new Label
        {
            Text = $"{Mathf.RoundToInt(curVol * 100f)}%",
            Position = new Vector2(168f, 52f),
            Size = new Vector2(52f, 14f),
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(_volPercentLabel, 8, new Color("#ecc686", 0.95f), glyphSpacing: 1, useCinzel: true);
        _panelRoot.AddChild(_volPercentLabel);

        _sliderHitArea = new Control
        {
            Position = new Vector2(24f, 65f),
            Size = new Vector2(196f, 16f),
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        _sliderHitArea.GuiInput += OnSliderGuiInput;
        _panelRoot.AddChild(_sliderHitArea);

        _sliderHitArea.AddChild(new ColorRect
        {
            Position = new Vector2(0f, 7f),
            Size = new Vector2(196f, 2f),
            Color = new Color("#2e344a", 0.88f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        });
        _sliderHitArea.AddChild(new ColorRect
        {
            Position = new Vector2(0f, 5f),
            Size = new Vector2(1f, 6f),
            Color = new Color("#887862", 0.80f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        });
        _sliderHitArea.AddChild(new ColorRect
        {
            Position = new Vector2(195f, 5f),
            Size = new Vector2(1f, 6f),
            Color = new Color("#887862", 0.80f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        });

        _sliderFill = new ColorRect
        {
            Position = new Vector2(0f, 7f),
            Size = new Vector2(196f * curVol, 2f),
            Color = new Color("#e8b262", 0.94f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _sliderHitArea.AddChild(_sliderFill);

        var sigilTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Title/menu_cursor_sigil.png");
        _sliderKnob = GothicUiTheme.CreateSizedTextureRect(
            sigilTex,
            new Vector2(196f * curVol - 6f, 2f),
            new Vector2(12f, 12f),
            TextureRect.StretchModeEnum.KeepAspectCentered);
        _sliderHitArea.AddChild(_sliderKnob);

        // ── 显示模式双选（窗口 / 全屏）──
        var modeTitle = new Label
        {
            Text = "显示模式",
            Position = new Vector2(24f, 89f),
            Size = new Vector2(80f, 14f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(modeTitle, 9, new Color("#d8d0c6", 0.92f), glyphSpacing: 2);
        _panelRoot.AddChild(modeTitle);

        var underlineTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Title/focus_underline_center.png");
        _modeUnderline = GothicUiTheme.CreateSizedTextureRect(underlineTex, new Vector2(146f, 95f), new Vector2(36f, 10f));
        _panelRoot.AddChild(_modeUnderline);

        _windowModeBtn = CreateModeSwitchButton("窗口", new Vector2(148f, 87f), () => ApplyDisplayMode(false));
        _fullscreenModeBtn = CreateModeSwitchButton("全屏", new Vector2(186f, 87f), () => ApplyDisplayMode(true));
        _panelRoot.AddChild(_windowModeBtn);
        _panelRoot.AddChild(_fullscreenModeBtn);

        // ── 三个精雕曜石按钮 ──
        var resumeBtn = GothicUiTheme.CreateGothicButton("继续征途", 10, accentEmber: true, glyphSpacing: 4);
        resumeBtn.Position = new Vector2(36f, 118f);
        resumeBtn.Size = new Vector2(172f, 27f);
        resumeBtn.Pressed += () => SetPaused(false);
        _panelRoot.AddChild(resumeBtn);

        var retryBtn = GothicUiTheme.CreateGothicButton("重开本层", 10, accentEmber: false, glyphSpacing: 4);
        retryBtn.Position = new Vector2(36f, 151f);
        retryBtn.Size = new Vector2(172f, 25f);
        retryBtn.Pressed += () =>
        {
            SetPaused(false);
            if (_isDungeonMode)
                GameManager.Instance?.RestartDungeonRun();
            else
                GameManager.Instance?.StartStage(_stageNumber);
        };
        _panelRoot.AddChild(retryBtn);

        var selectBtn = GothicUiTheme.CreateGothicButton("返回选人", 10, accentEmber: false, glyphSpacing: 4);
        selectBtn.Position = new Vector2(36f, 182f);
        selectBtn.Size = new Vector2(172f, 25f);
        selectBtn.Pressed += () =>
        {
            SetPaused(false);
            GameManager.Instance?.ReturnToHub();
        };
        _panelRoot.AddChild(selectBtn);

        var escHint = new Label
        {
            Text = "ESC  继续",
            Position = new Vector2(24f, 213f),
            Size = new Vector2(196f, 14f),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(escHint, 8, new Color("#a8a4b2", 0.72f), glyphSpacing: 2);
        _panelRoot.AddChild(escHint);

        RefreshDisplayModeState();
    }

    private Button CreateModeSwitchButton(string text, Vector2 pos, Action onPressed)
    {
        var empty = new StyleBoxEmpty();
        var btn = new Button
        {
            Text = text,
            Position = pos,
            Size = new Vector2(34f, 18f),
            Alignment = HorizontalAlignment.Center,
            FocusMode = Control.FocusModeEnum.None,
            Flat = true,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear
        };
        btn.AddThemeStyleboxOverride("normal", empty);
        btn.AddThemeStyleboxOverride("hover", empty);
        btn.AddThemeStyleboxOverride("pressed", empty);
        btn.AddThemeStyleboxOverride("focus", empty);
        var f = GothicUiTheme.GetSerifMenuFont(extraGlyphSpacing: 1);
        if (f != null) btn.AddThemeFontOverride("font", f);
        btn.AddThemeFontSizeOverride("font_size", 9);
        btn.AddThemeConstantOverride("outline_size", 0);
        btn.Pressed += () =>
        {
            AudioManager.Instance?.PlaySfx("ui_click", 0.04f, -8f);
            onPressed();
        };
        return btn;
    }

    private void OnSliderGuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            _draggingVolume = mb.Pressed;
            if (mb.Pressed)
                UpdateVolumeFromGlobalX(mb.GlobalPosition.X);
            else
                AudioManager.Instance?.PlaySfx("ui_hover", 0.04f, -9f);
            GetViewport().SetInputAsHandled();
        }
        else if (@event is InputEventMouseMotion mm && _draggingVolume)
        {
            UpdateVolumeFromGlobalX(mm.GlobalPosition.X);
            GetViewport().SetInputAsHandled();
        }
    }

    private void UpdateVolumeFromGlobalX(float globalX)
    {
        if (_sliderHitArea == null)
            return;
        float localX = globalX - _sliderHitArea.GlobalPosition.X;
        float ratio = Mathf.Clamp(localX / MathF.Max(1f, _sliderHitArea.Size.X), 0f, 1f);
        ratio = Mathf.Round(ratio * 20f) / 20f;
        AudioManager.Instance?.SetMasterVolume(ratio, persist: true);
        SyncVolumeVisual(ratio);
    }

    private void SyncVolumeVisual(float ratio)
    {
        float w = _sliderHitArea != null ? _sliderHitArea.Size.X : 196f;
        if (_sliderFill != null) _sliderFill.Size = new Vector2(w * ratio, 2f);
        if (_sliderKnob != null) _sliderKnob.Position = new Vector2(w * ratio - 6f, 2f);
        if (_volPercentLabel != null) _volPercentLabel.Text = $"{Mathf.RoundToInt(ratio * 100f)}%";
    }

    private void ApplyDisplayMode(bool fullscreen)
    {
        DisplayServer.WindowSetMode(fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
        RefreshDisplayModeState();
    }

    private void RefreshDisplayModeState()
    {
        bool isFull = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
        Color activeCol = new("#f6d08a", 1f);
        Color mutedCol = new("#9490a0", 0.80f);
        if (_windowModeBtn != null)
        {
            _windowModeBtn.AddThemeColorOverride("font_color", isFull ? mutedCol : activeCol);
            _windowModeBtn.AddThemeColorOverride("font_hover_color", activeCol);
        }
        if (_fullscreenModeBtn != null)
        {
            _fullscreenModeBtn.AddThemeColorOverride("font_color", isFull ? activeCol : mutedCol);
            _fullscreenModeBtn.AddThemeColorOverride("font_hover_color", activeCol);
        }
        if (_modeUnderline != null)
        {
            _modeUnderline.Position = new Vector2(isFull ? 185f : 147f, 95f);
        }
    }
}
