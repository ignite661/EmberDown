using System;
using System.Collections.Generic;
using EmberDown.Autoloads;
using EmberDown.Utils;
using Godot;

namespace EmberDown.UI;

/// <summary>
/// EmberDown 零 AI 味 · 电影级冷开场与左翼画卷主菜单（方案 B 定版）：
/// - Phase 0 (ColdOpen)   ：1.85s 纯黑屏 + 哥特十字余烬圣徽静谧渐燃（零文字，按任意键可跳过）。
/// - Phase 1 (IntroReveal -> PressAnyKey)：暗幕散开推入 2.5D 云海圣堂动态油画；纯英文 3D 金属雕刻 Logo 稳立左上风暴暗云负空间，右半圣堂与十字天光 100% 完整露脸。
/// - Phase 2 (Transitioning -> MenuReady)：点击或按任意键唤醒后，Logo 原地沉稳微凝不乱飞，左侧纵排雕版宋体菜单配定制羽化光带与哥特菱锋星芒浮现。
/// - 古典墨染设置抽屉：无圆角羽化底幕 + 上下消融古铜边线 + 定制锻铁菱形滑块（主音量）+ 古典文字双选开关（窗口/全屏）。
/// </summary>
public partial class TitleScreenUi : Control
{
    public event Action RequestEnterCharacterSelect;

    /// <summary>
    /// 从选人界面返回主菜单时置为 true，直接跳过冷开场与点击开幕，停留在主菜单展开态。
    /// </summary>
    public bool StartExpanded { get; set; }

    private enum TitlePhase
    {
        ColdOpen,
        IntroReveal,
        PressAnyKey,
        Transitioning,
        MenuReady
    }

    private sealed class MenuItemRef
    {
        public Control Row;
        public Button Btn;
        public TextureRect CursorSigil;
        public TextureRect FocusBrush;
        public float BaseX;
    }

    private readonly List<MenuItemRef> _menuItems = new();
    private TitlePhase _phase = TitlePhase.ColdOpen;
    private int _focusedIndex;
    private float _time;
    private float _phaseElapsed;

    // 2.5D 鼠标视差 + 镜头动态（全在 Shader 浮点 UV 里平滑插值，零像素抖动）
    private ShaderMaterial _posterMat;
    private Vector2 _mouseTarget = Vector2.Zero;
    private Vector2 _parallaxSmoothed = Vector2.Zero;
    private Vector2 _camOffset = Vector2.Zero;
    private float _camZoom = 1.095f;
    private float _menuVeil;
    private float _flashStrength;

    // 冷开场专属层（纯黑幕 + 中心暗赤微晕 + 哥特十字余烬圣徽，零文字）
    private Control _coldOpenLayer;
    private ColorRect _coldBlackVeil;
    private TextureRect _coldEmberGlow;
    private TextureRect _coldEmblem;
    private Tween _introSequenceTween;

    // 方案 B 左翼画卷核心节点
    private TextureRect _artLogo;
    private Control _pressAnyHintBox;
    private Label _pressAnyHintLabel;
    private Control _menuContainer;
    private Label _versionLabel;
    private CpuParticles2D _burstSparks;

    // 零 AI 味古典墨染设置抽屉
    private Control _settingsRoot;
    private Label _volumeValLabel;
    private Control _sliderHitArea;
    private ColorRect _sliderFill;
    private TextureRect _sliderKnob;
    private bool _draggingVolume;
    private Button _windowModeBtn;
    private Button _fullscreenModeBtn;
    private TextureRect _modeUnderline;

    // 方案 B 黄金左翼坐标（640x360 逻辑坐标，严格对应 1280x720 预览稿 0.5x）
    private static readonly Vector2 LogoPosOpen = new(36f, 44f);
    private static readonly Vector2 LogoPosMenu = new(36f, 41f);
    private static readonly Vector2 LogoSize = new(258f, 101f);

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ClipContents = true;

        BuildLivingBackdrop();
        BuildDepthParticles();
        BuildArtLogo();
        BuildPressAnyKeyHint();
        BuildMenuStack();
        BuildGothicSettingsDrawer();
        BuildVersionStamp();
        BuildColdOpenStage();

        AudioManager.Instance?.PlayBgm("title_bgm", targetVolumeDb: -8f, fadeSec: 1.4f);

        if (StartExpanded)
            EnterMenuImmediately();
        else
            PlayColdOpenThenReveal();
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

            if (_draggingVolume && _settingsRoot != null && _settingsRoot.Visible)
                UpdateVolumeFromGlobalX(mm.Position.X);
        }
        else if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && !mb.Pressed)
        {
            if (_draggingVolume)
            {
                _draggingVolume = false;
                AudioManager.Instance?.PlaySfx("ui_hover", 0.04f, -9f);
            }
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // F11 全屏快捷键放行给 MainController，并顺手同步设定面板高亮
        if (@event is InputEventKey fKey && fKey.Keycode == Key.F11)
        {
            if (fKey.Pressed && !fKey.Echo)
                CallDeferred(MethodName.RefreshDisplayModeState);
            return;
        }

        if (_phase == TitlePhase.ColdOpen)
        {
            if (_phaseElapsed > 0.25f && IsWakeTrigger(@event))
            {
                SkipColdOpenToBackdrop();
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (_phase == TitlePhase.IntroReveal)
        {
            if (_phaseElapsed > 0.45f && IsWakeTrigger(@event))
            {
                TriggerMenuReveal();
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (_phase == TitlePhase.PressAnyKey)
        {
            if (IsWakeTrigger(@event))
            {
                TriggerMenuReveal();
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (_phase != TitlePhase.MenuReady)
            return;

        // 点击设定面板外侧轻巧关闭抽屉
        if (_settingsRoot != null && _settingsRoot.Visible && @event is InputEventMouseButton click && click.Pressed && click.ButtonIndex == MouseButton.Left)
        {
            Rect2 panelRect = new(_settingsRoot.GlobalPosition, _settingsRoot.Size);
            if (!panelRect.HasPoint(click.Position))
            {
                // 避免吞掉直接点左侧其他菜单项的点击
                bool clickedLeftMenu = click.Position.X < 168f && click.Position.Y > 170f && click.Position.Y < 290f;
                if (!clickedLeftMenu)
                {
                    ToggleSettings(false);
                    GetViewport().SetInputAsHandled();
                    return;
                }
            }
        }

        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;

        if (_settingsRoot != null && _settingsRoot.Visible)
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
            if (key.Keycode is Key.Shift or Key.Ctrl or Key.Alt or Key.Meta or Key.F11 or Key.Print)
                return false;
            return true;
        }
        return false;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 1. 电影级 2.5D 微动态油画舞台（原生 GPU Shader）
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildLivingBackdrop()
    {
        var voidBg = new ColorRect { Color = new Color("#060810") };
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
    vec2 base_uv = (UV - vec2(0.5)) / max(u_zoom, 1.01) + vec2(0.5) + u_cam_offset;
    vec2 safe_base = clamp(base_uv, vec2(0.003), vec2(0.997));

    float depth = texture(u_depth_tex, safe_base).r;
    float focus_depth = depth - 0.36;
    vec2 p_uv = base_uv - u_parallax * focus_depth * vec2(0.025, 0.016);
    vec2 safe_p = clamp(p_uv, vec2(0.003), vec2(0.997));

    vec3 mask = texture(u_mask_tex, safe_p).rgb;
    float flow_w = mask.r;
    float cross_w = mask.g;
    float ember_w = mask.b;

    vec4 base_col = texture(TEXTURE, safe_p);
    vec4 col = base_col;
    if (flow_w > 0.01) {
        float upper_zone = 1.0 - smoothstep(0.34, 0.54, safe_p.y);
        vec2 plume_dir = vec2(0.024, 0.011);
        vec2 cloud_dir = vec2(-0.015, 0.002);
        vec2 flow_dir = mix(cloud_dir, plume_dir, upper_zone);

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

    float cross_breath = 0.5 + 0.5 * sin(u_time * 1.35);
    float beam_shimmer = 0.5 + 0.5 * sin(safe_p.y * 18.0 - u_time * 2.2 + safe_p.x * 4.0);
    float sacred_gain = cross_w * (0.10 + 0.14 * cross_breath + 0.08 * beam_shimmer + u_flash * 0.48);
    col.rgb += vec3(1.0, 0.93, 0.76) * sacred_gain;

    float ember_wave = 0.5 + 0.5 * sin(u_time * 2.15 + safe_p.x * 14.0) * cos(u_time * 1.45 - safe_p.y * 10.0);
    float ember_gain = ember_w * (0.06 + 0.20 * ember_wave + u_flash * 0.25);
    col.rgb += vec3(1.0, 0.38, 0.08) * ember_gain;

    vec2 centered = UV - vec2(0.5);
    float radial = dot(centered, centered);
    float edge_vignette = smoothstep(0.16, 0.58, radial) * 0.30;
    col.rgb *= (1.0 - edge_vignette);

    // 方案 B 左翼柔雾：展开菜单时温柔压暗左侧 0~50% 风暴云海区，右侧圣堂与十字天光 100% 璀璨无损
    float left_veil = 1.0 - smoothstep(0.06, 0.52, UV.x);
    float veil_alpha = left_veil * u_menu_veil * 0.62;
    col.rgb = mix(col.rgb, vec3(0.024, 0.033, 0.058), veil_alpha);

    col.rgb += vec3(0.18, 0.13, 0.08) * u_flash * (0.32 + 0.68 * cross_w);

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
    // 2. 三景深实时粒子层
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

        var mistGrad = new Gradient();
        mistGrad.Offsets = new[] { 0f, 0.30f, 0.72f, 1f };
        mistGrad.Colors = new[]
        {
            new Color("#e8eef8", 0f),
            new Color("#dde6f4", 0.07f),
            new Color("#d6e0f0", 0.05f),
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

        var burstGrad = new Gradient();
        burstGrad.Offsets = new[] { 0f, 0.15f, 0.65f, 1f };
        burstGrad.Colors = new[]
        {
            new Color("#fff9dc", 1f),
            new Color("#ffd074", 0.92f),
            new Color("#ff6826", 0.58f),
            new Color("#82160c", 0f)
        };
        _burstSparks = new CpuParticles2D
        {
            Position = LogoPosOpen + new Vector2(LogoSize.X * 0.5f, LogoSize.Y * 0.5f),
            Texture = sparkTex,
            TextureFilter = TextureFilterEnum.Linear,
            Material = addMat,
            OneShot = true,
            Emitting = false,
            Explosiveness = 0.90f,
            Amount = 28,
            Lifetime = 1.15f,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(88, 12),
            Direction = new Vector2(0f, -1f),
            Spread = 180f,
            Gravity = new Vector2(-12f, -14f),
            InitialVelocityMin = 18f,
            InitialVelocityMax = 68f,
            DampingMin = 28f,
            DampingMax = 52f,
            ScaleAmountMin = 0.10f,
            ScaleAmountMax = 0.28f,
            ScaleAmountCurve = sparkCurve,
            ColorRamp = burstGrad
        };
        AddChild(_burstSparks);
    }

    /// <summary>
    /// Godot 4 TextureRect 安全构造器：必须先设 ExpandMode=IgnoreSize，再赋 Texture 与 Size，
    /// 彻底杜绝高分辨率贴图把控件撑回原始像素尺寸的引擎经典坑！
    /// </summary>
    private static TextureRect CreateSizedTextureRect(
        Texture2D tex,
        Vector2 pos,
        Vector2 size,
        TextureRect.StretchModeEnum stretch = TextureRect.StretchModeEnum.Scale)
    {
        var rect = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = stretch,
            TextureFilter = TextureFilterEnum.Linear,
            CustomMinimumSize = Vector2.Zero,
            MouseFilter = MouseFilterEnum.Ignore
        };
        rect.Texture = tex;
        rect.Position = pos;
        rect.Size = size;
        return rect;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 3. 纯英文 3D 金属雕刻艺术 Logo（方案 B 左翼黄金负空间）
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildArtLogo()
    {
        var logoTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Title/emberdown_logo.png");
        _artLogo = CreateSizedTextureRect(logoTex, LogoPosOpen, LogoSize, TextureRect.StretchModeEnum.KeepAspectCentered);
        _artLogo.Modulate = new Color(1f, 1f, 1f, 0f);
        AddChild(_artLogo);
    }

    private void BuildPressAnyKeyHint()
    {
        // 左翼对齐于 Logo 正下方黄金位置 (center X = 165, y = 288)
        float centerX = LogoPosOpen.X + LogoSize.X * 0.5f;
        _pressAnyHintBox = new Control
        {
            Position = new Vector2(centerX - 115f, 282f),
            Size = new Vector2(230f, 34f),
            Modulate = new Color(1f, 1f, 1f, 0f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(_pressAnyHintBox);

        // 无痕深空椭圆柔雾底托（边缘严格归零，肉眼零矩形边）
        var mistTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Title/hint_mist_backdrop.png");
        if (mistTex != null)
            _pressAnyHintBox.AddChild(CreateSizedTextureRect(mistTex, Vector2.Zero, new Vector2(230f, 34f)));

        // 左右两端自然消融的极细圣金光针（彻底告别键盘破折号 —）
        var needleL = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Title/hint_needle_left.png");
        var needleR = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Title/hint_needle_right.png");
        if (needleL != null)
            _pressAnyHintBox.AddChild(CreateSizedTextureRect(needleL, new Vector2(18f, 14f), new Vector2(46f, 6f)));
        if (needleR != null)
            _pressAnyHintBox.AddChild(CreateSizedTextureRect(needleR, new Vector2(166f, 14f), new Vector2(46f, 6f)));

        _pressAnyHintLabel = new Label
        {
            Text = "按任意键继续",
            Position = new Vector2(56f, 9f),
            Size = new Vector2(118f, 18f),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(_pressAnyHintLabel, 9, new Color("#f5ecda", 0.95f), glyphSpacing: 4);
        _pressAnyHintBox.AddChild(_pressAnyHintLabel);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 4. 零 AI 味左翼沉稳纵排菜单（思源雕版宋体 + 羽化光带 + 鎏金菱锋星芒）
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

        float startY = 182f;
        float stepY = 33f;
        AddMenuItem("启程", startY + stepY * 0, () =>
        {
            AudioManager.Instance?.PlaySfx("ui_click", 0.03f, -5f);
            RequestEnterCharacterSelect?.Invoke();
        });
        AddMenuItem("设定", startY + stepY * 1, () =>
        {
            AudioManager.Instance?.PlaySfx("ui_click", 0.04f, -7f);
            ToggleSettings(_settingsRoot == null || !_settingsRoot.Visible);
        });
        AddMenuItem("退出", startY + stepY * 2, () =>
        {
            AudioManager.Instance?.PlaySfx("ui_click", 0.04f, -7f);
            GetTree().Quit();
        });
    }

    private void AddMenuItem(string labelText, float yPos, Action onPressed)
    {
        int idx = _menuItems.Count;
        float baseX = 58f;

        var row = new Control
        {
            Position = new Vector2(0, yPos),
            Size = new Vector2(210, 28),
            Modulate = new Color(1f, 1f, 1f, 0f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        _menuContainer.AddChild(row);

        // 定制选中态羽化暗金光晕底带（零 ColorRect 矩形线！）
        var brushTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Title/menu_focus_brush.png");
        var focusBrush = CreateSizedTextureRect(brushTex, new Vector2(baseX - 14f, -1f), new Vector2(146f, 24f));
        focusBrush.Modulate = new Color(1f, 1f, 1f, 0f);
        row.AddChild(focusBrush);

        // 定制哥特鎏金菱锋星芒图标（彻底替代系统字符 ◆）
        var sigilTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Title/menu_cursor_sigil.png");
        var cursorSigil = CreateSizedTextureRect(sigilTex, new Vector2(baseX - 12f, 5f), new Vector2(12f, 12f), TextureRect.StretchModeEnum.KeepAspectCentered);
        cursorSigil.PivotOffset = new Vector2(6f, 6f);
        cursorSigil.Modulate = new Color(1f, 1f, 1f, 0f);
        row.AddChild(cursorSigil);

        var emptyStyle = new StyleBoxEmpty();
        var btn = new Button
        {
            Text = labelText,
            Position = new Vector2(baseX, 0f),
            Size = new Vector2(128f, 24f),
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

        var serifFont = GothicUiTheme.GetSerifMenuFont(extraGlyphSpacing: 6);
        if (serifFont != null)
            btn.AddThemeFontOverride("font", serifFont);
        btn.AddThemeFontSizeOverride("font_size", 13);
        btn.AddThemeColorOverride("font_color", new Color("#dcd4cc", 0.84f));
        btn.AddThemeColorOverride("font_hover_color", new Color("#f8e0ae", 1f));
        btn.AddThemeColorOverride("font_pressed_color", new Color("#ffae52", 1f));
        // 零网游粗黑描边，改用干净柔和下影！
        btn.AddThemeConstantOverride("outline_size", 0);
        btn.AddThemeColorOverride("font_shadow_color", new Color("#050710", 0.80f));
        btn.AddThemeConstantOverride("shadow_offset_x", 0);
        btn.AddThemeConstantOverride("shadow_offset_y", 1);
        btn.AddThemeConstantOverride("shadow_outline_size", 0);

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
            CursorSigil = cursorSigil,
            FocusBrush = focusBrush,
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
                focused ? new Color("#f8e0ae", 1f) : new Color("#d8d2cc", 0.82f)
            );
            var tw = CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(item.Btn, "position:x", focused ? item.BaseX + 6f : item.BaseX, 0.18f)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(item.CursorSigil, "modulate:a", focused ? 1f : 0f, 0.16f);
            tw.TweenProperty(item.FocusBrush, "modulate:a", focused ? 1f : 0f, 0.20f)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 5. 零 AI 味古典墨染设置抽屉（无圆角底幕 + 定制锻铁菱形滑块 + 窗口/全屏双选）
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildGothicSettingsDrawer()
    {
        _settingsRoot = new Control
        {
            Position = new Vector2(180f, 174f),
            Size = new Vector2(204f, 118f),
            Visible = false,
            MouseFilter = MouseFilterEnum.Stop
        };
        AddChild(_settingsRoot);

        // 无圆角古典墨染羽化底幕 + 上下两端消融古铜细边线
        var veilTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Title/settings_veil_panel.png");
        if (veilTex != null)
            _settingsRoot.AddChild(CreateSizedTextureRect(veilTex, Vector2.Zero, _settingsRoot.Size));

        // 标题：设 定
        var hdr = new Label
        {
            Text = "设定",
            Position = new Vector2(16f, 12f),
            Size = new Vector2(80f, 16f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(hdr, 10, new Color("#eee0c6", 0.96f), glyphSpacing: 5);
        _settingsRoot.AddChild(hdr);

        // ── 行 1：主音量 + 定制锻铁细轨与鎏金菱形抓手（彻底取代原生 HSlider！）──
        var volTitle = new Label
        {
            Text = "主音量",
            Position = new Vector2(16f, 34f),
            Size = new Vector2(80f, 14f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(volTitle, 9, new Color("#d6cec4", 0.92f), glyphSpacing: 2);
        _settingsRoot.AddChild(volTitle);

        float initVol = AudioManager.Instance?.MasterVolume ?? 0.85f;
        _volumeValLabel = new Label
        {
            Text = $"{Mathf.RoundToInt(initVol * 100f)}%",
            Position = new Vector2(138f, 34f),
            Size = new Vector2(50f, 14f),
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(_volumeValLabel, 8, new Color("#ecc686", 0.95f), glyphSpacing: 1, useCinzel: true);
        _settingsRoot.AddChild(_volumeValLabel);

        // 定制可拖拽滑块交互区 (x: 16..188, w=172)
        _sliderHitArea = new Control
        {
            Position = new Vector2(16f, 47f),
            Size = new Vector2(172f, 16f),
            MouseDefaultCursorShape = CursorShape.PointingHand
        };
        _sliderHitArea.GuiInput += OnSliderGuiInput;
        _settingsRoot.AddChild(_sliderHitArea);

        // 底层冷铁细轨 + 左右刻槽锚点
        _sliderHitArea.AddChild(new ColorRect
        {
            Position = new Vector2(0f, 7f),
            Size = new Vector2(172f, 2f),
            Color = new Color("#2e344a", 0.88f),
            MouseFilter = MouseFilterEnum.Ignore
        });
        _sliderHitArea.AddChild(new ColorRect
        {
            Position = new Vector2(0f, 5f),
            Size = new Vector2(1f, 6f),
            Color = new Color("#887862", 0.80f),
            MouseFilter = MouseFilterEnum.Ignore
        });
        _sliderHitArea.AddChild(new ColorRect
        {
            Position = new Vector2(171f, 5f),
            Size = new Vector2(1f, 6f),
            Color = new Color("#887862", 0.80f),
            MouseFilter = MouseFilterEnum.Ignore
        });

        _sliderFill = new ColorRect
        {
            Position = new Vector2(0f, 7f),
            Size = new Vector2(172f * initVol, 2f),
            Color = new Color("#e8b262", 0.94f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        _sliderHitArea.AddChild(_sliderFill);

        var sigilTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Title/menu_cursor_sigil.png");
        _sliderKnob = CreateSizedTextureRect(sigilTex, new Vector2(172f * initVol - 6f, 2f), new Vector2(12f, 12f), TextureRect.StretchModeEnum.KeepAspectCentered);
        _sliderHitArea.AddChild(_sliderKnob);

        // ── 行 2：显示模式古典双选文字切换（窗口 / 全屏）──
        var modeTitle = new Label
        {
            Text = "显示模式",
            Position = new Vector2(16f, 74f),
            Size = new Vector2(84f, 14f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(modeTitle, 9, new Color("#d6cec4", 0.92f), glyphSpacing: 2);
        _settingsRoot.AddChild(modeTitle);

        var underlineTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Title/focus_underline_center.png");
        _modeUnderline = CreateSizedTextureRect(underlineTex, new Vector2(114f, 80f), new Vector2(36f, 10f));
        _settingsRoot.AddChild(_modeUnderline);

        _windowModeBtn = CreateModeSwitchButton("窗口", new Vector2(118f, 72f), () => ApplyDisplayMode(fullscreen: false));
        _fullscreenModeBtn = CreateModeSwitchButton("全屏", new Vector2(156f, 72f), () => ApplyDisplayMode(fullscreen: true));
        _settingsRoot.AddChild(_windowModeBtn);
        _settingsRoot.AddChild(_fullscreenModeBtn);

        // 底部极克制提示
        var escHint = new Label
        {
            Text = "ESC  返回",
            Position = new Vector2(16f, 97f),
            Size = new Vector2(172f, 14f),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(escHint, 8, new Color("#a8a4b2", 0.78f), glyphSpacing: 2);
        _settingsRoot.AddChild(escHint);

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
            FocusMode = FocusModeEnum.None,
            Flat = true,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            TextureFilter = TextureFilterEnum.Linear
        };
        btn.AddThemeStyleboxOverride("normal", empty);
        btn.AddThemeStyleboxOverride("hover", empty);
        btn.AddThemeStyleboxOverride("pressed", empty);
        btn.AddThemeStyleboxOverride("focus", empty);
        var f = GothicUiTheme.GetSerifMenuFont(extraGlyphSpacing: 1);
        if (f != null) btn.AddThemeFontOverride("font", f);
        btn.AddThemeFontSizeOverride("font_size", 9);
        btn.AddThemeConstantOverride("outline_size", 0);
        btn.AddThemeColorOverride("font_shadow_color", new Color("#050710", 0.78f));
        btn.AddThemeConstantOverride("shadow_offset_y", 1);
        btn.AddThemeConstantOverride("shadow_outline_size", 0);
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
        ratio = Mathf.Round(ratio * 20f) / 20f; // 5% 细腻步进
        AudioManager.Instance?.SetMasterVolume(ratio, persist: true);
        SyncVolumeVisual(ratio);
    }

    private void SyncVolumeVisual(float ratio)
    {
        float w = _sliderHitArea != null ? _sliderHitArea.Size.X : 172f;
        if (_sliderFill != null) _sliderFill.Size = new Vector2(w * ratio, 2f);
        if (_sliderKnob != null) _sliderKnob.Position = new Vector2(w * ratio - 6f, 2f);
        if (_volumeValLabel != null) _volumeValLabel.Text = $"{Mathf.RoundToInt(ratio * 100f)}%";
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
            float targetX = isFull ? 155f : 117f;
            var tw = CreateTween();
            tw.TweenProperty(_modeUnderline, "position:x", targetX, 0.16f)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }
    }

    private void ToggleSettings(bool show)
    {
        if (_settingsRoot == null)
            return;

        if (show)
        {
            SyncVolumeVisual(AudioManager.Instance?.MasterVolume ?? 0.85f);
            RefreshDisplayModeState();
            _settingsRoot.Visible = true;
            _settingsRoot.Modulate = new Color(1f, 1f, 1f, 0f);
            _settingsRoot.Position = new Vector2(174f, 174f);
            var tw = CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(_settingsRoot, "modulate:a", 1f, 0.18f)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(_settingsRoot, "position:x", 180f, 0.22f)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }
        else
        {
            _draggingVolume = false;
            var tw = CreateTween();
            tw.TweenProperty(_settingsRoot, "modulate:a", 0f, 0.12f);
            tw.TweenCallback(Callable.From(() => _settingsRoot.Visible = false));
        }
    }

    private void BuildVersionStamp()
    {
        _versionLabel = new Label
        {
            Text = "v0.1.2",
            Position = new Vector2(560f, 340f),
            Size = new Vector2(66f, 14f),
            HorizontalAlignment = HorizontalAlignment.Right,
            Modulate = new Color(1f, 1f, 1f, 0f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleCinemaLabel(_versionLabel, 7, new Color("#bab8c6", 0.65f), glyphSpacing: 1, useCinzel: true);
        AddChild(_versionLabel);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 6. 极简黑屏冷开场层（1.85s 十字余烬圣徽渐燃 · 零文字）
    // ═══════════════════════════════════════════════════════════════════════
    private void BuildColdOpenStage()
    {
        _coldOpenLayer = new Control
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        _coldOpenLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_coldOpenLayer);

        _coldBlackVeil = new ColorRect
        {
            Color = new Color("#04050a", 1f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        _coldBlackVeil.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _coldOpenLayer.AddChild(_coldBlackVeil);

        // 极克制暗红炭火径向微晕
        var glowTex = CreateSoftGlowTexture(96, 2.2f);
        _coldEmberGlow = CreateSizedTextureRect(glowTex, new Vector2(320f - 105f, 180f - 105f), new Vector2(210f, 210f));
        _coldEmberGlow.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _coldEmberGlow.Modulate = new Color(0.55f, 0.22f, 0.10f, 0f);
        _coldOpenLayer.AddChild(_coldEmberGlow);

        var emblemTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/Title/cold_open_emblem.png");
        _coldEmblem = CreateSizedTextureRect(emblemTex, new Vector2(320f - 66f, 180f - 66f), new Vector2(132f, 132f), TextureRect.StretchModeEnum.KeepAspectCentered);
        _coldEmblem.PivotOffset = new Vector2(66f, 66f);
        _coldEmblem.Scale = new Vector2(0.90f, 0.90f);
        _coldEmblem.Modulate = new Color(1f, 1f, 1f, 0f);
        _coldOpenLayer.AddChild(_coldEmblem);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 7. 电影感演出编排：ColdOpen -> IntroReveal -> PressAnyKey -> MenuReady
    // ═══════════════════════════════════════════════════════════════════════
    private void PlayColdOpenThenReveal()
    {
        _phase = TitlePhase.ColdOpen;
        _phaseElapsed = 0f;
        _camZoom = 1.105f;
        _camOffset = new Vector2(-0.008f, 0.005f);
        _menuVeil = 0f;
        _flashStrength = 0f;
        ApplyShaderCamera();

        _artLogo.Position = LogoPosOpen + new Vector2(0f, 8f);
        _artLogo.Modulate = new Color(1f, 1f, 1f, 0f);
        _pressAnyHintBox.Modulate = new Color(1f, 1f, 1f, 0f);
        _versionLabel.Modulate = new Color(1f, 1f, 1f, 0f);

        _introSequenceTween?.Kill();
        _introSequenceTween = CreateTween();
        _introSequenceTween.SetParallel(true);

        // 0.15s -> 0.80s: 哥特十字余烬圣徽静谧燃起
        _introSequenceTween.TweenProperty(_coldEmblem, "modulate:a", 1f, 0.65f).SetDelay(0.15f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        _introSequenceTween.TweenProperty(_coldEmblem, "scale", Vector2.One, 0.85f).SetDelay(0.15f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _introSequenceTween.TweenProperty(_coldEmberGlow, "modulate:a", 0.58f, 0.72f).SetDelay(0.18f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);

        // 1.38s -> 1.88s: 圣徽微绽消散，无缝进入云海圣堂画卷
        _introSequenceTween.TweenProperty(_coldEmblem, "modulate:a", 0f, 0.50f).SetDelay(1.38f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        _introSequenceTween.TweenProperty(_coldEmblem, "scale", new Vector2(1.07f, 1.07f), 0.50f).SetDelay(1.38f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _introSequenceTween.TweenProperty(_coldEmberGlow, "modulate:a", 0f, 0.50f).SetDelay(1.38f);

        _introSequenceTween.TweenCallback(Callable.From(BeginBackdropReveal)).SetDelay(1.78f);
    }

    private void SkipColdOpenToBackdrop()
    {
        if (_phase != TitlePhase.ColdOpen)
            return;

        _introSequenceTween?.Kill();
        var fadeEmblem = CreateTween();
        fadeEmblem.SetParallel(true);
        fadeEmblem.TweenProperty(_coldEmblem, "modulate:a", 0f, 0.22f);
        fadeEmblem.TweenProperty(_coldEmberGlow, "modulate:a", 0f, 0.22f);
        BeginBackdropReveal();
    }

    private void BeginBackdropReveal()
    {
        if (_phase is TitlePhase.IntroReveal or TitlePhase.PressAnyKey or TitlePhase.Transitioning or TitlePhase.MenuReady)
            return;

        _phase = TitlePhase.IntroReveal;
        _phaseElapsed = 0f;

        _introSequenceTween?.Kill();
        var tw = CreateTween();
        tw.SetParallel(true);

        // 黑幕如晨雾退去，先让玩家独享 0.45s 纯净云海圣堂与十字天光
        tw.TweenProperty(_coldBlackVeil, "modulate:a", 0f, 1.15f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tw.TweenCallback(Callable.From(() => _coldOpenLayer.Visible = false)).SetDelay(1.20f);

        // 镜头缓慢平拉定格
        tw.TweenMethod(Callable.From<float>(v => { _camZoom = v; ApplyShaderCamera(); }), _camZoom, 1.045f, 2.1f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tw.TweenMethod(Callable.From<Vector2>(v => { _camOffset = v; ApplyShaderCamera(); }), _camOffset, Vector2.Zero, 2.1f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);

        // 0.45s 后定制纯英文金属 Logo 在左上青蓝暗云黄金位优雅凝实
        tw.TweenProperty(_artLogo, "modulate:a", 1f, 0.90f).SetDelay(0.45f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(_artLogo, "position:y", LogoPosOpen.Y, 1.05f).SetDelay(0.45f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);

        // 1.15s 后极简提示浮现，解锁 PressAnyKey
        tw.TweenProperty(_pressAnyHintBox, "modulate:a", 1f, 0.65f).SetDelay(1.12f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tw.TweenCallback(Callable.From(() =>
        {
            if (_phase == TitlePhase.IntroReveal)
            {
                _phase = TitlePhase.PressAnyKey;
                _phaseElapsed = 0f;
            }
        })).SetDelay(1.20f);
    }

    private void TriggerMenuReveal()
    {
        if (_phase == TitlePhase.Transitioning || _phase == TitlePhase.MenuReady)
            return;

        _phase = TitlePhase.Transitioning;
        _phaseElapsed = 0f;

        AudioManager.Instance?.PlaySfx("ui_click", 0.02f, -6f);
        if (_burstSparks != null)
        {
            _burstSparks.Position = LogoPosMenu + new Vector2(LogoSize.X * 0.5f, LogoSize.Y * 0.5f);
            _burstSparks.Restart();
            _burstSparks.Emitting = true;
        }

        var tw = CreateTween();
        tw.SetParallel(true);

        // 1. 提示迅速轻散
        tw.TweenProperty(_pressAnyHintBox, "modulate:a", 0f, 0.22f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);

        // 2. 右侧圣堂十字天光一瞬圣金呼吸微闪
        tw.TweenMethod(Callable.From<float>(v => { _flashStrength = v; ApplyShaderCamera(); }), 0f, 0.48f, 0.14f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenMethod(Callable.From<float>(v => { _flashStrength = v; ApplyShaderCamera(); }), 0.48f, 0f, 0.68f).SetDelay(0.14f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);

        // 3. 镜头极沉稳地微推聚焦圣堂 + 左侧风暴暗云柔雾浮起
        tw.TweenMethod(Callable.From<float>(v => { _camZoom = v; ApplyShaderCamera(); }), _camZoom, 1.070f, 0.80f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tw.TweenMethod(Callable.From<Vector2>(v => { _camOffset = v; ApplyShaderCamera(); }), _camOffset, new Vector2(0.020f, -0.005f), 0.80f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tw.TweenMethod(Callable.From<float>(v => { _menuVeil = v; ApplyShaderCamera(); }), _menuVeil, 1.0f, 0.72f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);

        // 4. 艺术 Logo 原地沉稳微抬 3px 凝实（绝不做轻浮 PPT 飞字！）
        tw.TweenProperty(_artLogo, "modulate:a", 1f, 0.28f);
        tw.TweenProperty(_artLogo, "position", LogoPosMenu, 0.55f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);

        // 5. 左翼雕版宋体菜单错峰优雅浮现
        _menuContainer.Visible = true;
        for (int i = 0; i < _menuItems.Count; i++)
        {
            var item = _menuItems[i];
            item.Row.Position = new Vector2(-12f, item.Row.Position.Y);
            item.Row.Modulate = new Color(1f, 1f, 1f, 0f);
            float delay = 0.20f + i * 0.085f;
            tw.TweenProperty(item.Row, "position:x", 0f, 0.42f).SetDelay(delay)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(item.Row, "modulate:a", 1f, 0.38f).SetDelay(delay)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        }

        tw.TweenProperty(_versionLabel, "modulate:a", 1f, 0.48f).SetDelay(0.45f);
        tw.TweenCallback(Callable.From(() =>
        {
            _phase = TitlePhase.MenuReady;
            _phaseElapsed = 0f;
            SetFocusedIndex(0, playSfx: false);
        })).SetDelay(0.55f);
    }

    private void EnterMenuImmediately()
    {
        _phase = TitlePhase.MenuReady;
        _phaseElapsed = 0f;
        _camZoom = 1.070f;
        _camOffset = new Vector2(0.020f, -0.005f);
        _menuVeil = 1.0f;
        _flashStrength = 0f;
        ApplyShaderCamera();

        _pressAnyHintBox.Visible = false;
        _artLogo.Position = LogoPosMenu;
        _artLogo.Modulate = Colors.White;

        _menuContainer.Visible = true;
        foreach (var item in _menuItems)
        {
            item.Row.Position = new Vector2(0f, item.Row.Position.Y);
            item.Row.Modulate = Colors.White;
        }
        _versionLabel.Modulate = Colors.White;
        SetFocusedIndex(0, playSfx: false);

        // 从选人返回时直接跳过冷开场圣徽，仅做 0.26s 轻柔暗幕散开
        _coldEmblem.Visible = false;
        _coldEmberGlow.Visible = false;
        _coldBlackVeil.Modulate = new Color(1f, 1f, 1f, 0.85f);
        var tw = CreateTween();
        tw.TweenProperty(_coldBlackVeil, "modulate:a", 0f, 0.26f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tw.TweenCallback(Callable.From(() => _coldOpenLayer.Visible = false));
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
        _phaseElapsed += dt;

        // 鼠标 2.5D 视差平滑阻尼跟随
        Vector2 idleDrift = new(
            MathF.Sin(_time * 0.36f) * 0.20f,
            MathF.Cos(_time * 0.27f) * 0.14f
        );
        Vector2 desired = new(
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

        // PressAnyKey 极舒缓正弦呼吸
        if (_phase == TitlePhase.PressAnyKey && _pressAnyHintLabel != null)
        {
            float breath = 0.58f + 0.42f * (0.5f + 0.5f * MathF.Sin(_time * 2.2f));
            _pressAnyHintLabel.Modulate = new Color(1f, 1f, 1f, breath);
        }

        // 当前焦点菜单项的哥特菱锋星芒微呼吸闪烁
        if (_phase == TitlePhase.MenuReady && _focusedIndex >= 0 && _focusedIndex < _menuItems.Count)
        {
            var sigil = _menuItems[_focusedIndex].CursorSigil;
            if (sigil != null)
            {
                float s = 0.94f + 0.10f * (0.5f + 0.5f * MathF.Sin(_time * 3.4f));
                sigil.Scale = new Vector2(s, s);
            }
        }
    }
}
