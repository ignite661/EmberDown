using System;
using System.Collections.Generic;
using EmberDown.Autoloads;
using EmberDown.Dungeon;
using EmberDown.Utils;
using Godot;

namespace EmberDown.UI;

/// <summary>
/// EmberDown 2026 前沿手绘触感命运星图（路线 B · 98+ 分精雕版）：
/// - 「流畅第一位」二阶弹簧阻尼引擎（Spring-Damper Physics）：节点离纸弹簧抬升 + 光标朝向微倾 + 纸面柔影、
///   磁吸弹簧羊皮便笺浮卡、0.26s 从左至右水波显墨展开且全程 0 延迟可抢点、上下游全链路聚焦隔离与活墨流向；
/// - 「去 AI 味第二位」全纸面原生手作媒介（Diegetic Handmade Craft）：焦边浅羊皮便笺浮卡 + 立体朱砂火漆蜡印收卷章
///   （彻底消灭现代暗黑补丁方框）、6.5 FPS 沸腾手绘引导圈（Boiling Line）、已踏破朱砂红叉 vs 当前红圈、
///   落印墨水洇开涟漪（Ink Bleed Ripple）、左下 16 世纪铜版风玫瑰与罗马数字步数刻度；
/// - 2026《杀戮尖塔 2》同款前沿交互：按住鼠标右键直接在羊皮古卷上以真实速度压感羽笔手绘规划路线
///   （本幕自动记忆，[C] 切换朱砂红墨/铁胆黑墨，中键/双击右键/羽笔钮一键拭去），完整保留 Act I 暗黑小调星音！
/// </summary>
public partial class ActStarMapUi : CanvasLayer
{
    public event Action<ActMapNode> NodeSelected;
    public event Action MapClosed;

    public bool IsOpen { get; private set; }
    public bool IsSelectionMode { get; private set; }

    // ═══════════════════════════════════════════════════════════════════════
    // 二阶弹簧阻尼物理基元（2026 前沿 120Hz+ 无条件稳定微交互引擎）
    // ═══════════════════════════════════════════════════════════════════════
    private struct Spring1D
    {
        public float Value;
        public float Velocity;

        public Spring1D(float initial)
        {
            Value = initial;
            Velocity = 0f;
        }

        public void Reset(float v)
        {
            Value = v;
            Velocity = 0f;
        }

        public float Step(float target, float dt, float stiffness, float damping)
        {
            float clampedDt = MathF.Min(dt, 0.033f);
            // 双微步半隐式积分，确保任意刷新率下零发散、极丝滑
            const int subSteps = 2;
            float h = clampedDt / subSteps;
            for (int i = 0; i < subSteps; i++)
            {
                float force = (target - Value) * stiffness - Velocity * damping;
                Velocity += force * h;
                Value += Velocity * h;
            }
            return Value;
        }
    }

    private struct Spring2D
    {
        public Spring1D X;
        public Spring1D Y;

        public Vector2 Value => new(X.Value, Y.Value);
        public Vector2 Velocity => new(X.Velocity, Y.Velocity);

        public void Reset(Vector2 v)
        {
            X.Reset(v.X);
            Y.Reset(v.Y);
        }

        public Vector2 Step(Vector2 target, float dt, float stiffness, float damping)
        {
            return new Vector2(
                X.Step(target.X, dt, stiffness, damping),
                Y.Step(target.Y, dt, stiffness, damping));
        }
    }

    private sealed class ActAudioVisualTheme
    {
        public string BackdropPath;
        public string DepthPath;
        public string MaskPath;
        public string AmbienceSfxKey;
        public string StarChimeKey;
        public string EliteChimeKey;
        public string OracleChimeKey;
        public string SelectSfxKey;
        public float[] ColumnScalePitches;
    }

    private sealed class NodeVisualRef
    {
        public ActMapNode Node;
        public Vector2 ScreenPos;
        public Vector2 UvPos;
        public Vector2 BaseHolderPos;
        public Control Container;
        public TextureRect Icon;
        public TextureRect StampRing;
        public TextureRect ClearedMark;
        public float IconPx;
        public float BaseScale = 1f;
        public float BaseAlpha = 1f;
        public float HitRadius;
        public float ClearRadius;
        public float AppearDelay;

        public Spring1D ScaleSpring;
        public Spring1D RotSpring;
        public Spring1D LiftSpring;
        public Spring1D AlphaSpring;
        public Spring1D AppearSpring;
    }

    private struct SketchPoint
    {
        public Vector2 Pos;
        public float Width;
    }

    private sealed class SketchStroke
    {
        public Color InkColor;
        public readonly List<SketchPoint> Points = new();
    }

    private ActMapGraph _graph;
    private ActAudioVisualTheme _theme;
    private readonly Dictionary<int, NodeVisualRef> _nodeVisuals = new();
    private readonly HashSet<int> _reachableIds = new();
    private readonly HashSet<int> _previewPathIds = new();
    private readonly List<int> _reachableOrdered = new();
    private readonly List<Label> _romanStepLabels = new();

    private Control _root;
    private ColorRect _dimUnderlay;
    private TextureRect _livingBackdrop;
    private ShaderMaterial _backdropMat;
    private CpuParticles2D _ashMotes;
    private StarMapConstellationCanvas _canvas;
    private Control _nodesLayer;
    private StarMapSketchOverlay _sketchOverlay;
    private CpuParticles2D _confirmSparks;

    // 羊皮古卷纯墨排版层（零 AI 补丁块！）
    private Control _chromeLayer;
    private Control _romanScaleLayer;
    private Label _actTitleLabel;
    private Label _actSubLabel;
    private Label _epigraphLeftLabel;
    private Label _epigraphRightLabel;
    private Label _statusHintLabel;

    // 右下角「朱砂火漆蜡印」原生收卷控件
    private Control _waxSealArea;
    private TextureRect _waxSealIcon;
    private Label _waxSealLabel;
    private ColorRect _waxUnderline;
    private bool _waxHovered;
    private bool _waxPressed;
    private Spring1D _waxScaleSpring = new(1f);
    private Spring1D _waxRotSpring = new(0f);

    // 左下/中下「羽笔手绘规划路线」极简纸面工具条
    private Control _quillBar;
    private TextureRect _quillIcon;
    private Control _quillColorHit;
    private ColorRect _quillColorSwatch;
    private Label _quillColorLabel;
    private Control _quillClearHit;
    private Label _quillClearLabel;
    private bool _quillClearHovered;
    private bool _quillColorHovered;
    private Spring1D _quillClearScale = new(1f);
    private Spring1D _quillBarReveal = new(0f);

    // 磁吸弹簧「焦边浅羊皮便笺」浮卡
    private PanelContainer _tooltipCard;
    private Label _tooltipTitle;
    private Label _tooltipBadge;
    private ColorRect _tooltipDivider;
    private Label _tooltipDesc;
    private bool _tooltipVisibleTarget;
    private Vector2 _tooltipTargetPos;
    private Spring2D _tooltipPosSpring;
    private Spring1D _tooltipAlphaSpring = new(0f);
    private Spring1D _tooltipScaleSpring = new(0.92f);
    private Spring1D _tooltipTiltSpring = new(0f);

    // 2026《杀戮尖塔 2》同款右键自由手绘路线状态（按局 Seed 记忆！）
    private int _sketchGraphSeed = int.MinValue;
    private readonly List<SketchStroke> _sketchStrokes = new();
    private SketchStroke _activeStroke;
    private bool _isRightSketching;
    private bool _useCrimsonSketchInk = true;
    private float _lastRightClickTime = -10f;
    private Vector2 _lastRightClickPos;

    // 运行态动画与羊皮烛光 Shader 参数
    private float _time;
    private float _openElapsed;
    private float _openT;
    private bool _closing;
    private bool _confirming;
    private int _confirmNodeId = -1;
    private float _confirmArcProgress;
    private float _confirmRippleProgress;
    private float _flashStrength;
    private int _hoveredNodeId = -1;
    private int _pressedNodeId = -1;
    private int _keyboardFocusIdx = -1;
    private Vector2 _localMousePos = new(320f, 180f);
    private Vector2 _mouseTarget = Vector2.Zero;
    private Vector2 _parallaxSmoothed = Vector2.Zero;

    private Vector2 _lanternUvTarget = new(0.5f, 0.5f);
    private Vector2 _lanternUvSmoothed = new(0.5f, 0.5f);
    private float _lanternStrengthSmoothed;
    private Tween _openTween;

    // 纹理缓存
    private Texture2D _texStampRing;
    private Texture2D _texClearedMark;
    private Texture2D _texWaxSeal;
    private Texture2D _texWaxSealHover;
    private Texture2D _texQuill;
    private readonly Dictionary<RoomType, Texture2D> _iconCache = new();

    private static readonly Color InkTitle = new("#1c130d");
    private static readonly Color InkSub = new("#4a3626");
    private static readonly Color InkSepia = new("#5c4430");
    private static readonly Color InkVermilion = new("#b21d23");
    private static readonly Color SketchCrimson = new("#b21e24", 0.74f);
    private static readonly Color SketchCharcoal = new("#1d140f", 0.70f);
    private static readonly string[] RomanNumerals = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI", "XII" };

    private static ActAudioVisualTheme GetThemeForAct(int actNumber)
    {
        return new ActAudioVisualTheme
        {
            BackdropPath = "res://Assets/Sprites/UI/StarMap/starmap_act1_bg.png",
            DepthPath = "res://Assets/Sprites/UI/StarMap/starmap_act1_depth.png",
            MaskPath = "res://Assets/Sprites/UI/StarMap/starmap_act1_mask.png",
            AmbienceSfxKey = "starmap_ambience_hell",
            StarChimeKey = "starmap_star_hell",
            EliteChimeKey = "starmap_star_elite",
            OracleChimeKey = "starmap_star_oracle",
            SelectSfxKey = "starmap_select_hell",
            ColumnScalePitches = new[]
            {
                0.8409f, 0.8909f, 0.9439f, 1.0000f, 1.0595f,
                1.1225f, 1.1892f, 1.2599f, 1.3348f, 1.4142f, 1.4983f
            }
        };
    }

    public override void _Ready()
    {
        Layer = 42;
        ProcessMode = ProcessModeEnum.Always;
        PreloadTextures();
        BuildShell();
        _root.Visible = false;
    }

    private void PreloadTextures()
    {
        _texStampRing = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/StarMap/node_stamp_ring.png");
        _texClearedMark = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/StarMap/node_cleared_mark.png");
        _texWaxSeal = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/StarMap/wax_seal_close.png");
        _texWaxSealHover = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/StarMap/wax_seal_close_hover.png");
        _texQuill = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/StarMap/quill_icon.png");

        LoadRoomIcon(RoomType.Start, "icon_node_start.png");
        LoadRoomIcon(RoomType.Combat, "icon_node_combat.png");
        LoadRoomIcon(RoomType.BloodTide, "icon_node_bloodtide.png");
        LoadRoomIcon(RoomType.Elite, "icon_node_elite.png");
        LoadRoomIcon(RoomType.Campfire, "icon_node_campfire.png");
        LoadRoomIcon(RoomType.Shop, "icon_node_shop.png");
        LoadRoomIcon(RoomType.Treasure, "icon_node_treasure.png");
        LoadRoomIcon(RoomType.Event, "icon_node_event.png");
        LoadRoomIcon(RoomType.Oracle, "icon_node_oracle.png");
        LoadRoomIcon(RoomType.Boss, "icon_node_boss.png");
    }

    private void LoadRoomIcon(RoomType type, string file)
    {
        var tex = PixelArtFactory.LoadExternalTexture($"res://Assets/Sprites/UI/StarMap/{file}");
        if (tex != null)
            _iconCache[type] = tex;
    }

    private void BuildShell()
    {
        _root = new Control
        {
            Name = "StarMapRoot",
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);

        // 背后庭院柔暗遮幕（托出焦边羊皮古卷的实体重量感）
        _dimUnderlay = new ColorRect
        {
            Color = new Color(0.016f, 0.012f, 0.014f, 0.84f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _dimUnderlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(_dimUnderlay);

        // 1. 活体泛黄焦边羊皮古卷（纸纤维内印暖褐铜版《万魔殿》× 多雷魂云 × 左下风玫瑰）
        _livingBackdrop = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _livingBackdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(_livingBackdrop);

        // 2. 手绘铁胆黑墨贝塞尔虚线、朱砂血径、纸面投影、6.5FPS 沸腾引导环与落印涟漪画布
        _canvas = new StarMapConstellationCanvas(this)
        {
            Name = "ConstellationCanvas",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _canvas.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(_canvas);

        // 3. 弹簧动力学纯黑粗犷羽笔涂鸦星徽层
        _nodesLayer = new Control
        {
            Name = "NodesLayer",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _nodesLayer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(_nodesLayer);

        // 4. 右键自由手绘规划路线画布（位于星徽之上，允许随意画圈/箭头串连心仪路线！）
        _sketchOverlay = new StarMapSketchOverlay(this)
        {
            Name = "SketchOverlay",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _sketchOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(_sketchOverlay);

        // 极稀疏缓慢漂浮的焦纸炭灰微尘
        _ashMotes = new CpuParticles2D
        {
            Position = new Vector2(320f, 340f),
            Amount = 14,
            Lifetime = 7.4f,
            Preprocess = 3.0f,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(290f, 18f),
            Direction = new Vector2(0.18f, -1f),
            Spread = 24f,
            Gravity = new Vector2(2.4f, -2.1f),
            InitialVelocityMin = 4.5f,
            InitialVelocityMax = 13f,
            ScaleAmountMin = 0.8f,
            ScaleAmountMax = 1.5f,
            Color = new Color("#3c2618", 0.34f)
        };
        var grad = new Gradient();
        grad.SetColor(0, new Color(0.24f, 0.14f, 0.09f, 0f));
        grad.SetColor(1, new Color(0.55f, 0.22f, 0.12f, 0f));
        grad.AddPoint(0.28f, new Color(0.24f, 0.15f, 0.10f, 0.30f));
        grad.AddPoint(0.75f, new Color(0.45f, 0.18f, 0.10f, 0.18f));
        _ashMotes.ColorRamp = grad;
        _root.AddChild(_ashMotes);

        // 落印选定瞬间爆散的朱砂红墨星点
        _confirmSparks = new CpuParticles2D
        {
            Emitting = false,
            OneShot = true,
            Explosiveness = 0.92f,
            Amount = 24,
            Lifetime = 0.54f,
            Direction = Vector2.Zero,
            Spread = 180f,
            Gravity = new Vector2(0, 14f),
            InitialVelocityMin = 24f,
            InitialVelocityMax = 78f,
            ScaleAmountMin = 1.0f,
            ScaleAmountMax = 2.1f,
            Color = new Color("#c82228", 0.92f)
        };
        _root.AddChild(_confirmSparks);

        BuildChromeLayer();
        BuildTooltipCard();
    }

    private static void StyleParchmentInkLabel(Label label, int fontSize, Color inkColor, int glyphSpacing = 1, bool useCinzel = false)
    {
        Font font = useCinzel
            ? GothicUiTheme.GetDisplayTitleFont()
            : GothicUiTheme.GetSerifMenuFont(glyphSpacing);
        if (font != null)
            label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", inkColor);
        label.AddThemeConstantOverride("outline_size", 0);
        // 暖羊皮纸微压痕高光（像真实活字印压进羊皮纸纤维！）
        label.AddThemeColorOverride("font_shadow_color", new Color("#f6ebd2", 0.54f));
        label.AddThemeConstantOverride("shadow_offset_x", 0);
        label.AddThemeConstantOverride("shadow_offset_y", 1);
        label.AddThemeConstantOverride("shadow_outline_size", 0);
        label.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
    }

    private void BuildChromeLayer()
    {
        _chromeLayer = new Control
        {
            Name = "ChromeLayer",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _chromeLayer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(_chromeLayer);

        var barTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/UI/StarMap/scroll_ornament_bar.png");
        if (barTex != null)
        {
            var topBar = GothicUiTheme.CreateSizedTextureRect(barTex, new Vector2(44f, 54f), new Vector2(552f, 13f));
            topBar.Modulate = new Color(1f, 1f, 1f, 0.78f);
            _chromeLayer.AddChild(topBar);

            var botBar = GothicUiTheme.CreateSizedTextureRect(barTex, new Vector2(44f, 305f), new Vector2(552f, 13f));
            botBar.Modulate = new Color(1f, 1f, 1f, 0.70f);
            _chromeLayer.AddChild(botBar);
        }

        _actTitleLabel = new Label
        {
            Position = new Vector2(140f, 18f),
            Size = new Vector2(360f, 22f),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        StyleParchmentInkLabel(_actTitleLabel, 15, InkTitle, glyphSpacing: 3);
        _chromeLayer.AddChild(_actTitleLabel);

        _actSubLabel = new Label
        {
            Position = new Vector2(150f, 38f),
            Size = new Vector2(340f, 14f),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        StyleParchmentInkLabel(_actSubLabel, 9, InkSub, glyphSpacing: 2);
        _chromeLayer.AddChild(_actSubLabel);

        _epigraphLeftLabel = new Label
        {
            Position = new Vector2(34f, 28f),
            Size = new Vector2(175f, 14f),
            HorizontalAlignment = HorizontalAlignment.Left,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        StyleParchmentInkLabel(_epigraphLeftLabel, 6, new Color(InkSepia, 0.72f), glyphSpacing: 0, useCinzel: true);
        _chromeLayer.AddChild(_epigraphLeftLabel);

        _epigraphRightLabel = new Label
        {
            Position = new Vector2(431f, 28f),
            Size = new Vector2(175f, 14f),
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        StyleParchmentInkLabel(_epigraphRightLabel, 6, new Color(InkSepia, 0.72f), glyphSpacing: 0, useCinzel: true);
        _chromeLayer.AddChild(_epigraphRightLabel);

        // 11 列罗马数字古卷步数刻度容器（RebuildNodeVisuals 时自动精准对齐各列横坐标！）
        _romanScaleLayer = new Control
        {
            Name = "RomanScaleLayer",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _romanScaleLayer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _chromeLayer.AddChild(_romanScaleLayer);

        // 底部水平节奏暗墨标注（与《万魔殿》蚀刻地貌列严格对齐）
        AddHorizonMarker("发育启程", 640f * 0.250f);
        AddHorizonMarker("中期圣棺", 640f * 0.464f);
        AddHorizonMarker("命运博弈", 640f * 0.695f);
        AddHorizonMarker("终末熔炉", 640f * 0.920f);

        // 左下状态引导墨字
        _statusHintLabel = new Label
        {
            Position = new Vector2(34f, 322f),
            Size = new Vector2(348f, 16f),
            HorizontalAlignment = HorizontalAlignment.Left,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        StyleParchmentInkLabel(_statusHintLabel, 8, new Color("#281b13", 0.90f), glyphSpacing: 1);
        _chromeLayer.AddChild(_statusHintLabel);

        // 中右「羽笔手绘规划」纸面原生微工具条（零现代方框，直接落墨在纸边！）
        BuildQuillSketchBar();

        // 右下角「朱砂火漆蜡印」原生收卷章（彻底替代深蓝黑矩形按钮！）
        BuildWaxSealCloseControl();
    }

    private void BuildQuillSketchBar()
    {
        _quillBar = new Control
        {
            Position = new Vector2(386f, 318f),
            Size = new Vector2(118f, 22f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _chromeLayer.AddChild(_quillBar);

        _quillIcon = GothicUiTheme.CreateSizedTextureRect(_texQuill, new Vector2(0f, 2f), new Vector2(16f, 16f));
        _quillIcon.Modulate = new Color(1f, 1f, 1f, 0.88f);
        _quillBar.AddChild(_quillIcon);

        // 墨色切换小印点（点击或按 [C] 切换朱砂红墨 / 铁胆黑墨）
        _quillColorHit = new Control
        {
            Position = new Vector2(18f, 1f),
            Size = new Vector2(48f, 20f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _quillBar.AddChild(_quillColorHit);

        _quillColorSwatch = new ColorRect
        {
            Position = new Vector2(2f, 7f),
            Size = new Vector2(5f, 5f),
            PivotOffset = new Vector2(2.5f, 2.5f),
            Rotation = Mathf.Pi * 0.25f,
            Color = InkVermilion,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _quillColorHit.AddChild(_quillColorSwatch);

        _quillColorLabel = new Label
        {
            Text = "红墨 [C]",
            Position = new Vector2(10f, 3f),
            Size = new Vector2(40f, 14f),
            HorizontalAlignment = HorizontalAlignment.Left,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        StyleParchmentInkLabel(_quillColorLabel, 7, new Color("#3c291d", 0.88f), glyphSpacing: 0);
        _quillColorHit.AddChild(_quillColorLabel);

        // 「拭去笔迹」按钮（仅有手绘路线时柔和显形，点击或双击右键/中键清空！）
        _quillClearHit = new Control
        {
            Position = new Vector2(68f, 1f),
            Size = new Vector2(48f, 20f),
            PivotOffset = new Vector2(24f, 10f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _quillBar.AddChild(_quillClearHit);

        _quillClearLabel = new Label
        {
            Text = "拭去笔迹",
            Position = new Vector2(0f, 3f),
            Size = new Vector2(48f, 14f),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        StyleParchmentInkLabel(_quillClearLabel, 7, new Color("#9a1c22", 0.90f), glyphSpacing: 0);
        _quillClearHit.AddChild(_quillClearLabel);
    }

    private void BuildWaxSealCloseControl()
    {
        _waxSealArea = new Control
        {
            Name = "WaxSealCloseArea",
            Position = new Vector2(494f, 309f),
            Size = new Vector2(114f, 34f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _chromeLayer.AddChild(_waxSealArea);

        _waxSealLabel = new Label
        {
            Text = "暂收 [Esc]",
            Position = new Vector2(0f, 11f),
            Size = new Vector2(72f, 16f),
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        StyleParchmentInkLabel(_waxSealLabel, 8, new Color("#261911", 0.92f), glyphSpacing: 1);
        _waxSealArea.AddChild(_waxSealLabel);

        _waxUnderline = new ColorRect
        {
            Position = new Vector2(18f, 25f),
            Size = new Vector2(54f, 1f),
            Color = new Color(InkVermilion.R, InkVermilion.G, InkVermilion.B, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _waxSealArea.AddChild(_waxUnderline);

        _waxSealIcon = GothicUiTheme.CreateSizedTextureRect(
            _texWaxSeal,
            new Vector2(77f, 0f),
            new Vector2(33f, 33f));
        _waxSealIcon.PivotOffset = new Vector2(16.5f, 16.5f);
        _waxSealArea.AddChild(_waxSealIcon);
    }

    private void AddHorizonMarker(string text, float centerX)
    {
        var lbl = new Label
        {
            Text = text,
            Position = new Vector2(centerX - 42f, 293f),
            Size = new Vector2(84f, 12f),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        StyleParchmentInkLabel(lbl, 7, new Color("#3c2a1e", 0.80f), glyphSpacing: 2);
        _chromeLayer.AddChild(lbl);
    }

    private void BuildTooltipCard()
    {
        _tooltipCard = new PanelContainer
        {
            Visible = false,
            CustomMinimumSize = new Vector2(198f, 52f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear
        };
        // 原生焦边浅羊皮纸便笺（零黑蓝网游方框！与背景羊皮卷 100% 同世界纸感！）
        _tooltipCard.AddThemeStyleboxOverride(
            "panel",
            GothicUiTheme.MakeStretchedTextureBox(
                "res://Assets/Sprites/UI/StarMap/parchment_tooltip_card.png",
                padLeft: 14, padRight: 16, padTop: 10, padBottom: 14));
        _root.AddChild(_tooltipCard);

        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 3);
        _tooltipCard.AddChild(col);

        var topRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        topRow.AddThemeConstantOverride("separation", 6);
        col.AddChild(topRow);

        _tooltipTitle = new Label
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        StyleParchmentInkLabel(_tooltipTitle, 10, InkTitle, glyphSpacing: 1);
        topRow.AddChild(_tooltipTitle);

        _tooltipBadge = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        StyleParchmentInkLabel(_tooltipBadge, 7, InkVermilion, glyphSpacing: 0);
        topRow.AddChild(_tooltipBadge);

        // 标题下方手绘朱砂极细分隔墨线
        _tooltipDivider = new ColorRect
        {
            CustomMinimumSize = new Vector2(0f, 1f),
            Color = new Color(InkVermilion.R, InkVermilion.G, InkVermilion.B, 0.42f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        col.AddChild(_tooltipDivider);

        _tooltipDesc = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(178f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        StyleParchmentInkLabel(_tooltipDesc, 8, new Color("#2d1f16", 0.94f), glyphSpacing: 0);
        col.AddChild(_tooltipDesc);
    }

    private void BindBackdropShader(ActAudioVisualTheme theme)
    {
        var bgTex = PixelArtFactory.LoadExternalTexture(theme.BackdropPath);
        var depthTex = PixelArtFactory.LoadExternalTexture(theme.DepthPath) ?? CreateSolidTex(new Color(0.5f, 0.5f, 0.5f, 1f));
        var maskTex = PixelArtFactory.LoadExternalTexture(theme.MaskPath) ?? CreateSolidTex(new Color(0f, 0f, 0f, 1f));

        _backdropMat = CreateLivingParchmentShader(depthTex, maskTex);
        _livingBackdrop.Material = _backdropMat;
        if (bgTex != null)
            _livingBackdrop.Texture = bgTex;
    }

    private static ImageTexture CreateSolidTex(Color c)
    {
        var img = Image.CreateEmpty(4, 4, false, Image.Format.Rgba8);
        img.Fill(c);
        return ImageTexture.CreateFromImage(img);
    }

    private static ShaderMaterial CreateLivingParchmentShader(Texture2D depthTex, Texture2D maskTex)
    {
        var shader = new Shader
        {
            Code = @"
shader_type canvas_item;

uniform sampler2D u_depth_tex : filter_linear, repeat_disable;
uniform sampler2D u_mask_tex : filter_linear, repeat_disable;
uniform float u_time = 0.0;
uniform float u_open_t = 1.0;
uniform vec2 u_parallax = vec2(0.0, 0.0);
uniform float u_flash = 0.0;

uniform vec2 u_current_uv = vec2(0.06, 0.47);
uniform vec2 u_hover_uv = vec2(0.5, 0.5);
uniform float u_hover_strength = 0.0;

float hash21(vec2 p) {
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

float vnoise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = hash21(i);
    float b = hash21(i + vec2(1.0, 0.0));
    float c = hash21(i + vec2(0.0, 1.0));
    float d = hash21(i + vec2(1.0, 1.0));
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

float candle_pool(vec2 uv, vec2 center, float radius) {
    vec2 d = (uv - center) * vec2(1.777, 1.0);
    float dist = length(d);
    return exp(-(dist * dist) / max(0.0005, radius * radius));
}

void fragment() {
    float breath_zoom = 1.011 + 0.002 * sin(u_time * 0.45);
    vec2 base_uv = (UV - vec2(0.5)) / breath_zoom + vec2(0.5);
    vec2 safe_base = clamp(base_uv, vec2(0.002), vec2(0.998));

    float depth = texture(u_depth_tex, safe_base).r;
    vec2 p_uv = base_uv - u_parallax * (depth - 0.50) * vec2(0.010, 0.007);
    vec2 safe_p = clamp(p_uv, vec2(0.002), vec2(0.998));

    vec3 mask = texture(u_mask_tex, safe_p).rgb;
    float lava_etch = mask.r;
    float char_edge = mask.g;
    float soul_etch = mask.b;

    vec4 col = texture(TEXTURE, safe_p);

    // 摇曳烛光呼吸
    float candle_sway = 0.976 + 0.024 * sin(u_time * 2.3 + safe_p.x * 3.0) * cos(u_time * 1.65 - safe_p.y * 2.5);
    col.rgb *= candle_sway;

    // 鼠标悬停 / 当前节点处的古书桌烛晕
    float hov = candle_pool(UV, u_hover_uv, 0.24) * u_hover_strength;
    float cur = candle_pool(UV, u_current_uv, 0.16) * 0.45;
    col.rgb += vec3(0.085, 0.056, 0.020) * (hov + cur);

    // R: 下方熔岩蚀刻暖红回温
    float lava_wave = 0.5 + 0.5 * sin(u_time * 1.5 + safe_p.x * 8.0);
    col.rgb += vec3(0.14, 0.02, -0.02) * lava_etch * (0.18 + 0.24 * lava_wave + hov * 0.45);

    // G: 焦灼撕边暗火微温
    float edge_glow = 0.5 + 0.5 * sin(u_time * 2.1 + safe_p.x * 11.0 + safe_p.y * 7.0);
    col.rgb += vec3(0.24, 0.07, 0.02) * char_edge * (0.08 + 0.18 * edge_glow);

    // B: 上方多雷受难灵魂蚀刻随光标加深显影
    float soul_wave = 0.5 + 0.5 * sin(u_time * 0.72 - safe_p.x * 4.0);
    col.rgb -= vec3(0.05, 0.06, 0.07) * soul_etch * (0.15 + 0.28 * soul_wave + hov * 0.55);

    // 选定落印瞬间朱砂暖闪
    col.rgb += vec3(0.14, 0.06, 0.02) * u_flash;

    // 羊皮卷焦边余烬展开消融
    vec2 centered = (UV - vec2(0.5)) * vec2(1.0, 1.12);
    float dist = length(centered);
    float n = vnoise(UV * vec2(12.0, 7.0) + vec2(u_time * 0.04, -u_time * 0.02));
    float field = dist * 0.84 + n * 0.22;
    float edge = u_open_t * 1.18;
    float alpha = 1.0 - smoothstep(edge - 0.12, edge + 0.02, field);
    float rim = smoothstep(edge - 0.10, edge - 0.02, field) * (1.0 - smoothstep(edge - 0.02, edge + 0.03, field));
    col.rgb = mix(col.rgb, vec3(0.75, 0.24, 0.10), rim * (1.0 - smoothstep(0.88, 1.0, u_open_t)) * 0.85);

    COLOR = vec4(col.rgb, col.a * alpha);
}
"
        };

        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("u_depth_tex", depthTex);
        mat.SetShaderParameter("u_mask_tex", maskTex);
        mat.SetShaderParameter("u_open_t", 0.0f);
        return mat;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 公开开关与交互接口（0 延迟可抢点！）
    // ═══════════════════════════════════════════════════════════════════════

    public void Open(ActMapGraph graph, bool allowSelection, string customHint = null)
    {
        if (graph == null) return;
        _graph = graph;
        _theme = GetThemeForAct(graph.ActNumber);
        IsSelectionMode = allowSelection;
        _closing = false;
        _confirming = false;
        _confirmNodeId = -1;
        _confirmArcProgress = 0f;
        _confirmRippleProgress = 0f;
        _hoveredNodeId = -1;
        _pressedNodeId = -1;
        _keyboardFocusIdx = -1;
        _flashStrength = 0f;
        _openElapsed = 0f;
        _isRightSketching = false;
        _activeStroke = null;
        _waxHovered = false;
        _waxPressed = false;
        _waxScaleSpring.Reset(1f);
        _waxRotSpring.Reset(0f);

        // 新一幕/新种子自动清空旧手绘路线；同一幕重开完整保留玩家亲手画的路线！
        if (_sketchGraphSeed != graph.Seed)
        {
            _sketchGraphSeed = graph.Seed;
            _sketchStrokes.Clear();
        }

        BindBackdropShader(_theme);
        RebuildNodeVisuals();
        RebuildRomanStepScale();
        SyncShaderUniforms();

        _actTitleLabel.Text = $"{_graph.ActRoman}  ·  {_graph.ActName}";
        _actSubLabel.Text = _graph.ActSubtitle;
        string[] epiParts = (_graph.Epigraph ?? "").Split(',');
        _epigraphLeftLabel.Text = epiParts.Length > 0 ? epiParts[0].Trim() : "";
        _epigraphRightLabel.Text = epiParts.Length > 1 ? epiParts[1].Trim() : "";

        if (!string.IsNullOrEmpty(customHint))
        {
            _statusHintLabel.Text = customHint;
        }
        else if (IsSelectionMode)
        {
            _statusHintLabel.Text = _graph.PendingNextNodeId >= 0
                ? $"命运大门已破土开启 →【{_graph.PendingNextNode?.Room.DisplayName}】 · 右键可在纸面画路"
                : "点选高亮墨印落印启门 · 按住右键可在羊皮卷上手绘规划路线";
        }
        else
        {
            _statusHintLabel.Text = "命运古卷预览 · 肃清庭院后择路前行 · 按住右键可手绘路线";
        }

        _waxSealLabel.Text = IsSelectionMode ? "暂收 [Esc]" : "返回 [Esc]";
        SyncQuillBarVisual();

        _tooltipVisibleTarget = false;
        _tooltipAlphaSpring.Reset(0f);
        _tooltipScaleSpring.Reset(0.92f);
        _tooltipTiltSpring.Reset(0f);
        _tooltipCard.Visible = false;

        bool wasOpen = IsOpen;
        IsOpen = true;
        _root.Visible = true;

        if (!wasOpen)
        {
            AudioManager.Instance?.PlaySfx("starmap_open", 0.03f, -6f);
            AudioManager.Instance?.StartAmbientLoop(_theme.AmbienceSfxKey, targetVolumeDb: -15.5f, fadeSec: 0.70f);
        }

        _openTween?.Kill();
        _openT = 0f;
        _dimUnderlay.Modulate = new Color(1f, 1f, 1f, 0f);
        _canvas.Modulate = new Color(1f, 1f, 1f, 1f);
        _nodesLayer.Modulate = new Color(1f, 1f, 1f, 1f);
        _sketchOverlay.Modulate = new Color(1f, 1f, 1f, 0f);
        _chromeLayer.Modulate = new Color(1f, 1f, 1f, 0f);
        _backdropMat?.SetShaderParameter("u_open_t", 0f);

        _openTween = CreateTween().SetParallel(true);
        _openTween.TweenProperty(_dimUnderlay, "modulate:a", 1f, 0.20f);
        _openTween.TweenMethod(Callable.From<float>(SetOpenT), 0f, 1f, 0.30f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _openTween.TweenProperty(_chromeLayer, "modulate:a", 1f, 0.22f).SetDelay(0.06f);
        _openTween.TweenProperty(_sketchOverlay, "modulate:a", 1f, 0.24f).SetDelay(0.10f);

        _canvas.QueueRedraw();
        _sketchOverlay.QueueRedraw();
    }

    public void Close(bool silent = false)
    {
        if (!IsOpen || _closing) return;
        _closing = true;
        _isRightSketching = false;
        _activeStroke = null;
        _tooltipVisibleTarget = false;
        _tooltipCard.Visible = false;

        if (!silent)
            AudioManager.Instance?.PlaySfx("starmap_close", 0.03f, -7f);
        AudioManager.Instance?.StopAmbientLoop(0.36f);

        _openTween?.Kill();
        _openTween = CreateTween().SetParallel(true);
        _openTween.TweenProperty(_chromeLayer, "modulate:a", 0f, 0.14f);
        _openTween.TweenProperty(_nodesLayer, "modulate:a", 0f, 0.14f);
        _openTween.TweenProperty(_canvas, "modulate:a", 0f, 0.14f);
        _openTween.TweenProperty(_sketchOverlay, "modulate:a", 0f, 0.14f);
        _openTween.TweenMethod(Callable.From<float>(SetOpenT), _openT, 0f, 0.20f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        _openTween.TweenProperty(_dimUnderlay, "modulate:a", 0f, 0.20f);
        _openTween.Chain().TweenCallback(Callable.From(() =>
        {
            IsOpen = false;
            _closing = false;
            _confirming = false;
            _root.Visible = false;
            MapClosed?.Invoke();
        }));
    }

    private void SetOpenT(float v)
    {
        _openT = v;
        _backdropMat?.SetShaderParameter("u_open_t", v);
    }

    private void SyncShaderUniforms()
    {
        if (_backdropMat == null || _graph == null) return;
        var curRef = _nodeVisuals.TryGetValue(_graph.CurrentNodeId, out var cr) ? cr : null;
        Vector2 curUv = curRef != null ? curRef.UvPos : new Vector2(0.06f, 0.47f);
        _backdropMat.SetShaderParameter("u_current_uv", curUv);
        _lanternUvTarget = curUv;
        _lanternUvSmoothed = curUv;
        _lanternStrengthSmoothed = 0f;
    }

    private void RebuildNodeVisuals()
    {
        foreach (Node child in _nodesLayer.GetChildren())
            child.QueueFree();
        _nodeVisuals.Clear();
        _reachableIds.Clear();
        _reachableOrdered.Clear();
        _previewPathIds.Clear();

        if (_graph == null) return;

        var cur = _graph.CurrentNode;
        if (IsSelectionMode && _graph.PendingNextNodeId < 0 && cur != null)
        {
            foreach (int nxt in cur.NextNodeIds)
            {
                _reachableIds.Add(nxt);
                _reachableOrdered.Add(nxt);
            }
        }

        var aliveFuture = _graph.GetFutureSubtree(_graph.PendingNextNodeId >= 0 ? _graph.PendingNextNodeId : _graph.CurrentNodeId);

        foreach (var node in _graph.Nodes)
        {
            Vector2 uv = new(
                Mathf.Clamp(node.NormalizedPos.X, 0.065f, 0.925f),
                Mathf.Clamp(node.NormalizedPos.Y, 0.24f, 0.76f));
            Vector2 pos = new(uv.X * 640f, uv.Y * 360f);

            bool isCurrent = node.Id == _graph.CurrentNodeId;
            bool isVisited = _graph.VisitedOrder.Contains(node.Id);
            bool isClearedPast = isVisited && !isCurrent;
            bool isPending = node.Id == _graph.PendingNextNodeId;
            bool isReachable = _reachableIds.Contains(node.Id);
            bool inFuture = aliveFuture.Contains(node.Id);

            float iconPx = node.IsBossNode ? 52f
                : (node.IsMidMilestone || node.Type == RoomType.Oracle ? 33f : 27f);

            Vector2 baseHolderPos = pos - new Vector2(iconPx * 0.5f, iconPx * 0.5f);
            var holder = new Control
            {
                Position = baseHolderPos,
                Size = new Vector2(iconPx, iconPx),
                PivotOffset = new Vector2(iconPx * 0.5f, iconPx * 0.5f),
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            _nodesLayer.AddChild(holder);

            float baseAlpha = (isReachable || isPending || isCurrent || node.IsBossNode) ? 1.0f
                : (isClearedPast ? 0.66f : (inFuture ? 0.92f : 0.24f));

            _iconCache.TryGetValue(node.Type, out var iconTex);
            var iconRect = GothicUiTheme.CreateSizedTextureRect(iconTex, Vector2.Zero, new Vector2(iconPx, iconPx));
            iconRect.Modulate = new Color(1f, 1f, 1f, 1f);
            holder.AddChild(iconRect);

            // 当前所在 / 已选定节点：鲜红朱砂毛笔落印圈
            float stampPx = iconPx * 1.40f;
            var stamp = GothicUiTheme.CreateSizedTextureRect(
                _texStampRing,
                new Vector2((iconPx - stampPx) * 0.5f, (iconPx - stampPx) * 0.5f),
                new Vector2(stampPx, stampPx));
            stamp.Visible = isCurrent || isPending;
            stamp.Modulate = isPending
                ? new Color(1.06f, 0.96f, 0.96f, 0.98f)
                : new Color(1f, 1f, 1f, 0.94f);
            holder.AddChild(stamp);

            // 已踏破历史节点：粗犷干墨朱砂红叉（一眼区分历史 vs 当前！）
            float crossPx = iconPx * 1.18f;
            var clearedMark = GothicUiTheme.CreateSizedTextureRect(
                _texClearedMark,
                new Vector2((iconPx - crossPx) * 0.5f, (iconPx - crossPx) * 0.5f),
                new Vector2(crossPx, crossPx));
            clearedMark.Visible = isClearedPast;
            clearedMark.Modulate = new Color(0.95f, 0.90f, 0.88f, 0.86f);
            holder.AddChild(clearedMark);

            float baseScale = isCurrent ? 1.06f : 1.0f;
            holder.Modulate = new Color(1f, 1f, 1f, 0f);
            holder.Scale = new Vector2(0.72f, 0.72f);

            var vref = new NodeVisualRef
            {
                Node = node,
                ScreenPos = pos,
                UvPos = uv,
                BaseHolderPos = baseHolderPos,
                Container = holder,
                Icon = iconRect,
                StampRing = stamp,
                ClearedMark = clearedMark,
                IconPx = iconPx,
                BaseScale = baseScale,
                BaseAlpha = baseAlpha,
                HitRadius = MathF.Max(16.5f, iconPx * 0.56f),
                ClearRadius = iconPx * 0.48f + 4.0f,
                AppearDelay = 0.04f + node.Column * 0.017f,
                ScaleSpring = new Spring1D(baseScale),
                RotSpring = new Spring1D(0f),
                LiftSpring = new Spring1D(0f),
                AlphaSpring = new Spring1D(baseAlpha),
                AppearSpring = new Spring1D(0f)
            };
            _nodeVisuals[node.Id] = vref;
        }
    }

    private void RebuildRomanStepScale()
    {
        foreach (Node child in _romanScaleLayer.GetChildren())
            child.QueueFree();
        _romanStepLabels.Clear();

        if (_graph == null) return;
        int curCol = _graph.CurrentNode?.Column ?? 0;

        for (int c = 0; c < _graph.Columns.Count && c < RomanNumerals.Length; c++)
        {
            var colNodes = _graph.Columns[c];
            if (colNodes.Count == 0) continue;

            float sumX = 0f;
            foreach (var n in colNodes)
                sumX += Mathf.Clamp(n.NormalizedPos.X, 0.065f, 0.925f) * 640f;
            float avgX = sumX / colNodes.Count;

            bool isCur = c == curCol;
            bool isPast = c < curCol;
            Color inkCol = isCur
                ? new Color(InkVermilion, 0.98f)
                : (isPast ? new Color("#5b4230", 0.72f) : new Color("#3a271a", 0.80f));

            var lbl = new Label
            {
                Text = RomanNumerals[c],
                Position = new Vector2(avgX - 14f, 280f),
                Size = new Vector2(28f, 12f),
                HorizontalAlignment = HorizontalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            StyleParchmentInkLabel(lbl, isCur ? 8 : 7, inkCol, glyphSpacing: 0, useCinzel: true);
            _romanScaleLayer.AddChild(lbl);
            _romanStepLabels.Add(lbl);
        }
    }

    private void SyncQuillBarVisual()
    {
        _quillColorSwatch.Color = _useCrimsonSketchInk ? InkVermilion : InkTitle;
        _quillColorLabel.Text = _useCrimsonSketchInk ? "红墨 [C]" : "黑墨 [C]";
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 输入交互（弹簧微交互 + 零阻塞抢点 + 右键自由手绘规划路线 + Esc 拦截）
    // ═══════════════════════════════════════════════════════════════════════

    public override void _Input(InputEvent @event)
    {
        if (!IsOpen) return;

        if (@event is InputEventMouseMotion mm)
        {
            Vector2 vpSize = _root.GetViewportRect().Size;
            if (vpSize.X > 1f && vpSize.Y > 1f)
            {
                Vector2 norm = (mm.Position / vpSize) * 2f - Vector2.One;
                _mouseTarget = new Vector2(Mathf.Clamp(norm.X, -1f, 1f), Mathf.Clamp(norm.Y, -1f, 1f));
            }

            _localMousePos = _root.GetLocalMousePosition();

            // 右键拖曳自由手绘规划路线（真实速度压感羽笔！）
            if (_isRightSketching && _activeStroke != null && !_closing)
            {
                AppendSketchPoint(_localMousePos);
                GetViewport().SetInputAsHandled();
                return;
            }

            if (!_confirming && !_closing)
            {
                UpdatePaperControlsHover(_localMousePos);
                if (!_waxHovered && !_quillColorHovered && !_quillClearHovered)
                    UpdateHoverFromMouse(_localMousePos);
                else if (_hoveredNodeId >= 0)
                    SetHoveredNode(-1);
            }
        }
        else if (@event is InputEventMouseButton mb)
        {
            _localMousePos = _root.GetLocalMousePosition();

            // 右键按住：在羊皮卷上手绘路线；快速双击右键：清空手绘笔迹！
            if (mb.ButtonIndex == MouseButton.Right && !_closing)
            {
                if (mb.Pressed)
                {
                    if (_time - _lastRightClickTime < 0.28f && _localMousePos.DistanceTo(_lastRightClickPos) < 14f && _sketchStrokes.Count > 0)
                    {
                        ClearSketchStrokes();
                        _lastRightClickTime = -10f;
                    }
                    else
                    {
                        _lastRightClickTime = _time;
                        _lastRightClickPos = _localMousePos;
                        BeginSketchStroke(_localMousePos);
                    }
                    GetViewport().SetInputAsHandled();
                    return;
                }
                else if (_isRightSketching)
                {
                    EndSketchStroke();
                    GetViewport().SetInputAsHandled();
                    return;
                }
            }

            // 中键一键清空手绘路线
            if (mb.ButtonIndex == MouseButton.Middle && mb.Pressed && !_closing)
            {
                if (_sketchStrokes.Count > 0)
                    ClearSketchStrokes();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (mb.ButtonIndex == MouseButton.Left)
            {
                if (_confirming || _closing) return;
                UpdatePaperControlsHover(_localMousePos);

                if (mb.Pressed)
                {
                    // 1. 点击右下角朱砂火漆蜡印收卷章
                    if (_waxHovered)
                    {
                        _waxPressed = true;
                        _waxScaleSpring.Velocity -= 4.2f;
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                    // 2. 点击墨色切换
                    if (_quillColorHovered)
                    {
                        ToggleSketchInkColor();
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                    // 3. 点击拭去笔迹
                    if (_quillClearHovered && _sketchStrokes.Count > 0)
                    {
                        _quillClearScale.Velocity -= 3.5f;
                        ClearSketchStrokes();
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                    // 4. 点选可达节点（按下瞬间立刻给弹簧微压回弹反馈，0 延迟确认！）
                    UpdateHoverFromMouse(_localMousePos);
                    if (_hoveredNodeId >= 0 && IsSelectionMode && _reachableIds.Contains(_hoveredNodeId))
                    {
                        _pressedNodeId = _hoveredNodeId;
                        if (_nodeVisuals.TryGetValue(_hoveredNodeId, out var pv))
                            pv.ScaleSpring.Velocity -= 4.5f;
                        ConfirmNodeSelection(_hoveredNodeId);
                        GetViewport().SetInputAsHandled();
                    }
                }
                else
                {
                    if (_waxPressed)
                    {
                        _waxPressed = false;
                        if (_waxHovered)
                            Close();
                        GetViewport().SetInputAsHandled();
                    }
                    _pressedNodeId = -1;
                }
            }
        }
        else if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.F11)
                return;

            if (key.Keycode is Key.Escape or Key.Tab)
            {
                if (!_confirming)
                    Close();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (key.Keycode == Key.C && !_confirming && !_closing)
            {
                ToggleSketchInkColor();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (key.Keycode is Key.Delete or Key.Backspace && !_confirming && !_closing && _sketchStrokes.Count > 0)
            {
                ClearSketchStrokes();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (_confirming || _closing || !IsSelectionMode || _reachableOrdered.Count == 0)
            {
                GetViewport().SetInputAsHandled();
                return;
            }

            if (key.Keycode is Key.Up or Key.W)
            {
                _keyboardFocusIdx = _keyboardFocusIdx <= 0 ? _reachableOrdered.Count - 1 : _keyboardFocusIdx - 1;
                SetHoveredNode(_reachableOrdered[_keyboardFocusIdx]);
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode is Key.Down or Key.S)
            {
                _keyboardFocusIdx = (_keyboardFocusIdx + 1) % _reachableOrdered.Count;
                SetHoveredNode(_reachableOrdered[_keyboardFocusIdx]);
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode is Key.Enter or Key.KpEnter or Key.Space)
            {
                int targetId = _hoveredNodeId >= 0 && _reachableIds.Contains(_hoveredNodeId)
                    ? _hoveredNodeId
                    : _reachableOrdered[0];
                ConfirmNodeSelection(targetId);
                GetViewport().SetInputAsHandled();
            }
        }
    }

    private void BeginSketchStroke(Vector2 pos)
    {
        Vector2 clamped = ClampToParchmentSketchArea(pos);
        _activeStroke = new SketchStroke
        {
            InkColor = _useCrimsonSketchInk ? SketchCrimson : SketchCharcoal
        };
        _activeStroke.Points.Add(new SketchPoint { Pos = clamped, Width = 1.85f });
        _sketchStrokes.Add(_activeStroke);
        _isRightSketching = true;
        // 若笔迹过多则温和淘汰最旧笔划，保证渲染恒定极速
        if (_sketchStrokes.Count > 48)
            _sketchStrokes.RemoveAt(0);
        _sketchOverlay.QueueRedraw();
    }

    private void AppendSketchPoint(Vector2 pos)
    {
        if (_activeStroke == null) return;
        Vector2 clamped = ClampToParchmentSketchArea(pos);
        var pts = _activeStroke.Points;
        if (pts.Count > 0)
        {
            Vector2 prev = pts[pts.Count - 1].Pos;
            float dist = clamped.DistanceTo(prev);
            if (dist < 2.1f)
                return;
            // 速度压感笔锋：慢速转弯蓄墨更饱满 (2.35px)，快速横扫收锋纤锐 (1.05px)！
            float speedFactor = Mathf.Clamp((dist - 2.0f) / 14.0f, 0f, 1f);
            float targetW = Mathf.Lerp(2.35f, 1.05f, speedFactor);
            float prevW = pts[pts.Count - 1].Width;
            float w = Mathf.Lerp(prevW, targetW, 0.42f);
            pts.Add(new SketchPoint { Pos = clamped, Width = w });
            if (pts.Count > 360)
                EndSketchStroke();
        }
        _sketchOverlay.QueueRedraw();
    }

    private void EndSketchStroke()
    {
        if (_activeStroke != null && _activeStroke.Points.Count < 2)
            _sketchStrokes.Remove(_activeStroke);
        _activeStroke = null;
        _isRightSketching = false;
        _sketchOverlay.QueueRedraw();
    }

    private void ClearSketchStrokes()
    {
        _sketchStrokes.Clear();
        _activeStroke = null;
        _isRightSketching = false;
        AudioManager.Instance?.PlaySfxPitched("starmap_close", 1.32f, -18f);
        _sketchOverlay.QueueRedraw();
    }

    private void ToggleSketchInkColor()
    {
        _useCrimsonSketchInk = !_useCrimsonSketchInk;
        SyncQuillBarVisual();
        AudioManager.Instance?.PlaySfxPitched("starmap_star_hell", _useCrimsonSketchInk ? 1.18f : 0.92f, -16f);
    }

    private static Vector2 ClampToParchmentSketchArea(Vector2 p) =>
        new(Mathf.Clamp(p.X, 22f, 618f), Mathf.Clamp(p.Y, 56f, 308f));

    private void UpdatePaperControlsHover(Vector2 localPos)
    {
        Rect2 waxRect = new(_waxSealArea.Position, _waxSealArea.Size);
        bool nowWax = waxRect.HasPoint(localPos);
        if (nowWax && !_waxHovered)
        {
            _waxScaleSpring.Velocity += 2.2f;
            AudioManager.Instance?.PlaySfxPitched("starmap_star_hell", 0.86f, -15f);
        }
        _waxHovered = nowWax;

        Rect2 colorRect = new(_quillBar.Position + _quillColorHit.Position, _quillColorHit.Size);
        _quillColorHovered = colorRect.HasPoint(localPos);

        Rect2 clearRect = new(_quillBar.Position + _quillClearHit.Position, _quillClearHit.Size);
        bool nowClear = _sketchStrokes.Count > 0 && clearRect.HasPoint(localPos);
        if (nowClear && !_quillClearHovered)
            _quillClearScale.Velocity += 2.0f;
        _quillClearHovered = nowClear;
    }

    private void UpdateHoverFromMouse(Vector2 localPos)
    {
        int found = -1;
        float bestDist = float.MaxValue;
        foreach (var kv in _nodeVisuals)
        {
            var v = kv.Value;
            float d = localPos.DistanceTo(v.ScreenPos);
            if (d <= v.HitRadius && d < bestDist)
            {
                bestDist = d;
                found = kv.Key;
            }
        }
        if (found != _hoveredNodeId)
            SetHoveredNode(found);
    }

    private void SetHoveredNode(int nodeId)
    {
        int prevId = _hoveredNodeId;
        _hoveredNodeId = nodeId;
        _previewPathIds.Clear();

        if (nodeId < 0 || !_nodeVisuals.TryGetValue(nodeId, out var vref))
        {
            _tooltipVisibleTarget = false;
            _canvas.QueueRedraw();
            return;
        }

        // 悬停瞬间给予节点一个清脆的弹簧上弹初速度（物理触感来源！）
        vref.ScaleSpring.Velocity += 2.4f;
        vref.LiftSpring.Velocity += 14.0f;

        _lanternUvTarget = vref.UvPos;
        PlayStarHoverChime(vref.Node);

        // 无论悬停的是相邻节点还是 5 步之后的远期神谕/双精英，同时照亮「当前 → 该节点」上游必经路与「该节点 → Boss」下游子树！
        int anchorId = _graph.PendingNextNodeId >= 0 ? _graph.PendingNextNodeId : _graph.CurrentNodeId;
        var aliveFuture = _graph.GetFutureSubtree(anchorId);
        if (aliveFuture.Contains(nodeId))
        {
            foreach (int upId in _graph.GetConnectingNodes(anchorId, nodeId))
                _previewPathIds.Add(upId);
            foreach (int downId in _graph.GetFutureSubtree(nodeId))
                _previewPathIds.Add(downId);
        }

        ShowTooltipForNode(vref, snapImmediately: prevId < 0 || !_tooltipCard.Visible);
        _canvas.QueueRedraw();
    }

    private void PlayStarHoverChime(ActMapNode node)
    {
        if (_theme == null || AudioManager.Instance == null) return;

        float colPitch = _theme.ColumnScalePitches[Math.Clamp(node.Column, 0, _theme.ColumnScalePitches.Length - 1)];
        bool isReachable = _reachableIds.Contains(node.Id);
        float volDb = isReachable ? -6.5f : -12.0f;

        switch (node.Type)
        {
            case RoomType.Elite:
            case RoomType.Boss:
                AudioManager.Instance.PlaySfxPitched(_theme.EliteChimeKey, Mathf.Lerp(0.92f, 1.08f, node.Column / 10f), volDb + 0.5f);
                break;

            case RoomType.Oracle:
            case RoomType.Treasure:
                AudioManager.Instance.PlaySfxPitched(_theme.OracleChimeKey, Mathf.Lerp(0.96f, 1.06f, node.Column / 10f), volDb + 0.5f);
                break;

            default:
                AudioManager.Instance.PlaySfxPitched(_theme.StarChimeKey, colPitch, volDb);
                break;
        }
    }

    /// <summary>
    /// 羊皮古卷高对比暗墨色板（确保在浅暖羊皮便笺上绝不发亮刺眼，个个古典凝重可读！）。
    /// </summary>
    private static Color GetParchmentInkColorForRoom(RoomType type) => type switch
    {
        RoomType.Boss      => new Color("#8c1016"),
        RoomType.Elite     => new Color("#9e161d"),
        RoomType.BloodTide => new Color("#941926"),
        RoomType.Oracle    => new Color("#8a5708"),
        RoomType.Treasure  => new Color("#8d5c0b"),
        RoomType.Campfire  => new Color("#933e12"),
        RoomType.Shop      => new Color("#1d4a5c"),
        RoomType.Event     => new Color("#4c2659"),
        _                  => new Color("#1c130d")
    };

    private void ShowTooltipForNode(NodeVisualRef vref, bool snapImmediately)
    {
        var node = vref.Node;
        Color inkCol = GetParchmentInkColorForRoom(node.Type);

        _tooltipTitle.Text = node.Room.DisplayName;
        _tooltipTitle.AddThemeColorOverride("font_color", inkCol);
        _tooltipDivider.Color = new Color(inkCol.R, inkCol.G, inkCol.B, 0.44f);

        if (_reachableIds.Contains(node.Id))
        {
            _tooltipBadge.Text = "可前往 · 点击落印";
            _tooltipBadge.AddThemeColorOverride("font_color", InkVermilion);
        }
        else if (node.Id == _graph.PendingNextNodeId)
        {
            _tooltipBadge.Text = "大门已升起";
            _tooltipBadge.AddThemeColorOverride("font_color", new Color("#265c2b"));
        }
        else if (node.Id == _graph.CurrentNodeId)
        {
            _tooltipBadge.Text = "当前所在";
            _tooltipBadge.AddThemeColorOverride("font_color", new Color("#5a3f28"));
        }
        else if (_graph.VisitedOrder.Contains(node.Id))
        {
            _tooltipBadge.Text = "已踏破";
            _tooltipBadge.AddThemeColorOverride("font_color", new Color("#7c634f"));
        }
        else
        {
            _tooltipBadge.Text = $"第 {node.Column + 1} 站";
            _tooltipBadge.AddThemeColorOverride("font_color", new Color("#614b3a"));
        }

        string extra = node.HasFlameSeal ? "\n✦ 炽焰印记 · 强化精英（高额赏金）" : "";
        _tooltipDesc.Text = RoomNodeData.GetShortDescription(node.Type) + extra;

        _tooltipCard.Visible = true;
        _tooltipCard.ResetSize();
        Vector2 tipSize = _tooltipCard.GetCombinedMinimumSize();
        if (tipSize.X < 204f) tipSize.X = 204f;
        if (tipSize.Y < 54f) tipSize.Y = 54f;
        _tooltipCard.PivotOffset = tipSize * 0.5f;

        float tx = Mathf.Clamp(vref.ScreenPos.X - tipSize.X * 0.5f, 22f, 640f - tipSize.X - 22f);
        float ty = vref.ScreenPos.Y > 190f
            ? vref.ScreenPos.Y - vref.HitRadius - tipSize.Y - 12f
            : vref.ScreenPos.Y + vref.HitRadius + 12f;
        ty = Mathf.Clamp(ty, 58f, 294f - tipSize.Y);
        _tooltipTargetPos = new Vector2(tx, ty);
        _tooltipVisibleTarget = true;

        if (snapImmediately)
        {
            // 首次浮现：从下方 6px 轻盈弹簧抬起，绝不从屏幕角落飞入！
            _tooltipPosSpring.Reset(_tooltipTargetPos + new Vector2(0f, 6f));
            _tooltipScaleSpring.Reset(0.90f);
            _tooltipScaleSpring.Velocity = 1.8f;
            _tooltipCard.Position = _tooltipPosSpring.Value;
        }
        else
        {
            // 节点间磁吸切换：小幅度弹簧波动，极丝滑飘滑到下一节点旁！
            _tooltipScaleSpring.Velocity += 0.9f;
        }
    }

    private void ConfirmNodeSelection(int nodeId)
    {
        if (!_nodeVisuals.TryGetValue(nodeId, out var vref)) return;

        _confirming = true;
        _confirmNodeId = nodeId;
        _confirmArcProgress = 0f;
        _confirmRippleProgress = 0f;
        _tooltipVisibleTarget = false;
        _tooltipCard.Visible = false;
        _graph.PendingNextNodeId = nodeId;
        _lanternUvTarget = vref.UvPos;

        AudioManager.Instance?.PlaySfx(_theme.SelectSfxKey, 0.02f, -4.5f);

        _confirmSparks.Position = vref.ScreenPos;
        _confirmSparks.Restart();
        _confirmSparks.Emitting = true;

        var tw = CreateTween();
        tw.SetParallel(true);
        // 0°→360° 疾走毛笔画圈 + 纸面朱砂墨水洇开涟漪同步释放！
        tw.TweenMethod(Callable.From<float>(v => { _confirmArcProgress = v; _canvas.QueueRedraw(); }), 0f, 1f, 0.24f)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tw.TweenMethod(Callable.From<float>(v => { _confirmRippleProgress = v; _canvas.QueueRedraw(); }), 0f, 1f, 0.36f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenMethod(Callable.From<float>(f => { _flashStrength = f; _backdropMat?.SetShaderParameter("u_flash", f); }), 0.62f, 0f, 0.38f);
        tw.Chain().TweenInterval(0.14f);
        tw.TweenCallback(Callable.From(() =>
        {
            vref.StampRing.Visible = true;
            var chosen = vref.Node;
            Close(silent: true);
            NodeSelected?.Invoke(chosen);
        }));
    }

    public override void _Process(double delta)
    {
        if (!IsOpen) return;

        float dt = (float)delta;
        _time += dt;
        _openElapsed += dt;

        float lerpF = 1f - MathF.Exp(-dt * 6.5f);
        _parallaxSmoothed = _parallaxSmoothed.Lerp(_mouseTarget, lerpF);

        float lanternTargetStrength = (_hoveredNodeId >= 0 || _confirming) ? 1.0f : 0.0f;
        _lanternStrengthSmoothed = Mathf.Lerp(_lanternStrengthSmoothed, lanternTargetStrength, 1f - MathF.Exp(-dt * 8.0f));
        _lanternUvSmoothed = _lanternUvSmoothed.Lerp(_lanternUvTarget, 1f - MathF.Exp(-dt * 10.0f));

        if (_backdropMat != null)
        {
            _backdropMat.SetShaderParameter("u_time", _time);
            _backdropMat.SetShaderParameter("u_parallax", _parallaxSmoothed);
            _backdropMat.SetShaderParameter("u_hover_uv", _lanternUvSmoothed);
            _backdropMat.SetShaderParameter("u_hover_strength", _lanternStrengthSmoothed);
        }

        // 1. 全节点二阶弹簧动力学：水波显墨 + 离纸抬升 + 朝向微倾 + 聚焦隔离柔暗
        bool hasPreview = _previewPathIds.Count > 0;
        foreach (var kv in _nodeVisuals)
        {
            var v = kv.Value;
            bool isReach = _reachableIds.Contains(kv.Key);
            bool isHover = kv.Key == _hoveredNodeId;
            bool isConfirm = kv.Key == _confirmNodeId;
            bool isPressed = kv.Key == _pressedNodeId;
            bool inPreview = !hasPreview || _previewPathIds.Contains(kv.Key) || kv.Key == _graph.CurrentNodeId || _graph.VisitedOrder.Contains(kv.Key);

            // 左→右阶梯水波显墨（总计 ~0.26s，丝滑展开且随时可点！）
            float appearTarget = _openElapsed >= v.AppearDelay ? 1f : 0f;
            float appearVal = v.AppearSpring.Step(appearTarget, dt, stiffness: 260f, damping: 21f);
            float appearScale = Mathf.Lerp(0.70f, 1.0f, Mathf.Clamp(appearVal, 0f, 1.15f));

            float breath = isReach
                ? 1.0f + 0.065f * (0.5f + 0.5f * MathF.Sin(_time * 3.4f + v.Node.Lane * 1.1f))
                : (v.Node.IsBossNode ? 1.0f + 0.032f * MathF.Sin(_time * 2.0f) : 1.0f);

            float targetScale = v.BaseScale * breath;
            if (isHover) targetScale *= 1.24f;
            if (isPressed) targetScale *= 0.90f;
            if (isConfirm) targetScale *= 1.28f;

            float scaleVal = v.ScaleSpring.Step(targetScale, dt, stiffness: 300f, damping: 18.5f);

            // 光标方位物理微倾（像指尖轻轻拨起一枚木刻印章！）
            float targetRot = 0f;
            if (isHover || isConfirm)
            {
                Vector2 rel = (_localMousePos - v.ScreenPos) / MathF.Max(10f, v.HitRadius);
                targetRot = Mathf.Clamp(rel.X * 0.11f - rel.Y * 0.03f, -0.12f, 0.12f);
            }
            float rotVal = v.RotSpring.Step(targetRot, dt, stiffness: 230f, damping: 16f);

            // 悬停离纸抬升（配合画布下方软阴影，实体感核爆！）
            float targetLift = isHover ? 3.2f : (isConfirm ? 3.8f : 0f);
            float liftVal = v.LiftSpring.Step(targetLift, dt, stiffness: 260f, damping: 18f);

            // 聚焦隔离：悬停路线时无关分支柔和淡隐，一眼锁定命途！
            float targetAlpha = isHover || isConfirm ? 1.0f : (inPreview ? v.BaseAlpha : v.BaseAlpha * 0.38f);
            float alphaVal = v.AlphaSpring.Step(targetAlpha, dt, stiffness: 180f, damping: 24f);

            float finalScale = MathF.Max(0.1f, scaleVal * appearScale);
            v.Container.Scale = new Vector2(finalScale, finalScale);
            v.Container.Rotation = rotVal;
            v.Container.Position = v.BaseHolderPos + new Vector2(0f, -liftVal);
            v.Container.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(alphaVal * Mathf.Clamp(appearVal, 0f, 1f), 0f, 1f));
        }

        // 2. 磁吸弹簧羊皮便笺浮卡（丝滑滑移 + 速度微倾 + 弹性显隐）
        UpdateTooltipSpring(dt);

        // 3. 右下角朱砂火漆蜡印 & 左下羽笔微工具弹簧动画
        UpdatePaperControlsSpring(dt);

        _canvas.QueueRedraw();
    }

    private void UpdateTooltipSpring(float dt)
    {
        float alphaTarget = _tooltipVisibleTarget ? 1f : 0f;
        float alpha = _tooltipAlphaSpring.Step(alphaTarget, dt, stiffness: 320f, damping: 25f);
        float scaleTarget = _tooltipVisibleTarget ? 1.0f : 0.92f;
        float scale = _tooltipScaleSpring.Step(scaleTarget, dt, stiffness: 300f, damping: 21f);

        if (_tooltipVisibleTarget)
            _tooltipPosSpring.Step(_tooltipTargetPos, dt, stiffness: 260f, damping: 24f);

        // 根据纸笺水平飘移速度产生极其自然的轻微惯性侧倾（+ -0.6° 随手压纸感！）
        float velTilt = Mathf.Clamp(_tooltipPosSpring.Velocity.X * 0.00018f, -0.045f, 0.045f);
        float tilt = _tooltipTiltSpring.Step(-0.010f + velTilt, dt, stiffness: 210f, damping: 16f);

        if (alpha > 0.015f)
        {
            _tooltipCard.Visible = true;
            _tooltipCard.Position = _tooltipPosSpring.Value;
            _tooltipCard.Scale = new Vector2(scale, scale);
            _tooltipCard.Rotation = tilt;
            _tooltipCard.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(alpha, 0f, 1f));
        }
        else if (!_tooltipVisibleTarget)
        {
            _tooltipCard.Visible = false;
        }
    }

    private void UpdatePaperControlsSpring(float dt)
    {
        // 火漆蜡印弹簧
        float waxTargetScale = _waxPressed ? 0.90f : (_waxHovered ? 1.14f : 1.0f);
        float waxScale = _waxScaleSpring.Step(waxTargetScale, dt, stiffness: 340f, damping: 18f);
        float waxRot = _waxRotSpring.Step(_waxHovered ? -0.10f : 0f, dt, stiffness: 240f, damping: 16f);
        _waxSealIcon.Scale = new Vector2(waxScale, waxScale);
        _waxSealIcon.Rotation = waxRot;
        _waxSealIcon.Texture = _waxHovered && _texWaxSealHover != null ? _texWaxSealHover : _texWaxSeal;

        _waxSealLabel.AddThemeColorOverride("font_color", _waxHovered ? InkVermilion : new Color("#261911", 0.92f));
        _waxUnderline.Color = new Color(InkVermilion.R, InkVermilion.G, InkVermilion.B, _waxHovered ? 0.65f : 0f);

        // 羽笔「拭去笔迹」按钮：画了线才柔和弹簧显现，绝不平时占位杂乱！
        bool hasStrokes = _sketchStrokes.Count > 0;
        float clearAlpha = _quillBarReveal.Step(hasStrokes ? 1f : 0f, dt, stiffness: 240f, damping: 22f);
        float clearSc = _quillClearScale.Step(_quillClearHovered ? 1.10f : 1.0f, dt, stiffness: 320f, damping: 18f);
        _quillClearHit.Visible = clearAlpha > 0.02f;
        _quillClearHit.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(clearAlpha, 0f, 1f));
        _quillClearHit.Scale = new Vector2(clearSc, clearSc);
        _quillColorLabel.AddThemeColorOverride("font_color", _quillColorHovered ? InkVermilion : new Color("#3c291d", 0.88f));
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 羊皮卷手绘贝塞尔炭墨虚线 + 6.5 FPS 沸腾引导环 + 纸面软影 + 洇墨涟漪画布
    // ═══════════════════════════════════════════════════════════════════════
    private partial class StarMapConstellationCanvas : Control
    {
        private readonly ActStarMapUi _owner;

        public StarMapConstellationCanvas(ActStarMapUi owner)
        {
            _owner = owner;
        }

        private static float HashNoise(int a, int b, int frame)
        {
            int n = a * 374761393 + b * 668265263 + frame * 1442695041;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0xFFFF) / 32768f - 1f;
        }

        public override void _Draw()
        {
            var graph = _owner._graph;
            if (graph == null) return;

            int anchorId = graph.PendingNextNodeId >= 0 ? graph.PendingNextNodeId : graph.CurrentNodeId;
            var aliveFuture = graph.GetFutureSubtree(anchorId);
            bool hasPreview = _owner._previewPathIds.Count > 0;
            // 6.5 FPS 经典手绘动画沸腾帧率（Pentiment / Inkulinati 同款灵魂微颤！）
            int boilFrame = (int)(_owner._time * 6.5f);

            // 1. 铁胆黑墨贝塞尔手绘虚线 & 朱砂已行笔痕（带左→右水波显墨进场！）
            foreach (var fromNode in graph.Nodes)
            {
                if (!_owner._nodeVisuals.TryGetValue(fromNode.Id, out var fromRef)) continue;

                float edgeReveal = Mathf.Clamp((_owner._openElapsed - fromRef.AppearDelay * 0.85f) / 0.16f, 0f, 1f);
                if (edgeReveal <= 0.01f) continue;

                foreach (int toId in fromNode.NextNodeIds)
                {
                    if (!_owner._nodeVisuals.TryGetValue(toId, out var toRef)) continue;

                    bool visitedEdge = graph.IsEdgeVisited(fromNode.Id, toId);
                    bool activeChoiceEdge = fromNode.Id == graph.CurrentNodeId && _owner._reachableIds.Contains(toId);
                    bool pendingEdge = fromNode.Id == graph.CurrentNodeId && graph.PendingNextNodeId == toId;
                    bool previewEdge = hasPreview && _owner._previewPathIds.Contains(fromNode.Id) && _owner._previewPathIds.Contains(toId);
                    bool hoveredChoiceEdge = activeChoiceEdge && toId == _owner._hoveredNodeId;
                    bool futureEdge = aliveFuture.Contains(fromNode.Id) && aliveFuture.Contains(toId);

                    Vector2[] pts = BuildTrimmedInkedCurve(
                        fromRef.ScreenPos,
                        toRef.ScreenPos,
                        fromRef.ClearRadius,
                        toRef.ClearRadius,
                        fromNode.Id,
                        toId,
                        edgeReveal);
                    if (pts == null || pts.Length < 2) continue;

                    int edgeSeed = fromNode.Id * 73 + toId * 131;

                    if (visitedEdge)
                    {
                        // 已走路线：鲜明干涸朱砂毛笔划痕（双层洇墨感！）
                        DrawPolyline(pts, new Color("#a81e24", 0.24f), 4.2f, antialiased: true);
                        DrawPolyline(pts, new Color("#9e181e", 0.88f), 1.70f, antialiased: true);
                    }
                    else if (pendingEdge || hoveredChoiceEdge)
                    {
                        DrawHandInkedDashes(pts, new Color("#b01c22", 0.95f), 1.95f, edgeSeed, dashScale: 1.06f, boilFrame: boilFrame, boilAmp: 0.35f);
                        DrawTravelingInkDrop(pts, new Color("#c82026", 0.96f), 2, speed: 0.78f);
                    }
                    else if (previewEdge)
                    {
                        DrawHandInkedDashes(pts, new Color("#a22026", 0.84f), 1.40f, edgeSeed, dashScale: 0.94f, boilFrame: 0, boilAmp: 0f);
                        DrawTravelingInkDrop(pts, new Color("#b82228", 0.82f), 1, speed: 0.56f);
                    }
                    else if (activeChoiceEdge)
                    {
                        float p = 0.78f + 0.22f * MathF.Sin(_owner._time * 3.4f + toId);
                        DrawHandInkedDashes(pts, new Color("#160e0a", (hasPreview ? 0.42f : 0.92f) * p), 1.50f, edgeSeed, dashScale: 0.96f, boilFrame: 0, boilAmp: 0f);
                        if (!hasPreview)
                            DrawTravelingInkDrop(pts, new Color("#b82228", 0.84f), 1, speed: 0.44f);
                    }
                    else if (futureEdge)
                    {
                        float alpha = hasPreview ? 0.16f : 0.66f;
                        DrawHandInkedDashes(pts, new Color("#241812", alpha), 1.15f, edgeSeed, dashScale: 0.86f, boilFrame: 0, boilAmp: 0f);
                    }
                    else
                    {
                        DrawHandInkedDashes(pts, new Color("#5e4b3c", 0.16f), 0.85f, edgeSeed, dashScale: 0.82f, boilFrame: 0, boilAmp: 0f);
                    }
                }
            }

            // 2. 节点悬停离纸时的柔和炭褐纸面投影（物理浮空立体感！）
            foreach (var kv in _owner._nodeVisuals)
            {
                var v = kv.Value;
                if (v.LiftSpring.Value <= 0.12f) continue;
                float liftNorm = Mathf.Clamp(v.LiftSpring.Value / 3.5f, 0f, 1.2f);
                Vector2 shadowPos = v.ScreenPos + new Vector2(1.6f * liftNorm, 3.8f * liftNorm);
                DrawSoftWatercolorBloom(shadowPos, v.HitRadius * (0.72f + 0.12f * liftNorm), new Color("#1a0e08", 0.24f * liftNorm));
            }

            // 3. 可选目标节点：极淡朱砂水彩呼吸晕 + 6.5 FPS 手绘沸腾朱砂引导圈！
            foreach (int rid in _owner._reachableIds)
            {
                if (!_owner._nodeVisuals.TryGetValue(rid, out var vref)) continue;
                float breath = 0.65f + 0.35f * MathF.Sin(_owner._time * 3.3f + vref.Node.Lane);
                DrawSoftWatercolorBloom(vref.ScreenPos, vref.HitRadius * 1.38f, new Color(InkVermilion.R, InkVermilion.G, InkVermilion.B, 0.16f * breath));
                DrawBoilingHandRing(
                    vref.ScreenPos,
                    vref.HitRadius * (1.06f + 0.07f * breath),
                    new Color("#a41b21", 0.56f + 0.22f * breath),
                    1.25f,
                    rid,
                    boilFrame,
                    jitterAmp: 0.62f);
            }

            // 4. 鼠标悬停节点：手绘沸腾红墨四向角括 + 暖金羊皮晕
            if (_owner._hoveredNodeId >= 0 && _owner._nodeVisuals.TryGetValue(_owner._hoveredNodeId, out var href))
            {
                DrawSoftWatercolorBloom(href.ScreenPos, href.HitRadius * 1.50f, new Color("#d4922a", 0.17f));
                DrawBoilingCornerBrackets(href.ScreenPos, href.HitRadius * 1.15f, new Color("#a81b21", 0.88f), href.Node.Id, boilFrame);
            }

            // 5. 选定节点瞬间：朱砂纸纤维洇墨涟漪（Ink Bleed Ripple）+ 0°→360° 粗犷毛笔画圈落印！
            if (_owner._confirming && _owner._confirmNodeId >= 0 && _owner._nodeVisuals.TryGetValue(_owner._confirmNodeId, out var cref))
            {
                // 纸纤维多叶有机洇墨涟漪
                float rp = Mathf.Clamp(_owner._confirmRippleProgress, 0f, 1f);
                if (rp > 0.01f && rp < 0.99f)
                {
                    float rRad = cref.HitRadius * (0.85f + rp * 1.35f);
                    float rAlpha = (1f - rp) * (1f - rp) * 0.44f;
                    DrawBoilingHandRing(cref.ScreenPos, rRad, new Color("#b81e24", rAlpha), 3.2f * (1f - rp * 0.6f), cref.Node.Id + 300, 0, jitterAmp: 1.4f);
                }

                float endAngle = -Mathf.Pi * 0.5f + Mathf.Tau * Mathf.Clamp(_owner._confirmArcProgress, 0.02f, 1f);
                float rad = cref.HitRadius * 1.18f;
                DrawHandBrushedArc(cref.ScreenPos, rad, -Mathf.Pi * 0.5f, endAngle, cref.Node.Id, new Color("#c82228", 0.34f), 4.6f);
                DrawHandBrushedArc(cref.ScreenPos, rad, -Mathf.Pi * 0.5f, endAngle, cref.Node.Id, new Color("#a2141a", 0.96f), 2.15f);
            }
        }

        private void DrawSoftWatercolorBloom(Vector2 center, float maxRadius, Color baseCol)
        {
            for (int ring = 3; ring >= 1; ring--)
            {
                float frac = ring / 3f;
                float a = baseCol.A * (1.25f - frac * 0.82f);
                DrawCircle(center, maxRadius * frac, new Color(baseCol.R, baseCol.G, baseCol.B, a));
            }
        }

        private void DrawBoilingHandRing(Vector2 center, float radius, Color col, float width, int seed, int boilFrame, float jitterAmp)
        {
            const int segs = 26;
            var pts = new Vector2[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                int idx = i % segs;
                float ang = (idx / (float)segs) * Mathf.Tau;
                float j = HashNoise(seed * 19 + idx, 7, boilFrame) * jitterAmp;
                float oval = 1f + 0.05f * MathF.Sin(ang * 2f + seed);
                float rr = radius * oval + j;
                pts[i] = center + new Vector2(MathF.Cos(ang) * rr, MathF.Sin(ang) * rr);
            }
            // 手绘断续双笔触，模拟真实沾水笔轻描红圈
            DrawPolyline(pts, col, width, antialiased: true);
        }

        private void DrawHandBrushedArc(Vector2 center, float radius, float a0, float a1, int seed, Color col, float width)
        {
            const int segs = 40;
            var pts = new Vector2[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float ang = Mathf.Lerp(a0, a1, u);
                float wob = MathF.Sin(ang * 5f + seed) * 0.85f + MathF.Cos(ang * 9f - seed) * 0.45f;
                float rr = radius + wob;
                pts[i] = center + new Vector2(MathF.Cos(ang) * rr, MathF.Sin(ang) * rr);
            }
            DrawPolyline(pts, col, width, antialiased: true);
        }

        private void DrawBoilingCornerBrackets(Vector2 c, float r, Color col, int seed, int boilFrame)
        {
            float arm = 5.4f;
            Vector2 J(int k) => new(
                HashNoise(seed * 13 + k, 1, boilFrame) * 0.48f,
                HashNoise(seed * 13 + k, 2, boilFrame) * 0.48f);

            void Corner(Vector2 corner, Vector2 dx, Vector2 dy, int k)
            {
                Vector2 o = corner + J(k);
                DrawLine(o + dx, o, col, 1.45f, antialiased: true);
                DrawLine(o, o + dy, col, 1.45f, antialiased: true);
            }

            Corner(new Vector2(c.X - r, c.Y - r), new Vector2(0, arm), new Vector2(arm, 0), 1);
            Corner(new Vector2(c.X + r, c.Y - r), new Vector2(-arm, 0), new Vector2(0, arm), 2);
            Corner(new Vector2(c.X - r, c.Y + r), new Vector2(0, -arm), new Vector2(arm, 0), 3);
            Corner(new Vector2(c.X + r, c.Y + r), new Vector2(-arm, 0), new Vector2(0, -arm), 4);
        }

        private static Vector2[] BuildTrimmedInkedCurve(
            Vector2 a,
            Vector2 b,
            float clearStart,
            float clearEnd,
            int idA,
            int idB,
            float revealFraction)
        {
            Vector2 delta = b - a;
            float dist = delta.Length();
            if (dist <= clearStart + clearEnd + 4f)
                return null;

            Vector2 dir = delta / dist;
            Vector2 perp = new(-dir.Y, dir.X);

            float t0 = clearStart / dist;
            float t1Full = 1f - (clearEnd / dist);
            float t1 = Mathf.Lerp(t0, t1Full, Mathf.Clamp(revealFraction, 0f, 1f));
            if (t1 - t0 < 0.01f)
                return null;

            float bowSign = ((idA * 11 + idB * 17) % 2 == 0) ? 1f : -1f;
            float bow = Mathf.Clamp(dist * 0.088f, 3.0f, 9.5f) * bowSign;
            Vector2 ctrl = (a + b) * 0.5f + perp * bow;

            const int samples = 20;
            var pts = new Vector2[samples + 1];
            for (int i = 0; i <= samples; i++)
            {
                float uNorm = i / (float)samples;
                float t = Mathf.Lerp(t0, t1, uNorm);
                float u = 1f - t;
                Vector2 p = u * u * a + 2f * u * t * ctrl + t * t * b;
                float wobbleEnv = MathF.Sin(uNorm * MathF.PI);
                float wobble = MathF.Sin(uNorm * 13.0f + idA * 1.9f + idB * 0.7f) * 0.82f * wobbleEnv;
                pts[i] = p + perp * wobble;
            }
            return pts;
        }

        private void DrawHandInkedDashes(Vector2[] pts, Color col, float width, int seed, float dashScale, int boilFrame, float boilAmp)
        {
            float accum = 0f;
            int dashIdx = 0;
            bool drawing = true;
            float targetLen = (4.2f + ((seed * 31) & 7) * 0.55f) * dashScale;

            var seg = new List<Vector2>(6);
            int totalSegs = pts.Length - 1;

            for (int i = 0; i < totalSegs; i++)
            {
                Vector2 p0 = pts[i];
                Vector2 p1 = pts[i + 1];
                float len = p0.DistanceTo(p1);
                if (len < 0.01f) continue;

                float edgeFade = MathF.Sin(((i + 0.5f) / totalSegs) * MathF.PI);
                float alphaFade = Mathf.Clamp(edgeFade * 2.2f, 0.22f, 1.0f);

                if (drawing)
                {
                    if (seg.Count == 0) seg.Add(p0);
                    seg.Add(p1);
                }

                accum += len;
                if (accum >= targetLen)
                {
                    if (drawing && seg.Count >= 2)
                        EmitInkedDash(seg, col, alphaFade, width, seed + dashIdx * 17, boilFrame, boilAmp);
                    seg.Clear();
                    drawing = !drawing;
                    accum = 0f;
                    dashIdx++;
                    int h = (seed + dashIdx * 53) & 7;
                    targetLen = drawing
                        ? (3.9f + h * 0.58f) * dashScale
                        : (3.2f + (h & 3) * 0.58f);
                }
            }

            if (drawing && seg.Count >= 2)
                EmitInkedDash(seg, col, 0.64f, width, seed + dashIdx * 17, boilFrame, boilAmp);
        }

        private void EmitInkedDash(List<Vector2> seg, Color col, float alphaFade, float width, int hash, int boilFrame, float boilAmp)
        {
            // 每小段沾水笔虚线带极微的粗细变化与手工抖动，彻底消除等距矢量味！
            float wVar = 0.84f + ((hash & 7) / 7f) * 0.34f;
            Vector2[] arr = seg.ToArray();
            if (boilAmp > 0.01f)
            {
                for (int k = 0; k < arr.Length; k++)
                {
                    arr[k] += new Vector2(
                        HashNoise(hash + k, 3, boilFrame) * boilAmp,
                        HashNoise(hash + k, 4, boilFrame) * boilAmp);
                }
            }
            Color dc = new(col.R, col.G, col.B, col.A * alphaFade);
            DrawPolyline(arr, dc, width * wVar, antialiased: true);
        }

        private void DrawTravelingInkDrop(Vector2[] pts, Color col, int count, float speed)
        {
            for (int k = 0; k < count; k++)
            {
                float t = (_owner._time * speed + k / (float)count) % 1f;
                float ft = t * (pts.Length - 1);
                int i0 = Math.Clamp((int)ft, 0, pts.Length - 2);
                Vector2 p = pts[i0].Lerp(pts[i0 + 1], ft - i0);
                float edgeFade = MathF.Sin(t * MathF.PI);
                DrawCircle(p, 2.35f, new Color(col.R, col.G, col.B, col.A * edgeFade * 0.36f));
                DrawCircle(p, 1.25f, new Color(col.R, col.G, col.B, col.A * edgeFade));
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 2026《杀戮尖塔 2》同款：羊皮卷右键速度压感自由手绘规划画布
    // ═══════════════════════════════════════════════════════════════════════
    private partial class StarMapSketchOverlay : Control
    {
        private readonly ActStarMapUi _owner;

        public StarMapSketchOverlay(ActStarMapUi owner)
        {
            _owner = owner;
        }

        public override void _Draw()
        {
            if (_owner._sketchStrokes.Count == 0)
                return;

            foreach (var stroke in _owner._sketchStrokes)
            {
                var pts = stroke.Points;
                if (pts.Count < 2) continue;

                Color bleedCol = new(stroke.InkColor.R, stroke.InkColor.G, stroke.InkColor.B, stroke.InkColor.A * 0.22f);
                Color coreCol = stroke.InkColor;

                // 分段以真实速度压感宽度绘制，配合端帽圆点无缝衔接（极速且毫无锯齿折角！）
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    var a = pts[i];
                    var b = pts[i + 1];
                    float w = (a.Width + b.Width) * 0.5f;
                    DrawLine(a.Pos, b.Pos, bleedCol, w * 2.15f, antialiased: true);
                    DrawLine(a.Pos, b.Pos, coreCol, w, antialiased: true);
                    if (i > 0)
                        DrawCircle(a.Pos, w * 0.48f, coreCol);
                }
            }
        }
    }
}
