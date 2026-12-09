using System;
using System.Collections.Generic;
using EmberDown.Autoloads;
using EmberDown.Data;
using EmberDown.Utils;
using Godot;

namespace EmberDown.UI;

/// <summary>
/// 暗黑哥特血月整备营地：
/// - 血月夜空与墓园剪影实景底图 + 飘浮余烬火星
/// - 左侧 6 帧呼吸待机猎人实时展示台 + 哥特锻铁选关按钮
/// - 右侧铸铁军械库（附手枪 / M4A1 / 小刀 / 护甲专属像素图标）
/// </summary>
public partial class HubUi : Control
{
    private Label _coinsLabel;
    private Label _heroStatsLabel;
    private TextureRect _heroPreview;
    private Texture2D[] _idleFrames;
    private float _idleTimer;
    private int _idleIdx;

    private VBoxContainer _stagesBox;
    private VBoxContainer _armoryBox;
    private readonly List<(ColorRect mote, float vx, float vy, float phase)> _embers = new();
    private float _time;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ClipContents = true;

        _idleFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Player/Showcase/ember_hunter_idle6_sheet.png", 6);

        BuildLiveBackground();
        BuildLayout();
        RefreshAll();
        GameManager.Instance.SaveDataChanged += RefreshAll;
    }

    public override void _ExitTree()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.SaveDataChanged -= RefreshAll;
    }

    private void BuildLiveBackground()
    {
        var voidBg = new ColorRect { Color = new Color("#0c0916") };
        voidBg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(voidBg);

        // 血红巨月背景
        var skyTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/background.png");
        if (skyTex != null)
        {
            var sky = new TextureRect
            {
                Texture = skyTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                TextureFilter = TextureFilterEnum.Nearest,
                Modulate = new Color(0.85f, 0.80f, 0.92f, 0.82f)
            };
            sky.SetAnchorsPreset(LayoutPreset.FullRect);
            AddChild(sky);
        }

        // 远景墓园剪影压底
        var graveTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/graveyard.png");
        if (graveTex != null)
        {
            var grave = new TextureRect
            {
                Texture = graveTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                TextureFilter = TextureFilterEnum.Nearest,
                Position = new Vector2(0, 175),
                Size = new Vector2(640, 185),
                Modulate = new Color(0.7f, 0.65f, 0.85f, 0.72f)
            };
            AddChild(grave);
        }

        // 柔和深暗遮罩确保文字对比度高级舒适
        var veil = new ColorRect { Color = new Color(0.06f, 0.04f, 0.11f, 0.54f) };
        veil.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(veil);

        // 飘浮余烬火星层
        var rng = new Random(888);
        for (int i = 0; i < 18; i++)
        {
            int sz = rng.Next(2) == 0 ? 2 : 1;
            var mote = new ColorRect
            {
                Size = new Vector2(sz, sz),
                Position = new Vector2(rng.Next(0, 640), rng.Next(0, 360)),
                Color = rng.Next(2) == 0 ? new Color("#ff7e29", 0.72f) : new Color("#fcce4e", 0.82f),
                MouseFilter = MouseFilterEnum.Ignore
            };
            AddChild(mote);
            _embers.Add((mote, -(float)(rng.NextDouble() * 10.0 + 4.0), -(float)(rng.NextDouble() * 16.0 + 8.0), (float)(rng.NextDouble() * Math.Tau)));
        }
    }

    private void BuildLayout()
    {
        var rootMargin = new MarginContainer();
        rootMargin.SetAnchorsPreset(LayoutPreset.FullRect);
        rootMargin.AddThemeConstantOverride("margin_left", 12);
        rootMargin.AddThemeConstantOverride("margin_right", 12);
        rootMargin.AddThemeConstantOverride("margin_top", 8);
        rootMargin.AddThemeConstantOverride("margin_bottom", 6);
        AddChild(rootMargin);

        var mainVBox = new VBoxContainer();
        mainVBox.AddThemeConstantOverride("separation", 6);
        rootMargin.AddChild(mainVBox);

        // 顶部鎏金标题栏
        var headerBar = new PanelContainer();
        headerBar.AddThemeStyleboxOverride("panel", GothicUiTheme.PanelGothic(10, 4));
        mainVBox.AddChild(headerBar);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        headerBar.AddChild(header);

        var title = new Label
        {
            Text = "◆ EMBER DOWN",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true
        };
        GothicUiTheme.StyleLabel(title, 20, GothicUiTheme.TextEmber, 3);
        header.AddChild(title);

        var subTitle = new Label { Text = "血月整备营地" };
        GothicUiTheme.StyleLabel(subTitle, 10, GothicUiTheme.TextMuted, 2);
        subTitle.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        header.AddChild(subTitle);

        // 金币囊
        var coinPill = new PanelContainer();
        coinPill.AddThemeStyleboxOverride("panel", GothicUiTheme.PanelCard(7, 2));
        header.AddChild(coinPill);

        var coinRow = new HBoxContainer();
        coinRow.AddThemeConstantOverride("separation", 5);
        coinPill.AddChild(coinRow);
        coinRow.AddChild(GothicUiTheme.CreatePixelIcon("icon_coin.png", new Vector2(14, 14)));
        _coinsLabel = new Label { Text = "0 G" };
        GothicUiTheme.StyleLabel(_coinsLabel, 12, GothicUiTheme.TextGold, 2);
        coinRow.AddChild(_coinsLabel);

        var resetBtn = GothicUiTheme.CreateGothicButton("重置档", 9);
        resetBtn.CustomMinimumSize = new Vector2(56, 22);
        resetBtn.Pressed += () => GameManager.Instance.ResetSave();
        header.AddChild(resetBtn);

        // 主体两栏
        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 10);
        mainVBox.AddChild(body);

        // 左侧栏：猎人呼吸展示台 + 出击关卡
        var leftPanel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(218, 0),
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            ClipContents = true
        };
        leftPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.PanelGothic(8, 6));
        body.AddChild(leftPanel);

        var leftVBox = new VBoxContainer();
        leftVBox.AddThemeConstantOverride("separation", 5);
        leftPanel.AddChild(leftVBox);

        // 猎人实时动态展示框
        var heroCard = new PanelContainer { CustomMinimumSize = new Vector2(0, 68) };
        heroCard.AddThemeStyleboxOverride("panel", GothicUiTheme.PanelCard(6, 4));
        leftVBox.AddChild(heroCard);

        var heroRow = new HBoxContainer();
        heroRow.AddThemeConstantOverride("separation", 6);
        heroCard.AddChild(heroRow);

        _heroPreview = new TextureRect
        {
            Texture = _idleFrames != null && _idleFrames.Length > 0
                ? _idleFrames[0]
                : PixelArtFactory.GetPlayerFrame(0),
            CustomMinimumSize = new Vector2(62, 60),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = TextureFilterEnum.Nearest
        };
        heroRow.AddChild(_heroPreview);

        var heroInfo = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        heroInfo.AddThemeConstantOverride("separation", 2);
        heroRow.AddChild(heroInfo);

        var heroName = new Label { Text = "余烬猎人", ClipText = true };
        GothicUiTheme.StyleLabel(heroName, 11, GothicUiTheme.TextGold, 2);
        heroInfo.AddChild(heroName);

        _heroStatsLabel = new Label { Text = "生命 100 | 小刀 Lv.1", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        GothicUiTheme.StyleLabel(_heroStatsLabel, 9, GothicUiTheme.TextPrimary, 2);
        heroInfo.AddChild(_heroStatsLabel);

        // 选关标题
        var stageTitle = new Label { Text = "▸ 选择突击层数" };
        GothicUiTheme.StyleLabel(stageTitle, 10, GothicUiTheme.TextEmber, 2);
        leftVBox.AddChild(stageTitle);

        var stageScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        leftVBox.AddChild(stageScroll);

        _stagesBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _stagesBox.AddThemeConstantOverride("separation", 4);
        stageScroll.AddChild(_stagesBox);

        // 右侧栏：铸铁军械库与强化
        var rightPanel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipContents = true
        };
        rightPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.PanelGothic(8, 6));
        body.AddChild(rightPanel);

        var rightVBox = new VBoxContainer();
        rightVBox.AddThemeConstantOverride("separation", 6);
        rightPanel.AddChild(rightVBox);

        var armoryTitle = new Label { Text = "▸ 铸铁军械库与属性锻造" };
        GothicUiTheme.StyleLabel(armoryTitle, 11, GothicUiTheme.TextGold, 2);
        rightVBox.AddChild(armoryTitle);

        _armoryBox = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        _armoryBox.AddThemeConstantOverride("separation", 5);
        rightVBox.AddChild(_armoryBox);

        // 底部精致键位条
        var footer = new Label
        {
            Text = "WASD/方向键 移动  ·  J/左键 射击(按住锁朝向走射)  ·  K/右键 小刀高击退  ·  R 换弹  ·  Q/1/2 切枪",
            HorizontalAlignment = HorizontalAlignment.Center,
            ClipText = true
        };
        GothicUiTheme.StyleLabel(footer, 9, GothicUiTheme.TextMuted, 2);
        mainVBox.AddChild(footer);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;

        // 驱动展示台里的 6 帧猎人呼吸与护目镜流光
        if (_idleFrames != null && _idleFrames.Length > 0 && _heroPreview != null)
        {
            _idleTimer += dt;
            if (_idleTimer >= 0.13f)
            {
                _idleTimer = 0f;
                _idleIdx = (_idleIdx + 1) % _idleFrames.Length;
                _heroPreview.Texture = _idleFrames[_idleIdx];
            }
        }

        // 飘浮火星粒子
        for (int i = 0; i < _embers.Count; i++)
        {
            var (mote, vx, vy, phase) = _embers[i];
            Vector2 p = mote.Position;
            p.X += (vx + MathF.Sin(_time * 2.1f + phase) * 6f) * dt;
            p.Y += vy * dt;
            if (p.Y < -4f) p.Y = 364f;
            if (p.X < -4f) p.X = 644f;
            mote.Position = p;
        }
    }

    private void RefreshAll()
    {
        var gm = GameManager.Instance;
        _coinsLabel.Text = $"{gm.Save.Coins} G";
        _heroStatsLabel.Text = $"生命 {gm.GetPlayerMaxHp()}  |  已解锁 {gm.GetUnlockedGuns().Count} 枪\n最高进度 1-{gm.Save.HighestUnlockedStage}";

        ClearChildren(_stagesBox);
        foreach (var stage in GameCatalog.Stages)
        {
            bool unlocked = stage.StageNumber <= gm.Save.HighestUnlockedStage;
            bool isFrontier = stage.StageNumber == gm.Save.HighestUnlockedStage;
            string labelText = unlocked
                ? $"{(isFrontier ? "★" : "▸")} {stage.StageName}  (×{stage.EnemyHpMultiplier:0.0} | +{stage.ClearBonusCoins}G)"
                : $"[封印] {stage.StageName}";

            var btn = GothicUiTheme.CreateGothicButton(labelText, 9, accentEmber: isFrontier);
            btn.Disabled = !unlocked;
            btn.Alignment = HorizontalAlignment.Left;
            btn.ClipText = true;
            btn.CustomMinimumSize = new Vector2(0, 29);
            btn.SizeFlagsHorizontal = SizeFlags.ExpandFill;

            int stageNum = stage.StageNumber;
            btn.Pressed += () => gm.StartStage(stageNum);
            _stagesBox.AddChild(btn);
        }

        ClearChildren(_armoryBox);

        foreach (var gun in GameCatalog.Guns)
        {
            string iconFile = gun.Id == "m4a1" ? "icon_m4a1.png" : "icon_pistol.png";
            bool unlocked = gm.IsGunUnlocked(gun.Id);
            if (!unlocked)
            {
                AddArmoryRow(
                    iconFile,
                    $"{gun.DisplayName}  [未解锁]",
                    $"全自动连发 · 暴击 {Mathf.RoundToInt(gun.CritChance * 100f)}% (1.5×) · 弹匣 {gun.MagazineSize}",
                    $"解锁 {gun.UnlockCost}G",
                    gm.Save.Coins >= gun.UnlockCost,
                    () => gm.TryUnlockGun(gun.Id),
                    highlightBuy: true
                );
            }
            else
            {
                int lv = gm.GetGunLevel(gun.Id);
                int dmg = gun.GetDamage(lv);
                int cost = gun.GetUpgradeCost(lv);
                int maxRes = gun.GetMaxReserve(lv);
                string ammoInfo = maxRes < 0 ? "无限备弹" : $"备弹 {maxRes}";
                AddArmoryRow(
                    iconFile,
                    $"{gun.DisplayName}  Lv.{lv}",
                    $"伤害 {dmg}(+{gun.DamagePerLevel}) · 暴击 {Mathf.RoundToInt(gun.CritChance * 100f)}% · {ammoInfo}",
                    $"强化 {cost}G",
                    gm.Save.Coins >= cost,
                    () => gm.TryUpgradeGun(gun.Id)
                );
            }
        }

        var melee = GameCatalog.DefaultMelee;
        int mLv = gm.Save.MeleeLevel;
        int mCost = melee.GetUpgradeCost(mLv);
        AddArmoryRow(
            "icon_knife.png",
            $"{melee.DisplayName} (常驻近战)  Lv.{mLv}",
            $"伤害 {melee.GetDamage(mLv)}(+{melee.DamagePerLevel}) · 暴击 {Mathf.RoundToInt(melee.CritChance * 100f)}% ({melee.CritMultiplier:0.0}×) · 高击退",
            $"强化 {mCost}G",
            gm.Save.Coins >= mCost,
            () => gm.TryUpgradeMelee()
        );

        int hpLv = gm.Save.PlayerHpLevel;
        int hpCost = gm.GetHpUpgradeCost();
        AddArmoryRow(
            "icon_armor.png",
            $"余烬防护甲 (最大生命)  Lv.{hpLv}",
            $"当前最大生命 {gm.GetPlayerMaxHp()} HP  ·  每级 +20 HP",
            $"强化 {hpCost}G",
            gm.Save.Coins >= hpCost,
            () => gm.TryUpgradeHp()
        );
    }

    private void AddArmoryRow(
        string iconFile,
        string title,
        string subtitle,
        string btnText,
        bool canAfford,
        Action onClick,
        bool highlightBuy = false)
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", highlightBuy ? GothicUiTheme.PanelEmber(7, 5) : GothicUiTheme.PanelCard(7, 5));

        var hbox = new HBoxContainer();
        hbox.AddThemeConstantOverride("separation", 8);
        panel.AddChild(hbox);

        // 武器/装备专属高精像素图标槽（加宽至 64x34 清晰展示 72x36 军械细节）
        var iconSlot = new PanelContainer { CustomMinimumSize = new Vector2(64, 34) };
        iconSlot.AddThemeStyleboxOverride("panel", GothicUiTheme.PanelCard(3, 3));
        iconSlot.AddChild(GothicUiTheme.CreatePixelIcon(iconFile, new Vector2(56, 28)));
        hbox.AddChild(iconSlot);

        var textCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        textCol.AddThemeConstantOverride("separation", 2);
        hbox.AddChild(textCol);

        var tLbl = new Label { Text = title, ClipText = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        GothicUiTheme.StyleLabel(tLbl, 11, highlightBuy ? GothicUiTheme.TextGold : GothicUiTheme.TextPrimary, 2);
        textCol.AddChild(tLbl);

        var sLbl = new Label
        {
            Text = subtitle,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        GothicUiTheme.StyleLabel(sLbl, 9, GothicUiTheme.TextMuted, 2);
        textCol.AddChild(sLbl);

        var btn = GothicUiTheme.CreateGothicButton(btnText, 10, accentEmber: highlightBuy && canAfford);
        btn.Disabled = !canAfford;
        btn.CustomMinimumSize = new Vector2(78, 30);
        btn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        btn.Pressed += onClick;
        hbox.AddChild(btn);

        _armoryBox.AddChild(panel);
    }

    private static void ClearChildren(Node container)
    {
        foreach (Node child in container.GetChildren())
            child.QueueFree();
    }
}
