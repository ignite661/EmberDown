"""
基于 GothicVania Cemetery 的暗紫月夜哥特色板，生成与之 100% 无缝衔接的 2.5D 墓道补充素材：
1. road_25d_tile.png (256x188): 透视近大远小的风化墓道石板路 + 路缘石 + 暗苔与碎石
2. iron_fence_tile.png (128x46): 哥特熟铁尖刺围栏 + 矮石墙（透出后方血月与墓园）
3. brazier_stand.png (28x36): 哥特黑铁石墩火盆底座（承接 pixelfx 动态火焰）
4. lock_gate.png (24x196): 战区锁屏降落的重型余烬铁艺尖刺栅栏门
"""

import math
import random
from pathlib import Path
from PIL import Image, ImageDraw

OUT_DIR = Path(r"d:\Godot\GodotProject\EmberDown\Assets\Sprites\Environment\Cemetery")
OUT_DIR.mkdir(parents=True, exist_ok=True)

# 精确取自 GothicVania Cemetery & EmberDown 的冷暗哥特紫蓝石色调
C_VOID = (12, 9, 24, 255)
C_OUTLINE = (18, 12, 32, 255)
C_GROUT = (17, 13, 29, 255)
C_STONE_DARK = (30, 24, 46, 255)
C_STONE_MID = (42, 34, 62, 255)
C_STONE_LIGHT = (58, 48, 82, 255)
C_STONE_MOON = (82, 64, 108, 255)   # 血月紫微反光边缘
C_MOSS_DARK = (24, 42, 46, 255)
C_MOSS_MID = (36, 68, 62, 255)
C_IRON_DARK = (20, 18, 30, 255)
C_IRON_MID = (44, 42, 62, 255)
C_IRON_HIGH = (78, 74, 104, 255)
C_EMBER = (232, 92, 34, 255)
C_GOLD = (252, 198, 72, 255)


def make_road_25d():
    w, h = 256, 188
    img = Image.new("RGBA", (w, h), C_GROUT)
    d = ImageDraw.Draw(img)
    rng = random.Random(2026)

    # 1. 顶部路缘石墩 (y = 0..16)
    curb_w = 32
    for x in range(0, w, curb_w):
        d.rectangle((x + 1, 1, x + curb_w - 2, 14), fill=C_STONE_MID)
        d.line([(x + 1, 1), (x + curb_w - 2, 1)], fill=C_STONE_MOON)
        d.line([(x + 1, 2), (x + curb_w - 2, 2)], fill=C_STONE_LIGHT)
        d.line([(x + 1, 13), (x + curb_w - 2, 13)], fill=C_STONE_DARK)
        # 少量石块裂纹
        if rng.random() < 0.5:
            cx = x + rng.randint(6, curb_w - 7)
            d.line([(cx, 2), (cx + 2, 7), (cx + 1, 11)], fill=C_GROUT)
    # 路缘下方环境遮蔽阴影带 (y = 15..20)
    for y in range(15, 21):
        alpha_blend = (y - 15) / 6.0
        col = tuple(int(C_VOID[i] * (1 - alpha_blend) + C_GROUT[i] * alpha_blend) for i in range(3)) + (255,)
        d.line([(0, y), (w, y)], fill=col)

    # 2. 透视错缝大石板行（由远及近，行高逐渐增厚：14 -> 17 -> 20 -> 24 -> 28 -> 32 -> 34）
    row_heights = [14, 16, 19, 22, 26, 30, 32]
    y = 18
    for r_idx, rh in enumerate(row_heights):
        tile_w = 32 if r_idx < 3 else 64
        offset = (tile_w // 2) if (r_idx % 2 == 1) else 0
        # 靠近前景略微深沉有质感，中间行略带微弱月光紫
        for gx in range(-tile_w, w + tile_w, tile_w):
            x0 = gx + offset
            x1 = x0 + tile_w - 1
            # 水平无缝包装绘制
            tone_pick = rng.random()
            base = C_STONE_DARK if tone_pick < 0.35 else (C_STONE_MID if tone_pick < 0.85 else C_STONE_LIGHT)
            top_hi = C_STONE_LIGHT if base != C_STONE_LIGHT else C_STONE_MOON

            for sx in range(x0 + 1, x1):
                wx = sx % w
                for sy in range(y + 1, min(h - 10, y + rh - 1)):
                    c = base
                    if sy == y + 1:
                        c = top_hi
                    elif sy == y + rh - 2:
                        c = C_STONE_DARK
                    elif rng.random() < 0.035:
                        c = C_STONE_DARK
                    elif rng.random() < 0.015:
                        c = C_STONE_LIGHT
                    img.putpixel((wx, sy), c)

            # 随机裂纹（水平包装）
            if rng.random() < 0.45:
                cx = (x0 + rng.randint(5, tile_w - 6)) % w
                cy = y + rng.randint(2, max(3, rh - 5))
                for _ in range(rng.randint(3, 7)):
                    if cy < h - 11:
                        img.putpixel((cx % w, cy), C_GROUT)
                    cx += rng.choice([-1, 0, 1])
                    cy += rng.choice([0, 1])

            # 偶发砖缝暗夜冷苔（贴近上边缘更有墓道年久失修感）
            if r_idx <= 2 and rng.random() < 0.4:
                mx = (x0 + rng.randint(2, tile_w - 6)) % w
                for k in range(rng.randint(3, 6)):
                    img.putpixel(((mx + k) % w, y + 1), C_MOSS_MID if k % 2 == 0 else C_MOSS_DARK)
                    if y + 2 < h - 10:
                        img.putpixel(((mx + k) % w, y + 2), C_MOSS_DARK)

        y += rh

    # 3. 道路中心极淡的古老石道磨损微光（不抢眼，增加横版方向引导）
    for sy in range(84, 114):
        dist = abs(sy - 99) / 15.0
        if dist < 1.0:
            for sx in range(w):
                r, g, b, a = img.getpixel((sx, sy))
                boost = int((1.0 - dist) * 7)
                img.putpixel((sx, sy), (min(255, r + boost), min(255, g + boost), min(255, b + boost + 3), a))

    # 4. 底部路缘阴影收边 (y = 176..188)
    for sy in range(176, h):
        col = C_STONE_DARK if sy < 180 else C_VOID
        d.line([(0, sy), (w, sy)], fill=col)
    d.line([(0, 176), (w, 176)], fill=C_STONE_LIGHT)

    img.save(OUT_DIR / "road_25d_tile.png")


def make_iron_fence():
    w, h = 128, 46
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # 底部矮石墙基座 (y = 33..45)
    for x in range(0, w, 16):
        d.rectangle((x, 34, x + 15, 45), fill=C_STONE_DARK, outline=C_OUTLINE)
        d.line([(x + 1, 35), (x + 14, 35)], fill=C_STONE_LIGHT)

    # 横向铁横梁
    d.rectangle((0, 15, w - 1, 17), fill=C_IRON_DARK)
    d.line([(0, 15), (w - 1, 15)], fill=C_IRON_MID)
    d.rectangle((0, 29, w - 1, 31), fill=C_IRON_DARK)
    d.line([(0, 29), (w - 1, 29)], fill=C_IRON_MID)

    # 竖向哥特尖矛铁栏杆（每 12px 一根，带菱形矛头）
    for x in range(6, w, 12):
        # 跳过两侧石柱位置
        if x < 10 or x > w - 10:
            continue
        d.rectangle((x, 9, x + 2, 33), fill=C_IRON_DARK)
        d.line([(x + 1, 10), (x + 1, 33)], fill=C_IRON_MID)
        # 矛尖
        d.polygon([(x + 1, 2), (x + 3, 7), (x + 1, 10), (x - 1, 7)], fill=C_IRON_MID, outline=C_OUTLINE)
        d.point((x + 1, 4), fill=C_IRON_HIGH)

    # 每 128px 一根厚重风化石柱（放在左端 x = 0..11）
    d.rectangle((0, 6, 11, 45), fill=C_STONE_MID, outline=C_OUTLINE)
    d.rectangle((2, 8, 9, 44), fill=C_STONE_DARK)
    d.line([(2, 8), (2, 44)], fill=C_STONE_LIGHT)
    # 石柱顶帽
    d.rectangle((0, 3, 12, 7), fill=C_STONE_LIGHT, outline=C_OUTLINE)
    d.line([(1, 4), (11, 4)], fill=C_STONE_MOON)

    img.save(OUT_DIR / "iron_fence_tile.png")


def make_brazier():
    w, h = 28, 36
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # 底座石墩
    d.rectangle((6, 29, 21, 35), fill=C_STONE_MID, outline=C_OUTLINE)
    d.line([(7, 30), (20, 30)], fill=C_STONE_LIGHT)
    # 铁柱
    d.rectangle((11, 17, 16, 29), fill=C_IRON_DARK, outline=C_OUTLINE)
    d.line([(12, 18), (12, 28)], fill=C_IRON_MID)
    # 哥特火盆碗
    d.polygon([(5, 10), (22, 10), (19, 18), (8, 18)], fill=C_IRON_DARK, outline=C_OUTLINE)
    d.line([(6, 11), (21, 11)], fill=C_IRON_HIGH)
    d.line([(8, 14), (19, 14)], fill=C_IRON_MID)
    # 盆内灼热余烬炭火
    d.rectangle((8, 9, 19, 11), fill=C_EMBER)
    d.rectangle((10, 8, 17, 10), fill=C_GOLD)

    img.save(OUT_DIR / "brazier_stand.png")


def make_lock_gate():
    w, h = 24, 196
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # 左右重型铁门框
    d.rectangle((2, 0, 6, h - 1), fill=C_IRON_DARK, outline=C_OUTLINE)
    d.line([(3, 0), (3, h - 1)], fill=C_IRON_MID)
    d.rectangle((17, 0, 21, h - 1), fill=C_IRON_DARK, outline=C_OUTLINE)
    d.line([(18, 0), (18, h - 1)], fill=C_IRON_MID)

    # 中间双铁柱
    d.rectangle((9, 0, 14, h - 1), fill=C_IRON_DARK, outline=C_OUTLINE)
    d.line([(11, 0), (11, h - 1)], fill=C_IRON_HIGH)

    # 横向加固铁栓与余烬封印符文光点
    for y in range(18, h - 14, 32):
        d.rectangle((1, y, 22, y + 5), fill=C_IRON_MID, outline=C_OUTLINE)
        d.line([(2, y + 1), (21, y + 1)], fill=C_IRON_HIGH)
        # 发光余烬符文核心
        d.rectangle((10, y + 1, 13, y + 4), fill=C_EMBER)
        d.rectangle((11, y + 2, 12, y + 3), fill=C_GOLD)

    img.save(OUT_DIR / "lock_gate.png")


if __name__ == "__main__":
    make_road_25d()
    make_iron_fence()
    make_brazier()
    make_lock_gate()
    print("Generated 2.5D Cemetery road, iron fence, brazier, and lock gate!")
