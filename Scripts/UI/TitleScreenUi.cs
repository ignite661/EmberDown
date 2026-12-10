using System;
using System.Collections.Generic;
using EmberDown.Autoloads;
using EmberDown.Utils;
using Godot;

namespace EmberDown.UI;

/// <summary>
/// EmberDown 电影级微动态主菜单（两段式开幕 + 2.5D 深度视差 + 点击丝滑归位）：
/// - 加载专属 16:9 油画主图 poster_title.png + DepthAnythingV2 深度图 poster_title_depth.png + RGB 区域动效遮罩 poster_title_mask.png。
/// - 原生分辨率 GPU Shader 驱动：2.5D 鼠标实时景深视差、双相位无痕火云/云海流动、十字圣光呼吸与熔岩余烬明灭。
/// - Phase 0/1（Intro -> PressAnyKey）：全屏纯享画卷 + 居中雕版大标题 EMBER DOWN + 底部呼吸提示，零遮罩零按钮。
/// - Phase 2（Transitioning -> MenuReady）：点击任意处或按任意键后，迸发余烬星尘、镜头微推、标题滑移归位至左上角、无框菜单项阶梯浮现。
/// - 从选人界面返回时通过 StartExpanded = true 直接停留在已归位菜单态，避免反复打扰。
/// </summary>
public partial class TitleScreenUi : Control
{
    public event Action RequestEnterCharacterSelect;

    /// <summary>
    /// 从选人界面返回主菜单时置为 true，直接跳过点击屏幕开幕动画进入菜单态。
    /// </summary>
    public bool StartExpanded { get; set; }

    private enum TitlePhase
    {
        Intro,
        PressAnyKey,
        Transitioning,
        MenuReady
    }

    private sealed class MenuItemRef
    {
        public Control Row;
        public Button Btn;
        public Label Cursor;
        public ColorRect GlowUnderline;
        public float BaseX;
    }

    private readonly List<MenuItemRef> _menuItems = new();
    private TitlePhase _phase = TitlePhase.Intro;
    private int _focusedIndex;
    private float _time;

    // 2.5D 鼠标视差 + 镜头动态（全在 Shader 浮点 UV 里平滑插值，零像素抖动）
    private ShaderMaterial _posterMat;
    private Vector2 _mouseTarget = Vector2.Zero;
    private Vector2 _parallaxSmoothed = Vector2.Zero;
    private Vector2 _camOffset = Vector2.Zero;
    private float _camZoom = 1.095f;
    private float _menuVeil;
    private float _flashStrength;

    // 开幕与归位核心节点
    private ColorRect _introBlackFade;
    private Control _titleCluster;
    private Label _mainTitleLabel;
    private ColorRect _dividerLine;
    private Label _subTitleLabel;
    private Control _pressAnyHintBox;
    private Label _pressAnyHintLabel;
    private Control _menuContainer;
    private Label _footerLabel;
    private CpuParticles2D _burstSparks;

    // 内嵌设置面板
    private PanelContainer _settingsPanel;
    private Label _volumeValLabel;
    private HSlider _volumeSlider;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ClipContents = true;

        BuildLivingBackdrop();
        BuildDepthParticles();
        BuildTitleCluster();
        BuildPressAnyKeyHint();
        BuildMenuStack();
        BuildInlineSettingsPanel();
        BuildFooterWhisper();
        BuildIntroFadeVeil();

        AudioManager.Instance?.PlayBgm("title_bgm", targetVolumeDb: -8f, fadeSec: 1.1f);

        if (StartExpanded)
            EnterMenuImmediately();
        else
            PlayCinematicIntro();
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseMotion mm)
        {
            var vpSize = GetViewportRect().Size;
            if (vpSize.X > 1f && vpSize.Y > 1f)
            {
                Vector2 norm = (mm.Position / vpSize) * 2f - Vector2.One;
                _mouseTarget = new Vector2(
                    Mathf.Clamp(norm.X, -1f, 1f),
                    Mathf.Clamp(norm.Y, -1f, 1f)
                );
            }
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // F11 全屏快捷键放行给 MainController
        if (@event is InputEventKey fKey && fKey.Keycode == Key.F11)
            return;

        if (_phase == TitlePhase.Intro)
        {
            // 允许心急的玩家在开幕后期提前点击直接触发归位
            if (_time > 0.55f && IsWakeTrigger(@event))
            {
                TriggerSettleTransition();
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (_phase == TitlePhase.PressAnyKey)
        {
            if (IsWakeTrigger(@event))
            {
                TriggerSettleTransition();
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (_phase != TitlePhase.MenuReady)
            return;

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
                _menuItems[_focusedIndex].Btn.EmitSignal(BaseButton.SignalName.Pressed);
            GetViewport().SetInputAsHandled();
        }
    }

    private static bool IsWakeTrigger(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.Pressed &&
            (mb.ButtonIndex == MouseButton.Left || mb.ButtonIndex == MouseButton.Right))
            return true;

        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            // 忽略单纯修饰键或系统键
            if (key.Keycode is Key.Shift or Key.Ctrl or Key.Alt or Key.Meta or Key.F11 or Key.Print)
                return false;
            return true;
        }
        return false;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 1. 电影级 2.5D 微动态背景舞台（原生 GPU Shader）
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildLivingBackdrop()
    {
        var voidBg = new ColorRect { Color = new Color("#080a12") };
        voidBg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(voidBg);

        var titlePoster = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Posters/poster_title.png");
        if (titlePoster != null)
        {
            var depthTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Posters/poster_title_depth.png")
                           ?? CreateFallbackFlatTexture(new Color(0.5f, 0.5f, 0.5f, 1f));
            var maskTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Posters/poster_title_mask.png")
                          ?? CreateFallbackFlatTexture(new Color(0f, 0f, 0f, 1f));

            _posterMat = CreateLivingOilShaderMaterial(depthTex, maskTex);

            var rect = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                TextureFilter = TextureFilterEnum.Linear,
                Material = _posterMat,
                MouseFilter = MouseFilterEnum.Ignore
            };
            rect.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            rect.Texture = titlePoster;
            AddChild(rect);
        }
        else
        {
            // 兜底暗夜天空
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
        }
    }

    private static ImageTexture CreateFallbackFlatTexture(Color color)
    {
        var img = Image.CreateEmpty(4, 4, false, Image.Format.Rgba8);
        img.Fill(color);
        return ImageTexture.CreateFromImage(img);
    }

    private static ShaderMaterial CreateLivingOilShaderMaterial(Texture2D depthTex, Texture2D maskTex)
    {
        var shader = new Shader
        {
            Code = @"
shader_type canvas_item;

uniform sampler2D u_depth_tex : filter_linear, repeat_disable;
uniform sampler2D u_mask_tex : filter_linear, repeat_disable;
uniform float u_time = 0.0;
uniform vec2 u_parallax = vec2(0.0, 0.0);
uniform vec2 u_cam_offset = vec2(0.0, 0.0);
uniform float u_zoom = 1.05;
uniform float u_menu_veil = 0.0;
uniform float u_flash = 0.0;

varying vec4 v_modulate;

void vertex() {
    v_modulate = COLOR;
}

void fragment() {
    // 1. 电影镜头缩放 + 偏移（浮点 UV 空间，彻底规避 2D 像素吸附抖动）
    vec2 base_uv = (UV - vec2(0.5)) / max(u_zoom, 1.01) + vec2(0.5) + u_cam_offset;
    vec2 safe_base = clamp(base_uv, vec2(0.003), vec2(0.997));

    // 2. DepthAnythingV2 驱动的 2.5D 景深鼠标视差（焦平面设在中景云海雪山 0.36）
    float depth = texture(u_depth_tex, safe_base).r;
    float focus_depth = depth - 0.36;
    vec2 p_uv = base_uv - u_parallax * focus_depth * vec2(0.025, 0.016);
    vec2 safe_p = clamp(p_uv, vec2(0.003), vec2(0.997));

    // 3. 读取 RGB 三通道局部动效遮罩（R=火云与云海流动, G=十字圣光, B=熔岩余烬）
    vec3 mask = texture(u_mask_tex, safe_p).rgb;
    float flow_w = mask.r;
    float cross_w = mask.g;
    float ember_w = mask.b;

    // 4. 双相位无痕流体漂移（Dual-Phase Flow Map）：火云向左上方飘涌，谷底云海向右舒缓流动
    vec4 base_col = texture(TEXTURE, safe_p);
    vec4 col = base_col;
    if (flow_w > 0.01) {
        float upper_zone = 1.0 - smoothstep(0.34, 0.54, safe_p.y);
        // 上方赤金火云向左上方飘散（UV 采样向右下偏移 = 视觉向左上方流），下方云海缓慢向右漂
        vec2 plume_dir = vec2(0.024, 0.011);
        vec2 cloud_dir = vec2(-0.015, 0.002);
        vec2 flow_dir = mix(cloud_dir, plume_dir, upper_zone);

        // 叠一层轻柔低频湍流涡旋，让火云更有翻卷感
        float swirl = sin(safe_p.x * 11.0 + u_time * 0.55) * cos(safe_p.y * 9.0 - u_time * 0.42);
        flow_dir += vec2(-flow_dir.y, flow_dir.x) * swirl * 0.28;

        float speed = mix(0.055, 0.095, upper_zone);
        float ph0 = fract(u_time * speed);
        float ph1 = fract(u_time * speed + 0.5);
        float blend = abs(2.0 * ph0 - 1.0);

        vec2 uv0 = clamp(safe_p + flow_dir * (ph0 - 0.5) * flow_w, vec2(0.003), vec2(0.997));
        vec2 uv1 = clamp(safe_p + flow_dir * (ph1 - 0.5) * flow_w, vec2(0.003), vec2(0.997));

        vec4 flow_col = mix(texture(TEXTURE, uv0), texture(TEXTURE, uv1), blend);
        col = mix(base_col, flow_col, smoothstep(0.02, 0.35, flow_w));
    }

    // 5. 十字圣光庄严呼吸 + 垂直神辉流动（G 通道）
    float cross_breath = 0.5 + 0.5 * sin(u_time * 1.35);
    float beam_shimmer = 0.5 + 0.5 * sin(safe_p.y * 18.0 - u_time * 2.2 + safe_p.x * 4.0);
    float sacred_gain = cross_w * (0.10 + 0.14 * cross_breath + 0.08 * beam_shimmer + u_flash * 0.45);
    col.rgb += vec3(1.0, 0.93, 0.76) * sacred_gain;

    // 6. 熔岩裂崖与圣堂火光有机炭火明灭（B 通道）
    float ember_wave = 0.5 + 0.5 * sin(u_time * 2.15 + safe_p.x * 14.0) * cos(u_time * 1.45 - safe_p.y * 10.0);
    float ember_gain = ember_w * (0.06 + 0.20 * ember_wave + u_flash * 0.25);
    col.rgb += vec3(1.0, 0.38, 0.08) * ember_gain;

    // 7. 极克制的古典油画边缘呼吸暗角（保留广角云海通透明朗感）
    vec2 centered = UV - vec2(0.5);
    float radial = dot(centered, centered);
    float edge_vignette = smoothstep(0.18, 0.58, radial) * 0.28;
    col.rgb *= (1.0 - edge_vignette);

    // 8. 点击归位后的左侧克制夜云柔雾（顺应 4A 左上青蓝云层色调，托字不毁画！）
    float left_veil = (1.0 - smoothstep(0.06, 0.54, UV.x)) * (0.68 + 0.32 * (1.0 - smoothstep(0.15, 0.85, UV.y)));
    float veil_alpha = left_veil * u_menu_veil * 0.64;
    col.rgb = mix(col.rgb, vec3(0.032, 0.042, 0.072), veil_alpha);

    // 9. 点击唤醒余烬刹那的极轻全局圣金微闪
    col.rgb += vec3(0.18, 0.13, 0.08) * u_flash * (0.35 + 0.65 * cross_w);

    COLOR = col * v_modulate;
}
"
        };

        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("u_depth_tex", depthTex);
        mat.SetShaderParameter("u_mask_tex", maskTex);
        mat.SetShaderParameter("u_zoom", 1.095f);
        mat.SetShaderParameter("u_cam_offset", Vector2.Zero);
        mat.SetShaderParameter("u_parallax", Vector2.Zero);
        mat.SetShaderParameter("u_menu_veil", 0f);
        mat.SetShaderParameter("u_flash", 0f);
        return mat;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 2. 三景深实时粒子层（圣堂细火星 + 云海薄纱雾 + 前景失焦余烬 + 唤醒爆发）
    // ═══════════════════════════════════════════════════════════════════════
    private static ImageTexture CreateSoftGlowTexture(int size = 24, float power = 2.6f)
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
                a = MathF.Pow(a, power);
                img.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        return ImageTexture.CreateFromImage(img);
    }

    private void BuildDepthParticles()
    {
        var sparkTex = CreateSoftGlowTexture(16, 2.8f);
        var mistTex = CreateSoftGlowTexture(32, 1.9f);
        var addMat = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };

        var sparkCurve = new Curve();
        sparkCurve.AddPoint(new Vector2(0f, 0.15f));
        sparkCurve.AddPoint(new Vector2(0.22f, 1.0f));
        sparkCurve.AddPoint(new Vector2(0.75f, 0.65f));
        sparkCurve.AddPoint(new Vector2(1f, 0f));

        var emberGrad = new Gradient();
        emberGrad.Offsets = new[] { 0f, 0.18f, 0.62f, 1f };
        emberGrad.Colors = new[]
        {
            new Color("#fff7cf", 0f),
            new Color("#ffbe5c", 0.92f),
            new Color("#ff5a22", 0.68f),
            new Color("#7a140c", 0f)
        };

        // 层 A（远景）：自右上圣堂火云向左上方飘洒的细密余烬星尘
        var cathedralEmbers = new CpuParticles2D
        {
            Position = new Vector2(468, 108),
            Texture = sparkTex,
            TextureFilter = TextureFilterEnum.Linear,
            Material = addMat,
            Amount = 34,
            Lifetime = 4.6f,
            Preprocess = 4.0f,
            Randomness = 0.45f,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(68, 22),
            Direction = new Vector2(-1.0f, -0.45f),
            Spread = 24f,
            Gravity = new Vector2(-10f, -6f),
            InitialVelocityMin = 16f,
            InitialVelocityMax = 44f,
            ScaleAmountMin = 0.08f,
            ScaleAmountMax = 0.22f,
            ScaleAmountCurve = sparkCurve,
            ColorRamp = emberGrad
        };
        AddChild(cathedralEmbers);

        // 层 B（中景）：极其克制通透的云海漂浮薄雾丝
        var mistGrad = new Gradient();
        mistGrad.Offsets = new[] { 0f, 0.30f, 0.72f, 1f };
        mistGrad.Colors = new[]
        {
            new Color("#e8eef8", 0f),
            new Color("#dde6f4", 0.075f),
            new Color("#d6e0f0", 0.055f),
            new Color("#c5d2e8", 0f)
        };
        var cloudMist = new CpuParticles2D
        {
            Position = new Vector2(-40, 262),
            Texture = mistTex,
            TextureFilter = TextureFilterEnum.Linear,
            Amount = 14,
            Lifetime = 11.5f,
            Preprocess = 10.0f,
            Randomness = 0.35f,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(30, 56),
            Direction = new Vector2(1.0f, -0.04f),
            Spread = 8f,
            Gravity = Vector2.Zero,
            InitialVelocityMin = 42f,
            InitialVelocityMax = 72f,
            ScaleAmountMin = 2.8f,
            ScaleAmountMax = 5.2f,
            ColorRamp = mistGrad
        };
        AddChild(cloudMist);

        // 层 C（近景）：右下熔岩崖升起的柔和失焦前景大火星
        var nearEmbers = new CpuParticles2D
        {
            Position = new Vector2(438, 354),
            Texture = sparkTex,
            TextureFilter = TextureFilterEnum.Linear,
            Material = addMat,
            Amount = 18,
            Lifetime = 4.4f,
            Preprocess = 3.5f,
            Randomness = 0.55f,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(145, 14),
            Direction = new Vector2(-0.35f, -1.0f),
            Spread = 32f,
            Gravity = new Vector2(-8f, -14f),
            InitialVelocityMin = 12f,
            InitialVelocityMax = 36f,
            ScaleAmountMin = 0.16f,
            ScaleAmountMax = 0.44f,
            ScaleAmountCurve = sparkCurve,
            ColorRamp = emberGrad
        };
        AddChild(nearEmbers);

        // 点击唤醒瞬发余烬绽放簇
        var burstGrad = new Gradient();
        burstGrad.Offsets = new[] { 0f, 0.15f, 0.65f, 1f };
        burstGrad.Colors = new[]
        {
            new Color("#fff9dc", 1f),
            new Color("#ffd074", 0.95f),
            new Color("#ff6826", 0.60f),
            new Color("#82160c", 0f)
        };
        _burstSparks = new CpuParticles2D
        {
            Position = new Vector2(320, 140),
            Texture = sparkTex,
            TextureFilter = TextureFilterEnum.Linear,
            Material = addMat,
            OneShot = true,
            Emitting = false,
            Explosiveness = 0.92f,
            Amount = 36,
            Lifetime = 1.15f,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(110, 14),
            Direction = new Vector2(0f, -1f),
            Spread = 180f,
            Gravity = new Vector2(-14f, -16f),
            InitialVelocityMin = 24f,
            InitialVelocityMax = 88f,
            DampingMin = 28f,
            DampingMax = 52f,
            ScaleAmountMin = 0.12f,
            ScaleAmountMax = 0.34f,
            ScaleAmountCurve = sparkCurve,
            ColorRamp = burstGrad
        };
        AddChild(_burstSparks);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 3. 雕版大标题（支持居中开幕 -> 丝滑飞移缩放归位左上）
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildTitleCluster()
    {
        // 锚定容器宽 340、高 92；开幕居中放 (150, 106)，归位飞至 (42, 48) 缩放 0.78
        _titleCluster = new Control
        {
            Position = new Vector2(150, 106),
            Size = new Vector2(340, 92),
            PivotOffset = Vector2.Zero,
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(_titleCluster);

        _mainTitleLabel = new Label
        {
            Text = "EMBER DOWN",
            Position = new Vector2(0, 0),
            Size = new Vector2(340, 48),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleDisplayTitle(_mainTitleLabel, 34, new Color("#f7efe1"), 5);
        _mainTitleLabel.AddThemeColorOverride("font_shadow_color", new Color("#090b14", 0.85f));
        _mainTitleLabel.AddThemeConstantOverride("shadow_offset_x", 0);
        _mainTitleLabel.AddThemeConstantOverride("shadow_offset_y", 2);
        _titleCluster.AddChild(_mainTitleLabel);

        _dividerLine = new ColorRect
        {
            Position = new Vector2(85, 50),
            Size = new Vector2(170, 1),
            Color = new Color("#ffb45c", 0.78f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        _titleCluster.AddChild(_dividerLine);

        _subTitleLabel = new Label
        {
            Text = "余   烬   坠   落",
            Position = new Vector2(0, 56),
            Size = new Vector2(340, 24),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleLabel(_subTitleLabel, 12, new Color("#e6dccb", 0.90f), 2);
        _subTitleLabel.AddThemeColorOverride("font_shadow_color", new Color("#090b14", 0.80f));
        _subTitleLabel.AddThemeConstantOverride("shadow_offset_x", 0);
        _subTitleLabel.AddThemeConstantOverride("shadow_offset_y", 1);
        _titleCluster.AddChild(_subTitleLabel);
    }

    private void BuildPressAnyKeyHint()
    {
        _pressAnyHintBox = new Control
        {
            Position = new Vector2(120, 294),
            Size = new Vector2(400, 28),
            Modulate = new Color(1f, 1f, 1f, 0f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(_pressAnyHintBox);

        _pressAnyHintLabel = new Label
        {
            Text = "—  点击屏幕或按任意键唤醒余烬  —",
            Position = Vector2.Zero,
            Size = new Vector2(400, 24),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleLabel(_pressAnyHintLabel, 11, new Color("#f2e7d5", 0.92f), 2);
        _pressAnyHintLabel.AddThemeColorOverride("font_shadow_color", new Color("#080a12", 0.88f));
        _pressAnyHintLabel.AddThemeConstantOverride("shadow_offset_x", 0);
        _pressAnyHintLabel.AddThemeConstantOverride("shadow_offset_y", 1);
        _pressAnyHintBox.AddChild(_pressAnyHintLabel);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 4. 极简无框纵排菜单（归位后阶梯错峰浮现）
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildMenuStack()
    {
        _menuContainer = new Control
        {
            Position = Vector2.Zero,
            Size = new Vector2(640, 360),
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(_menuContainer);

        float startY = 166f;
        float stepY = 36f;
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

        var row = new Control
        {
            Position = new Vector2(0, yPos),
            Size = new Vector2(240, 30),
            Modulate = new Color(1f, 1f, 1f, 0f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        _menuContainer.AddChild(row);

        var cursor = new Label
        {
            Text = "◆",
            Position = new Vector2(baseX - 15, 5),
            Size = new Vector2(14, 20),
            Modulate = new Color(1f, 1f, 1f, 0f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleLabel(cursor, 9, GothicUiTheme.TextEmber, 2);
        row.AddChild(cursor);

        // 悬停时的细长余烬微光底线
        var underline = new ColorRect
        {
            Position = new Vector2(baseX, 24),
            Size = new Vector2(0, 1),
            Color = new Color("#ffb866", 0.72f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        row.AddChild(underline);

        var emptyStyle = new StyleBoxEmpty();
        var btn = new Button
        {
            Text = labelText,
            Position = new Vector2(baseX, 0),
            Size = new Vector2(156, 26),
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
        btn.AddThemeColorOverride("font_color", new Color("#e2d9e8", 0.88f));
        btn.AddThemeColorOverride("font_hover_color", GothicUiTheme.TextGold);
        btn.AddThemeColorOverride("font_pressed_color", GothicUiTheme.TextEmber);
        btn.AddThemeColorOverride("font_outline_color", new Color("#0a0c16", 0.95f));
        btn.AddThemeConstantOverride("outline_size", 3);

        btn.MouseEntered += () =>
        {
            if (_phase == TitlePhase.MenuReady)
                SetFocusedIndex(idx, playSfx: true);
        };
        btn.Pressed += () =>
        {
            if (_phase == TitlePhase.MenuReady)
                onPressed();
        };
        row.AddChild(btn);

        _menuItems.Add(new MenuItemRef
        {
            Row = row,
            Btn = btn,
            Cursor = cursor,
            GlowUnderline = underline,
            BaseX = baseX
        });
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
            var item = _menuItems[i];
            bool focused = i == _focusedIndex;

            item.Btn.AddThemeColorOverride(
                "font_color",
                focused ? GothicUiTheme.TextGold : new Color("#dcd4e2", 0.84f)
            );
            var tw = CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(item.Btn, "position:x", focused ? item.BaseX + 7f : item.BaseX, 0.16f)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(item.Cursor, "modulate:a", focused ? 1f : 0f, 0.15f);
            tw.TweenProperty(item.GlowUnderline, "size:x", focused ? 86f : 0f, 0.20f)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(item.GlowUnderline, "position:x", focused ? item.BaseX + 7f : item.BaseX, 0.16f)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 5. 两段式开幕 & 点击归位演出编排
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildIntroFadeVeil()
    {
        _introBlackFade = new ColorRect
        {
            Color = new Color("#05060b", 1f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        _introBlackFade.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_introBlackFade);
    }

    private void PlayCinematicIntro()
    {
        _phase = TitlePhase.Intro;
        _camZoom = 1.105f;
        _camOffset = new Vector2(-0.008f, 0.006f);
        _menuVeil = 0f;
        _flashStrength = 0f;
        ApplyShaderCamera();

        // 标题居中初始隐藏，轻微下沉待浮现
        _titleCluster.Position = new Vector2(150, 124);
        _titleCluster.Scale = Vector2.One;
        _titleCluster.Modulate = new Color(1f, 1f, 1f, 0f);
        _dividerLine.Position = new Vector2(170, 50);
        _dividerLine.Size = new Vector2(0, 1);
        _subTitleLabel.Modulate = new Color(1f, 1f, 1f, 0f);
        _footerLabel.Modulate = new Color(1f, 1f, 1f, 0f);

        var tw = CreateTween();
        tw.SetParallel(true);

        // 暗幕如晨雾散开 + 镜头优雅缓拉定格
        tw.TweenProperty(_introBlackFade, "modulate:a", 0f, 1.15f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tw.TweenMethod(Callable.From<float>(v => { _camZoom = v; ApplyShaderCamera(); }), 1.105f, 1.045f, 2.2f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tw.TweenMethod(Callable.From<Vector2>(v => { _camOffset = v; ApplyShaderCamera(); }), new Vector2(-0.008f, 0.006f), Vector2.Zero, 2.2f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);

        // 0.40s 后雕版大标题轻盈上浮显现
        tw.TweenProperty(_titleCluster, "modulate:a", 1f, 0.85f).SetDelay(0.40f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(_titleCluster, "position:y", 110f, 1.05f).SetDelay(0.40f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);

        // 0.72s 后余烬细金线自中轴向两侧拉展 + 副标题淡入
        tw.TweenProperty(_dividerLine, "position:x", 85f, 0.70f).SetDelay(0.72f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(_dividerLine, "size:x", 170f, 0.70f).SetDelay(0.72f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(_subTitleLabel, "modulate:a", 1f, 0.65f).SetDelay(0.92f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);

        // 1.25s 后唤醒提示浮现并进入 PressAnyKey 态
        tw.TweenProperty(_pressAnyHintBox, "modulate:a", 1f, 0.65f).SetDelay(1.20f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tw.TweenCallback(Callable.From(() =>
        {
            if (_phase == TitlePhase.Intro)
                _phase = TitlePhase.PressAnyKey;
        })).SetDelay(1.25f);
    }

    private void TriggerSettleTransition()
    {
        if (_phase == TitlePhase.Transitioning || _phase == TitlePhase.MenuReady)
            return;

        _phase = TitlePhase.Transitioning;

        // 轻柔厚重的唤醒音效 + 余烬火星绽放
        AudioManager.Instance?.PlaySfx("ui_click", 0.02f, -6f);
        if (_burstSparks != null)
        {
            _burstSparks.Position = _titleCluster.Position + new Vector2(170f, 34f);
            _burstSparks.Restart();
            _burstSparks.Emitting = true;
        }

        // 精确计算居中状态下文字的真实左边缘，切左对齐瞬间做到零像素跳变
        float leftEdgeOffset = 56f;
        var titleFont = _mainTitleLabel.GetThemeFont("font");
        int titleSize = _mainTitleLabel.GetThemeFontSize("font_size");
        if (titleFont != null && titleSize > 0)
        {
            float textW = titleFont.GetStringSize(_mainTitleLabel.Text, HorizontalAlignment.Left, -1, titleSize).X;
            leftEdgeOffset = Mathf.Max(0f, (_mainTitleLabel.Size.X - textW) * 0.5f);
        }

        _mainTitleLabel.HorizontalAlignment = HorizontalAlignment.Left;
        _subTitleLabel.HorizontalAlignment = HorizontalAlignment.Left;
        _titleCluster.Position = new Vector2(_titleCluster.Position.X + leftEdgeOffset, _titleCluster.Position.Y);
        _dividerLine.Position = new Vector2(2f, 50f);

        var tw = CreateTween();
        tw.SetParallel(true);

        // 1. 底部提示迅速淡出
        tw.TweenProperty(_pressAnyHintBox, "modulate:a", 0f, 0.22f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);

        // 2. 点击刹那圣光微闪（0 -> 0.55 -> 0）
        tw.TweenMethod(Callable.From<float>(v => { _flashStrength = v; ApplyShaderCamera(); }), 0f, 0.55f, 0.14f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenMethod(Callable.From<float>(v => { _flashStrength = v; ApplyShaderCamera(); }), 0.55f, 0f, 0.68f).SetDelay(0.14f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);

        // 3. 镜头丝滑微推 + 轻微右移聚焦右侧圣堂十字光 + 左侧夜云柔雾浮起
        float startZoom = _camZoom;
        Vector2 startOff = _camOffset;
        tw.TweenMethod(Callable.From<float>(v => { _camZoom = v; ApplyShaderCamera(); }), startZoom, 1.072f, 0.82f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tw.TweenMethod(Callable.From<Vector2>(v => { _camOffset = v; ApplyShaderCamera(); }), startOff, new Vector2(0.022f, -0.006f), 0.82f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tw.TweenMethod(Callable.From<float>(v => { _menuVeil = v; ApplyShaderCamera(); }), _menuVeil, 1.0f, 0.72f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);

        // 4. 大标题飞移并缩放归位至左上黄金位 (52, 54)
        tw.TweenProperty(_titleCluster, "position", new Vector2(52f, 54f), 0.78f)
            .SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(_titleCluster, "scale", new Vector2(0.82f, 0.82f), 0.78f)
            .SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(_titleCluster, "modulate:a", 1f, 0.30f);
        tw.TweenProperty(_dividerLine, "size:x", 224f, 0.65f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(_subTitleLabel, "modulate:a", 1f, 0.45f);

        // 5. 菜单项阶梯错峰从左向右轻盈浮现
        _menuContainer.Visible = true;
        for (int i = 0; i < _menuItems.Count; i++)
        {
            var item = _menuItems[i];
            item.Row.Position = new Vector2(-18f, item.Row.Position.Y);
            item.Row.Modulate = new Color(1f, 1f, 1f, 0f);
            float delay = 0.28f + i * 0.085f;
            tw.TweenProperty(item.Row, "position:x", 0f, 0.44f).SetDelay(delay)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(item.Row, "modulate:a", 1f, 0.38f).SetDelay(delay)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        }

        // 6. 右下角低压提示同步淡入
        tw.TweenProperty(_footerLabel, "modulate:a", 1f, 0.50f).SetDelay(0.55f);

        // 7. 归位完成，正式解锁菜单操作与默认高亮
        tw.TweenCallback(Callable.From(() =>
        {
            _phase = TitlePhase.MenuReady;
            SetFocusedIndex(0, playSfx: false);
        })).SetDelay(0.62f);
    }

    private void EnterMenuImmediately()
    {
        _phase = TitlePhase.MenuReady;
        _camZoom = 1.072f;
        _camOffset = new Vector2(0.022f, -0.006f);
        _menuVeil = 1.0f;
        _flashStrength = 0f;
        ApplyShaderCamera();

        _pressAnyHintBox.Visible = false;
        _mainTitleLabel.HorizontalAlignment = HorizontalAlignment.Left;
        _subTitleLabel.HorizontalAlignment = HorizontalAlignment.Left;
        _titleCluster.Position = new Vector2(52f, 54f);
        _titleCluster.Scale = new Vector2(0.82f, 0.82f);
        _titleCluster.Modulate = Colors.White;
        _dividerLine.Position = new Vector2(2f, 50f);
        _dividerLine.Size = new Vector2(224f, 1f);
        _subTitleLabel.Modulate = Colors.White;

        _menuContainer.Visible = true;
        foreach (var item in _menuItems)
        {
            item.Row.Position = new Vector2(0f, item.Row.Position.Y);
            item.Row.Modulate = Colors.White;
        }
        _footerLabel.Modulate = Colors.White;

        SetFocusedIndex(0, playSfx: false);

        // 柔和短淡入（0.28s）
        _introBlackFade.Modulate = new Color(1f, 1f, 1f, 0.85f);
        var tw = CreateTween();
        tw.TweenProperty(_introBlackFade, "modulate:a", 0f, 0.28f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 6. 内嵌音量面板 & 页脚
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildInlineSettingsPanel()
    {
        _settingsPanel = new PanelContainer
        {
            Position = new Vector2(224, 194),
            Size = new Vector2(218, 78),
            Visible = false
        };
        var sb = new StyleBoxFlat
        {
            BgColor = new Color("#0a0d17", 0.84f),
            BorderColor = new Color("#ffae52", 0.42f),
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
            CustomMinimumSize = new Vector2(186, 16),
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
            tw.TweenProperty(_settingsPanel, "modulate:a", 1f, 0.16f);
        }
        else
        {
            _settingsPanel.Visible = false;
        }
    }

    private void BuildFooterWhisper()
    {
        _footerLabel = new Label
        {
            Text = "F11 全屏  ·  EmberDown",
            Position = new Vector2(444, 338),
            Size = new Vector2(180, 14),
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleLabel(_footerLabel, 9, new Color("#c5cadb", 0.72f), 1);
        AddChild(_footerLabel);
    }

    private void ApplyShaderCamera()
    {
        if (_posterMat == null)
            return;
        _posterMat.SetShaderParameter("u_zoom", _camZoom);
        _posterMat.SetShaderParameter("u_cam_offset", _camOffset);
        _posterMat.SetShaderParameter("u_menu_veil", _menuVeil);
        _posterMat.SetShaderParameter("u_flash", _flashStrength);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;

        // 极其丝滑的阻尼跟随：鼠标视差 + 无人操作时的微弱悬浮呼吸漂移
        Vector2 idleDrift = new Vector2(
            MathF.Sin(_time * 0.36f) * 0.22f,
            MathF.Cos(_time * 0.27f) * 0.16f
        );
        Vector2 desired = new Vector2(
            Mathf.Clamp(_mouseTarget.X * 0.78f + idleDrift.X, -1f, 1f),
            Mathf.Clamp(_mouseTarget.Y * 0.72f + idleDrift.Y, -1f, 1f)
        );
        float smooth = 1f - MathF.Exp(-dt * 3.8f);
        _parallaxSmoothed = _parallaxSmoothed.Lerp(desired, smooth);

        if (_posterMat != null)
        {
            _posterMat.SetShaderParameter("u_time", _time);
            _posterMat.SetShaderParameter("u_parallax", _parallaxSmoothed);
        }

        // PressAnyKey 呼吸提示正弦律动
        if (_phase == TitlePhase.PressAnyKey && _pressAnyHintLabel != null)
        {
            float breath = 0.56f + 0.44f * (0.5f + 0.5f * MathF.Sin(_time * 2.4f));
            _pressAnyHintLabel.Modulate = new Color(1f, 1f, 1f, breath);
        }
    }
}
