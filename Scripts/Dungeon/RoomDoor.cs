using System;
using EmberDown.Autoloads;
using EmberDown.Combat;
using EmberDown.UI;
using EmberDown.Utils;
using Godot;

namespace EmberDown.Dungeon;

/// <summary>
/// EmberDown 32-bit 精雕破土哥特大门（9 房型专属色彩建筑材质 + 法线实时光照 + 像素化异界旋涡 Shader + 前后双层裂岩 + 四拍电影级破土演出）：
/// - 每种房型拥有专属石材色调与哥特尖拱建筑体量（冷玄武 / 暗酒红血月 / 幽紫奇遇 / 暖金明亮砂岩篝火 / 青铜鬼火黑市 / 鎏金圣棺 / 苍白象牙金缮神谕 / 血红凝血曜石精英 / 万魔殿焦黑熔炉双塔 Boss）；
/// - 拱心石深槽发光图腾 1:1 呼应羊皮古卷命运星图落印；
/// - PlayRiseFromGround() 四拍演出：地底裂光蓄力 -> 沉重顿挫石磨破土（高频微颤 + 弹跳玄武碎岩/翻涌尘烟/星火）-> 过冲重锚砸地定音 -> 铭文点亮 + 旋涡门幕撕开 + PointLight2D 实时泼光至法线石板！
/// </summary>
public partial class RoomDoor : Node2D
{
    public DoorDirection Direction { get; private set; }
    public RoomNodeData TargetRoom { get; private set; }
    public ActMapNode TargetMapNode { get; private set; }
    public bool IsUnlocked { get; private set; }
    public bool IsRising { get; private set; }

    private static Texture2D _sharedRadialLightTex;

    private string _gateKind = "combat";
    private Vector2 _gateSize = new(92f, 96f);
    private Color _themeColor;
    private Color _portalCoreColor;
    private Color _portalEdgeColor;
    private float _lightTargetEnergy = 1.15f;

    // 前后双层破土地缝节点
    private Sprite2D _fissureBack;
    private Sprite2D _fissureGlow;
    private Sprite2D _fissureFrontLip;

    // 破土裁切视口与门体三层结构（门洞光幕 Shader / 法线石雕门体 / Unshaded 发光符文层）
    private Control _clipMask;
    private Node2D _archBody;
    private Sprite2D _portalSprite;
    private ShaderMaterial _portalMat;
    private Sprite2D _stoneSprite;
    private Sprite2D _emissiveSprite;

    // 门前实时法线光照、常驻门洞星火与门顶雕版标题
    private PointLight2D _portalLight;
    private CpuParticles2D _ambientSparks;
    private Label _tagLabel;

    // 运行态动画状态
    private float _pulseTime;
    private float _emissiveIgnition = 1f;
    private float _portalOpenAmount = 1f;
    private float _riseElapsed;
    private bool _isGrindingUp;
    private Vector2 _archFinalPos;
    private Vector2 _triggerHalfSize;

    /// <summary>
    /// 新版星图选路专用：初始化一座等待从地底破土升起的 32-bit 专属哥特大门。
    /// </summary>
    public void InitializeRisingGate(ActMapNode targetNode, Vector2 position)
    {
        Direction = DoorDirection.North;
        TargetMapNode = targetNode;
        TargetRoom = targetNode.Room;
        Position = position;

        ResolveRoomVisualProfile(TargetRoom.Type);
        BuildMonumentalRisingGateVisual();
        SetUnlocked(false);
    }

    /// <summary>
    /// 兼容旧接口的四向实体门初始化。
    /// </summary>
    public void Initialize(DoorDirection direction, RoomNodeData targetRoom, Vector2 position)
    {
        Direction = direction;
        TargetRoom = targetRoom;
        Position = position;

        ResolveRoomVisualProfile(targetRoom.Type);
        BuildMonumentalRisingGateVisual();
        SetUnlocked(false);
    }

    /// <summary>
    /// 调试/检视入口：直接按房型枚举值在实机庭院中预览破土大门。
    /// </summary>
    public void InitializePreviewGate(int roomTypeInt, Vector2 position)
    {
        var type = (RoomType)roomTypeInt;
        var dummyRoom = new RoomNodeData { Type = type };
        Initialize(DoorDirection.North, dummyRoom, position);
    }

    public void PlayPreviewRise(StageCamera camera = null) => PlayRiseFromGround(camera, null);

    private void ResolveRoomVisualProfile(RoomType type)
    {
        _themeColor = RoomNodeData.GetThemeColor(type);
        switch (type)
        {
            case RoomType.BloodTide:
                _gateKind = "bloodtide";
                _portalEdgeColor = new Color("#5e091b");
                _portalCoreColor = new Color("#f0345a");
                _lightTargetEnergy = 1.22f;
                break;
            case RoomType.Event:
                _gateKind = "event";
                _portalEdgeColor = new Color("#2c125e");
                _portalCoreColor = new Color("#b57aff");
                _lightTargetEnergy = 1.18f;
                break;
            case RoomType.Campfire:
                _gateKind = "campfire";
                _portalEdgeColor = new Color("#943408");
                _portalCoreColor = new Color("#ffbe55");
                _lightTargetEnergy = 1.48f; // 篝火门温暖明亮，把门前石板照得暖洋洋！
                break;
            case RoomType.Shop:
                _gateKind = "shop";
                _portalEdgeColor = new Color("#0a4a52");
                _portalCoreColor = new Color("#4ff2e2");
                _lightTargetEnergy = 1.26f;
                break;
            case RoomType.Treasure:
                _gateKind = "treasure";
                _portalEdgeColor = new Color("#7d4d06");
                _portalCoreColor = new Color("#ffe066");
                _lightTargetEnergy = 1.42f;
                break;
            case RoomType.Oracle:
                _gateKind = "oracle";
                _portalEdgeColor = new Color("#9c7822");
                _portalCoreColor = new Color("#fff9dc");
                _lightTargetEnergy = 1.62f; // 神谕圣堂极高反差苍白圣辉！
                break;
            case RoomType.Elite:
                _gateKind = "elite";
                _portalEdgeColor = new Color("#6e060c");
                _portalCoreColor = new Color("#ff3038");
                _lightTargetEnergy = 1.42f; // 精英血红压迫感！
                break;
            case RoomType.Boss:
                _gateKind = "boss";
                _portalEdgeColor = new Color("#7a1004");
                _portalCoreColor = new Color("#ff7624");
                _lightTargetEnergy = 1.72f; // 关底万魔殿熔炉巨门最高能量！
                break;
            default:
                _gateKind = "combat";
                _portalEdgeColor = new Color("#1c3a6e");
                _portalCoreColor = new Color("#7ec0ff");
                _lightTargetEnergy = 1.08f;
                break;
        }
    }

    private void BuildMonumentalRisingGateVisual()
    {
        ZIndex = -13;

        string basePath = $"res://Assets/Sprites/Environment/Gates/gate_{_gateKind}";
        var gateTex = PixelArtFactory.LoadExternalTexture($"{basePath}.png");
        var gateNormal = PixelArtFactory.LoadExternalTexture($"{basePath}_normal.png");
        var emissiveTex = PixelArtFactory.LoadExternalTexture($"{basePath}_emissive.png");
        var portalMaskTex = PixelArtFactory.LoadExternalTexture($"{basePath}_portal_mask.png");
        var apparitionTex = PixelArtFactory.LoadExternalTexture($"{basePath}_apparition_3f.png");

        _gateSize = gateTex != null ? gateTex.GetSize() : new Vector2(92f, 96f);
        float gateW = _gateSize.X;
        float gateH = _gateSize.Y;
        float fissureScaleX = Mathf.Clamp(gateW / 102f, 0.84f, 1.24f);
        _triggerHalfSize = new Vector2(MathF.Max(26f, gateW * 0.28f), 19f);

        var unshadedMat = new CanvasItemMaterial { LightMode = CanvasItemMaterial.LightModeEnum.Unshaded };

        // 1. 后层锯齿焦裂地坑 + 可染色地底裂缝熔光（位于裁切视口之后）
        var fissureBackTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Gates/gate_fissure_back.png");
        if (fissureBackTex != null)
        {
            _fissureBack = new Sprite2D
            {
                Texture = fissureBackTex,
                Position = new Vector2(0f, 1f),
                Scale = new Vector2(fissureScaleX, 1f),
                TextureFilter = TextureFilterEnum.Nearest,
                ZIndex = -2
            };
            AddChild(_fissureBack);
        }

        var fissureGlowTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Gates/gate_fissure_glow.png");
        if (fissureGlowTex != null)
        {
            _fissureGlow = new Sprite2D
            {
                Texture = fissureGlowTex,
                Position = new Vector2(0f, 1f),
                Scale = new Vector2(fissureScaleX, 1f),
                Modulate = new Color(_portalCoreColor.R, _portalCoreColor.G, _portalCoreColor.B, 0.32f),
                Material = unshadedMat,
                TextureFilter = TextureFilterEnum.Nearest,
                ZIndex = -1
            };
            AddChild(_fissureGlow);
        }

        // 2. 破土裁切视口（底部精准卡在 y=+2 地缝中心，上方留足 26px 空间容纳过冲与火光！）
        float clipW = gateW + 32f;
        float clipH = gateH + 28f;
        _clipMask = new Control
        {
            Position = new Vector2(-clipW * 0.5f, -(gateH + 26f)),
            Size = new Vector2(clipW, clipH),
            ClipContents = true,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        AddChild(_clipMask);

        _archFinalPos = new Vector2(clipW * 0.5f, gateH + 26f);
        _archBody = new Node2D { Position = _archFinalPos };
        _clipMask.AddChild(_archBody);

        // 2a. 门洞内部：深邃暗渊雾气 + 3 帧活体手绘简笔画「门扉幻象」Shader（精英燃烧狂笑鬼脸 / 篝火安详圣母 / 神谕六翼圣瞳...）
        if (portalMaskTex != null)
        {
            float fireShimmer = TargetRoom.Type is RoomType.Elite or RoomType.Boss or RoomType.BloodTide ? 1.0f : 0.0f;
            float animFps = TargetRoom.Type switch
            {
                RoomType.Elite or RoomType.Boss => 6.2f,    // 狂笑鬼脸/怒吼熔炉：狂野急促燃烧感！
                RoomType.Campfire or RoomType.Oracle => 3.2f, // 圣母/神谕圣瞳：安详缓慢圣洁呼吸！
                _ => 4.8f
            };
            _portalMat = CreatePixelPortalShader(portalMaskTex, apparitionTex, _portalEdgeColor, _portalCoreColor, fireShimmer, animFps);
            _portalSprite = new Sprite2D
            {
                Texture = portalMaskTex,
                Centered = false,
                Position = new Vector2(-gateW * 0.5f, -gateH + 2f),
                Material = _portalMat,
                TextureFilter = TextureFilterEnum.Nearest
            };
            _archBody.AddChild(_portalSprite);
        }

        // 2b. 32-bit 石雕门体（CanvasTexture 绑定法线贴图，实时吃庭院火盆 + 自身门光！）
        if (gateTex != null)
        {
            Texture2D finalStoneTex = gateTex;
            if (gateNormal != null)
            {
                finalStoneTex = new CanvasTexture
                {
                    DiffuseTexture = gateTex,
                    NormalTexture = gateNormal,
                    TextureFilter = TextureFilterEnum.Nearest
                };
            }

            _stoneSprite = new Sprite2D
            {
                Texture = finalStoneTex,
                Centered = false,
                Position = new Vector2(-gateW * 0.5f, -gateH + 2f),
                TextureFilter = TextureFilterEnum.Nearest
            };
            _archBody.AddChild(_stoneSprite);
        }

        // 2c. 独立发光符文/拱心星图/灯火/熔裂层（Unshaded，Beat 3 逐一点亮燃烧！）
        if (emissiveTex != null)
        {
            _emissiveSprite = new Sprite2D
            {
                Texture = emissiveTex,
                Centered = false,
                Position = new Vector2(-gateW * 0.5f, -gateH + 2f),
                Material = unshadedMat,
                TextureFilter = TextureFilterEnum.Nearest
            };
            _archBody.AddChild(_emissiveSprite);
        }

        // 3. 前层被顶翘的 32-bit 玄武碎石唇边（位于裁切视口前方，真实咬合遮挡门脚破土接缝！）
        var lipTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Gates/gate_fissure_front_lip.png");
        if (lipTex != null)
        {
            Texture2D finalLipTex = lipTex;
            var lipNorm = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Gates/gate_fissure_front_lip_normal.png");
            if (lipNorm != null)
            {
                finalLipTex = new CanvasTexture
                {
                    DiffuseTexture = lipTex,
                    NormalTexture = lipNorm,
                    TextureFilter = TextureFilterEnum.Nearest
                };
            }

            _fissureFrontLip = new Sprite2D
            {
                Texture = finalLipTex,
                Position = new Vector2(0f, 3f),
                Scale = new Vector2(fissureScaleX, 1f),
                TextureFilter = TextureFilterEnum.Nearest,
                ZIndex = 2
            };
            AddChild(_fissureFrontLip);
        }

        // 4. 门前专属动态 PointLight2D（略微压低重心至门洞下段，让实时彩光同时洗亮门雕与门前两排法线玄武大石板！）
        _portalLight = new PointLight2D
        {
            Position = new Vector2(0f, -14f),
            Texture = GetOrCreateRadialLightTexture(),
            TextureScale = TargetRoom.Type == RoomType.Boss ? 2.6f : (TargetRoom.Type is RoomType.Oracle or RoomType.Elite or RoomType.Campfire ? 2.25f : 1.95f),
            Color = _portalCoreColor.Lerp(Colors.White, 0.12f),
            Energy = 0f,
            BlendMode = Light2D.BlendModeEnum.Add
        };
        AddChild(_portalLight);

        // 5. 解锁后从门洞缓缓升腾的细微房型余烬/光尘粒子（常驻氛围呼吸！）
        _ambientSparks = new CpuParticles2D
        {
            Position = new Vector2(0f, -gateH * 0.30f),
            Emitting = false,
            Amount = TargetRoom.Type is RoomType.Boss or RoomType.Oracle or RoomType.Campfire ? 14 : 9,
            Lifetime = 1.65f,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(gateW * 0.22f, gateH * 0.24f),
            Direction = new Vector2(0f, -1f),
            Spread = 22f,
            Gravity = new Vector2(0f, -14f),
            InitialVelocityMin = 6f,
            InitialVelocityMax = 18f,
            ScaleAmountMin = 1.0f,
            ScaleAmountMax = 1.8f,
            Color = new Color(_portalCoreColor.R, _portalCoreColor.G, _portalCoreColor.B, 0.85f),
            Material = unshadedMat,
            ZIndex = 1
        };
        var sparkGrad = new Gradient();
        sparkGrad.SetColor(0, new Color(1f, 1f, 1f, 0f));
        sparkGrad.SetColor(1, new Color(1f, 1f, 1f, 0f));
        sparkGrad.AddPoint(0.22f, new Color(1f, 1f, 1f, 0.92f));
        sparkGrad.AddPoint(0.76f, new Color(1f, 1f, 1f, 0.45f));
        _ambientSparks.ColorRamp = sparkGrad;
        AddChild(_ambientSparks);

        // 6. 门顶/门阶极简雕版标题（常规门置于尖塔之上；关底巨门高度惊人，改置门阶前防裁切并完整露出恶魔巨角！）
        float tagY = TargetRoom.Type == RoomType.Boss ? 12f : MathF.Max(-(gateH + 15f), -114f);
        _tagLabel = new Label
        {
            Position = new Vector2(-78f, tagY),
            Size = new Vector2(156f, 16f),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = 4
        };
        GothicUiTheme.StyleLabel(_tagLabel, 9, _portalCoreColor.Lerp(Colors.White, 0.32f), 2);
        string glyph = RoomNodeData.GetMapGlyph(TargetRoom.Type);
        string prefix = string.IsNullOrEmpty(glyph) ? "" : $"{glyph} ";
        _tagLabel.Text = $"{prefix}{TargetRoom.DisplayName}";
        AddChild(_tagLabel);
    }

    private static ShaderMaterial CreatePixelPortalShader(
        Texture2D archMask,
        Texture2D apparitionTex,
        Color edgeCol,
        Color coreCol,
        float fireShimmer,
        float animFps)
    {
        var shader = new Shader
        {
            Code = @"
shader_type canvas_item;
render_mode unshaded;

uniform sampler2D u_arch_mask : filter_nearest, repeat_disable;
uniform sampler2D u_apparition_tex : filter_linear, repeat_disable;
uniform float u_has_apparition = 0.0;
uniform float u_fire_shimmer = 0.0;
uniform float u_anim_fps = 5.0;
uniform float u_time = 0.0;
uniform float u_open_amount = 1.0;
uniform float u_flash = 0.0;
uniform vec4 u_edge_col : source_color = vec4(0.15, 0.25, 0.50, 1.0);
uniform vec4 u_core_col : source_color = vec4(0.55, 0.80, 1.00, 1.0);

float hash21(vec2 p) {
    p = fract(p * vec2(127.1, 311.7));
    p += dot(p, p + 34.5);
    return fract(p.x * p.y);
}

float vnoise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(
        mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x),
        mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x),
        f.y
    );
}

void fragment() {
    float mask = texture(u_arch_mask, UV).r;
    if (mask < 0.5) {
        discard;
    }

    // 1. 完整保留第一版浓郁饱满的 32-bit 发光异界门幕（鲜红/暖金/苍白/幽青涡流雾光 + 门框内壁阴影纵深！）
    vec2 puv = floor(UV * vec2(68.0, 74.0)) / vec2(68.0, 74.0);
    vec2 center = vec2(0.50, 0.62);
    vec2 d = (puv - center) * vec2(1.42, 0.92);
    float r = length(d);
    float ang = atan(d.y, d.x);

    float swirl = sin(ang * 2.0 - r * 14.0 + u_time * 1.9) * 0.5 + 0.5;
    float mist1 = vnoise(vec2(puv.x * 11.0 + sin(u_time * 0.55 + puv.y * 4.0) * 0.45, puv.y * 12.0 + u_time * 1.35));
    float mist2 = vnoise(vec2(puv.x * 20.0 - u_time * 0.4, puv.y * 18.0 + u_time * 2.2));
    float depth_core = pow(clamp(1.0 - r * 1.32, 0.0, 1.0), 1.35);
    float bg_energy = clamp(depth_core * 0.74 + (mist1 * 0.65 + mist2 * 0.35) * 0.36 + swirl * 0.14 - r * 0.22, 0.0, 1.0);
    float q = floor(bg_energy * 6.0) / 5.0;

    vec3 abyss = u_edge_col.rgb * 0.24;
    vec3 col = mix(abyss, u_edge_col.rgb * 0.95, clamp(q * 1.35, 0.0, 1.0));
    col = mix(col, u_core_col.rgb * 0.96, clamp((q - 0.38) * 1.52, 0.0, 1.0));
    col = mix(col, vec3(1.0, 0.97, 0.88), clamp((q - 0.86) * 2.4, 0.0, 0.38));
    float edge_ao = smoothstep(0.20, 0.56, r);
    col *= (1.0 - edge_ao * 0.38);

    // 2. 在饱满红/金/苍白门幕之上叠加 3 帧活体 Q 版黑墨简笔画幻象（铁胆黑线锐利不发灰 + 眼瞳圣环火焰炽亮呼吸！）
    if (u_has_apparition > 0.5) {
        float frame_idx = floor(mod(u_time * u_anim_fps, 3.0));
        vec2 auv = UV;
        if (u_fire_shimmer > 0.5) {
            float wave = sin(UV.y * 26.0 - u_time * 9.5) * 0.005 * (1.0 - UV.y * 0.45);
            auv.x += wave;
        } else {
            auv.y += sin(u_time * 1.9) * 0.006;
        }
        auv = clamp(auv, vec2(0.002), vec2(0.998));
        vec2 strip_uv = vec2((auv.x + frame_idx) / 3.0, auv.y);
        vec4 sketch = texture(u_apparition_tex, strip_uv);

        float sketch_lum = dot(sketch.rgb, vec3(0.299, 0.587, 0.114));
        float breath = u_fire_shimmer > 0.5
            ? (0.94 + 0.14 * sin(u_time * 7.8) + 0.05 * sin(u_time * 15.2))
            : (0.94 + 0.10 * sin(u_time * 2.2));
        // 仅对亮部（火焰/眼瞳/光环）施加呼吸辉光，保持 Q 版纯黑简笔线条干净刀刻！
        vec3 styled_sketch = mix(sketch.rgb, sketch.rgb * breath, smoothstep(0.25, 0.65, sketch_lum));
        float reveal = smoothstep(0.18, 0.92, u_open_amount);
        float sa = sketch.a * reveal;
        col = mix(col, styled_sketch, clamp(sa, 0.0, 1.0));
        col += sketch.rgb * sa * smoothstep(0.45, 0.85, sketch_lum) * 0.18;
    }

    // 3. Beat 3 门扉自中缝撕开绽放演出！
    float open_dist = abs(puv.x - 0.5) * 2.1 + abs(puv.y - 0.60) * 0.55;
    float open_mask = 1.0 - smoothstep(u_open_amount * 1.18 - 0.14, u_open_amount * 1.18 + 0.02, open_dist);
    float seam_rim = smoothstep(u_open_amount * 1.18 - 0.16, u_open_amount * 1.18 - 0.04, open_dist)
                   * (1.0 - smoothstep(u_open_amount * 1.18 - 0.04, u_open_amount * 1.18 + 0.04, open_dist));

    vec3 sealed_dark = vec3(0.025, 0.020, 0.045);
    vec3 final_rgb = mix(sealed_dark, col, open_mask);
    final_rgb += u_core_col.rgb * seam_rim * (1.0 - smoothstep(0.86, 1.0, u_open_amount)) * 1.45;
    final_rgb += vec3(0.45, 0.42, 0.36) * u_flash;

    COLOR = vec4(final_rgb, 0.97);
}
"
        };

        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter("u_arch_mask", archMask);
        if (apparitionTex != null)
        {
            mat.SetShaderParameter("u_apparition_tex", apparitionTex);
            mat.SetShaderParameter("u_has_apparition", 1.0f);
        }
        else
        {
            mat.SetShaderParameter("u_has_apparition", 0.0f);
        }
        mat.SetShaderParameter("u_fire_shimmer", fireShimmer);
        mat.SetShaderParameter("u_anim_fps", animFps);
        mat.SetShaderParameter("u_edge_col", edgeCol);
        mat.SetShaderParameter("u_core_col", coreCol);
        mat.SetShaderParameter("u_open_amount", 1.0f);
        mat.SetShaderParameter("u_flash", 0.0f);
        return mat;
    }

    private static Texture2D GetOrCreateRadialLightTexture()
    {
        if (_sharedRadialLightTex != null)
            return _sharedRadialLightTex;

        const int size = 128;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = MathF.Sqrt((x - half) * (x - half) + (y - half) * (y - half)) / half;
                float a = MathF.Max(0f, 1f - d);
                a = a * a * (3f - 2f * a);
                img.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        _sharedRadialLightTex = ImageTexture.CreateFromImage(img);
        return _sharedRadialLightTex;
    }

    /// <summary>
    /// 四拍电影级破土升起演出（总时长 ~1.38s，厚重、有顿挫、零拖沓！）：
    /// Beat 0 (0.00~0.22s): 地表裂开焦缝 + 地底渗光 + 碎石原地抖跳蓄力
    /// Beat 1 (0.22~0.98s): 三段石材磨蚀顿挫顶升 + 高频微颤 + 弹跳玄武碎岩/遮缝尘烟/星火三层粒子
    /// Beat 2 (0.98~1.12s): 过冲 2.6px 后沉重砸地落锁 + 定点重震屏 + 左右贴地冲击尘波
    /// Beat 3 (1.12~1.40s): 拱心星图浮雕与灯火逐一点亮 + 异界旋涡中缝撕开 + PointLight2D 泼光玄武石板！
    /// </summary>
    public void PlayRiseFromGround(StageCamera camera = null, Action onFinished = null)
    {
        IsRising = true;
        _isGrindingUp = false;
        _riseElapsed = 0f;
        SetUnlocked(false);

        float gateH = _gateSize.Y;
        float gateW = _gateSize.X;
        float fissureScaleX = Mathf.Clamp(gateW / 102f, 0.84f, 1.24f);

        // 初始隐藏态：门体完全埋在地缝之下，发光符文暗淡，门洞封锁，地缝从极细裂开！
        Vector2 buriedPos = _archFinalPos + new Vector2(0f, gateH + 10f);
        _archBody.Position = buriedPos;
        _emissiveIgnition = 0.08f;
        _portalOpenAmount = 0f;
        ApplyEmissiveAndPortalState(flash: 0f);
        if (_portalLight != null) _portalLight.Energy = 0f;
        if (_tagLabel != null) _tagLabel.Modulate = new Color(1f, 1f, 1f, 0f);

        if (_fissureBack != null) _fissureBack.Scale = new Vector2(0.18f, 0.40f);
        if (_fissureFrontLip != null)
        {
            _fissureFrontLip.Scale = new Vector2(fissureScaleX * 0.45f, 0.20f);
            _fissureFrontLip.Modulate = new Color(1f, 1f, 1f, 0f);
        }
        if (_fissureGlow != null)
        {
            _fissureGlow.Scale = new Vector2(0.18f, 0.40f);
            _fissureGlow.Modulate = new Color(_portalCoreColor.R, _portalCoreColor.G, _portalCoreColor.B, 0f);
        }

        // Beat 0: 低频破土轰鸣起响 + 轻微地面震颤 + 地缝初裂碎尘
        AudioManager.Instance?.PlaySfx("door_rise", 0.03f, -4.0f);
        camera?.AddShake(2.0f);
        SpawnPebbleTremorParticles(gateW * 0.38f);

        var tw = CreateTween();

        // ── Beat 0 (0.00 ~ 0.22s): 地表“咔嚓”裂开，地底对应色光芒喷薄，前层碎石唇翘起！ ──
        tw.SetParallel(true);
        if (_fissureBack != null)
            tw.TweenProperty(_fissureBack, "scale", new Vector2(fissureScaleX, 1f), 0.20f)
                .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        if (_fissureGlow != null)
        {
            tw.TweenProperty(_fissureGlow, "scale", new Vector2(fissureScaleX * 1.06f, 1.15f), 0.20f)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(_fissureGlow, "modulate:a", 1.0f, 0.18f);
        }
        if (_fissureFrontLip != null)
        {
            tw.TweenProperty(_fissureFrontLip, "scale", new Vector2(fissureScaleX, 1f), 0.22f)
                .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(_fissureFrontLip, "modulate:a", 1f, 0.16f);
        }
        if (_portalLight != null)
            tw.TweenProperty(_portalLight, "energy", _lightTargetEnergy * 0.34f, 0.20f);

        // ── Beat 1 (0.22 ~ 0.98s): 三层粒子伴随沉重石磨顿挫顶升（带微过冲 -2.6px！） ──
        tw.Chain().TweenCallback(Callable.From(() =>
        {
            _isGrindingUp = true;
            camera?.AddShake(3.2f);
            SpawnHeavyRiseParticles(gateW * 0.44f);
        }));

        Vector2 overshootPos = _archFinalPos + new Vector2(0f, -2.6f);
        tw.TweenMethod(
            Callable.From<float>(u =>
            {
                // 3 段重石阻力脉动曲线：不是平滑电梯，而是千斤石门卡着岩层一寸寸拱出！
                float ease = 1f - MathF.Pow(1f - u, 2.35f);
                float heavePulse = MathF.Sin(u * MathF.PI * 3.0f) * 0.022f * (1f - u * 0.65f);
                float p = Mathf.Clamp(ease + heavePulse, 0f, 1.03f);
                float y = Mathf.Lerp(buriedPos.Y, overshootPos.Y, p);
                float jitterX = _isGrindingUp ? MathF.Sin(_riseElapsed * 56f) * 1.35f * (1f - u * 0.35f) : 0f;
                _archBody.Position = new Vector2(_archFinalPos.X + jitterX, y);
                // 升起过程铭文开始隐隐预热
                _emissiveIgnition = Mathf.Lerp(0.08f, 0.34f, u);
                ApplyEmissiveAndPortalState(flash: 0f);
            }),
            0f, 1f, 0.76f);

        // ── Beat 2 (0.98 ~ 1.12s): 最高点猛然顿挫砸地重锚落锁 + 定点重震 + 横扫贴地尘波！ ──
        tw.Chain().TweenCallback(Callable.From(() =>
        {
            _isGrindingUp = false;
            _archBody.Position = new Vector2(_archFinalPos.X, overshootPos.Y);
        }));
        tw.TweenProperty(_archBody, "position", _archFinalPos, 0.11f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tw.Chain().TweenCallback(Callable.From(() =>
        {
            camera?.AddShake(TargetRoom.Type is RoomType.Boss or RoomType.Elite ? 6.2f : 4.6f);
            AudioManager.Instance?.PlaySfxPitched("starmap_select_hell", 0.74f, -10.5f);
            SpawnGroundSlamShockwave(gateW * 0.52f);
        }));

        // ── Beat 3 (1.12 ~ 1.40s): 铭文图腾爆亮、异界旋涡从中心撕开、PointLight2D 泼光石板并解锁！ ──
        tw.Chain().SetParallel(true);
        tw.TweenMethod(
            Callable.From<float>(t =>
            {
                _portalOpenAmount = t;
                // 铭文瞬间冲高至 1.45 再柔和回落至 1.0，制造清晰“点亮定格感”
                float flare = MathF.Sin(t * MathF.PI) * 0.48f;
                _emissiveIgnition = Mathf.Lerp(0.35f, 1.0f, t) + flare;
                ApplyEmissiveAndPortalState(flash: MathF.Sin(t * MathF.PI) * 0.65f);
            }),
            0f, 1f, 0.28f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        if (_portalLight != null)
            tw.TweenProperty(_portalLight, "energy", _lightTargetEnergy, 0.28f)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        if (_fissureGlow != null)
            tw.TweenProperty(_fissureGlow, "modulate:a", 0.42f, 0.34f);

        tw.Chain().TweenCallback(Callable.From(() =>
        {
            _emissiveIgnition = 1f;
            _portalOpenAmount = 1f;
            ApplyEmissiveAndPortalState(flash: 0f);
            IsRising = false;
            SetUnlocked(true);
            onFinished?.Invoke();
        }));
        if (_tagLabel != null)
            tw.TweenProperty(_tagLabel, "modulate:a", 1f, 0.22f);
    }

    private void SpawnPebbleTremorParticles(float halfSpan)
    {
        var pebbles = new CpuParticles2D
        {
            Position = new Vector2(0f, 1f),
            Emitting = true,
            OneShot = true,
            Explosiveness = 0.75f,
            Amount = 12,
            Lifetime = 0.42f,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(halfSpan, 3f),
            Direction = new Vector2(0f, -1f),
            Spread = 32f,
            Gravity = new Vector2(0f, 220f),
            InitialVelocityMin = 24f,
            InitialVelocityMax = 56f,
            ScaleAmountMin = 1.4f,
            ScaleAmountMax = 2.4f,
            Color = new Color("#506394", 0.92f),
            ZIndex = 3
        };
        AddChild(pebbles);
        AutoFreeParticles(pebbles, 0.8f);
    }

    private void SpawnHeavyRiseParticles(float halfSpan)
    {
        // 1. 重力弹跳的 Style B1 玄武碎石块（持续伴随 0.75s 破土顶升！）
        var chunks = new CpuParticles2D
        {
            Position = new Vector2(0f, 1f),
            Emitting = true,
            OneShot = true,
            Explosiveness = 0.25f,
            Amount = 26,
            Lifetime = 0.76f,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(halfSpan, 4f),
            Direction = new Vector2(0f, -1f),
            Spread = 54f,
            Gravity = new Vector2(0f, 240f),
            InitialVelocityMin = 42f,
            InitialVelocityMax = 104f,
            ScaleAmountMin = 1.8f,
            ScaleAmountMax = 3.4f,
            Color = new Color("#3c4b75", 0.96f),
            ZIndex = 3
        };
        AddChild(chunks);
        AutoFreeParticles(chunks, 1.5f);

        // 2. 翻涌遮缝古墓尘烟（横向铺开掩盖地底拉出接缝，质感飙升！）
        var dust = new CpuParticles2D
        {
            Position = new Vector2(0f, 2f),
            Emitting = true,
            OneShot = true,
            Explosiveness = 0.22f,
            Amount = 22,
            Lifetime = 0.85f,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(halfSpan * 1.05f, 3f),
            Direction = new Vector2(0f, -0.45f),
            Spread = 78f,
            Gravity = new Vector2(0f, -8f),
            InitialVelocityMin = 14f,
            InitialVelocityMax = 38f,
            ScaleAmountMin = 3.5f,
            ScaleAmountMax = 6.2f,
            Color = new Color("#2c324a", 0.62f),
            ZIndex = 3
        };
        var dustGrad = new Gradient();
        dustGrad.SetColor(0, new Color(0.24f, 0.26f, 0.38f, 0.56f));
        dustGrad.SetColor(1, new Color(0.18f, 0.20f, 0.30f, 0f));
        dust.ColorRamp = dustGrad;
        AddChild(dust);
        AutoFreeParticles(dust, 1.6f);

        // 3. 房型专属星火/光尘（与门体色彩呼应！）
        var unshadedMat = new CanvasItemMaterial { LightMode = CanvasItemMaterial.LightModeEnum.Unshaded };
        var sparks = new CpuParticles2D
        {
            Position = new Vector2(0f, 0f),
            Emitting = true,
            OneShot = true,
            Explosiveness = 0.30f,
            Amount = 20,
            Lifetime = 0.95f,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(halfSpan * 0.92f, 3f),
            Direction = new Vector2(0f, -1f),
            Spread = 34f,
            Gravity = new Vector2(0f, -24f),
            InitialVelocityMin = 28f,
            InitialVelocityMax = 76f,
            ScaleAmountMin = 1.2f,
            ScaleAmountMax = 2.4f,
            Color = new Color(_portalCoreColor.R, _portalCoreColor.G, _portalCoreColor.B, 0.95f),
            Material = unshadedMat,
            ZIndex = 4
        };
        AddChild(sparks);
        AutoFreeParticles(sparks, 1.8f);
    }

    private void SpawnGroundSlamShockwave(float halfSpan)
    {
        // 砸地定锚瞬间向左右两侧贴地横扫的灰尘冲击波！
        foreach (int dirX in new[] { -1, 1 })
        {
            var wave = new CpuParticles2D
            {
                Position = new Vector2(dirX * halfSpan * 0.35f, 3f),
                Emitting = true,
                OneShot = true,
                Explosiveness = 0.94f,
                Amount = 10,
                Lifetime = 0.46f,
                Direction = new Vector2(dirX, -0.18f).Normalized(),
                Spread = 22f,
                Gravity = new Vector2(0f, 10f),
                InitialVelocityMin = 38f,
                InitialVelocityMax = 88f,
                DampingMin = 95f,
                DampingMax = 140f,
                ScaleAmountMin = 2.6f,
                ScaleAmountMax = 4.6f,
                Color = new Color("#56648a", 0.52f),
                ZIndex = 3
            };
            var wg = new Gradient();
            wg.SetColor(0, new Color(0.45f, 0.50f, 0.65f, 0.55f));
            wg.SetColor(1, new Color(0.25f, 0.28f, 0.40f, 0f));
            wave.ColorRamp = wg;
            AddChild(wave);
            AutoFreeParticles(wave, 1.0f);
        }
    }

    private void AutoFreeParticles(CpuParticles2D p, float delaySec)
    {
        var t = CreateTween();
        t.TweenInterval(delaySec);
        t.TweenCallback(Callable.From(() =>
        {
            if (IsInstanceValid(p))
                p.QueueFree();
        }));
    }

    private void ApplyEmissiveAndPortalState(float flash)
    {
        if (_emissiveSprite != null)
        {
            float e = MathF.Max(0f, _emissiveIgnition);
            float boost = 1f + MathF.Max(0f, e - 1f);
            _emissiveSprite.Modulate = new Color(boost, boost, boost, Mathf.Clamp(e, 0f, 1f));
        }
        if (_portalMat != null)
        {
            _portalMat.SetShaderParameter("u_open_amount", _portalOpenAmount);
            _portalMat.SetShaderParameter("u_flash", flash);
        }
    }

    public void SetUnlocked(bool unlocked)
    {
        IsUnlocked = unlocked;
        if (_tagLabel != null)
            _tagLabel.Visible = unlocked;
        if (_ambientSparks != null)
            _ambientSparks.Emitting = unlocked;

        if (!IsRising)
        {
            _emissiveIgnition = unlocked ? 1.0f : 0.16f;
            _portalOpenAmount = unlocked ? 1.0f : 0.0f;
            ApplyEmissiveAndPortalState(flash: 0f);
            if (_portalLight != null)
                _portalLight.Energy = unlocked ? _lightTargetEnergy : 0f;
        }
    }

    public bool IsPlayerInsideTrigger(Vector2 playerPos)
    {
        if (!IsUnlocked || IsRising) return false;
        Vector2 d = playerPos - GlobalPosition;
        return MathF.Abs(d.X) <= _triggerHalfSize.X && MathF.Abs(d.Y) <= _triggerHalfSize.Y;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _pulseTime += dt;
        if (IsRising)
            _riseElapsed += dt;

        _portalMat?.SetShaderParameter("u_time", _pulseTime);

        if (!IsUnlocked || IsRising)
            return;

        // 门扉解锁后的活体呼吸：符文微脉动 + 门前法线光照摇曳 + 地缝微光呼应！
        float wave = MathF.Sin(_pulseTime * 2.8f) * 0.5f + 0.5f;
        float flicker = MathF.Sin(_pulseTime * 6.3f) * 0.04f;
        if (_emissiveSprite != null)
        {
            float lum = 0.88f + 0.18f * wave + flicker;
            _emissiveSprite.Modulate = new Color(lum, lum, lum, 1f);
        }
        if (_portalLight != null)
        {
            _portalLight.Energy = _lightTargetEnergy * (0.90f + 0.14f * wave + flicker);
        }
        if (_fissureGlow != null)
        {
            _fissureGlow.Modulate = new Color(_portalCoreColor.R, _portalCoreColor.G, _portalCoreColor.B, 0.30f + 0.16f * wave);
        }
    }
}
