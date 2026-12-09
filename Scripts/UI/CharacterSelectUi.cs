using System;
using System.Collections.Generic;
using EmberDown.Autoloads;
using EmberDown.Data;
using EmberDown.Utils;
using Godot;

namespace EmberDown.UI;

/// <summary>
/// 杀戮尖塔 2 构图风格 · 极简克制选人界面：
/// - 100% 全屏 16:9 伪动态海报画布（支持缓慢呼吸缩放 + 轻鼠标视差 + 余烬火星；放入 poster_<id>.png 自动无缝接管）
/// - 左侧单张通透暗幕浮层卡（无厚重粗框，不抢海报风头：大名 / 生命与闪避 / 短句 / 三武装微缩行 / 特性）
/// - 底部居中 4 个纯净无字角色方块槽位 + 右侧利落确认启程按钮
/// </summary>
public partial class CharacterSelectUi : Control
{
    public event Action RequestReturnTitle;

    private readonly List<PanelContainer> _slotFrames = new();
    private readonly List<StyleBoxFlat> _slotNormalStyles = new();
    private readonly List<StyleBoxFlat> _slotSelectedStyles = new();

    private Control _posterPivot;
    private TextureRect _posterRect;
    private ShaderMaterial _posterShaderMat;
    private CpuParticles2D _sparkParticles;
    private CpuParticles2D _glowParticles;

    private Control _liveStage;
    private TextureRect _liveSpriteRect;
    private TextureRect _lockedStageBadge;
    private Label _stageStatusLabel;

    private PanelContainer _infoCard;
    private Label _nameLabel;
    private Label _metaLabel;
    private Label _taglineLabel;
    private HBoxContainer _weaponsStrip;
    private Label _passiveLabel;

    private Button _startBtn;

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
                Texture = skyTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                TextureFilter = TextureFilterEnum.Nearest,
                Modulate = new Color(0.68f, 0.62f, 0.78f, 0.72f)
            };
            sky.SetAnchorsPreset(LayoutPreset.FullRect);
            AddChild(sky);
        }

        var graveTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/graveyard.png");
        if (graveTex != null)
        {
            var grave = new TextureRect
            {
                Texture = graveTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                TextureFilter = TextureFilterEnum.Nearest,
                Position = new Vector2(0, 176),
                Size = new Vector2(640, 184),
                Modulate = new Color(0.48f, 0.44f, 0.62f, 0.78f)
            };
            AddChild(grave);
        }

        // ==================== 全屏 16:9 伪动态海报层 ====================
        // 采用原生分辨率 UV 着色器实现丝滑亚像素呼吸 + 披风/围巾微风拂动 + 高光呼吸脉冲，
        // 彻底规避 640×360 像素吸附导致的顶点抖动！
        _posterPivot = new Control
        {
            Position = Vector2.Zero,
            Size = new Vector2(640, 360),
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(_posterPivot);

        _posterShaderMat = CreatePosterLivingMaterial();
        _posterRect = new TextureRect
        {
            Position = Vector2.Zero,
            Size = new Vector2(640, 360),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            TextureFilter = TextureFilterEnum.Linear,
            Material = _posterShaderMat,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _posterPivot.AddChild(_posterRect);

        // ==================== 海报未就绪时的极简动态像素立绘舞台（无丑方框！） ====================
        _liveStage = new Control
        {
            Position = new Vector2(332, 46),
            Size = new Vector2(260, 232),
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(_liveStage);

        var groundShadow = new TextureRect
        {
            Texture = PixelArtFactory.GetShadowTexture(48, 12),
            Position = new Vector2(68, 198),
            Size = new Vector2(124, 24),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = TextureFilterEnum.Nearest,
            Modulate = new Color(1f, 1f, 1f, 0.80f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        _liveStage.AddChild(groundShadow);

        _liveSpriteRect = new TextureRect
        {
            Position = new Vector2(28, 16),
            Size = new Vector2(204, 204),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _liveStage.AddChild(_liveSpriteRect);

        _lockedStageBadge = new TextureRect
        {
            Position = new Vector2(92, 74),
            Size = new Vector2(76, 76),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = TextureFilterEnum.Nearest,
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _liveStage.AddChild(_lockedStageBadge);

        _stageStatusLabel = new Label
        {
            Position = new Vector2(30, 164),
            Size = new Vector2(200, 18),
            HorizontalAlignment = HorizontalAlignment.Center,
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleLabel(_stageStatusLabel, 10, GothicUiTheme.TextMuted, 2);
        _liveStage.AddChild(_stageStatusLabel);

        // ==================== 角色专属加色发光粒子层（燃烧余烬 / 星海星尘） ====================
        BuildLivingParticles();

        // 左上角极低调的「‹ 返回」主菜单入口
        var backBtn = new Button
        {
            Text = "‹ 返回",
            Position = new Vector2(14, 10),
            Size = new Vector2(54, 20),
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
        var (bFont, bSize) = GothicUiTheme.GetPixelFont(11);
        if (bFont != null)
            backBtn.AddThemeFontOverride("font", bFont);
        backBtn.AddThemeFontSizeOverride("font_size", bSize);
        backBtn.AddThemeColorOverride("font_color", new Color("#b8acc9", 0.78f));
        backBtn.AddThemeColorOverride("font_hover_color", GothicUiTheme.TextGold);
        backBtn.AddThemeColorOverride("font_pressed_color", GothicUiTheme.TextEmber);
        backBtn.AddThemeColorOverride("font_outline_color", GothicUiTheme.OutlineDark);
        backBtn.AddThemeConstantOverride("outline_size", 2);
        backBtn.MouseEntered += () => AudioManager.Instance?.PlaySfx("ui_hover", 0.05f, -12f);
        backBtn.Pressed += () =>
        {
            AudioManager.Instance?.PlaySfx("ui_click", 0.04f, -7f);
            RequestReturnTitle?.Invoke();
        };
        AddChild(backBtn);

        // 右上角极低调的全屏快捷键微标
        var f11Hint = new Label
        {
            Text = "F11",
            Position = new Vector2(604, 8),
            Size = new Vector2(28, 12),
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleLabel(f11Hint, 9, new Color("#7f7694", 0.65f), 1);
        AddChild(f11Hint);
    }

    private void BuildLeftFloatingCard()
    {
        // 对标《杀戮尖塔 2》左侧悬浮通透暗卡：无厚重铁框、不抢海报视觉重心！
        _infoCard = new PanelContainer
        {
            Position = new Vector2(46, 96),
            Size = new Vector2(246, 146),
            MouseFilter = MouseFilterEnum.Ignore
        };

        var glass = new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.04f, 0.09f, 0.64f),
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = 14,
            ContentMarginRight = 14,
            ContentMarginTop = 12,
            ContentMarginBottom = 12
        };
        _infoCard.AddThemeStyleboxOverride("panel", glass);
        AddChild(_infoCard);

        var col = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 5);
        _infoCard.AddChild(col);

        // 1. 角色大名
        _nameLabel = new Label { Text = "灰烬" };
        GothicUiTheme.StyleLabel(_nameLabel, 20, GothicUiTheme.TextGold, 3);
        col.AddChild(_nameLabel);

        // 2. 极简属性一行（生命 · 闪避 · 定位）
        _metaLabel = new Label { Text = "♥ 100   ·   战术滑步   ·   均衡" };
        GothicUiTheme.StyleLabel(_metaLabel, 10, GothicUiTheme.TextPrimary, 2);
        col.AddChild(_metaLabel);

        // 3. 精炼短句
        _taglineLabel = new Label
        {
            Text = "进退有度的武装行者。",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        GothicUiTheme.StyleLabel(_taglineLabel, 10, new Color("#cfc6dc"), 2);
        col.AddChild(_taglineLabel);

        // 4. 极简三武装一行微缩图标（主 / 副 / 特）
        _weaponsStrip = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _weaponsStrip.AddThemeConstantOverride("separation", 8);
        col.AddChild(_weaponsStrip);

        // 5. 极简特性一行
        _passiveLabel = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        GothicUiTheme.StyleLabel(_passiveLabel, 9, GothicUiTheme.TextGold, 2);
        col.AddChild(_passiveLabel);
    }

    private void BuildBottomSlotsAndConfirm()
    {
        // 底部居中 4 个纯净无字方形角色槽（严格复刻杀戮尖塔 2 干净利落的视觉重心！）
        var slotsRow = new HBoxContainer
        {
            Position = new Vector2(204, 296),
            Size = new Vector2(232, 48),
            Alignment = BoxContainer.AlignmentMode.Center
        };
        slotsRow.AddThemeConstantOverride("separation", 10);
        AddChild(slotsRow);

        for (int i = 0; i < GameCatalog.Characters.Count; i++)
        {
            var ch = GameCatalog.Characters[i];
            int idx = i;

            var normalStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.06f, 0.05f, 0.10f, 0.82f),
                BorderColor = new Color("#3a324a"),
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 2,
                CornerRadiusTopRight = 2,
                CornerRadiusBottomLeft = 2,
                CornerRadiusBottomRight = 2,
                ContentMarginLeft = 2,
                ContentMarginRight = 2,
                ContentMarginTop = 2,
                ContentMarginBottom = 2
            };
            var selectedStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.10f, 0.07f, 0.12f, 0.94f),
                BorderColor = ch.AccentColor,
                BorderWidthLeft = 2,
                BorderWidthRight = 2,
                BorderWidthTop = 2,
                BorderWidthBottom = 2,
                CornerRadiusTopLeft = 2,
                CornerRadiusTopRight = 2,
                CornerRadiusBottomLeft = 2,
                CornerRadiusBottomRight = 2,
                ContentMarginLeft = 2,
                ContentMarginRight = 2,
                ContentMarginTop = 2,
                ContentMarginBottom = 2
            };
            _slotNormalStyles.Add(normalStyle);
            _slotSelectedStyles.Add(selectedStyle);

            var frame = new PanelContainer
            {
                CustomMinimumSize = new Vector2(44, 44),
                SizeFlagsVertical = SizeFlags.ShrinkEnd
            };
            frame.AddThemeStyleboxOverride("panel", normalStyle);
            slotsRow.AddChild(frame);
            _slotFrames.Add(frame);

            var btn = new Button
            {
                Flat = true,
                FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = CursorShape.PointingHand,
                CustomMinimumSize = new Vector2(40, 40)
            };

            var icon = GothicUiTheme.CreatePixelIcon(ch.AvatarIcon, new Vector2(40, 40));
            icon.SetAnchorsPreset(LayoutPreset.FullRect);
            icon.MouseFilter = MouseFilterEnum.Ignore;
            if (!ch.IsPlayable)
                icon.Modulate = new Color(0.58f, 0.55f, 0.66f, 0.90f);
            btn.AddChild(icon);

            btn.MouseEntered += () => AudioManager.Instance?.PlaySfx("ui_hover", 0.06f, -12f);
            btn.Pressed += () => SelectSlot(idx, playSfx: true);
            frame.AddChild(btn);
        }

        // 右侧靠边确认启程按钮（复刻杀戮尖塔 2 右侧利落确认键）
        _startBtn = GothicUiTheme.CreateGothicButton("启程 ▸", 12, accentEmber: true);
        _startBtn.Position = new Vector2(548, 240);
        _startBtn.Size = new Vector2(82, 36);
        _startBtn.Pressed += OnStartPressed;
        AddChild(_startBtn);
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
                : (ch.IsPlayable ? new Color(0.75f, 0.72f, 0.82f) : new Color(0.55f, 0.52f, 0.62f));
        }

        // 更新左侧浮层卡情报
        _nameLabel.Text = _currentChar.DisplayName;
        GothicUiTheme.StyleLabel(_nameLabel, 20, _currentChar.AccentColor, 3);

        string hpTxt = _currentChar.BaseMaxHp > 0 ? $"♥ {_currentChar.BaseMaxHp}" : "♥ —";
        _metaLabel.Text = $"{hpTxt}   ·   {_currentChar.DashName}   ·   {_currentChar.RoleTag}";
        _taglineLabel.Text = _currentChar.Tagline;

        RebuildWeaponsStrip(_currentChar);

        _passiveLabel.Text = $"◆ {_currentChar.PassiveTitle}：{_currentChar.PassiveDesc}";

        // 轻量淡入位移转场
        _infoCard.Modulate = new Color(1f, 1f, 1f, 0f);
        _infoCard.Position = new Vector2(38, 96);
        var tw = CreateTween();
        tw.SetParallel(true);
        tw.TweenProperty(_infoCard, "modulate:a", 1f, 0.16f);
        tw.TweenProperty(_infoCard, "position:x", 46f, 0.16f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);

        RefreshStageVisual(_currentChar);

        if (_currentChar.IsPlayable)
        {
            _startBtn.Disabled = false;
            _startBtn.Text = "启程 ›";
            GameManager.Instance?.SelectCharacter(_currentChar.Id);
        }
        else
        {
            _startBtn.Disabled = true;
            _startBtn.Text = string.IsNullOrEmpty(_currentChar.LockedHint) ? "未解锁" : _currentChar.LockedHint;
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
        var box = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 3);
        _weaponsStrip.AddChild(box);

        var icon = GothicUiTheme.CreatePixelIcon(iconFile, new Vector2(30, 15));
        if (!playable)
            icon.Modulate = new Color(0.68f, 0.65f, 0.76f, 0.85f);
        box.AddChild(icon);

        // 只取极简短名，保持一行清爽不折行
        string shortName = weaponName.Split(' ')[0];
        var lbl = new Label { Text = shortName };
        GothicUiTheme.StyleLabel(lbl, 9, playable ? GothicUiTheme.TextPrimary : GothicUiTheme.TextMuted, 2);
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
    }
}
