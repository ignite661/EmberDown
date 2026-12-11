using System;
using System.Collections.Generic;
using EmberDown.Autoloads;
using EmberDown.Combat;
using EmberDown.Data;
using EmberDown.Dungeon;
using EmberDown.Enemy;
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
    private HBoxContainer _hpPipsRow;
    private Label _hpLabel;
    private Label _stageLabel;
    private HBoxContainer _zoneDotsRow;
    private readonly List<ColorRect> _zoneDots = new();

    private HBoxContainer _relicStrip;
    private PanelContainer _relicTooltip;
    private Label _relicTooltipTitle;
    private Label _relicTooltipDesc;
    private RelicRuntime _boundRelics;
    private DungeonSessionController _boundDungeon;
    private bool _boneShieldActive;
    private int _lastCurrentHp = 6;
    private int _lastMaxHp = 6;

    // 受伤屏幕边缘血红瞬闪 + 关底 Boss 底部专属血条
    private Panel _hurtVignette;
    private float _hurtVignetteTimer;
    private PanelContainer _bossBarPanel;
    private Label _bossNameLabel;
    private ColorRect _bossHpTrail;
    private ColorRect _bossHpFill;
    private Label _bossHpText;
    private EnemyController _trackedBoss;
    private float _bossHpRatio = 1f;
    private float _bossTrailRatio = 1f;
    private const float BossBarWidth = 256f;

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
        stage.Player.Health.Damaged += (_, _) =>
        {
            _avatarHurtTimer = 0.28f;
            _hurtVignetteTimer = 0.26f;
        };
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
        _boundDungeon = dungeon;
        _stageNumber = 1;
        _stageLabel.Text = $"{dungeon.Floor.ActNumber}-{dungeon.Floor.SubFloor} · {dungeon.CurrentRoom?.DisplayName ?? "余烬入口"}";
        _coinLabel.Text = $"{dungeon.RunCoins} G";
        BuildZoneDots(Math.Min(10, dungeon.Floor.Rooms.Count));

        dungeon.Player.Health.HealthChanged += OnHealthChanged;
        dungeon.Player.Health.Damaged += (_, _) =>
        {
            _avatarHurtTimer = 0.28f;
            _hurtVignetteTimer = 0.28f;
        };
        dungeon.Player.StatusHint += OnStatusHint;

        dungeon.CoinsChanged += OnCoinsChanged;
        dungeon.BannerMessage += ShowBanner;
        dungeon.RoomChanged += (roomLabel, cleared, total) =>
        {
            _stageLabel.Text = roomLabel;
            OnProgressChanged(cleared, total);
        };
        dungeon.FloorChanged += (_, _, totalRooms) =>
        {
            BuildZoneDots(Math.Min(10, totalRooms));
        };
        dungeon.BossEncounterChanged += OnBossEncounterChanged;
        dungeon.RunEnded += OnStageEnded;

        _boundRelics = dungeon.Relics;
        if (_boundRelics != null)
        {
            _boundRelics.RelicsChanged += RefreshRelicStrip;
            _boundRelics.ShieldStateChanged += OnShieldStateChanged;
            _boneShieldActive = _boundRelics.IsBoneShieldActive;
        }

        OnHealthChanged(dungeon.Player.Health.CurrentHp, dungeon.Player.Health.MaxHp);
        OnProgressChanged(dungeon.Floor.CountClearedRooms(), dungeon.Floor.Rooms.Count);
        RefreshRelicStrip();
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

        // 归一化小血量心格层（当 MaxHp <= 16 时以清晰分格血块直观展示每滴血！）
        _hpPipsRow = new HBoxContainer
        {
            Position = Vector2.Zero,
            Size = new Vector2(HpBarInnerWidth, HpBarInnerHeight),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _hpPipsRow.AddThemeConstantOverride("separation", 2);
        hpInner.AddChild(_hpPipsRow);

        _hpLabel = new Label
        {
            Text = "6/6",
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

        // 左上角下方：紧凑局内遗物与武器质变微标栏（悬停查看详情，战斗零干扰）
        _relicStrip = new HBoxContainer
        {
            Position = new Vector2(8, 46),
            Size = new Vector2(360, 18),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _relicStrip.AddThemeConstantOverride("separation", 3);
        root.AddChild(_relicStrip);

        _relicTooltip = new PanelContainer
        {
            Position = new Vector2(8, 67),
            CustomMinimumSize = new Vector2(214, 42),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _relicTooltip.AddThemeStyleboxOverride("panel", GothicUiTheme.PanelGothic(8, 6));
        root.AddChild(_relicTooltip);

        var tipCol = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        tipCol.AddThemeConstantOverride("separation", 2);
        _relicTooltip.AddChild(tipCol);

        _relicTooltipTitle = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        GothicUiTheme.StyleLabel(_relicTooltipTitle, 10, GothicUiTheme.TextGold, 2);
        tipCol.AddChild(_relicTooltipTitle);

        _relicTooltipDesc = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(198, 0),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleLabel(_relicTooltipDesc, 9, GothicUiTheme.TextPrimary, 1);
        tipCol.AddChild(_relicTooltipDesc);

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

        // ==================== 受伤红边瞬闪（6 滴血小数值下受击反馈一眼入魂！） ====================
        _hurtVignette = new Panel
        {
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _hurtVignette.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var hurtStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.85f, 0.08f, 0.14f, 0.14f),
            BorderColor = new Color("#ff2244", 0.85f),
            BorderWidthLeft = 5,
            BorderWidthRight = 5,
            BorderWidthTop = 5,
            BorderWidthBottom = 5
        };
        _hurtVignette.AddThemeStyleboxOverride("panel", hurtStyle);
        root.AddChild(_hurtVignette);

        // ==================== 关底 Boss 专属血条 ====================
        _bossBarPanel = new PanelContainer
        {
            Position = new Vector2(184, 316),
            Size = new Vector2(BossBarWidth + 16f, 34f),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _bossBarPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.PanelGothic(8, 5));
        root.AddChild(_bossBarPanel);

        var bossCol = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        bossCol.AddThemeConstantOverride("separation", 3);
        _bossBarPanel.AddChild(bossCol);

        var bossHead = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        bossCol.AddChild(bossHead);

        _bossNameLabel = new Label
        {
            Text = "熔炉屠夫",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleLabel(_bossNameLabel, 10, new Color("#ff922b"), 2);
        bossHead.AddChild(_bossNameLabel);

        _bossHpText = new Label
        {
            Text = "150/150",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleLabel(_bossHpText, 9, Colors.White, 2);
        bossHead.AddChild(_bossHpText);

        var bossTrack = new ColorRect
        {
            CustomMinimumSize = new Vector2(BossBarWidth, 8f),
            Color = new Color("#120c1a"),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        bossCol.AddChild(bossTrack);

        _bossHpTrail = new ColorRect
        {
            Position = new Vector2(1f, 1f),
            Size = new Vector2(BossBarWidth - 2f, 6f),
            Color = new Color("#ffd447"),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        bossTrack.AddChild(_bossHpTrail);

        _bossHpFill = new ColorRect
        {
            Position = new Vector2(1f, 1f),
            Size = new Vector2(BossBarWidth - 2f, 6f),
            Color = new Color("#e63946"),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        bossTrack.AddChild(_bossHpFill);
    }

    private void OnBossEncounterChanged(EnemyController boss)
    {
        _trackedBoss = boss;
        if (_bossBarPanel == null) return;
        if (boss == null || !GodotObject.IsInstanceValid(boss) || boss.IsDead)
        {
            _bossBarPanel.Visible = false;
            return;
        }
        _bossBarPanel.Visible = true;
        _bossHpRatio = 1f;
        _bossTrailRatio = 1f;
        RefreshBossBar();
    }

    private void RefreshBossBar()
    {
        if (_trackedBoss == null || !GodotObject.IsInstanceValid(_trackedBoss) || _trackedBoss.IsDead || _trackedBoss.Health == null)
        {
            if (_bossBarPanel != null) _bossBarPanel.Visible = false;
            _trackedBoss = null;
            return;
        }

        int cur = _trackedBoss.Health.CurrentHp;
        int max = _trackedBoss.Health.MaxHp;
        _bossHpRatio = max > 0 ? Mathf.Clamp((float)cur / max, 0f, 1f) : 0f;
        _bossHpFill.Size = new Vector2((BossBarWidth - 2f) * _bossHpRatio, 6f);
        _bossHpText.Text = $"{cur}/{max}";

        bool p2 = _trackedBoss.IsBossPhaseTwo;
        _bossNameLabel.Text = p2 ? "◆ 熔炉屠夫 · 熔炉过载 ◆" : "◆ 熔炉屠夫 ◆";
        _bossNameLabel.AddThemeColorOverride("font_color", p2 ? new Color("#ff2244") : new Color("#ff922b"));
        _bossHpFill.Color = p2 ? new Color("#ff2244") : new Color("#e63946");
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

        if (_hurtVignetteTimer > 0f && _hurtVignette != null)
        {
            _hurtVignetteTimer = MathF.Max(0f, _hurtVignetteTimer - dt);
            _hurtVignette.Visible = _hurtVignetteTimer > 0f;
            _hurtVignette.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(_hurtVignetteTimer / 0.28f, 0f, 1f));
        }

        if (_trackedBoss != null && _bossBarPanel != null && _bossBarPanel.Visible)
        {
            RefreshBossBar();
            if (_bossTrailRatio > _bossHpRatio)
                _bossTrailRatio = MathF.Max(_bossHpRatio, _bossTrailRatio - dt * 0.45f);
            else
                _bossTrailRatio = _bossHpRatio;
            _bossHpTrail.Size = new Vector2((BossBarWidth - 2f) * _bossTrailRatio, 6f);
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
        _lastCurrentHp = current;
        _lastMaxHp = max;
        _hpRatio = max > 0 ? Mathf.Clamp((float)current / max, 0f, 1f) : 0f;
        _hpFill.Size = new Vector2(HpBarInnerWidth * _hpRatio, HpBarInnerHeight);

        bool usePips = max > 0 && max <= 16;
        _hpPipsRow.Visible = usePips;
        _hpFill.Visible = !usePips;
        _hpTrail.Visible = !usePips;

        if (usePips)
        {
            RebuildHealthPips(current, max);
            _hpLabel.Text = _boneShieldActive ? $"{current}/{max} +盾" : $"{current}/{max}";
        }
        else
        {
            _hpLabel.Text = $"{current}/{max}";
        }
    }

    private void OnShieldStateChanged(bool active)
    {
        _boneShieldActive = active;
        OnHealthChanged(_lastCurrentHp, _lastMaxHp);
    }

    private void RebuildHealthPips(int current, int max)
    {
        foreach (Node c in _hpPipsRow.GetChildren())
            c.QueueFree();

        int totalSlots = max + (_boneShieldActive ? 1 : 0);
        for (int i = 0; i < max; i++)
        {
            bool filled = i < current;
            var pip = new ColorRect
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(totalSlots > 10 ? 5f : 8f, HpBarInnerHeight),
                Color = filled ? new Color("#e03445") : new Color("#2b1f33"),
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            _hpPipsRow.AddChild(pip);
        }

        if (_boneShieldActive)
        {
            var shieldPip = new ColorRect
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(8f, HpBarInnerHeight),
                Color = new Color("#eef4ff"),
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            _hpPipsRow.AddChild(shieldPip);
        }
    }

    private void RefreshRelicStrip()
    {
        if (_relicStrip == null || _boundRelics == null) return;
        foreach (Node c in _relicStrip.GetChildren())
            c.QueueFree();
        _relicTooltip.Visible = false;

        foreach (var id in _boundRelics.OwnedRelicIds)
        {
            var r = RelicCatalog.GetRelic(id);
            if (r == null) continue;
            AddStripBadge(r.Glyph, r.AccentColor, $"【{r.DisplayName}】({r.CategoryLabel})", r.Description);
        }

        foreach (var kv in _boundRelics.WeaponMods)
        {
            var mod = RelicCatalog.GetWeaponMod(kv.Value);
            if (mod == null) continue;
            AddStripBadge("改", mod.AccentColor, $"武器质变 · {mod.DisplayName}", mod.Description);
        }
    }

    private void AddStripBadge(string glyph, Color accent, string tipTitle, string tipDesc)
    {
        var box = new PanelContainer
        {
            CustomMinimumSize = new Vector2(18, 18),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        var style = new StyleBoxFlat
        {
            BgColor = new Color(accent.R * 0.28f, accent.G * 0.25f, accent.B * 0.32f, 0.92f),
            BorderColor = accent,
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 2,
            CornerRadiusTopRight = 2,
            CornerRadiusBottomLeft = 2,
            CornerRadiusBottomRight = 2
        };
        box.AddThemeStyleboxOverride("panel", style);

        var lbl = new Label
        {
            Text = glyph,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleLabel(lbl, 9, Colors.White, 1);
        box.AddChild(lbl);

        box.MouseEntered += () =>
        {
            _relicTooltipTitle.Text = tipTitle;
            _relicTooltipTitle.AddThemeColorOverride("font_color", accent);
            _relicTooltipDesc.Text = tipDesc;
            _relicTooltip.Visible = true;
        };
        box.MouseExited += () => _relicTooltip.Visible = false;

        _relicStrip.AddChild(box);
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
        string progressLine = _boundDungeon != null
            ? $"抵达层级：1-{_boundDungeon.CurrentSubFloor}/{FloorBlueprint.Act1TotalFloors}   ·   击杀魔物：{_boundDungeon.TotalRunKills}\n"
            : "";
        string buildLine = _boundRelics != null
            ? $"\n本局构筑：遗物 {_boundRelics.OwnedRelicIds.Count} 件   ·   武器质变 {_boundRelics.WeaponMods.Count} 项"
            : "";
        _resultDetail.Text = victory
            ? $"{progressLine}拾取金币：{stageCoins} G   ·   通关赏金：+{clearBonus} G\n总计获得：+{totalGain} G{buildLine}"
            : $"{progressLine}本场拾取：{stageCoins} G{buildLine}\n整理装备，再度启程。";

        _nextStageBtn.Visible = !_isDungeonMode && victory && _stageNumber < GameCatalog.Stages.Count;
    }
}
