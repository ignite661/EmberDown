using System;
using System.Collections.Generic;
using EmberDown.Utils;
using Godot;

namespace EmberDown.Combat;

/// <summary>
/// EmberDown 血月墓道 5 层视差 + 2.5D 透视石板路 + pixelfx 真火焰火盆 + PointLight2D 摇曳火光环境管理器。
/// </summary>
public partial class CemeteryEnvironment : Node2D
{
    private readonly List<(PointLight2D light, float baseEnergy, float phase)> _torchLights = new();
    private readonly List<(ColorRect mote, float vx, float vy, float phase)> _embers = new();
    private float _time;
    private float _corridorLength;
    private Camera2D _camera;
    private bool _courtyardMode;

    private Texture2D _lightGlowTex;

    public void Build(float corridorLength, Color ambientTint, Camera2D camera)
    {
        BuildInternal(corridorLength, ambientTint, camera, courtyardMode: false, seed: 1024);
    }

    /// <summary>
    /// 宽阔以撒式 2.5D 暗黑庭院模式：
    /// - 抬高北缘围栏至 y=120，把纵向可行走战场从 172px 拓宽至 216px（WalkY: 124..340）！
    /// - 无生硬弹出的铁栏杆封路，改为自然石柱与深邃庭院边界。
    /// </summary>
    public void BuildCourtyard(float roomWidth, Color ambientTint, Camera2D camera, int roomSeed = 1024)
    {
        BuildInternal(roomWidth, ambientTint, camera, courtyardMode: true, seed: roomSeed);
    }

    private void BuildInternal(float corridorLength, Color ambientTint, Camera2D camera, bool courtyardMode, int seed)
    {
        _corridorLength = corridorLength;
        _camera = camera;
        _courtyardMode = courtyardMode;

        _lightGlowTex = CreateRadialLightTexture(128);

        // 全局轻度冷暗调色（保留清晰可读性，同时让暖橙火把光晕极具氛围感！）
        var canvasMod = new CanvasModulate
        {
            Color = new Color(
                0.78f * ambientTint.R,
                0.76f * ambientTint.G,
                0.88f * ambientTint.B,
                1.0f)
        };
        AddChild(canvasMod);

        BuildParallaxSkyAndHills();
        BuildWalkableCemeteryRoad(seed);
        BuildRoomFloorDecals(seed);
        BuildMidgroundPropsAndBraziers(seed);
        BuildForegroundTrim();
        BuildFloatingEmbers();
    }

    private void BuildParallaxSkyAndHills()
    {
        var unshadedMat = new CanvasItemMaterial
        {
            LightMode = CanvasItemMaterial.LightModeEnum.Unshaded
        };

        // Layer 0: 血红巨月 + 深紫哥特云海（现代 Godot 4.5 Parallax2D，Unshaded 保持血月璀璨）
        var bgTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/background.png");
        if (bgTex != null)
        {
            var skyParallax = new Parallax2D
            {
                ScrollScale = new Vector2(0.05f, 0f),
                RepeatSize = new Vector2(640f, 0f),
                RepeatTimes = 2,
                ZIndex = -60
            };
            AddChild(skyParallax);

            var skySprite = new Sprite2D
            {
                Texture = bgTex,
                Centered = false,
                Position = new Vector2(0, -10),
                Scale = new Vector2(640f / bgTex.GetWidth(), 220f / bgTex.GetHeight()),
                Material = unshadedMat,
                TextureFilter = TextureFilterEnum.Nearest
            };
            skyParallax.AddChild(skySprite);
        }

        // Layer 1: 暗紫尖峰群山剪影（0.20x 视差无缝循环）
        var mtnTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/mountains.png");
        if (mtnTex != null)
        {
            float tileW = mtnTex.GetWidth();
            var mtnParallax = new Parallax2D
            {
                ScrollScale = new Vector2(0.20f, 0f),
                RepeatSize = new Vector2(tileW, 0f),
                RepeatTimes = 5,
                ZIndex = -50
            };
            AddChild(mtnParallax);

            var sp = new Sprite2D
            {
                Texture = mtnTex,
                Centered = false,
                Position = new Vector2(0, _courtyardMode ? 4 : 22),
                Material = unshadedMat,
                TextureFilter = TextureFilterEnum.Nearest
            };
            mtnParallax.AddChild(sp);
        }

        // Layer 2: 荒冢枯树与墓园小礼拜堂（0.48x 中景视差无缝循环）
        var graveTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/graveyard.png");
        if (graveTex != null)
        {
            float tileW = graveTex.GetWidth();
            var graveParallax = new Parallax2D
            {
                ScrollScale = new Vector2(0.48f, 0f),
                RepeatSize = new Vector2(tileW, 0f),
                RepeatTimes = 3,
                ZIndex = -40
            };
            AddChild(graveParallax);

            var sp = new Sprite2D
            {
                Texture = graveTex,
                Centered = false,
                Position = new Vector2(0, _courtyardMode ? 32 : 56),
                Material = unshadedMat,
                TextureFilter = TextureFilterEnum.Nearest
            };
            graveParallax.AddChild(sp);
        }
    }

    private void BuildWalkableCemeteryRoad(int seed)
    {
        float phaseShift = _courtyardMode ? ((Math.Abs(seed) % 4) * 64f) : 0f;
        float length = _corridorLength + 320f + phaseShift;
        float fenceY = _courtyardMode ? 76f : 108f;
        float fenceH = 46f;
        float roadY = _courtyardMode ? 120f : 152f;
        float roadH = _courtyardMode ? 228f : 188f;

        // 哥特熟铁尖刺围栏 + 矮石墙（立在墓道北缘，无缝平铺）
        var fenceTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/iron_fence_tile.png");
        if (fenceTex != null)
        {
            var fenceRect = new TextureRect
            {
                Texture = fenceTex,
                StretchMode = TextureRect.StretchModeEnum.Tile,
                Position = new Vector2(-120, fenceY),
                Size = new Vector2(_corridorLength + 320f, fenceH),
                TextureFilter = TextureFilterEnum.Nearest,
                ZIndex = -18
            };
            AddChild(fenceRect);
        }

        // 2.5D 透视精雕玄武大石板地面（512x232 零竖向穿帮 + CanvasTexture 实时像素法线光照！）
        var roadTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/road_25d_tile.png");
        if (roadTex != null)
        {
            Texture2D finalRoadTex = roadTex;
            var roadNormal = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/road_25d_normal.png");
            if (roadNormal != null)
            {
                finalRoadTex = new CanvasTexture
                {
                    DiffuseTexture = roadTex,
                    NormalTexture = roadNormal,
                    TextureFilter = TextureFilterEnum.Nearest,
                    TextureRepeat = TextureRepeatEnum.Enabled
                };
            }

            var roadRect = new TextureRect
            {
                Texture = finalRoadTex,
                StretchMode = TextureRect.StretchModeEnum.Tile,
                Position = new Vector2(-120f - phaseShift, roadY),
                Size = new Vector2(length, roadH),
                TextureFilter = TextureFilterEnum.Nearest,
                ZIndex = -16
            };
            AddChild(roadRect);
        }

        if (_courtyardMode)
        {
            // 32-bit 阶梯砌石自然侧壁（彻底告别纯色 ColorRect！）
            BuildNaturalSideWall(0f, true);
            BuildNaturalSideWall(_corridorLength, false);
        }
        else
        {
            // 终点余烬撤离门标志（柔和暖金地阵微光）
            var exitMarker = new ColorRect
            {
                Position = new Vector2(_corridorLength - 52f, 156f),
                Size = new Vector2(28f, 174f),
                Color = new Color(0.96f, 0.46f, 0.14f, 0.18f),
                ZIndex = -12
            };
            AddChild(exitMarker);
        }
    }

    private void BuildRoomFloorDecals(int seed)
    {
        Texture2D[] decals =
        {
            PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/floor_decal_0.png"),
            PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/floor_decal_1.png"),
            PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/floor_decal_2.png"),
            PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/floor_decal_3.png"),
        };

        var valid = new List<Texture2D>();
        foreach (var d in decals)
            if (d != null) valid.Add(d);
        if (valid.Count == 0) return;

        var rng = new Random(seed ^ 0x5A3C);
        float minY = _courtyardMode ? 144f : 170f;
        float maxY = _courtyardMode ? 330f : 322f;
        float midX = _corridorLength * 0.5f;
        int count = _courtyardMode ? rng.Next(4, 7) : Math.Max(4, (int)(_corridorLength / 180f));
        var placed = new List<Vector2>();

        for (int i = 0; i < count; i++)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float x = 58f + (float)rng.NextDouble() * MathF.Max(80f, _corridorLength - 116f);
                float y = minY + (float)rng.NextDouble() * (maxY - minY);

                // 庭院模式下避开正中功能设施区与南北门口，保证画面干净聚焦
                if (_courtyardMode && MathF.Abs(x - midX) < 68f && (y < 164f || y > 304f || MathF.Abs(y - 230f) < 42f))
                    continue;

                bool tooClose = false;
                foreach (var p in placed)
                {
                    if (p.DistanceSquaredTo(new Vector2(x, y)) < 68f * 68f)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose) continue;

                placed.Add(new Vector2(x, y));
                var tex = valid[rng.Next(valid.Count)];
                var sp = new Sprite2D
                {
                    Texture = tex,
                    Position = new Vector2(MathF.Round(x), MathF.Round(y)),
                    FlipH = rng.Next(2) == 0,
                    Modulate = new Color(0.92f, 0.94f, 1.0f, 0.88f),
                    TextureFilter = TextureFilterEnum.Nearest,
                    ZIndex = -15
                };
                AddChild(sp);
                break;
            }
        }
    }

    private void BuildNaturalSideWall(float edgeX, bool isLeft)
    {
        var wallTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/side_wall_tile.png");
        if (wallTex != null)
        {
            var wallSprite = new Sprite2D
            {
                Texture = wallTex,
                Centered = false,
                FlipH = !isLeft,
                Position = new Vector2(isLeft ? edgeX - 6f : edgeX - wallTex.GetWidth() + 6f, 118f),
                TextureFilter = TextureFilterEnum.Nearest,
                ZIndex = -13
            };
            AddChild(wallSprite);
        }
        else
        {
            float wallW = 20f;
            float wallX = isLeft ? edgeX - 8f : edgeX - 12f;
            AddChild(new ColorRect
            {
                Position = new Vector2(wallX, 110f),
                Size = new Vector2(wallW, 240f),
                Color = new Color("#111528", 0.96f),
                ZIndex = -13
            });
        }

        // 外延深暗雾墙，确保镜头贴边时绝不穿帮
        var outerShadow = new ColorRect
        {
            Position = new Vector2(isLeft ? edgeX - 140f : edgeX + 6f, 0f),
            Size = new Vector2(134f, 360f),
            Color = new Color("#050512", 0.95f),
            ZIndex = 38
        };
        AddChild(outerShadow);
    }

    private void BuildMidgroundPropsAndBraziers(int seed)
    {
        float wallBaseY = _courtyardMode ? 120f : 151f;
        var tree1 = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/props/tree-1.png");
        var tree2 = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/props/tree-2.png");
        var statue = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/props/statue.png");
        var bushL = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/props/bush-large.png");
        var bushS = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/props/bush-small.png");
        Texture2D[] stones =
        {
            PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/props/stone-1.png"),
            PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/props/stone-2.png"),
            PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/props/stone-3.png"),
            PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/props/stone-4.png"),
        };
        var brazierTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/brazier_stand.png");

        // 加载离线预烘焙好的 pixelfx 火盆 SpriteFrames（零运行期 CPU 渲染，开局第 1 帧满帧丝滑！）
        SpriteFrames brazierFrames = ResourceLoader.Exists("res://Assets/Sprites/Environment/Cemetery/brazier_flame.res")
            ? ResourceLoader.Load<SpriteFrames>("res://Assets/Sprites/Environment/Cemetery/brazier_flame.res")
            : null;

        var rng = new Random(seed);
        float centerDoorAvoidMin = _corridorLength * 0.5f - 54f;
        float centerDoorAvoidMax = _corridorLength * 0.5f + 54f;

        // 沿走廊错落摆放枯树、哥特石像、墓碑与暗夜灌木（全部锚定在墓道北缘外侧，不挡北门与走位！）
        for (float x = 56f; x < _corridorLength - 60f; x += 155f)
        {
            // 枯树（置于围栏后方，剪影大气磅礴）
            if (rng.NextDouble() < 0.62)
            {
                var tTex = rng.Next(2) == 0 ? tree1 : tree2;
                if (tTex != null)
                {
                    float tx = x + rng.Next(-28, 28);
                    var tree = new Sprite2D
                    {
                        Texture = tTex,
                        Position = new Vector2(tx, (wallBaseY - 5f) - tTex.GetHeight() * 0.48f),
                        FlipH = rng.Next(2) == 0,
                        Modulate = new Color(0.86f, 0.84f, 0.95f),
                        TextureFilter = TextureFilterEnum.Nearest,
                        ZIndex = -22
                    };
                    AddChild(tree);
                }
            }

            // 哥特石像或墓碑群（紧贴围栏北缘，避开庭院北门正中）
            float propX = x + 48f;
            bool nearNorthDoor = _courtyardMode && propX > centerDoorAvoidMin && propX < centerDoorAvoidMax;
            if (!nearNorthDoor && statue != null && rng.NextDouble() < 0.36)
            {
                var st = new Sprite2D
                {
                    Texture = statue,
                    Position = new Vector2(propX, (wallBaseY - 1f) - statue.GetHeight() * 0.5f),
                    FlipH = rng.Next(2) == 0,
                    TextureFilter = TextureFilterEnum.Nearest,
                    ZIndex = -17
                };
                AddChild(st);
            }
            else if (!nearNorthDoor)
            {
                var stTex = stones[rng.Next(stones.Length)];
                if (stTex != null)
                {
                    var stone = new Sprite2D
                    {
                        Texture = stTex,
                        Position = new Vector2(x + rng.Next(12, 56), wallBaseY - stTex.GetHeight() * 0.5f),
                        TextureFilter = TextureFilterEnum.Nearest,
                        ZIndex = -17
                    };
                    AddChild(stone);
                }
            }

            // 暗夜灌木
            var bTex = rng.Next(2) == 0 ? bushL : bushS;
            float bushX = x + rng.Next(65, 118);
            bool bushNearNorth = _courtyardMode && bushX > centerDoorAvoidMin && bushX < centerDoorAvoidMax;
            if (!bushNearNorth && bTex != null && rng.NextDouble() < 0.72)
            {
                var bush = new Sprite2D
                {
                    Texture = bTex,
                    Position = new Vector2(bushX, (wallBaseY + 2f) - bTex.GetHeight() * 0.46f),
                    Modulate = new Color(0.82f, 0.82f, 0.92f),
                    TextureFilter = TextureFilterEnum.Nearest,
                    ZIndex = -15
                };
                AddChild(bush);
            }
        }

        // 竖起哥特铁火盆 + pixelfx 真火盆火焰 + PointLight2D 摇曳暖橙光（庭院模式自动左右对称摆放在门两侧！）
        List<float> brazierXs = new();
        if (_courtyardMode)
        {
            brazierXs.Add(126f);
            brazierXs.Add(_corridorLength * 0.5f - 66f);
            brazierXs.Add(_corridorLength * 0.5f + 66f);
            brazierXs.Add(_corridorLength - 126f);
        }
        else
        {
            for (float x = 140f; x < _corridorLength - 80f; x += 260f)
                brazierXs.Add(x);
        }

        int idx = 0;
        // brazier_flame.res 自带三脚铜铁火盆本体，brazier_stand.png 为其脚下的玄武石台基座
        float brazierStandY = _courtyardMode ? 123f : 153f;
        float brazierFlameY = _courtyardMode ? 119f : 149f;
        foreach (float x in brazierXs)
        {
            idx++;
            if (brazierTex != null)
            {
                var stand = new Sprite2D
                {
                    Texture = brazierTex,
                    Position = new Vector2(x, brazierStandY),
                    TextureFilter = TextureFilterEnum.Nearest,
                    ZIndex = -14
                };
                AddChild(stand);
            }

            // 挂载离线预烘焙的真像素火盆火焰（共享同一份 SpriteFrames，错开初始帧更自然）
            if (brazierFrames != null)
            {
                var flame = new AnimatedSprite2D
                {
                    SpriteFrames = brazierFrames,
                    Centered = false,
                    Offset = new Vector2(-56f, -136f),
                    Position = new Vector2(x, brazierFlameY),
                    Scale = new Vector2(0.85f, 0.85f),
                    TextureFilter = TextureFilterEnum.Nearest,
                    ZIndex = -13
                };
                AddChild(flame);
                flame.Play("default");
                int frameCount = brazierFrames.GetFrameCount("default");
                if (frameCount > 0)
                    flame.Frame = (idx * 17) % frameCount;
            }

            // Godot 4 实时 2D 暖橙火光（锚定火盆焰心，Height=34 配合地板 NormalMap 立体照亮石砖棱角与裂纹！）
            var light = new PointLight2D
            {
                Texture = _lightGlowTex,
                Position = new Vector2(x, brazierFlameY - 22f),
                Color = new Color("#ff8a36"),
                Energy = 1.18f,
                Height = 34f,
                TextureScale = 2.05f,
                BlendMode = Light2D.BlendModeEnum.Add
            };
            AddChild(light);
            _torchLights.Add((light, 1.18f, idx * 1.7f));
        }
    }

    private void BuildForegroundTrim()
    {
        // 画面最底部深暗墓道边缘（庭院模式下压低至 y=348，释放更多底部走位视野！）
        float edgeY = _courtyardMode ? 348f : 336f;
        var bottomEdge = new ColorRect
        {
            Position = new Vector2(-120, edgeY),
            Size = new Vector2(_corridorLength + 320f, 360f - edgeY + 14f),
            Color = new Color("#060614"),
            ZIndex = 45
        };
        AddChild(bottomEdge);

        // 前景偶发暗影灌木剪影（庭院模式避开南门石阶中央区域）
        var bushS = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Environment/Cemetery/props/bush-small.png");
        if (bushS != null)
        {
            float midX = _corridorLength * 0.5f;
            for (float x = 84f; x < _corridorLength - 50f; x += 260f)
            {
                if (_courtyardMode && MathF.Abs(x - midX) < 76f)
                    continue;
                var fgBush = new Sprite2D
                {
                    Texture = bushS,
                    Position = new Vector2(x, _courtyardMode ? 352f : 342f),
                    Scale = new Vector2(1.35f, 1.2f),
                    Modulate = new Color(0.18f, 0.14f, 0.28f, 0.90f),
                    TextureFilter = TextureFilterEnum.Nearest,
                    ZIndex = 46
                };
                AddChild(fgBush);
            }
        }
    }

    private void BuildFloatingEmbers()
    {
        var rng = new Random(777);
        for (int i = 0; i < 24; i++)
        {
            int sz = rng.Next(2) == 0 ? 2 : 1;
            var mote = new ColorRect
            {
                Size = new Vector2(sz, sz),
                Position = new Vector2(rng.Next(0, 640), rng.Next(60, 340)),
                Color = rng.Next(2) == 0 ? new Color("#f77622", 0.78f) : new Color("#fee761", 0.85f),
                ZIndex = 50
            };
            AddChild(mote);
            _embers.Add((mote, -(float)(rng.NextDouble() * 14.0 + 6.0), -(float)(rng.NextDouble() * 18.0 + 10.0), (float)(rng.NextDouble() * Math.Tau)));
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;

        // 火盆光晕呼吸摇曳
        for (int i = 0; i < _torchLights.Count; i++)
        {
            var (light, baseE, phase) = _torchLights[i];
            float flicker = MathF.Sin(_time * 7.5f + phase) * 0.12f + MathF.Sin(_time * 17.3f + phase * 2.1f) * 0.06f;
            light.Energy = baseE + flicker;
            light.TextureScale = 1.92f + flicker * 0.35f;
        }

        // 余烬火星环绕当前镜头视口漂浮升腾
        float camLeft = _camera != null ? _camera.GlobalPosition.X - 330f : 0f;
        float camRight = camLeft + 660f;
        for (int i = 0; i < _embers.Count; i++)
        {
            var (mote, vx, vy, phase) = _embers[i];
            Vector2 p = mote.Position;
            p.X += (vx + MathF.Sin(_time * 2.4f + phase) * 8f) * dt;
            p.Y += vy * dt;
            if (p.Y < 30f) p.Y = 340f;
            if (p.X < camLeft) p.X = camRight - 4f;
            if (p.X > camRight) p.X = camLeft + 4f;
            mote.Position = p;
        }
    }

    private static Texture2D CreateRadialLightTexture(int size)
    {
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = MathF.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float v = MathF.Max(0f, 1f - dist);
                v = v * v;
                img.SetPixel(x, y, new Color(1f, 1f, 1f, v));
            }
        }
        return ImageTexture.CreateFromImage(img);
    }
}
