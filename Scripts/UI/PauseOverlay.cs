using System;
using EmberDown.Autoloads;
using EmberDown.Combat;
using EmberDown.Dungeon;
using Godot;

namespace EmberDown.UI;

/// <summary>
/// 战斗内 Esc 极简暗黑哥特暂停菜单：
/// - ProcessMode = Always，暂停战斗树后依然流畅操作
/// - 支持主音量滑块实时调节并自动持久化至存档
/// - 一键继续 / 重开本层 / 返回选人
/// </summary>
public partial class PauseOverlay : CanvasLayer
{
    private Control _backdrop;
    private HSlider _volSlider;
    private Label _volPercentLabel;
    private StageController _stage;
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

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_stageEnded) return;
        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
        {
            SetPaused(!_isPaused);
            AudioManager.Instance?.PlaySfx("ui_click", 0.04f, -8f);
            GetViewport().SetInputAsHandled();
        }
    }

    private void SetPaused(bool paused)
    {
        _isPaused = paused;
        if (_backdrop != null)
            _backdrop.Visible = paused;
        if (GetTree() != null)
            GetTree().Paused = paused;
    }

    private void BuildUi()
    {
        _backdrop = new ColorRect
        {
            Color = new Color(0.03f, 0.02f, 0.06f, 0.72f),
            Visible = false
        };
        _backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_backdrop);

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _backdrop.AddChild(center);

        var card = new PanelContainer { CustomMinimumSize = new Vector2(226, 178) };
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.07f, 0.05f, 0.11f, 0.94f),
            BorderColor = new Color("#5c4a75"),
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
            ContentMarginLeft = 16,
            ContentMarginRight = 16,
            ContentMarginTop = 12,
            ContentMarginBottom = 12
        };
        card.AddThemeStyleboxOverride("panel", style);
        center.AddChild(card);

        var col = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        col.AddThemeConstantOverride("separation", 8);
        card.AddChild(col);

        var title = new Label
        {
            Text = "暂  停",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        GothicUiTheme.StyleLabel(title, 18, GothicUiTheme.TextGold, 3);
        col.AddChild(title);

        // 音量调节行
        var volRow = new HBoxContainer();
        volRow.AddThemeConstantOverride("separation", 6);
        col.AddChild(volRow);

        var volTitle = new Label { Text = "音量", CustomMinimumSize = new Vector2(26, 0) };
        GothicUiTheme.StyleLabel(volTitle, 10, GothicUiTheme.TextPrimary, 2);
        volRow.AddChild(volTitle);

        float curVol = AudioManager.Instance?.MasterVolume ?? 0.85f;
        _volSlider = new HSlider
        {
            MinValue = 0.0,
            MaxValue = 100.0,
            Step = 5.0,
            Value = Math.Round(curVol * 100.0),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            FocusMode = Control.FocusModeEnum.None
        };
        _volSlider.ValueChanged += OnVolumeChanged;
        _volSlider.DragEnded += _ => AudioManager.Instance?.PlaySfx("ui_click", 0.03f, -6f);
        volRow.AddChild(_volSlider);

        _volPercentLabel = new Label
        {
            Text = $"{Mathf.RoundToInt(curVol * 100f)}%",
            CustomMinimumSize = new Vector2(30, 0),
            HorizontalAlignment = HorizontalAlignment.Right
        };
        GothicUiTheme.StyleLabel(_volPercentLabel, 9, GothicUiTheme.TextGold, 2);
        volRow.AddChild(_volPercentLabel);

        // 三个极简按钮
        var resumeBtn = GothicUiTheme.CreateGothicButton("继续征途", 10, accentEmber: true);
        resumeBtn.CustomMinimumSize = new Vector2(0, 26);
        resumeBtn.Pressed += () => SetPaused(false);
        col.AddChild(resumeBtn);

        var retryBtn = GothicUiTheme.CreateGothicButton("重开本层", 10);
        retryBtn.CustomMinimumSize = new Vector2(0, 25);
        retryBtn.Pressed += () =>
        {
            SetPaused(false);
            if (_isDungeonMode)
                GameManager.Instance?.RestartDungeonRun();
            else
                GameManager.Instance?.StartStage(_stageNumber);
        };
        col.AddChild(retryBtn);

        var selectBtn = GothicUiTheme.CreateGothicButton("返回选人", 10);
        selectBtn.CustomMinimumSize = new Vector2(0, 25);
        selectBtn.Pressed += () =>
        {
            SetPaused(false);
            GameManager.Instance?.ReturnToHub();
        };
        col.AddChild(selectBtn);
    }

    private void OnVolumeChanged(double val)
    {
        float linear = (float)(val / 100.0);
        _volPercentLabel.Text = $"{Mathf.RoundToInt(linear * 100f)}%";
        AudioManager.Instance?.SetMasterVolume(linear, persist: true);
    }
}
