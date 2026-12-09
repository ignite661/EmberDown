using System;
using System.Collections.Generic;
using EmberDown.Autoloads;
using EmberDown.Combat;
using EmberDown.Data;
using EmberDown.Dungeon;
using Godot;

namespace EmberDown.UI;

/// <summary>
/// 极简沉浸式 32-bit 战斗 HUD：
/// - 彻底释放底部视野（弹药数与换弹条贴身随角色脚下显示，切枪名浮现于角色头顶！）
/// - 左上角：大幅瘦身的紧凑型血条铭牌 + 战区进度微点
/// - 右上角：紧凑金币囊 + 返回选人按钮
/// - 中上方：战区警报横幅 + 右侧推进 GO 提示 + 结算弹窗
/// </summary>
public partial class CombatHud : CanvasLayer
{
    private TextureRect _avatarIcon;
    private ColorRect _hpTrail;
    private ColorRect _hpFill;
    private Label _hpLabel;
    private Label _stageLabel;
    private HBoxContainer _zoneDotsRow;
    private readonly List<ColorRect> _zoneDots = new();

    private Label _coinLabel;

    private PanelContainer _bannerBox;
    private Label _bannerLabel;
    private Label _hintLabel;
    private PanelContainer _goBox;
    private Label _goLabel;

    private Control _resultOverlay;
    private PanelContainer _resultCard;
    private Label _resultTitle;
    private Label _resultDetail;
    private Button _nextStageBtn;

    private float _hpRatio = 1f;
    private float _trailRatio = 1f;
    private float _avatarHurtTimer;
    private float _bannerTimer;
    private float _hintTimer;
    private float _goPulse;
    private bool _goVisible;
    private int _stageNumber;
    private bool _isDungeonMode;

    private const float HpBarInnerWidth = 104f;
    private const float HpBarInnerHeight = 8f;

    public override void _Ready()
    {
        Layer = 20;
        BuildHud();
        BuildResultModal();
    }

    public void Bind(StageController stage)
    {
        _stageNumber = stage.Stage.StageNumber;
        _stageLabel.Text = stage.Stage.StageName;
        _coinLabel.Text = "0 G";
        BuildZoneDots(stage.Stage.Encounters.Count);

        stage.Player.Health.HealthChanged += OnHealthChanged;
        stage.Player.Health.Damaged += (_, _) => _avatarHurtTimer = 0.28f;
        stage.Player.StatusHint += OnStatusHint;

        stage.CoinsChanged += OnCoinsChanged;
        stage.BannerMessage += ShowBanner;
        stage.GoIndicatorChanged += SetGoIndicator;
        stage.ProgressChanged += OnProgressChanged;
        stage.StageEnded += OnStageEnded;

        OnHealthChanged(stage.Player.Health.CurrentHp, stage.Player.Health.MaxHp);
        _trailRatio = _hpRatio;
    }

    public void BindDungeon(DungeonSessionController dungeon)
    {
        _isDungeonMode = true;
        _stageNumber = 1;
        _stageLabel.Text = dungeon.CurrentRoom?.DisplayName ?? "余烬入口";
        _coinLabel.Text = $"{dungeon.Floor.RunCoins} G";
        BuildZoneDots(Math.Min(10, dungeon.Floor.Rooms.Count));

        dungeon.Player.Health.HealthChanged += OnHealthChanged;
        dungeon.Player.Health.Damaged += (_, _) => _avatarHurtTimer = 0.28f;
        dungeon.Player.StatusHint += OnStatusHint;

        dungeon.CoinsChanged += OnCoinsChanged;
        dungeon.BannerMessage += ShowBanner;
        dungeon.RoomChanged += (roomLabel, cleared, total) =>
        {
            _stageLabel.Text = roomLabel;
            OnProgressChanged(cleared, total);
        };
        dungeon.RunEnded += OnStageEnded;

        OnHealthChanged(dungeon.Player.Health.CurrentHp, dungeon.Player.Health.MaxHp);
        OnProgressChanged(dungeon.Floor.CountClearedRooms(), dungeon.Floor.Rooms.Count);
        _trailRatio = _hpRatio;
    }

    private void BuildHud()
    {
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        // ==================== 左上角：大幅瘦身的极简血条铭牌 ====================
        var topLeft = new PanelContainer
        {
            Position = new Vector2(8, 8),
            Size = new Vector2(150, 34)
        };
        var compactBg = new StyleBoxFlat
        {
            BgColor = new Color(0.06f, 0.05f, 0.10f, 0.72f),
            BorderColor = new Color("#3f3552", 0.85f),
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 3,
            CornerRadiusTopRight = 3,
            CornerRadiusBottomLeft = 3,
            CornerRadiusBottomRight = 3,
            ContentMarginLeft = 5,
            ContentMarginRight = 6,
            ContentMarginTop = 4,
            ContentMarginBottom = 4
        };
        topLeft.AddThemeStyleboxOverride("panel", compactBg);
        root.AddChild(topLeft);

        var tlRow = new HBoxContainer();
        tlRow.AddThemeConstantOverride("separation", 5);
        topLeft.AddChild(tlRow);

        string avatarFile = GameManager.Instance?.SelectedCharacter?.AvatarIcon ?? "icon_hero_avatar.png";
        _avatarIcon = GothicUiTheme.CreatePixelIcon(avatarFile, new Vector2(24, 24));
        tlRow.AddChild(_avatarIcon);

        var tlRight = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        tlRight.AddThemeConstantOverride("separation", 2);
        tlRow.AddChild(tlRight);

        // 紧凑血条槽
        var hpBg = new ColorRect
        {
            CustomMinimumSize = new Vector2(HpBarInnerWidth + 2f, HpBarInnerHeight + 2f),
            Color = new Color("#120d1a")
        };
        tlRight.AddChild(hpBg);

        var hpInner = new Control
        {
            Position = new Vector2(1f, 1f),
            Size = new Vector2(HpBarInnerWidth, HpBarInnerHeight)
        };
        hpBg.AddChild(hpInner);

        _hpTrail = new ColorRect
        {
            Position = Vector2.Zero,
            Size = new Vector2(HpBarInnerWidth, HpBarInnerHeight),
            Color = new Color("#fcce4e")
        };
        hpInner.AddChild(_hpTrail);

        _hpFill = new ColorRect
        {
            Position = Vector2.Zero,
            Size = new Vector2(HpBarInnerWidth, HpBarInnerHeight),
            Color = new Color("#d93240")
        };
        hpInner.AddChild(_hpFill);

        var hpGloss = new ColorRect
        {
            Position = new Vector2(0, 1),
            Size = new Vector2(HpBarInnerWidth, 1),
            Color = new Color(1f, 0.78f, 0.78f, 0.35f)
        };
        _hpFill.AddChild(hpGloss);

        _hpLabel = new Label
        {
            Text = "100/100",
            Position = new Vector2(2, -2),
            Size = new Vector2(HpBarInnerWidth - 4, 12),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        GothicUiTheme.StyleLabel(_hpLabel, 9, Colors.White, 2);
        hpInner.AddChild(_hpLabel);

        // 关卡名 + 进度微点
        var stageRow = new HBoxContainer();
        stageRow.AddThemeConstantOverride("separation", 4);
        tlRight.AddChild(stageRow);

        _stageLabel = new Label { Text = "1-1", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true };
        GothicUiTheme.StyleLabel(_stageLabel, 9, GothicUiTheme.TextMuted, 2);
        stageRow.AddChild(_stageLabel);

        _zoneDotsRow = new HBoxContainer();
        _zoneDotsRow.AddThemeConstantOverride("separation", 2);
        _zoneDotsRow.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        stageRow.AddChild(_zoneDotsRow);

        // ==================== 右上角：紧凑金币与返回 ====================
        var topRight = new HBoxContainer
        {
            Position = new Vector2(492, 8),
            Size = new Vector2(140, 22),
            Alignment = BoxContainer.AlignmentMode.End
        };
        topRight.AddThemeConstantOverride("separation", 5);
        root.AddChild(topRight);

        var coinBox = new PanelContainer();
        coinBox.AddThemeStyleboxOverride("panel", GothicUiTheme.PanelCard(6, 2));
        topRight.AddChild(coinBox);

        var coinInner = new HBoxContainer();
        coinInner.AddThemeConstantOverride("separation", 4);
        coinBox.AddChild(coinInner);
        coinInner.AddChild(GothicUiTheme.CreatePixelIcon("icon_coin.png", new Vector2(11, 11)));
        _coinLabel = new Label { Text = "0 G" };
        GothicUiTheme.StyleLabel(_coinLabel, 10, GothicUiTheme.TextGold, 2);
        coinInner.AddChild(_coinLabel);

        var retreatBtn = GothicUiTheme.CreateGothicButton("返回", 9);
        retreatBtn.CustomMinimumSize = new Vector2(42, 22);
        retreatBtn.Pressed += () => GameManager.Instance.ReturnToHub();
        topRight.AddChild(retreatBtn);

        // ==================== 中上方：哥特战区警报横幅 ====================
        _bannerBox = new PanelContainer
        {
            Position = new Vector2(160, 44),
            Size = new Vector2(320, 26),
            Visible = false
        };
        _bannerBox.AddThemeStyleboxOverride("panel", GothicUiTheme.PanelEmber(10, 4));
        root.AddChild(_bannerBox);

        _bannerLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        GothicUiTheme.StyleLabel(_bannerLabel, 10, GothicUiTheme.TextGold, 3);
        _bannerBox.AddChild(_bannerLabel);

        // 轻量状态提示（仅弹药耗尽等必要提醒）
        _hintLabel = new Label
        {
            Position = new Vector2(160, 330),
            Size = new Vector2(320, 16),
            HorizontalAlignment = HorizontalAlignment.Center,
            Visible = false
        };
        GothicUiTheme.StyleLabel(_hintLabel, 9, new Color("#ffd447"), 2);
        root.AddChild(_hintLabel);

        // ==================== 右侧：推进指示 ====================
        _goBox = new PanelContainer
        {
            Position = new Vector2(552, 148),
            Size = new Vector2(78, 28),
            Visible = false
        };
        _goBox.AddThemeStyleboxOverride("panel", GothicUiTheme.PanelEmber(6, 3));
        root.AddChild(_goBox);

        _goLabel = new Label
        {
            Text = "GO ▸▸",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        GothicUiTheme.StyleLabel(_goLabel, 12, GothicUiTheme.TextGold, 3);
        _goBox.AddChild(_goLabel);
    }

    private void BuildZoneDots(int count)
    {
        foreach (Node c in _zoneDotsRow.GetChildren())
            c.QueueFree();
        _zoneDots.Clear();

        for (int i = 0; i < count; i++)
        {
            var dot = new ColorRect
            {
                CustomMinimumSize = new Vector2(5, 5),
                Color = new Color("#3a334f")
            };
            _zoneDotsRow.AddChild(dot);
            _zoneDots.Add(dot);
        }
    }

    private void BuildResultModal()
    {
        _resultOverlay = new ColorRect
        {
            Color = new Color(0.04f, 0.03f, 0.08f, 0.80f),
            Visible = false
        };
        _resultOverlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_resultOverlay);

        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _resultOverlay.AddChild(center);

        _resultCard = new PanelContainer { CustomMinimumSize = new Vector2(320, 176) };
        _resultCard.AddThemeStyleboxOverride("panel", GothicUiTheme.PanelEmber(16, 14));
        center.AddChild(_resultCard);

        var vbox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        vbox.AddThemeConstantOverride("separation", 10);
        _resultCard.AddChild(vbox);

        _resultTitle = new Label
        {
            Text = "◆ 战区肃清 ◆",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        GothicUiTheme.StyleLabel(_resultTitle, 17, GothicUiTheme.TextGold, 3);
        vbox.AddChild(_resultTitle);

        _resultDetail = new Label
        {
            Text = "",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        GothicUiTheme.StyleLabel(_resultDetail, 10, GothicUiTheme.TextPrimary, 2);
        vbox.AddChild(_resultDetail);

        var btnRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        btnRow.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(btnRow);

        _nextStageBtn = GothicUiTheme.CreateGothicButton("继续深入", 10, accentEmber: true);
        _nextStageBtn.CustomMinimumSize = new Vector2(82, 28);
        _nextStageBtn.Pressed += () => GameManager.Instance.StartStage(_stageNumber + 1);
        btnRow.AddChild(_nextStageBtn);

        var retryBtn = GothicUiTheme.CreateGothicButton("重新挑战", 10);
        retryBtn.CustomMinimumSize = new Vector2(78, 28);
        retryBtn.Pressed += () =>
        {
            if (_isDungeonMode)
                GameManager.Instance.RestartDungeonRun();
            else
                GameManager.Instance.StartStage(_stageNumber);
        };
        btnRow.AddChild(retryBtn);

        var hubBtn = GothicUiTheme.CreateGothicButton("返回选人", 10);
        hubBtn.CustomMinimumSize = new Vector2(78, 28);
        hubBtn.Pressed += () => GameManager.Instance.ReturnToHub();
        btnRow.AddChild(hubBtn);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;

        if (_trailRatio > _hpRatio)
        {
            _trailRatio = MathF.Max(_hpRatio, _trailRatio - dt * 0.55f);
            _hpTrail.Size = new Vector2(HpBarInnerWidth * _trailRatio, HpBarInnerHeight);
        }
        else
        {
            _trailRatio = _hpRatio;
            _hpTrail.Size = new Vector2(HpBarInnerWidth * _trailRatio, HpBarInnerHeight);
        }

        if (_avatarHurtTimer > 0f)
        {
            _avatarHurtTimer -= dt;
            _avatarIcon.Modulate = _avatarHurtTimer > 0f ? new Color(1.4f, 0.45f, 0.45f) : Colors.White;
        }

        if (_bannerTimer > 0f)
        {
            _bannerTimer -= dt;
            if (_bannerTimer < 0.35f)
                _bannerBox.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(_bannerTimer / 0.35f, 0f, 1f));
            if (_bannerTimer <= 0f)
                _bannerBox.Visible = false;
        }

        if (_hintTimer > 0f)
        {
            _hintTimer -= dt;
            if (_hintTimer <= 0f) _hintLabel.Visible = false;
        }

        if (_goVisible)
        {
            _goPulse += dt * 6.5f;
            _goBox.Modulate = new Color(1f, 1f, 1f, 0.62f + 0.38f * MathF.Sin(_goPulse));
            _goBox.Position = new Vector2(552f + MathF.Sin(_goPulse) * 3.5f, 148f);
        }
    }

    private void OnHealthChanged(int current, int max)
    {
        _hpRatio = max > 0 ? Mathf.Clamp((float)current / max, 0f, 1f) : 0f;
        _hpFill.Size = new Vector2(HpBarInnerWidth * _hpRatio, HpBarInnerHeight);
        _hpLabel.Text = $"{current}/{max}";
    }

    private void OnCoinsChanged(int stageCoins)
    {
        _coinLabel.Text = $"{stageCoins} G";
    }

    private void OnProgressChanged(int cleared, int total)
    {
        for (int i = 0; i < _zoneDots.Count; i++)
        {
            if (i < cleared)
                _zoneDots[i].Color = GothicUiTheme.TextGold;
            else if (i == cleared)
                _zoneDots[i].Color = GothicUiTheme.TextEmber;
            else
                _zoneDots[i].Color = new Color("#3a334f");
        }
    }

    private void ShowBanner(string message, float duration)
    {
        _bannerLabel.Text = $"◆  {message}  ◆";
        _bannerBox.Visible = true;
        _bannerBox.Modulate = Colors.White;
        _bannerBox.Position = new Vector2(160, 34);
        var tw = _bannerBox.CreateTween();
        tw.TweenProperty(_bannerBox, "position:y", 44f, 0.20f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        _bannerTimer = duration;
    }

    private void OnStatusHint(string hint)
    {
        _hintLabel.Text = hint;
        _hintLabel.Visible = true;
        _hintTimer = 1.6f;
    }

    private void SetGoIndicator(bool visible)
    {
        _goVisible = visible;
        _goBox.Visible = visible;
    }

    private void OnStageEnded(bool victory, int stageCoins, int clearBonus)
    {
        _goVisible = false;
        _goBox.Visible = false;
        _resultOverlay.Visible = true;
        _resultCard.AddThemeStyleboxOverride("panel", victory ? GothicUiTheme.PanelEmber(16, 14) : GothicUiTheme.PanelGothic(16, 14));

        _resultTitle.Text = victory ? "◆ 区域肃清 ◆" : "◆ 征途终结 ◆";
        _resultTitle.AddThemeColorOverride("font_color", victory ? GothicUiTheme.TextGold : GothicUiTheme.TextCrimson);

        int totalGain = stageCoins + clearBonus;
        _resultDetail.Text = victory
            ? $"拾取金币：{stageCoins} G   ·   通关赏金：+{clearBonus} G\n总计获得：+{totalGain} G"
            : $"本场拾取：{stageCoins} G\n整理装备，再度启程。";

        _nextStageBtn.Visible = !_isDungeonMode && victory && _stageNumber < GameCatalog.Stages.Count;
    }
}
