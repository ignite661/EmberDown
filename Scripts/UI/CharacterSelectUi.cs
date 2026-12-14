using System;
using System.Collections.Generic;
using EmberDown.Autoloads;
using EmberDown.Data;
using EmberDown.Utils;
using Godot;

namespace EmberDown.UI;

/// <summary>
/// EmberDown 零 AI 味 · 电影级全屏画卷选人界面（与主菜单同一套墨染古铜雕版美学）：
/// - 100% 全屏 16:9 伪动态油画/海报舞台（原生 UV 呼吸 + 披风微风 + 余烬/星尘粒子）
/// - 左翼无缝羽化墨纱底幕 + 无框雕版宋体角色档案（零圆角方框、零 Unicode 符号、零硬黑描边）
/// - 底部居中 4 枚锻铁切角鎏金槽位 + 右下齐平精雕曜石「启程」铭牌
/// </summary>
public partial class CharacterSelectUi : Control
{
    public event Action RequestReturnTitle;

    private readonly List<PanelContainer> _slotFrames = new();
    private readonly List<StyleBoxTexture> _slotNormalStyles = new();
    private readonly List<StyleBoxTexture> _slotSelectedStyles = new();

    private Control _posterPivot;
    private TextureRect _posterRect;
    private ShaderMaterial _posterShaderMat;
    private CpuParticles2D _sparkParticles;
    private CpuParticles2D _glowParticles;

    private Control _liveStage;
    private TextureRect _liveSpriteRect;
    private TextureRect _lockedStageBadge;
    private Label _stageStatusLabel;

    private Control _infoDossier;
    private Label _nameLabel;
    private TextureRect _nameDivider;
    private Label _hpValLabel;
    private Label _dashValLabel;
    private Label _roleValLabel;
    private Label _taglineLabel;
    private HBoxContainer _weaponsStrip;
    private Label _passiveTitleLabel;
    private Label _passiveDescLabel;

    private Button _startBtn;
    private TextureRect _startSigil;

    private int _selectedIndex;
    private CharacterData _currentChar;
    private Texture2D[] _activeIdleFrames;
    private float _idleTimer;
    private int _idleIdx;
    private float _time;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ClipContents = true;

        GameCatalog.EnsureInitialized();

        BuildFullScreenPosterStage();
        BuildLeftFloatingCard();
        BuildBottomSlotsAndConfirm();

        string savedId = GameManager.Instance?.Save?.SelectedCharacterId ?? "ash";
        int initIdx = 0;
        for (int i = 0; i < GameCatalog.Characters.Count; i++)
        {
            if (GameCatalog.Characters[i].Id == savedId)
            {
                initIdx = i;
                break;
            }
        }
        SelectSlot(initIdx, playSfx: false);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;

        if (key.Keycode == Key.Left || key.Keycode == Key.A)
        {
            int next = (_selectedIndex - 1 + GameCatalog.Characters.Count) % GameCatalog.Characters.Count;
            SelectSlot(next, playSfx: true);
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.Right || key.Keycode == Key.D)
        {
            int next = (_selectedIndex + 1) % GameCatalog.Characters.Count;
            SelectSlot(next, playSfx: true);
            GetViewport().SetInputAsHandled();
        }
        else if ((key.Keycode == Key.Enter || key.Keycode == Key.KpEnter) && _currentChar != null && _currentChar.IsPlayable)
        {
            OnStartPressed();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.Escape)
        {
            AudioManager.Instance?.PlaySfx("ui_click", 0.04f, -7f);
            RequestReturnTitle?.Invoke();
            GetViewport().SetInputAsHandled();
        }
    }

    private void BuildFullScreenPosterStage()
    {
        var voidBg = new ColorRect { Color = new Color("#09070f") };
        voidBg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(voidBg);

        // 兜底暗夜血月实景底图（仅在未放专属全屏海报时显露）
        var skyTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/background.png");
        if (skyTex != null)
        {
            var sky = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                TextureFilter = TextureFilterEnum.Nearest,
                Modulate = new Color(0.68f, 0.62f, 0.78f, 0.72f),
                MouseFilter = MouseFilterEnum.Ignore
            };
            sky.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            sky.Texture = skyTex;
            AddChild(sky);
        }

        var graveTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/graveyard.png");
        if (graveTex != null)
        {
            var grave = GothicUiTheme.CreateSizedTextureRect(
                graveTex,
                new Vector2(0, 176),
                new Vector2(640, 184),
                TextureRect.StretchModeEnum.KeepAspectCovered,
                TextureFilterEnum.Nearest);
            grave.Modulate = new Color(0.48f, 0.44f, 0.62f, 0.78f);
            AddChild(grave);
        }

        // ==================== 全屏 16:9 伪动态海报层 ====================
        _posterPivot = new Control
        {
            Position = Vector2.Zero,
            Size = new Vector2(640, 360),
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(_posterPivot);

        _posterShaderMat = CreatePosterLivingMaterial();
        _posterRect = GothicUiTheme.CreateSizedTextureRect(
            null,
            Vector2.Zero,
            new Vector2(640, 360),
            TextureRect.StretchModeEnum.KeepAspectCovered,
            TextureFilterEnum.Linear);
        _posterRect.Material = _posterShaderMat;
        _posterPivot.AddChild(_posterRect);

        // ==================== 海报未就绪时的极简动态像素立绘舞台 ====================
        _liveStage = new Control
        {
            Position = new Vector2(332, 46),
            Size = new Vector2(260, 232),
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(_liveStage);

        var groundShadow = GothicUiTheme.CreateSizedTextureRect(
            PixelArtFactory.GetShadowTexture(48, 12),
            new Vector2(68, 198),
            new Vector2(124, 24),
            TextureRect.StretchModeEnum.Scale,
            TextureFilterEnum.Nearest);
        groundShadow.Modulate = new Color(1f, 1f, 1f, 0.80f);
        _liveStage.AddChild(groundShadow);

        _liveSpriteRect = GothicUiTheme.CreateSizedTextureRect(
            null,
            new Vector2(28, 16),
            new Vector2(204, 204),
            TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilterEnum.Nearest);
        _liveStage.AddChild(_liveSpriteRect);

        _lockedStageBadge = GothicUiTheme.CreateSizedTextureRect(
            null,
            new Vector2(92, 74),
            new Vector2(76, 76),
            TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilterEnum.Nearest);
        _lockedStageBadge.Visible = false;
        _liveStage.AddChild(_lockedStageBadge);

        _stageStatusLabel = new Label
        {
            Position = new Vector2(30, 164),
            Size = new Vector2(200, 18),
            HorizontalAlignment = HorizontalAlignment.Center,
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(_stageStatusLabel, 10, new Color("#c2bacd", 0.88f), glyphSpacing: 3);
        _liveStage.AddChild(_stageStatusLabel);

        // ==================== 角色专属加色发光粒子层 ====================
        BuildLivingParticles();

        // 左翼无缝羽化墨纱底幕（彻底取代半透明圆角方框，右侧平滑归零毫无切边！）
        var veilTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Gothic/dossier_veil_left.png");
        if (veilTex != null)
            AddChild(GothicUiTheme.CreateSizedTextureRect(veilTex, Vector2.Zero, new Vector2(316f, 360f)));

        // 左上角电影级极简「返回」入口（定制渐隐圣金细针 + 雕版宋体，零 ASCII 符号 ‹）
        var backRow = new Control
        {
            Position = new Vector2(18, 14),
            Size = new Vector2(76, 20),
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(backRow);

        var needleTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Title/hint_needle_left.png");
        TextureRect backNeedle = null;
        if (needleTex != null)
        {
            backNeedle = GothicUiTheme.CreateSizedTextureRect(needleTex, new Vector2(0, 7), new Vector2(18, 5));
            backNeedle.Modulate = new Color(1f, 1f, 1f, 0.78f);
            backRow.AddChild(backNeedle);
        }

        var backBtn = new Button
        {
            Text = "返回",
            Position = new Vector2(22, 0),
            Size = new Vector2(52, 20),
            Alignment = HorizontalAlignment.Left,
            FocusMode = FocusModeEnum.None,
            Flat = true,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            TextureFilter = TextureFilterEnum.Linear
        };
        var emptyStyle = new StyleBoxEmpty();
        backBtn.AddThemeStyleboxOverride("normal", emptyStyle);
        backBtn.AddThemeStyleboxOverride("hover", emptyStyle);
        backBtn.AddThemeStyleboxOverride("pressed", emptyStyle);
        backBtn.AddThemeStyleboxOverride("focus", emptyStyle);
        var bFont = GothicUiTheme.GetSerifMenuFont(extraGlyphSpacing: 3);
        if (bFont != null)
            backBtn.AddThemeFontOverride("font", bFont);
        backBtn.AddThemeFontSizeOverride("font_size", 10);
        backBtn.AddThemeColorOverride("font_color", new Color("#d2cbc4", 0.82f));
        backBtn.AddThemeColorOverride("font_hover_color", new Color("#f8e0ae", 1f));
        backBtn.AddThemeColorOverride("font_pressed_color", new Color("#ffae52", 1f));
        backBtn.AddThemeConstantOverride("outline_size", 0);
        backBtn.MouseEntered += () =>
        {
            AudioManager.Instance?.PlaySfx("ui_hover", 0.05f, -12f);
            if (backNeedle != null)
            {
                var tw = CreateTween();
                tw.SetParallel(true);
                tw.TweenProperty(backNeedle, "position:x", -3f, 0.14f);
                tw.TweenProperty(backNeedle, "modulate:a", 1f, 0.14f);
            }
        };
        backBtn.MouseExited += () =>
        {
            if (backNeedle != null)
            {
                var tw = CreateTween();
                tw.SetParallel(true);
                tw.TweenProperty(backNeedle, "position:x", 0f, 0.14f);
                tw.TweenProperty(backNeedle, "modulate:a", 0.78f, 0.14f);
            }
        };
        backBtn.Pressed += () =>
        {
            AudioManager.Instance?.PlaySfx("ui_click", 0.04f, -7f);
            RequestReturnTitle?.Invoke();
        };
        backRow.AddChild(backBtn);

        // 右上角极克制 Cinzel 微标（与主菜单右下角版本号同源克制美学）
        var f11Hint = new Label
        {
            Text = "F11",
            Position = new Vector2(602, 12),
            Size = new Vector2(26, 12),
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(f11Hint, 7, new Color("#bab8c6", 0.52f), glyphSpacing: 1, useCinzel: true);
        AddChild(f11Hint);
    }

    private void BuildLeftFloatingCard()
    {
        // 无方框无圆角电影级左翼角色档案（直接浮于左侧墨染羽化底幕之上！）
        _infoDossier = new Control
        {
            Position = new Vector2(32, 66),
            Size = new Vector2(248, 206),
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(_infoDossier);

        var col = new VBoxContainer
        {
            Position = Vector2.Zero,
            Size = new Vector2(248, 206),
            MouseFilter = MouseFilterEnum.Ignore
        };
        col.AddThemeConstantOverride("separation", 6);
        _infoDossier.AddChild(col);

        // 1. 雕版宋体角色大名
        _nameLabel = new Label { Text = "灰烬", MouseFilter = MouseFilterEnum.Ignore };
        GothicUiTheme.StyleCinemaLabel(_nameLabel, 22, new Color("#f6d294"), glyphSpacing: 5);
        col.AddChild(_nameLabel);

        // 2. 左锚渐隐古铜雕花细线
        _nameDivider = GothicUiTheme.CreateOrnamentIcon(
            "res://Assets/Sprites/UI/Gothic/ornament_divider_left.png",
            new Vector2(188, 7),
            TextureRect.StretchModeEnum.Scale);
        _nameDivider.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        col.AddChild(_nameDivider);

        // 3. 精炼属性一行（哥特红晶微标 + 数值 | 闪避 | 定位，彻底去除 Unicode ♥）
        var metaRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        metaRow.AddThemeConstantOverride("separation", 6);
        col.AddChild(metaRow);

        metaRow.AddChild(GothicUiTheme.CreateOrnamentIcon("res://Assets/Sprites/UI/Gothic/icon_hp_drop.png", new Vector2(10, 10)));

        _hpValLabel = new Label { Text = "6", MouseFilter = MouseFilterEnum.Ignore };
        GothicUiTheme.StyleCinemaLabel(_hpValLabel, 9, new Color("#f2e8da"), glyphSpacing: 1, useCinzel: true);
        metaRow.AddChild(_hpValLabel);

        metaRow.AddChild(CreateVerticalHairline());

        _dashValLabel = new Label { Text = "战术翻滚", MouseFilter = MouseFilterEnum.Ignore };
        GothicUiTheme.StyleCinemaLabel(_dashValLabel, 9, new Color("#e2dad0"), glyphSpacing: 1);
        metaRow.AddChild(_dashValLabel);

        metaRow.AddChild(CreateVerticalHairline());

        _roleValLabel = new Label { Text = "均衡", MouseFilter = MouseFilterEnum.Ignore };
        GothicUiTheme.StyleCinemaLabel(_roleValLabel, 9, new Color("#e8c88c"), glyphSpacing: 1);
        metaRow.AddChild(_roleValLabel);

        // 4. 人物短句
        _taglineLabel = new Label
        {
            Text = "进退有度的武装行者。",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(238, 0),
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(_taglineLabel, 10, new Color("#cec6be", 0.92f), glyphSpacing: 1);
        col.AddChild(_taglineLabel);

        // 5. 三武装微缩曜石铭牌行
        _weaponsStrip = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _weaponsStrip.AddThemeConstantOverride("separation", 5);
        col.AddChild(_weaponsStrip);

        // 6. 特性区块（定制哥特鎏金菱锋星芒 + 标题与描述，零 Unicode ◆）
        var passiveBox = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        passiveBox.AddThemeConstantOverride("separation", 2);
        col.AddChild(passiveBox);

        var passiveHeader = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        passiveHeader.AddThemeConstantOverride("separation", 5);
        passiveBox.AddChild(passiveHeader);

        passiveHeader.AddChild(GothicUiTheme.CreateOrnamentIcon("res://Assets/Sprites/UI/Title/menu_cursor_sigil.png", new Vector2(9, 9)));

        _passiveTitleLabel = new Label { Text = "快刀断换", MouseFilter = MouseFilterEnum.Ignore };
        GothicUiTheme.StyleCinemaLabel(_passiveTitleLabel, 9, new Color("#f2cf88"), glyphSpacing: 2);
        passiveHeader.AddChild(_passiveTitleLabel);

        _passiveDescLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(236, 0),
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(_passiveDescLabel, 9, new Color("#d2cbc4", 0.88f), glyphSpacing: 0);
        passiveBox.AddChild(_passiveDescLabel);
    }

    private static Control CreateVerticalHairline()
    {
        var holder = new CenterContainer
        {
            CustomMinimumSize = new Vector2(4, 11),
            MouseFilter = MouseFilterEnum.Ignore
        };
        holder.AddChild(new ColorRect
        {
            CustomMinimumSize = new Vector2(1, 8),
            Color = new Color("#b89c72", 0.45f),
            MouseFilter = MouseFilterEnum.Ignore
        });
        return holder;
    }

    private void BuildBottomSlotsAndConfirm()
    {
        // 底部居中 4 枚锻铁切角角色槽（与底部视觉水平线浑然一体）
        var slotsRow = new HBoxContainer
        {
            Position = new Vector2(198, 294),
            Size = new Vector2(244, 50),
            Alignment = BoxContainer.AlignmentMode.Center
        };
        slotsRow.AddThemeConstantOverride("separation", 10);
        AddChild(slotsRow);

        for (int i = 0; i < GameCatalog.Characters.Count; i++)
        {
            var ch = GameCatalog.Characters[i];
            int idx = i;

            var normalStyle = GothicUiTheme.PanelSlotFrame(selected: false, pad: 4);
            var selectedStyle = GothicUiTheme.PanelSlotFrame(selected: true, pad: 4);
            _slotNormalStyles.Add(normalStyle);
            _slotSelectedStyles.Add(selectedStyle);

            var frame = new PanelContainer
            {
                CustomMinimumSize = new Vector2(46, 46),
                SizeFlagsVertical = SizeFlags.ShrinkEnd,
                TextureFilter = TextureFilterEnum.Linear
            };
            frame.AddThemeStyleboxOverride("panel", normalStyle);
            slotsRow.AddChild(frame);
            _slotFrames.Add(frame);

            var btn = new Button
            {
                Flat = true,
                FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = CursorShape.PointingHand,
                CustomMinimumSize = new Vector2(38, 38)
            };
            var empty = new StyleBoxEmpty();
            btn.AddThemeStyleboxOverride("normal", empty);
            btn.AddThemeStyleboxOverride("hover", empty);
            btn.AddThemeStyleboxOverride("pressed", empty);
            btn.AddThemeStyleboxOverride("focus", empty);

            var icon = GothicUiTheme.CreatePixelIcon(ch.AvatarIcon, new Vector2(38, 38));
            icon.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            icon.MouseFilter = MouseFilterEnum.Ignore;
            if (!ch.IsPlayable)
                icon.Modulate = new Color(0.56f, 0.54f, 0.64f, 0.85f);
            btn.AddChild(icon);

            btn.MouseEntered += () => AudioManager.Instance?.PlaySfx("ui_hover", 0.06f, -12f);
            btn.Pressed += () => SelectSlot(idx, playSfx: true);
            frame.AddChild(btn);
        }

        // 右下齐平精雕曜石「启程」铭牌（与底部角色槽共享地平线，不再悬空遮挡海报右侧主体！）
        _startBtn = GothicUiTheme.CreateGothicButton("启程", 12, accentEmber: true, glyphSpacing: 6);
        _startBtn.Position = new Vector2(512, 300);
        _startBtn.Size = new Vector2(102, 34);
        _startBtn.Pressed += OnStartPressed;
        AddChild(_startBtn);

        var sigilTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Title/menu_cursor_sigil.png");
        _startSigil = GothicUiTheme.CreateSizedTextureRect(
            sigilTex,
            new Vector2(522, 311),
            new Vector2(12, 12),
            TextureRect.StretchModeEnum.KeepAspectCentered);
        _startSigil.PivotOffset = new Vector2(6f, 6f);
        AddChild(_startSigil);
    }

    private void SelectSlot(int index, bool playSfx)
    {
        if (index < 0 || index >= GameCatalog.Characters.Count)
            return;

        _selectedIndex = index;
        _currentChar = GameCatalog.Characters[index];

        if (playSfx)
            AudioManager.Instance?.PlaySfx("ui_click", 0.04f, -7f);

        for (int i = 0; i < _slotFrames.Count; i++)
        {
            bool selected = i == _selectedIndex;
            var ch = GameCatalog.Characters[i];
            _slotFrames[i].AddThemeStyleboxOverride("panel", selected ? _slotSelectedStyles[i] : _slotNormalStyles[i]);
            _slotFrames[i].Modulate = selected
                ? Colors.White
                : (ch.IsPlayable ? new Color(0.76f, 0.74f, 0.82f) : new Color(0.56f, 0.54f, 0.64f));
        }

        // 更新左翼角色档案情报
        Color displayAccent = _currentChar.IsPlayable
            ? new Color("#f6d294")
            : (_currentChar.Id == "swordsman" ? new Color("#a8dcff") : new Color("#9b95a8"));
        _nameLabel.Text = _currentChar.DisplayName;
        GothicUiTheme.StyleCinemaLabel(_nameLabel, 22, displayAccent, glyphSpacing: 5);

        _hpValLabel.Text = _currentChar.BaseMaxHp > 0 ? $"{_currentChar.BaseMaxHp}" : "—";
        _dashValLabel.Text = _currentChar.DashName;
        _roleValLabel.Text = _currentChar.RoleTag;
        _taglineLabel.Text = _currentChar.Tagline;

        RebuildWeaponsStrip(_currentChar);

        _passiveTitleLabel.Text = _currentChar.PassiveTitle;
        _passiveDescLabel.Text = _currentChar.PassiveDesc;

        // 电影级轻柔滑入淡现
        _infoDossier.Modulate = new Color(1f, 1f, 1f, 0f);
        _infoDossier.Position = new Vector2(24, 66);
        var tw = CreateTween();
        tw.SetParallel(true);
        tw.TweenProperty(_infoDossier, "modulate:a", 1f, 0.20f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(_infoDossier, "position:x", 32f, 0.22f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);

        RefreshStageVisual(_currentChar);

        if (_currentChar.IsPlayable)
        {
            _startBtn.Disabled = false;
            _startBtn.Text = "启程";
            if (_startSigil != null) _startSigil.Visible = true;
            GameManager.Instance?.SelectCharacter(_currentChar.Id);
        }
        else
        {
            _startBtn.Disabled = true;
            _startBtn.Text = string.IsNullOrEmpty(_currentChar.LockedHint) ? "未解锁" : _currentChar.LockedHint;
            if (_startSigil != null) _startSigil.Visible = false;
        }
    }

    private void RebuildWeaponsStrip(CharacterData ch)
    {
        foreach (Node child in _weaponsStrip.GetChildren())
            child.QueueFree();

        AddCompactWeaponChip(ch.PrimaryWeaponIcon, ch.PrimaryWeaponName, ch.IsPlayable);
        AddCompactWeaponChip(ch.SecondaryWeaponIcon, ch.SecondaryWeaponName, ch.IsPlayable);
        AddCompactWeaponChip(ch.SpecialWeaponIcon, ch.SpecialWeaponName, ch.IsPlayable);
    }

    private void AddCompactWeaponChip(string iconFile, string weaponName, bool playable)
    {
        var tray = new PanelContainer
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        tray.AddThemeStyleboxOverride(
            "panel",
            GothicUiTheme.PanelObsidianFrame(
                new Color(playable ? "#7c694e" : "#4b4658", 0.56f),
                padX: 5,
                padY: 3,
                bgAlpha: 0.62f));
        _weaponsStrip.AddChild(tray);

        var box = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 4);
        tray.AddChild(box);

        var icon = GothicUiTheme.CreatePixelIcon(iconFile, new Vector2(26, 13));
        if (!playable)
            icon.Modulate = new Color(0.65f, 0.62f, 0.72f, 0.80f);
        box.AddChild(icon);

        string shortName = weaponName.Split(' ')[0];
        var lbl = new Label { Text = shortName, MouseFilter = MouseFilterEnum.Ignore };
        GothicUiTheme.StyleCinemaLabel(lbl, 9, playable ? new Color("#eae2d8") : new Color("#8e889b"), glyphSpacing: 0);
        box.AddChild(lbl);
    }

    private void RefreshStageVisual(CharacterData ch)
    {
        _activeIdleFrames = null;
        _idleTimer = 0f;
        _idleIdx = 0;

        Texture2D poster = !string.IsNullOrEmpty(ch.PosterPath)
            ? PixelArtFactory.LoadExternalTexture(ch.PosterPath)
            : null;

        if (poster != null)
        {
            _posterRect.Texture = poster;
            _posterPivot.Visible = true;
            _posterPivot.Modulate = new Color(1f, 1f, 1f, 0f);
            var ptw = CreateTween();
            ptw.TweenProperty(_posterPivot, "modulate:a", 1f, 0.24f);
            _liveStage.Visible = false;
            ApplyCharacterAtmosphere(ch.Id);
            return;
        }

        ApplyCharacterAtmosphere(ch.Id);
        _posterPivot.Visible = false;
        _liveStage.Visible = true;

        if (!string.IsNullOrEmpty(ch.IdleSheetPath) && ch.IdleFrameCount > 0)
            _activeIdleFrames = PixelArtFactory.LoadExternalSpriteSheet(ch.IdleSheetPath, ch.IdleFrameCount);

        if (_activeIdleFrames != null && _activeIdleFrames.Length > 0)
        {
            _liveSpriteRect.Texture = _activeIdleFrames[0];
            _liveSpriteRect.Visible = true;
            _lockedStageBadge.Visible = false;
            _stageStatusLabel.Visible = false;

            _liveSpriteRect.Modulate = new Color(1f, 1f, 1f, 0f);
            var stw = CreateTween();
            stw.TweenProperty(_liveSpriteRect, "modulate:a", 1f, 0.18f);
        }
        else
        {
            _liveSpriteRect.Visible = false;
            _lockedStageBadge.Texture = PixelArtFactory.LoadExternalTexture($"res://Assets/Sprites/UI/{ch.AvatarIcon}");
            _lockedStageBadge.Visible = true;
            _lockedStageBadge.Modulate = new Color(0.75f, 0.72f, 0.84f, 0.82f);

            _stageStatusLabel.Text = string.IsNullOrEmpty(ch.LockedHint) ? "尚未开启" : ch.LockedHint;
            _stageStatusLabel.Visible = true;
        }
    }

    private void OnStartPressed()
    {
        if (_currentChar == null || !_currentChar.IsPlayable)
            return;
        GameManager.Instance?.StartRun(_currentChar.Id);
    }

    private static ShaderMaterial CreatePosterLivingMaterial()
    {
        var shader = new Shader
        {
            Code = @"
shader_type canvas_item;

uniform float u_time = 0.0;
uniform float u_glow_mode = 0.0; // 0.0 = 灰烬(暖橙余烬呼吸), 1.0 = 剑士(星海蓝紫闪烁)
varying vec4 v_modulate;

void vertex() {
    v_modulate = COLOR;
}

void fragment() {
    vec2 uv = UV;

    // 1. 角色局部规律呼吸（聚焦右侧人物胸肩区域，四周与月影保持沉稳不晃）
    float breathWave = sin(u_time * 1.45);
    vec2 bodyCenter = vec2(0.70, 0.58);
    float bodyDist = length((uv - bodyCenter) * vec2(1.35, 1.05));
    float bodyMask = 1.0 - smoothstep(0.08, 0.48, bodyDist);

    // 呼吸时胸肩微微起伏 + 极轻幅扩张，模拟规律呼吸感
    uv.y += breathWave * 0.0038 * bodyMask;
    uv -= (uv - bodyCenter) * (breathWave * 0.0055 * bodyMask);

    // 2. 左侧飘逸围巾 / 星光披风的柔和微风律动（丝滑波纹，绝不抽搐）
    float clothX = 1.0 - smoothstep(0.02, 0.62, uv.x);
    float clothY = smoothstep(0.16, 0.55, uv.y);
    float clothMask = clothX * clothY;
    float wave1 = sin(uv.x * 9.5 + u_time * 1.85 + uv.y * 2.5);
    float wave2 = cos(uv.x * 5.2 - u_time * 1.15);
    uv.y += (wave1 * 0.0026 + wave2 * 0.0012) * clothMask;
    uv.x += wave1 * 0.0014 * clothMask;

    vec2 safeUv = clamp(uv, vec2(0.001), vec2(0.999));
    vec4 col = texture(TEXTURE, safeUv);

    // 3. 局部自发光元素呼吸脉冲（灰烬面甲与火星 / 剑士星云披风）
    float pulse = 0.5 + 0.5 * sin(u_time * 2.3 + uv.x * 4.0 - uv.y * 3.0);
    if (u_glow_mode < 0.5) {
        // 暖橙/绯红余烬区域轻微明暗燃烧感
        float emberMask = smoothstep(0.45, 0.85, col.r) * smoothstep(0.18, 0.45, col.r - col.b);
        col.rgb += vec3(0.18, 0.07, 0.01) * emberMask * (0.35 + 0.65 * pulse);
    } else {
        // 蓝青/靛紫星尘区域轻微星辉闪烁感
        float starMask = smoothstep(0.38, 0.82, col.b) * smoothstep(0.10, 0.36, col.b - col.r);
        float twinkle = 0.5 + 0.5 * sin(u_time * 3.1 + uv.x * 18.0 + uv.y * 14.0);
        col.rgb += vec3(0.04, 0.12, 0.22) * starMask * (0.30 + 0.70 * twinkle);
    }

    COLOR = col * v_modulate;
}
"
        };
        return new ShaderMaterial { Shader = shader };
    }

    private static ImageTexture CreateSoftGlowTexture(int size = 16)
    {
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float d = MathF.Sqrt(dx * dx + dy * dy);
                float a = MathF.Max(0f, 1f - d);
                a = a * a * a; // 柔亮核心 + 平滑外晕
                img.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        return ImageTexture.CreateFromImage(img);
    }

    private void BuildLivingParticles()
    {
        var glowTex = CreateSoftGlowTexture(16);
        var addMat = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };

        // 1. 前景灼热火星 / 星海微尘（高频灵动粒子）
        _sparkParticles = new CpuParticles2D
        {
            Position = new Vector2(360, 368),
            Texture = glowTex,
            TextureFilter = TextureFilterEnum.Linear,
            Material = addMat,
            Amount = 42,
            Lifetime = 3.8f,
            Preprocess = 3.0f,
            Randomness = 0.45f,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(340, 16),
            Direction = new Vector2(-0.55f, -1f),
            Spread = 32f,
            Gravity = new Vector2(-14f, -22f),
            InitialVelocityMin = 18f,
            InitialVelocityMax = 52f,
            ScaleAmountMin = 0.14f,
            ScaleAmountMax = 0.42f,
            ScaleAmountCurve = CreateParticleScaleCurve(),
            ColorRamp = CreateEmberGradient()
        };
        AddChild(_sparkParticles);

        // 2. 底层柔和热浪光斑 / 漂浮星雾（大颗粒低不透明氛围层）
        _glowParticles = new CpuParticles2D
        {
            Position = new Vector2(340, 376),
            Texture = glowTex,
            TextureFilter = TextureFilterEnum.Linear,
            Material = addMat,
            Amount = 14,
            Lifetime = 5.2f,
            Preprocess = 4.0f,
            Randomness = 0.5f,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(330, 18),
            Direction = new Vector2(-0.45f, -1f),
            Spread = 24f,
            Gravity = new Vector2(-8f, -10f),
            InitialVelocityMin = 10f,
            InitialVelocityMax = 24f,
            ScaleAmountMin = 1.2f,
            ScaleAmountMax = 2.6f,
            ScaleAmountCurve = CreateParticleScaleCurve(),
            ColorRamp = CreateEmberGlowGradient()
        };
        AddChild(_glowParticles);
    }

    private static Curve CreateParticleScaleCurve()
    {
        var c = new Curve();
        c.AddPoint(new Vector2(0f, 0.25f));
        c.AddPoint(new Vector2(0.22f, 1.0f));
        c.AddPoint(new Vector2(0.75f, 0.72f));
        c.AddPoint(new Vector2(1f, 0f));
        return c;
    }

    private static Gradient CreateEmberGradient()
    {
        var g = new Gradient();
        g.Offsets = new[] { 0f, 0.18f, 0.62f, 1f };
        g.Colors = new[]
        {
            new Color("#fff2b2", 0f),
            new Color("#ffae42", 0.92f),
            new Color("#ff4518", 0.68f),
            new Color("#8f1108", 0f)
        };
        return g;
    }

    private static Gradient CreateEmberGlowGradient()
    {
        var g = new Gradient();
        g.Offsets = new[] { 0f, 0.35f, 0.75f, 1f };
        g.Colors = new[]
        {
            new Color("#ff6a22", 0f),
            new Color("#ff5218", 0.16f),
            new Color("#c21c22", 0.10f),
            new Color("#660a14", 0f)
        };
        return g;
    }

    private static Gradient CreateStarlightGradient()
    {
        var g = new Gradient();
        g.Offsets = new[] { 0f, 0.20f, 0.65f, 1f };
        g.Colors = new[]
        {
            new Color("#e8f8ff", 0f),
            new Color("#8be2ff", 0.90f),
            new Color("#3b82f6", 0.62f),
            new Color("#2d1b69", 0f)
        };
        return g;
    }

    private static Gradient CreateStarlightGlowGradient()
    {
        var g = new Gradient();
        g.Offsets = new[] { 0f, 0.35f, 0.75f, 1f };
        g.Colors = new[]
        {
            new Color("#4cc9ff", 0f),
            new Color("#3898ff", 0.16f),
            new Color("#4c35c8", 0.10f),
            new Color("#140c3d", 0f)
        };
        return g;
    }

    private void ApplyCharacterAtmosphere(string charId)
    {
        bool isSwordsman = charId == "swordsman";
        _posterShaderMat?.SetShaderParameter("u_glow_mode", isSwordsman ? 1.0f : 0.0f);

        if (_sparkParticles != null)
        {
            _sparkParticles.ColorRamp = isSwordsman ? CreateStarlightGradient() : CreateEmberGradient();
            _sparkParticles.Gravity = isSwordsman ? new Vector2(-18f, -12f) : new Vector2(-14f, -24f);
            _sparkParticles.InitialVelocityMin = isSwordsman ? 12f : 18f;
            _sparkParticles.InitialVelocityMax = isSwordsman ? 36f : 54f;
        }

        if (_glowParticles != null)
        {
            _glowParticles.ColorRamp = isSwordsman ? CreateStarlightGlowGradient() : CreateEmberGlowGradient();
            _glowParticles.Gravity = isSwordsman ? new Vector2(-10f, -6f) : new Vector2(-8f, -11f);
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;

        // 1. 原生分辨率 UV 着色器驱动：规律人物呼吸 + 披风/围巾拂动 + 火星/星辉脉动（零像素吸附抖动！）
        if (_posterShaderMat != null && _posterPivot != null && _posterPivot.Visible)
        {
            _posterShaderMat.SetShaderParameter("u_time", _time);
        }

        // 2. 过渡期动态像素立绘呼吸帧
        if (_activeIdleFrames != null && _activeIdleFrames.Length > 0 && _liveSpriteRect.Visible)
        {
            _idleTimer += dt;
            if (_idleTimer >= 0.13f)
            {
                _idleTimer = 0f;
                _idleIdx = (_idleIdx + 1) % _activeIdleFrames.Length;
                _liveSpriteRect.Texture = _activeIdleFrames[_idleIdx];
            }
        }
        // 3. 右下启程铭牌的鎏金菱锋微呼吸脉冲
        if (_startSigil != null && _startSigil.Visible)
        {
            float s = 0.92f + 0.12f * (0.5f + 0.5f * MathF.Sin(_time * 3.2f));
            _startSigil.Scale = new Vector2(s, s);
        }
    }
}
