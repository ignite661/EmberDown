using System;
using System.Collections.Generic;
using EmberDown.Autoloads;
using EmberDown.Combat;
using EmberDown.Data;
using EmberDown.Dungeon;
using EmberDown.Enemy;
using EmberDown.Utils;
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
    private TextureRect _hurtVignette;
    private float _hurtVignetteTimer;
    private Control _bossBarPanel;
    private Label _bossNameLabel;
    private ColorRect _bossHpTrail;
    private ColorRect _bossHpFill;
    private Label _bossHpText;
    private EnemyController _trackedBoss;
    private float _bossHpRatio = 1f;
    private float _bossTrailRatio = 1f;
    private const float BossBarWidth = 256f;

    private Label _coinLabel;
    private Button _starMapBtn;
    private bool _starMapReadyGlow;
    private float _starMapBtnPulse;

    private Control _bannerBox;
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
        int totalCols = dungeon.ActMap != null ? ActMapGraph.TotalColumns : 11;
        int stepNum = (dungeon.ActMap?.CurrentNode?.Column ?? 0) + 1;
        _stageLabel.Text = $"ACT I · {stepNum}/{totalCols} · {dungeon.CurrentRoom?.DisplayName ?? "余烬入口"}";
        _coinLabel.Text = $"{dungeon.RunCoins} G";
        BuildZoneDots(totalCols);

        if (_starMapBtn != null)
            _starMapBtn.Visible = true;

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
        dungeon.StarMapReadyChanged += ready =>
        {
            _starMapReadyGlow = ready;
            if (_starMapBtn != null)
                _starMapBtn.Text = ready ? "择路星图 [Tab]" : "命运星图 [Tab]";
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
        OnProgressChanged(stepNum, totalCols);
        RefreshRelicStrip();
        _trailRatio = _hpRatio;
    }

    private void BuildHud()
    {
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        // ==================== 左上角：零圆角锻铁曜石极简血条铭牌 ====================
        var topLeft = new PanelContainer
        {
            Position = new Vector2(8, 8),
            Size = new Vector2(154, 34)
        };
        topLeft.AddThemeStyleboxOverride(
            "panel",
            GothicUiTheme.PanelObsidianFrame(new Color("#70604c", 0.70f), padX: 5, padY: 4, bgAlpha: 0.78f));
        root.AddChild(topLeft);

        var tlRow = new HBoxContainer();
        tlRow.AddThemeConstantOverride("separation", 5);
        topLeft.AddChild(tlRow);

        var avatarFrame = new PanelContainer
        {
            CustomMinimumSize = new Vector2(26, 26),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear
        };
        avatarFrame.AddThemeStyleboxOverride("panel", GothicUiTheme.PanelSlotFrame(selected: false, pad: 2));
        tlRow.AddChild(avatarFrame);

        string avatarFile = GameManager.Instance?.SelectedCharacter?.AvatarIcon ?? "icon_hero_avatar.png";
        _avatarIcon = GothicUiTheme.CreatePixelIcon(avatarFile, new Vector2(22, 22));
        avatarFrame.AddChild(_avatarIcon);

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
            Position = new Vector2(2, -1),
            Size = new Vector2(HpBarInnerWidth - 4, 12),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        GothicUiTheme.StyleCinemaLabel(_hpLabel, 8, new Color("#f6efe4"), glyphSpacing: 1, useCinzel: true);
        hpInner.AddChild(_hpLabel);

        // 关卡名 + 进度微点
        var stageRow = new HBoxContainer();
        stageRow.AddThemeConstantOverride("separation", 4);
        tlRight.AddChild(stageRow);

        _stageLabel = new Label { Text = "1-1", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true };
        GothicUiTheme.StyleCinemaLabel(_stageLabel, 9, new Color("#c8c0d0"), glyphSpacing: 0);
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
            CustomMinimumSize = new Vector2(218, 42),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _relicTooltip.AddThemeStyleboxOverride(
            "panel",
            GothicUiTheme.PanelObsidianFrame(new Color("#9e845c", 0.72f), padX: 9, padY: 7, bgAlpha: 0.92f, topBorderWidth: 2));
        root.AddChild(_relicTooltip);

        var tipCol = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        tipCol.AddThemeConstantOverride("separation", 2);
        _relicTooltip.AddChild(tipCol);

        _relicTooltipTitle = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        GothicUiTheme.StyleCinemaLabel(_relicTooltipTitle, 10, new Color("#f6d294"), glyphSpacing: 1);
        tipCol.AddChild(_relicTooltipTitle);

        _relicTooltipDesc = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(200, 0),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(_relicTooltipDesc, 9, new Color("#e2dad0"), glyphSpacing: 0);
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
        coinBox.AddThemeStyleboxOverride(
            "panel",
            GothicUiTheme.PanelObsidianFrame(new Color("#70604c", 0.68f), padX: 6, padY: 2, bgAlpha: 0.78f));
        topRight.AddChild(coinBox);

        var coinInner = new HBoxContainer();
        coinInner.AddThemeConstantOverride("separation", 4);
        coinBox.AddChild(coinInner);
        coinInner.AddChild(GothicUiTheme.CreatePixelIcon("icon_coin.png", new Vector2(11, 11)));
        _coinLabel = new Label { Text = "0 G" };
        GothicUiTheme.StyleCinemaLabel(_coinLabel, 9, new Color("#f6d294"), glyphSpacing: 1, useCinzel: true);
        coinInner.AddChild(_coinLabel);

        var retreatBtn = GothicUiTheme.CreateGothicButton("返回", 9, accentEmber: false, glyphSpacing: 1);
        retreatBtn.CustomMinimumSize = new Vector2(44, 22);
        retreatBtn.Pressed += () => GameManager.Instance.ReturnToHub();
        topRight.AddChild(retreatBtn);

        // 右上角次排：极简「命运星图 [Tab]」唤起铭牌（仅地牢模式显示，清房待择路时暖金微呼吸！）
        _starMapBtn = GothicUiTheme.CreateGothicButton("命运星图 [Tab]", 8, accentEmber: false, glyphSpacing: 1);
        _starMapBtn.CustomMinimumSize = new Vector2(96, 20);
        _starMapBtn.Size = new Vector2(96, 20);
        _starMapBtn.Position = new Vector2(536, 34);
        _starMapBtn.Visible = false;
        _starMapBtn.Pressed += () => _boundDungeon?.ToggleStarMapFromUi();
        root.AddChild(_starMapBtn);

        // ==================== 中上方：电影级羽化柔雾战区横幅（零粗框、零 ◆！） ====================
        _bannerBox = new Control
        {
            Position = new Vector2(170, 40),
            Size = new Vector2(300, 32),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        root.AddChild(_bannerBox);

        var mistTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Title/hint_mist_backdrop.png");
        if (mistTex != null)
            _bannerBox.AddChild(GothicUiTheme.CreateSizedTextureRect(mistTex, Vector2.Zero, new Vector2(300, 32)));

        var needleL = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Title/hint_needle_left.png");
        var needleR = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Title/hint_needle_right.png");
        if (needleL != null)
            _bannerBox.AddChild(GothicUiTheme.CreateSizedTextureRect(needleL, new Vector2(16, 13), new Vector2(44, 6)));
        if (needleR != null)
            _bannerBox.AddChild(GothicUiTheme.CreateSizedTextureRect(needleR, new Vector2(240, 13), new Vector2(44, 6)));

        _bannerLabel = new Label
        {
            Position = new Vector2(56, 7),
            Size = new Vector2(188, 18),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(_bannerLabel, 10, new Color("#f6dca6"), glyphSpacing: 3);
        _bannerBox.AddChild(_bannerLabel);

        // 轻量状态提示（仅弹药耗尽等必要提醒）
        _hintLabel = new Label
        {
            Position = new Vector2(160, 330),
            Size = new Vector2(320, 16),
            HorizontalAlignment = HorizontalAlignment.Center,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(_hintLabel, 9, new Color("#f6d294"), glyphSpacing: 1);
        root.AddChild(_hintLabel);

        // ==================== 右侧：推进指示 ====================
        _goBox = new PanelContainer
        {
            Position = new Vector2(558, 148),
            Size = new Vector2(68, 26),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _goBox.AddThemeStyleboxOverride(
            "panel",
            GothicUiTheme.PanelObsidianFrame(new Color("#e09f4c", 0.80f), padX: 8, padY: 3, bgAlpha: 0.84f));
        root.AddChild(_goBox);

        var goRow = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        goRow.AddThemeConstantOverride("separation", 4);
        _goBox.AddChild(goRow);

        _goLabel = new Label
        {
            Text = "GO",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(_goLabel, 11, new Color("#f8d794"), glyphSpacing: 2, useCinzel: true);
        goRow.AddChild(_goLabel);
        goRow.AddChild(GothicUiTheme.CreateOrnamentIcon("res://Assets/Sprites/UI/Title/menu_cursor_sigil.png", new Vector2(10, 10)));

        // ==================== 受伤柔化血晕（电影级边缘暗赤径向晕，告别生硬红方框！） ====================
        _hurtVignette = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _hurtVignette.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _hurtVignette.Texture = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Gothic/hud_vignette_hurt.png");
        root.AddChild(_hurtVignette);

        // ==================== 关底 Boss 专属魂系浮空血条 ====================
        _bossBarPanel = new Control
        {
            Position = new Vector2(160, 306),
            Size = new Vector2(320, 48),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        root.AddChild(_bossBarPanel);

        var bossMistTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Gothic/boss_bar_backdrop.png");
        if (bossMistTex != null)
            _bossBarPanel.AddChild(GothicUiTheme.CreateSizedTextureRect(bossMistTex, Vector2.Zero, new Vector2(320, 48)));

        _bossNameLabel = new Label
        {
            Text = "守棺苦行王",
            Position = new Vector2(32, 6),
            Size = new Vector2(196, 16),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(_bossNameLabel, 10, new Color("#f2a65a"), glyphSpacing: 3);
        _bossBarPanel.AddChild(_bossNameLabel);

        _bossHpText = new Label
        {
            Text = "182/182",
            Position = new Vector2(228, 7),
            Size = new Vector2(60, 14),
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(_bossHpText, 8, new Color("#ebe4dc"), glyphSpacing: 1, useCinzel: true);
        _bossBarPanel.AddChild(_bossHpText);

        var bossFrame = new PanelContainer
        {
            Position = new Vector2(32, 25),
            Size = new Vector2(BossBarWidth + 2f, 9f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        bossFrame.AddThemeStyleboxOverride(
            "panel",
            GothicUiTheme.PanelObsidianFrame(new Color("#9e8258", 0.78f), padX: 1, padY: 1, bgAlpha: 0.96f));
        _bossBarPanel.AddChild(bossFrame);

        var bossTrack = new Control
        {
            CustomMinimumSize = new Vector2(BossBarWidth, 7f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        bossFrame.AddChild(bossTrack);

        _bossHpTrail = new ColorRect
        {
            Position = Vector2.Zero,
            Size = new Vector2(BossBarWidth, 7f),
            Color = new Color("#f2c872"),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        bossTrack.AddChild(_bossHpTrail);

        _bossHpFill = new ColorRect
        {
            Position = Vector2.Zero,
            Size = new Vector2(BossBarWidth, 7f),
            Color = new Color("#cf3240"),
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
        _bossHpFill.Size = new Vector2(BossBarWidth * _bossHpRatio, 7f);
        _bossHpText.Text = $"{cur}/{max}";

        bool p2 = _trackedBoss.IsBossPhaseTwo;
        string bossName = _trackedBoss.Data != null && !string.IsNullOrEmpty(_trackedBoss.Data.DisplayName)
            ? _trackedBoss.Data.DisplayName
            : "守棺苦行王";
        _bossNameLabel.Text = p2 ? $"{bossName} · 破棺秽渊" : bossName;
        _bossNameLabel.AddThemeColorOverride("font_color", p2 ? new Color("#ff3b5c") : new Color("#f2c97d"));
        _bossHpFill.Color = p2 ? new Color("#ff2e4c") : new Color("#cf3240");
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
            Color = new Color(0.02f, 0.024f, 0.052f, 0.82f),
            Visible = false
        };
        _resultOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_resultOverlay);

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _resultOverlay.AddChild(center);

        _resultCard = new PanelContainer
        {
            CustomMinimumSize = new Vector2(336, 190),
            TextureFilter = CanvasItem.TextureFilterEnum.Linear
        };
        _resultCard.AddThemeStyleboxOverride("panel", GothicUiTheme.PanelModalVeil(20, 16));
        center.AddChild(_resultCard);

        var vbox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        vbox.AddThemeConstantOverride("separation", 8);
        _resultCard.AddChild(vbox);

        _resultTitle = new Label
        {
            Text = "区域肃清",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        GothicUiTheme.StyleCinemaLabel(_resultTitle, 17, new Color("#f6d294"), glyphSpacing: 6);
        vbox.AddChild(_resultTitle);

        vbox.AddChild(GothicUiTheme.CreateCenterDivider(220f, 8f));

        _resultDetail = new Label
        {
            Text = "",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        GothicUiTheme.StyleCinemaLabel(_resultDetail, 10, new Color("#e2dad0"), glyphSpacing: 1);
        vbox.AddChild(_resultDetail);

        var btnRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        btnRow.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(btnRow);

        _nextStageBtn = GothicUiTheme.CreateGothicButton("继续深入", 10, accentEmber: true, glyphSpacing: 2);
        _nextStageBtn.CustomMinimumSize = new Vector2(84, 28);
        _nextStageBtn.Pressed += () => GameManager.Instance.StartStage(_stageNumber + 1);
        btnRow.AddChild(_nextStageBtn);

        var retryBtn = GothicUiTheme.CreateGothicButton("重新挑战", 10, accentEmber: false, glyphSpacing: 2);
        retryBtn.CustomMinimumSize = new Vector2(82, 28);
        retryBtn.Pressed += () =>
        {
            if (_isDungeonMode)
                GameManager.Instance.RestartDungeonRun();
            else
                GameManager.Instance.StartStage(_stageNumber);
        };
        btnRow.AddChild(retryBtn);

        var hubBtn = GothicUiTheme.CreateGothicButton("返回选人", 10, accentEmber: false, glyphSpacing: 2);
        hubBtn.CustomMinimumSize = new Vector2(82, 28);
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

        if (_starMapBtn != null && _starMapBtn.Visible)
        {
            if (_starMapReadyGlow)
            {
                _starMapBtnPulse += dt * 3.4f;
                float g = 0.86f + 0.14f * MathF.Sin(_starMapBtnPulse);
                _starMapBtn.Modulate = new Color(1.06f * g, 0.96f * g, 0.78f * g, 1f);
            }
            else
            {
                _starMapBtn.Modulate = Colors.White;
            }
        }

        if (_trackedBoss != null && _bossBarPanel != null && _bossBarPanel.Visible)
        {
            RefreshBossBar();
            if (_bossTrailRatio > _bossHpRatio)
                _bossTrailRatio = MathF.Max(_bossHpRatio, _bossTrailRatio - dt * 0.45f);
            else
                _bossTrailRatio = _bossHpRatio;
            _bossHpTrail.Size = new Vector2(BossBarWidth * _bossTrailRatio, 7f);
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
            _goBox.Position = new Vector2(558f + MathF.Sin(_goPulse) * 3.5f, 148f);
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
            MouseFilter = Control.MouseFilterEnum.Stop,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear
        };
        var frame = GothicUiTheme.PanelSlotFrame(selected: false, pad: 1);
        frame.ModulateColor = new Color(
            Mathf.Lerp(0.75f, accent.R, 0.62f),
            Mathf.Lerp(0.72f, accent.G, 0.62f),
            Mathf.Lerp(0.78f, accent.B, 0.62f),
            1f);
        box.AddThemeStyleboxOverride("panel", frame);

        var lbl = new Label
        {
            Text = glyph,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(lbl, 9, new Color("#f6efe4"), glyphSpacing: 0);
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
        _bannerLabel.Text = message.Replace("◆", "").Trim();
        _bannerBox.Visible = true;
        _bannerBox.Modulate = Colors.White;
        _bannerBox.Position = new Vector2(170, 32);
        var tw = _bannerBox.CreateTween();
        tw.TweenProperty(_bannerBox, "position:y", 40f, 0.22f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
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
        _resultCard.AddThemeStyleboxOverride("panel", GothicUiTheme.PanelModalVeil(20, 16));

        _resultTitle.Text = victory ? "区域肃清" : "征途终结";
        _resultTitle.AddThemeColorOverride("font_color", victory ? new Color("#f6d294") : new Color("#ff5c77"));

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
