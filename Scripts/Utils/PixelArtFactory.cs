using System;
using System.Collections.Generic;
using Godot;

namespace EmberDown.Utils;

/// <summary>
/// 运行时像素美术工坊：零外部素材依赖生成高辨识度像素纹理，后续可无缝替换为 Assets/Sprites 里的 PNG。
/// </summary>
public static class PixelArtFactory
{
    private static readonly Dictionary<string, Texture2D> Cache = new();
    private static readonly Dictionary<string, Texture2D[]> SheetCache = new();

    public static Texture2D LoadExternalTexture(string resPath)
    {
        string cacheKey = $"ext::{resPath}";
        if (Cache.TryGetValue(cacheKey, out var cached))
            return cached;

        Texture2D tex = null;
        if (ResourceLoader.Exists(resPath))
        {
            tex = ResourceLoader.Load<Texture2D>(resPath);
        }
        if (tex == null && FileAccess.FileExists(resPath))
        {
            byte[] bytes = FileAccess.GetFileAsBytes(resPath);
            if (bytes != null && bytes.Length > 0)
            {
                var img = new Image();
                if (img.LoadPngFromBuffer(bytes) == Error.Ok)
                    tex = ImageTexture.CreateFromImage(img);
            }
        }

        if (tex != null)
            Cache[cacheKey] = tex;
        return tex;
    }

    public static Texture2D[] LoadExternalSpriteSheet(string resPath, int frameCount)
    {
        string key = $"sheet::{resPath}::{frameCount}";
        if (SheetCache.TryGetValue(key, out var cached))
            return cached;

        var sheet = LoadExternalTexture(resPath);
        if (sheet == null || frameCount <= 0)
            return null;

        int fw = sheet.GetWidth() / frameCount;
        int fh = sheet.GetHeight();
        var frames = new Texture2D[frameCount];
        for (int i = 0; i < frameCount; i++)
        {
            frames[i] = new AtlasTexture
            {
                Atlas = sheet,
                Region = new Rect2(i * fw, 0, fw, fh)
            };
        }

        SheetCache[key] = frames;
        return frames;
    }

    public static Texture2D GetOrCreate(string key, Func<Image> generator)
    {
        if (Cache.TryGetValue(key, out var tex))
            return tex;

        var img = generator();
        tex = ImageTexture.CreateFromImage(img);
        Cache[key] = tex;
        return tex;
    }

    private static Image FromAscii(string[] rows, Dictionary<char, Color> palette)
    {
        int h = rows.Length;
        int w = rows[0].Length;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        img.Fill(Colors.Transparent);

        for (int y = 0; y < h; y++)
        {
            var row = rows[y];
            for (int x = 0; x < w && x < row.Length; x++)
            {
                if (palette.TryGetValue(row[x], out var col))
                    img.SetPixel(x, y, col);
            }
        }
        return img;
    }

    public static Texture2D GetShadowTexture(int w = 16, int h = 6)
    {
        return GetOrCreate($"shadow_{w}x{h}", () =>
        {
            var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;
            float rx = w * 0.48f;
            float ry = h * 0.48f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = (x - cx) / rx;
                    float dy = (y - cy) / ry;
                    float d = dx * dx + dy * dy;
                    if (d <= 1.0f)
                        img.SetPixel(x, y, new Color(0f, 0f, 0f, d < 0.55f ? 0.52f : 0.28f));
                }
            }
            return img;
        });
    }

    public static Texture2D GetPlayerFrame(int frame)
    {
        return GetOrCreate($"player_{frame}", () =>
        {
            var p = new Dictionary<char, Color>
            {
                ['o'] = new Color("#120e1a"), // 描边
                ['h'] = new Color("#3a4466"), // 头发/头盔暗
                ['H'] = new Color("#5a6988"), // 头盔亮
                ['s'] = new Color("#f2c29b"), // 皮肤
                ['g'] = new Color("#fee761"), // 护目镜/余烬金
                ['r'] = new Color("#e43b44"), // 红围巾
                ['R'] = new Color("#9e2835"), // 围巾暗
                ['c'] = new Color("#262b44"), // 风衣主体
                ['C'] = new Color("#3f486b"), // 风衣高光
                ['b'] = new Color("#181425"), // 裤子/靴子
                ['l'] = new Color("#8b9bb4"), // 金属扣
            };

            string[] rows = frame == 0
                ? new[]
                {
                    "....oooooo......",
                    "...oHHHHHHo.....",
                    "..oHhhhhhhHo....",
                    "..ohsssssggo....",
                    "..ohsssssggo....",
                    "...oRRRRrro.....",
                    "..orrrrRRRro....",
                    "..oCCcCCccCo....",
                    "..oCCclCccCo....",
                    "..oCCcCCccCo....",
                    "..oCccCCccCo....",
                    "...occccccCo....",
                    "...occcccco.....",
                    "...obboobbo.....",
                    "...obboobbo.....",
                    "...obboobbo.....",
                    "...ooorooor.....",
                    "...oooo.oooo....",
                }
                : new[]
                {
                    "....oooooo......",
                    "...oHHHHHHo.....",
                    "..oHhhhhhhHo....",
                    "..ohsssssggo....",
                    "..ohsssssggo....",
                    "...oRRRRrro.....",
                    ".orrrrrRRRro....",
                    "..oCCcCCccCo....",
                    "..oCCclCccCo....",
                    "..oCCcCCccCo....",
                    "..oCccCCccCo....",
                    "...occccccCo....",
                    "...occcccco.....",
                    "..obbo..obbo....",
                    "..obbo..obbo....",
                    ".obbo....obbo...",
                    ".oooo....oooo...",
                    "................",
                };

            return FromAscii(rows, p);
        });
    }

    public static Texture2D GetGunTexture(string gunId)
    {
        return GetOrCreate($"gun_{gunId}", () =>
        {
            var p = new Dictionary<char, Color>
            {
                ['o'] = new Color("#0f0c14"),
                ['m'] = new Color("#5a6988"),
                ['M'] = new Color("#c0cbdc"),
                ['d'] = new Color("#262b44"),
                ['w'] = new Color("#8a4836"),
                ['e'] = new Color("#feae34"),
            };

            if (gunId == "m4a1")
            {
                return FromAscii(new[]
                {
                    "......oooo..............",
                    ".....oMMMMo.............",
                    ".oooooooooooooooooooooo.",
                    "oMMmddddMMddddmmmmMMMMMo",
                    "odddddddMMddddmmmmddooo.",
                    "oddo..oowwo.oodo........",
                    ".oo....oo...odo.........",
                    "............oo..........",
                }, p);
            }

            // Default: Pistol
            return FromAscii(new[]
            {
                ".oooooooooo.",
                "oMMMMMMMMMMo",
                "odddmmmmddoo",
                ".oowwo......",
                ".oowo.......",
                "..oo........",
            }, p);
        });
    }

    public static Texture2D GetKnifeSlashTexture()
    {
        return GetOrCreate("knife_slash", () =>
        {
            var p = new Dictionary<char, Color>
            {
                ['w'] = new Color(1f, 1f, 1f, 0.95f),
                ['c'] = new Color("#63c74d"),
                ['b'] = new Color("#0095e9"),
                ['y'] = new Color("#fee761"),
                ['o'] = new Color("#f77622"),
            };
            return FromAscii(new[]
            {
                "....oooo........",
                "......ooyy......",
                "........oyww....",
                ".........oywww..",
                "..........ywwww.",
                "..........ywwww.",
                "..........ywwww.",
                ".........oywww..",
                "........oyww....",
                "......ooyy......",
                "....oooo........",
            }, p);
        });
    }

    public static Texture2D GetEnemyFrame(string enemyId, int frame)
    {
        return GetOrCreate($"enemy_{enemyId}_{frame}", () =>
        {
            if (enemyId == "skeleton_ranged")
            {
                var p = new Dictionary<char, Color>
                {
                    ['o'] = new Color("#120e1a"),
                    ['b'] = new Color("#e8edf2"),
                    ['B'] = new Color("#9badb7"),
                    ['e'] = new Color("#ff4d6d"),
                    ['c'] = new Color("#5e2c52"),
                    ['C'] = new Color("#8f3f6c"),
                    ['w'] = new Color("#c28569"),
                };
                string[] rows = frame == 0
                    ? new[]
                    {
                        "....oooooo......",
                        "...obbbbbbo.....",
                        "..obbbbbbBbo....",
                        "..obebbbbeBo....",
                        "..obbbbbbbBo....",
                        "...obBoBboo.....",
                        "..oCCCcCCCo.....",
                        ".oCCcCCcCCwo....",
                        ".oCCcCCcCCwwo...",
                        "..occcccCCwo....",
                        "..occcccccCo....",
                        "...occcccco.....",
                        "...oBbo.oBbo....",
                        "...oBbo.oBbo....",
                        "...oBbo.oBbo....",
                        "...oooo.oooo....",
                    }
                    : new[]
                    {
                        "....oooooo......",
                        "...obbbbbbo.....",
                        "..obbbbbbBbo....",
                        "..obebbbbeBo....",
                        "..obbbbbbbBo....",
                        "...obBoBboo.....",
                        "..oCCCcCCCo.....",
                        ".oCCcCCcCCwo....",
                        ".oCCcCCcCCwwo...",
                        "..occcccCCwo....",
                        "..occcccccCo....",
                        "...occcccco.....",
                        "..oBbo...oBbo...",
                        "..oBbo...oBbo...",
                        ".oooo.....oooo..",
                        "................",
                    };
                return FromAscii(rows, p);
            }

            if (enemyId == "brute_boss")
            {
                var p = new Dictionary<char, Color>
                {
                    ['o'] = new Color("#120e1a"),
                    ['a'] = new Color("#3a3f58"),
                    ['A'] = new Color("#657392"),
                    ['f'] = new Color("#f77622"),
                    ['F'] = new Color("#fee761"),
                    ['r'] = new Color("#e43b44"),
                    ['d'] = new Color("#211f30"),
                };
                string[] rows = frame == 0
                    ? new[]
                    {
                        "......oooooooooo......",
                        "....ooAAAAAAAAAAoo....",
                        "...oAAaaaaaaaaaaAAo...",
                        "..oAAaFFaaFFaaaaAAo...",
                        "..oAAarrFFrraaaaAAo...",
                        ".ooAAaaaaaaaaaaAAoo...",
                        "oFFAAaAAaAAaAAaAAFFo..",
                        "ofAAAaAAfFFfAAaAAAfo..",
                        "oAAAAaAAfFFfAAaAAAAo..",
                        "oAAaaaAAaaaaAAaaaAAo..",
                        "oAAaaaAAAAAAAAaaaAAo..",
                        ".ooaaaAAddddAAaaaoo...",
                        "..oaaaAAddddAAaaao....",
                        "..oaaaAAAAAAAAaaao....",
                        "...oaaAAaaaaAAaao.....",
                        "...oaaaa....aaaao.....",
                        "...oaaaa....aaaao.....",
                        "...odddd....ddddo.....",
                        "...odddd....ddddo.....",
                        "..oodddd....ddddoo....",
                        "..oooooo....oooooo....",
                    }
                    : new[]
                    {
                        "......oooooooooo......",
                        "....ooAAAAAAAAAAoo....",
                        "...oAAaaaaaaaaaaAAo...",
                        "..oAAaFFaaFFaaaaAAo...",
                        "..oAAarrFFrraaaaAAo...",
                        ".ooAAaaaaaaaaaaAAoo...",
                        "oFFAAaAAaAAaAAaAAFFo..",
                        "ofAAAaAAfFFfAAaAAAfo..",
                        "oAAAAaAAfFFfAAaAAAAo..",
                        "oAAaaaAAaaaaAAaaaAAo..",
                        "oAAaaaAAAAAAAAaaaAAo..",
                        ".ooaaaAAddddAAaaaoo...",
                        "..oaaaAAddddAAaaao....",
                        "..oaaaAAAAAAAAaaao....",
                        "...oaaAAaaaaAAaao.....",
                        "..oaaaa......aaaao....",
                        "..oaaaa......aaaao....",
                        ".odddd........ddddo...",
                        ".odddd........ddddo...",
                        ".ooooo........ooooo...",
                        "......................",
                    };
                return FromAscii(rows, p);
            }

            // Default: zombie_melee
            var zp = new Dictionary<char, Color>
            {
                ['o'] = new Color("#120e1a"),
                ['g'] = new Color("#6b8e58"),
                ['G'] = new Color("#91b578"),
                ['e'] = new Color("#fee761"),
                ['r'] = new Color("#b8333a"),
                ['c'] = new Color("#473d52"),
                ['C'] = new Color("#655773"),
                ['b'] = new Color("#282130"),
            };
            string[] zrows = frame == 0
                ? new[]
                {
                    "....oooooo......",
                    "...oGGGGggo.....",
                    "..oGGggggggo....",
                    "..oGgegggego....",
                    "..oGggggrggo....",
                    "...oggggggo.....",
                    "..oCCcCCcCCo....",
                    ".oCCrcCCccGGo...",
                    ".oCCccCCccGGo...",
                    "..oCCcCCccoo....",
                    "..occcccccCo....",
                    "...occcccco.....",
                    "...obbo.obbo....",
                    "...obbo.obbo....",
                    "...obbo.obbo....",
                    "...oooo.oooo....",
                }
                : new[]
                {
                    "....oooooo......",
                    "...oGGGGggo.....",
                    "..oGGggggggo....",
                    "..oGgegggego....",
                    "..oGggggrggo....",
                    "...oggggggo.....",
                    "..oCCcCCcCCo....",
                    ".oCCrcCCccGGo...",
                    ".oCCccCCccGGo...",
                    "..oCCcCCccoo....",
                    "..occcccccCo....",
                    "...occcccco.....",
                    "..obbo...obbo...",
                    "..obbo...obbo...",
                    ".oooo.....oooo..",
                    "................",
                };
            return FromAscii(zrows, zp);
        });
    }

    public static Texture2D GetBulletTexture(bool isPlayer, bool isM4)
    {
        return GetOrCreate($"bullet_{isPlayer}_{isM4}", () =>
        {
            if (!isPlayer)
            {
                var ep = new Dictionary<char, Color>
                {
                    ['o'] = new Color("#68183b"),
                    ['m'] = new Color("#e43b44"),
                    ['c'] = new Color("#fee761"),
                };
                return FromAscii(new[]
                {
                    "..oooo..",
                    ".ommmmo.",
                    "omccccmo",
                    "omccccmo",
                    ".ommmmo.",
                    "..oooo..",
                }, ep);
            }

            int w = isM4 ? 10 : 7;
            int h = 3;
            var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
            var tail = isM4 ? new Color("#f77622") : new Color("#feae34");
            var core = new Color("#fff7b2");
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (y == 1)
                        img.SetPixel(x, y, x >= w - 3 ? Colors.White : core);
                    else if (x >= 1 && x < w - 1)
                        img.SetPixel(x, y, tail);
                }
            }
            return img;
        });
    }

    public static Texture2D GetPickupTexture(string type)
    {
        return GetOrCreate($"pickup_{type}", () =>
        {
            if (type == "health")
            {
                var p = new Dictionary<char, Color>
                {
                    ['o'] = new Color("#120e1a"),
                    ['w'] = new Color("#f2f4f8"),
                    ['g'] = new Color("#c0cbdc"),
                    ['r'] = new Color("#e43b44"),
                };
                return FromAscii(new[]
                {
                    "..oooooooo..",
                    ".owwwwwwwwo.",
                    "owwwrrowwwwo",
                    "owwwrrwwwwwo",
                    "owrrrrrrwwwo",
                    "owrrrrrrwwwo",
                    "owwwrrwwwwwo",
                    "owwwrrgggggo",
                    ".oggggggggo.",
                    "..oooooooo..",
                }, p);
            }

            if (type == "ammo")
            {
                var p = new Dictionary<char, Color>
                {
                    ['o'] = new Color("#120e1a"),
                    ['g'] = new Color("#3e6958"),
                    ['G'] = new Color("#63c74d"),
                    ['y'] = new Color("#feae34"),
                    ['d'] = new Color("#263d36"),
                };
                return FromAscii(new[]
                {
                    ".oooooooooo.",
                    "oGGGGGGGGGGoo",
                    "oggggggggggo",
                    "ogyyyyyyyygo",
                    "oggggggggggo",
                    "oddddddddddo",
                    "oddddddddddo",
                    ".oooooooooo.",
                }, p);
            }

            // coin
            var cp = new Dictionary<char, Color>
            {
                ['o'] = new Color("#3a2010"),
                ['y'] = new Color("#feae34"),
                ['Y'] = new Color("#fee761"),
                ['d'] = new Color("#d97218"),
            };
            return FromAscii(new[]
            {
                "..oooo..",
                ".oYYYYo.",
                "oYYyyYdo",
                "oYyyYddo",
                "oYyyYddo",
                "oYyydddo",
                ".oddddo.",
                "..oooo..",
            }, cp);
        });
    }

    public static Texture2D GetDungeonWallTile()
    {
        return GetOrCreate("dungeon_wall_tile", () =>
        {
            int w = 64;
            int h = 110;
            var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
            var mortar = new Color("#14111d");
            var brickA = new Color("#272336");
            var brickB = new Color("#322d45");
            var highlight = new Color("#443d5c");
            var darkBase = new Color("#1b1726");

            img.Fill(mortar);
            var rng = new Random(42);
            int brickH = 14;
            int brickW = 32;

            for (int row = 0; row * brickH < h - 10; row++)
            {
                int y0 = row * brickH;
                int offset = (row % 2 == 0) ? 0 : brickW / 2;
                for (int x = -brickW; x < w + brickW; x += brickW)
                {
                    int bx = x + offset;
                    Color baseCol = rng.Next(2) == 0 ? brickA : brickB;
                    for (int py = y0 + 1; py < Math.Min(y0 + brickH - 1, h - 10); py++)
                    {
                        for (int px = Math.Max(0, bx + 1); px < Math.Min(w, bx + brickW - 1); px++)
                        {
                            Color c = py == y0 + 1 ? highlight : baseCol;
                            img.SetPixel(px, py, c);
                        }
                    }
                }
            }

            // Bottom wall trim / shadow skirting
            for (int y = h - 10; y < h; y++)
            {
                Color c = y == h - 10 ? highlight : darkBase;
                for (int x = 0; x < w; x++)
                    img.SetPixel(x, y, c);
            }

            // Wall torch bracket at center-top
            for (int y = 42; y < 56; y++)
            {
                for (int x = 30; x < 34; x++)
                    img.SetPixel(x, y, new Color("#5a4a42"));
            }
            // Torch flame
            Color[] flameCols = { new("#e43b44"), new("#f77622"), new("#fee761") };
            for (int y = 32; y < 43; y++)
            {
                for (int x = 28; x < 36; x++)
                {
                    int dist = Math.Abs(x - 32) + Math.Abs(y - 38);
                    if (dist <= 4)
                        img.SetPixel(x, y, flameCols[Math.Clamp(2 - dist / 2, 0, 2)]);
                }
            }

            return img;
        });
    }

    public static Texture2D GetDungeonFloorTile()
    {
        return GetOrCreate("dungeon_floor_tile", () =>
        {
            int w = 64;
            int h = 64;
            var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
            var grout = new Color("#1a1724");
            var stoneA = new Color("#2c293a");
            var stoneB = new Color("#332f42");
            var speckle = new Color("#3d384f");

            img.Fill(grout);
            var rng = new Random(1337);
            int tileSize = 32;
            for (int ty = 0; ty < 2; ty++)
            {
                for (int tx = 0; tx < 2; tx++)
                {
                    Color col = ((tx + ty) % 2 == 0) ? stoneA : stoneB;
                    for (int y = ty * tileSize + 1; y < (ty + 1) * tileSize - 1; y++)
                    {
                        for (int x = tx * tileSize + 1; x < (tx + 1) * tileSize - 1; x++)
                        {
                            img.SetPixel(x, y, rng.Next(24) == 0 ? speckle : col);
                        }
                    }
                }
            }
            return img;
        });
    }
}
