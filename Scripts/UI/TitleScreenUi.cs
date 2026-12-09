using System;
using System.Collections.Generic;
using EmberDown.Autoloads;
using EmberDown.Utils;
using Godot;

namespace EmberDown.UI;

/// <summary>
/// EmberDown 极简哥特主菜单：
/// - 优先自动加载专属 16:9 主菜单海报 res://Assets/Sprites/UI/Posters/poster_title.png（带丝滑 UV 呼吸）；
///   未放置海报时使用血月墓园暗夜全景 + 双座离线烘焙燃烧火盆 + 飘升加色余烬粒子营造厚重氛围。
/// - 左侧极简雕版大标题 EMBER DOWN (Cinzel Bold) + 霞鹜文楷无框纵排选项 + 内嵌通透音量面板。
/// - 启动自动尝试淡入 res://Assets/Audio/Music/title_bgm.{ogg|wav|mp3}。
/// </summary>
public partial class TitleScreenUi : Control
{
    public event Action RequestEnterCharacterSelect;

    private readonly List<(Button btn, Label cursor, float baseX)> _menuItems = new();
    private int _focusedIndex;
    private float _time;

    private ShaderMaterial _posterMat;
    private PanelContainer _settingsPanel;
    private Label _volumeValLabel;
    private HSlider _volumeSlider;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ClipContents = true;

        BuildBackdrop();
        BuildLivingParticles();
        BuildTitleAndMenu();
        BuildInlineSettingsPanel();
        BuildFooterWhisper();

        AudioManager.Instance?.PlayBgm("title_bgm", targetVolumeDb: -8f, fadeSec: 0.9f);

        SetFocusedIndex(0, playSfx: false);

        // 轻量沉稳入场淡入
        Modulate = new Color(1f, 1f, 1f, 0f);
        var tw = CreateTween();
        tw.TweenProperty(this, "modulate:a", 1f, 0.35f);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;

        if (_settingsPanel != null && _settingsPanel.Visible)
        {
            if (key.Keycode == Key.Escape)
            {
                ToggleSettings(false);
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (key.Keycode == Key.Up || key.Keycode == Key.W)
        {
            int next = (_focusedIndex - 1 + _menuItems.Count) % _menuItems.Count;
            SetFocusedIndex(next, playSfx: true);
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.Down || key.Keycode == Key.S)
        {
            int next = (_focusedIndex + 1) % _menuItems.Count;
            SetFocusedIndex(next, playSfx: true);
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.Enter || key.Keycode == Key.KpEnter || key.Keycode == Key.Space)
        {
            if (_focusedIndex >= 0 && _focusedIndex < _menuItems.Count)
                _menuItems[_focusedIndex].btn.EmitSignal(BaseButton.SignalName.Pressed);
            GetViewport().SetInputAsHandled();
        }
    }

    private void BuildBackdrop()
    {
        var voidBg = new ColorRect { Color = new Color("#07050c") };
        voidBg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(voidBg);

        // 若存在专属 16:9 主菜单海报 poster_title.png，直接热插拔接管（带丝滑 UV 微动）
        var titlePoster = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Posters/poster_title.png");
        if (titlePoster != null)
        {
            _posterMat = CreateSubtleBreathMaterial();
            var rect = new TextureRect
            {
                Texture = titlePoster,
                Position = Vector2.Zero,
                Size = new Vector2(640, 360),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                TextureFilter = TextureFilterEnum.Linear,
                Material = _posterMat,
                MouseFilter = MouseFilterEnum.Ignore
            };
            AddChild(rect);
        }
        else
        {
            // 兜底电影级暗夜血月墓园实景舞台 + 实时燃烧火盆
            var skyTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/background.png");
            if (skyTex != null)
            {
                var sky = new TextureRect
                {
                    Texture = skyTex,
                    Position = Vector2.Zero,
                    Size = new Vector2(640, 360),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.Scale,
                    TextureFilter = TextureFilterEnum.Nearest,
                    Modulate = new Color(0.84f, 0.72f, 0.88f, 0.92f),
                    MouseFilter = MouseFilterEnum.Ignore
                };
                AddChild(sky);
            }

            var mtTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/mountains.png");
            if (mtTex != null)
            {
                var mt = new TextureRect
                {
                    Texture = mtTex,
                    Position = new Vector2(0, 128),
                    Size = new Vector2(640, 232),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                    TextureFilter = TextureFilterEnum.Nearest,
                    Modulate = new Color(0.68f, 0.58f, 0.78f, 0.88f),
                    MouseFilter = MouseFilterEnum.Ignore
                };
                AddChild(mt);
            }

            var graveTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/graveyard.png");
            if (graveTex != null)
            {
                var grave = new TextureRect
                {
                    Texture = graveTex,
                    Position = new Vector2(0, 178),
                    Size = new Vector2(640, 182),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                    TextureFilter = TextureFilterEnum.Nearest,
                    Modulate = new Color(0.56f, 0.48f, 0.68f, 0.92f),
                    MouseFilter = MouseFilterEnum.Ignore
                };
                AddChild(grave);
            }

            // 离线烘焙燃烧火盆（零运行时卡顿，右侧孤独守望的余烬火光）
            var flameFrames = ResourceLoader.Exists("res://Assets/Sprites/VFX/brazier_flame.res")
                ? ResourceLoader.Load<SpriteFrames>("res://Assets/Sprites/VFX/brazier_flame.res")
                : null;
            if (flameFrames != null)
            {
                AddBrazierFlame(flameFrames, new Vector2(458, 258), 1.35f, 0.88f);
                AddBrazierFlame(flameFrames, new Vector2(566, 266), 0.95f, 0.72f);
            }
        }

        // 左侧丝绒渐暗遮罩，让雕版大标题与无框文字永远锐利高级
        var vignette = new ColorRect
        {
            Position = Vector2.Zero,
            Size = new Vector2(640, 360),
            Material = CreateLeftVignetteMaterial(),
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(vignette);
    }

    private void AddBrazierFlame(SpriteFrames frames, Vector2 pos, float scale, float alpha)
    {
        var holder = new Node2D { Position = pos, ZIndex = 1 };
        AddChild(holder);

        var pedestal = new ColorRect
        {
            Position = new Vector2(-8 * scale, 10 * scale),
            Size = new Vector2(16 * scale, 22 * scale),
            Color = new Color("#120d1a", 0.95f)
        };
        holder.AddChild(pedestal);

        var bowl = new ColorRect
        {
            Position = new Vector2(-12 * scale, 6 * scale),
            Size = new Vector2(24 * scale, 6 * scale),
            Color = new Color("#261c30", 0.96f)
        };
        holder.AddChild(bowl);

        var flame = new AnimatedSprite2D
        {
            SpriteFrames = frames,
            Position = new Vector2(0, -10 * scale),
            Scale = new Vector2(scale, scale),
            TextureFilter = TextureFilterEnum.Nearest,
            Modulate = new Color(1f, 0.92f, 0.82f, alpha)
        };
        flame.Play();
        holder.AddChild(flame);
    }

    private static ShaderMaterial CreateSubtleBreathMaterial()
    {
        var shader = new Shader
        {
            Code = @"
shader_type canvas_item;
uniform float u_time = 0.0;
varying vec4 v_modulate;
void vertex() { v_modulate = COLOR; }
void fragment() {
    vec2 uv = UV;
    float wave = sin(u_time * 0.95);
    vec2 c = vec2(0.65, 0.55);
    uv -= (uv - c) * (wave * 0.0045);
    vec4 col = texture(TEXTURE, clamp(uv, vec2(0.001), vec2(0.999)));
    float ember = smoothstep(0.48, 0.88, col.r) * smoothstep(0.18, 0.45, col.r - col.b);
    float pulse = 0.5 + 0.5 * sin(u_time * 2.2 + uv.x * 5.0);
    col.rgb += vec3(0.16, 0.06, 0.01) * ember * (0.35 + 0.65 * pulse);
    COLOR = col * v_modulate;
}
"
        };
        return new ShaderMaterial { Shader = shader };
    }

    private static ShaderMaterial CreateLeftVignetteMaterial()
    {
        var shader = new Shader
        {
            Code = @"
shader_type canvas_item;
void fragment() {
    float leftFade = 1.0 - smoothstep(0.0, 0.68, UV.x);
    float bottomFade = smoothstep(0.62, 1.0, UV.y) * 0.45;
    float topFade = (1.0 - smoothstep(0.0, 0.22, UV.y)) * 0.35;
    float a = clamp(leftFade * 0.72 + bottomFade + topFade, 0.0, 0.88);
    COLOR = vec4(0.03, 0.02, 0.055, a);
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
                a = a * a * a;
                img.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        return ImageTexture.CreateFromImage(img);
    }

    private void BuildLivingParticles()
    {
        var glowTex = CreateSoftGlowTexture(16);
        var addMat = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };

        var curve = new Curve();
        curve.AddPoint(new Vector2(0f, 0.2f));
        curve.AddPoint(new Vector2(0.22f, 1.0f));
        curve.AddPoint(new Vector2(0.78f, 0.68f));
        curve.AddPoint(new Vector2(1f, 0f));

        var emberGrad = new Gradient();
        emberGrad.Offsets = new[] { 0f, 0.20f, 0.65f, 1f };
        emberGrad.Colors = new[]
        {
            new Color("#fff3bd", 0f),
            new Color("#ffae42", 0.90f),
            new Color("#ff4518", 0.65f),
            new Color("#7d0d08", 0f)
        };

        var sparks = new CpuParticles2D
        {
            Position = new Vector2(360, 368),
            Texture = glowTex,
            TextureFilter = TextureFilterEnum.Linear,
            Material = addMat,
            Amount = 48,
            Lifetime = 4.2f,
            Preprocess = 3.5f,
            Randomness = 0.45f,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(340, 16),
            Direction = new Vector2(-0.42f, -1f),
            Spread = 28f,
            Gravity = new Vector2(-12f, -20f),
            InitialVelocityMin = 14f,
            InitialVelocityMax = 46f,
            ScaleAmountMin = 0.14f,
            ScaleAmountMax = 0.40f,
            ScaleAmountCurve = curve,
            ColorRamp = emberGrad
        };
        AddChild(sparks);
    }

    private void BuildTitleAndMenu()
    {
        // 主标题区（左对齐黄金比例）
        var titleBox = new Control
        {
            Position = new Vector2(54, 72),
            Size = new Vector2(320, 88),
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(titleBox);

        var mainTitle = new Label
        {
            Text = "EMBER DOWN",
            Position = new Vector2(0, 0),
            Size = new Vector2(320, 44),
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleDisplayTitle(mainTitle, 30, new Color("#f2e8da"), 4);
        titleBox.AddChild(mainTitle);

        // 余烬细金分割线
        var divider = new ColorRect
        {
            Position = new Vector2(2, 46),
            Size = new Vector2(186, 1),
            Color = new Color("#ff7e29", 0.65f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        titleBox.AddChild(divider);

        var subTitle = new Label
        {
            Text = "余  烬  坠  落",
            Position = new Vector2(2, 52),
            Size = new Vector2(220, 22),
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleLabel(subTitle, 11, new Color("#c4b7cf", 0.85f), 2);
        titleBox.AddChild(subTitle);

        // 极简无框纵排菜单（对标空洞骑士 / 黑魂 / 杀戮尖塔 2）
        float startY = 178f;
        float stepY = 34f;
        AddMenuItem("开始征途", startY + stepY * 0, () =>
        {
            AudioManager.Instance?.PlaySfx("ui_click", 0.03f, -5f);
            RequestEnterCharacterSelect?.Invoke();
        });
        AddMenuItem("音量设置", startY + stepY * 1, () =>
        {
            AudioManager.Instance?.PlaySfx("ui_click", 0.04f, -7f);
            ToggleSettings(_settingsPanel == null || !_settingsPanel.Visible);
        });
        AddMenuItem("退出游戏", startY + stepY * 2, () =>
        {
            AudioManager.Instance?.PlaySfx("ui_click", 0.04f, -7f);
            GetTree().Quit();
        });
    }

    private void AddMenuItem(string labelText, float yPos, Action onPressed)
    {
        int idx = _menuItems.Count;
        float baseX = 56f;

        var cursor = new Label
        {
            Text = "◆",
            Position = new Vector2(baseX - 14, yPos + 5),
            Size = new Vector2(12, 20),
            Modulate = new Color(1f, 1f, 1f, 0f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleLabel(cursor, 9, GothicUiTheme.TextEmber, 2);
        AddChild(cursor);

        var emptyStyle = new StyleBoxEmpty();
        var btn = new Button
        {
            Text = labelText,
            Position = new Vector2(baseX, yPos),
            Size = new Vector2(148, 26),
            Alignment = HorizontalAlignment.Left,
            FocusMode = FocusModeEnum.None,
            Flat = true,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            TextureFilter = TextureFilterEnum.Linear
        };
        btn.AddThemeStyleboxOverride("normal", emptyStyle);
        btn.AddThemeStyleboxOverride("hover", emptyStyle);
        btn.AddThemeStyleboxOverride("pressed", emptyStyle);
        btn.AddThemeStyleboxOverride("focus", emptyStyle);

        var (font, size) = GothicUiTheme.GetPixelFont(14);
        if (font != null)
            btn.AddThemeFontOverride("font", font);
        btn.AddThemeFontSizeOverride("font_size", size);
        btn.AddThemeColorOverride("font_color", new Color("#dcd2e4", 0.88f));
        btn.AddThemeColorOverride("font_hover_color", GothicUiTheme.TextGold);
        btn.AddThemeColorOverride("font_pressed_color", GothicUiTheme.TextEmber);
        btn.AddThemeColorOverride("font_outline_color", GothicUiTheme.OutlineDark);
        btn.AddThemeConstantOverride("outline_size", 3);

        btn.MouseEntered += () => SetFocusedIndex(idx, playSfx: true);
        btn.Pressed += onPressed;
        AddChild(btn);

        _menuItems.Add((btn, cursor, baseX));
    }

    private void SetFocusedIndex(int idx, bool playSfx)
    {
        if (idx < 0 || idx >= _menuItems.Count)
            return;

        bool changed = idx != _focusedIndex;
        _focusedIndex = idx;
        if (playSfx && changed)
            AudioManager.Instance?.PlaySfx("ui_hover", 0.05f, -12f);

        for (int i = 0; i < _menuItems.Count; i++)
        {
            var (btn, cursor, baseX) = _menuItems[i];
            bool focused = i == _focusedIndex;

            btn.AddThemeColorOverride("font_color", focused ? GothicUiTheme.TextGold : new Color("#cfc5d8", 0.82f));
            var tw = CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(btn, "position:x", focused ? baseX + 6f : baseX, 0.14f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(cursor, "modulate:a", focused ? 1f : 0f, 0.14f);
        }
    }

    private void BuildInlineSettingsPanel()
    {
        _settingsPanel = new PanelContainer
        {
            Position = new Vector2(226, 206),
            Size = new Vector2(216, 76),
            Visible = false
        };
        var sb = new StyleBoxFlat
        {
            BgColor = new Color("#0b0813", 0.82f),
            BorderColor = new Color("#ff7e29", 0.35f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4,
            ContentMarginLeft = 14,
            ContentMarginRight = 14,
            ContentMarginTop = 10,
            ContentMarginBottom = 10
        };
        _settingsPanel.AddThemeStyleboxOverride("panel", sb);
        AddChild(_settingsPanel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 6);
        _settingsPanel.AddChild(vbox);

        var topRow = new HBoxContainer();
        vbox.AddChild(topRow);

        var titleLbl = new Label { Text = "主音量", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        GothicUiTheme.StyleLabel(titleLbl, 11, GothicUiTheme.TextPrimary, 2);
        topRow.AddChild(titleLbl);

        float initVol = AudioManager.Instance?.MasterVolume ?? 0.85f;
        _volumeValLabel = new Label { Text = $"{Mathf.RoundToInt(initVol * 100f)}%" };
        GothicUiTheme.StyleLabel(_volumeValLabel, 11, GothicUiTheme.TextGold, 2);
        topRow.AddChild(_volumeValLabel);

        _volumeSlider = new HSlider
        {
            MinValue = 0.0,
            MaxValue = 1.0,
            Step = 0.05,
            Value = initVol,
            CustomMinimumSize = new Vector2(184, 16),
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand
        };
        _volumeSlider.ValueChanged += val =>
        {
            float v = (float)val;
            AudioManager.Instance?.SetMasterVolume(v, persist: true);
            _volumeValLabel.Text = $"{Mathf.RoundToInt(v * 100f)}%";
        };
        _volumeSlider.DragEnded += _ => AudioManager.Instance?.PlaySfx("ui_hover", 0.04f, -8f);
        vbox.AddChild(_volumeSlider);

        var hintLbl = new Label { Text = "Esc 关闭  ·  F11 切换全屏" };
        GothicUiTheme.StyleLabel(hintLbl, 9, GothicUiTheme.TextMuted, 1);
        vbox.AddChild(hintLbl);
    }

    private void ToggleSettings(bool show)
    {
        if (_settingsPanel == null)
            return;

        if (show)
        {
            float vol = AudioManager.Instance?.MasterVolume ?? 0.85f;
            _volumeSlider.Value = vol;
            _volumeValLabel.Text = $"{Mathf.RoundToInt(vol * 100f)}%";
            _settingsPanel.Visible = true;
            _settingsPanel.Modulate = new Color(1f, 1f, 1f, 0f);
            var tw = CreateTween();
            tw.TweenProperty(_settingsPanel, "modulate:a", 1f, 0.14f);
        }
        else
        {
            _settingsPanel.Visible = false;
        }
    }

    private void BuildFooterWhisper()
    {
        var ver = new Label
        {
            Text = "F11 全屏  ·  EmberDown",
            Position = new Vector2(468, 338),
            Size = new Vector2(160, 14),
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleLabel(ver, 9, new Color("#9187a6", 0.65f), 1);
        AddChild(ver);
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        _posterMat?.SetShaderParameter("u_time", _time);
    }
}
