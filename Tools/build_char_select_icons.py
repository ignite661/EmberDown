"""
EmberDown 选人界面暗黑哥特像素图标工坊：
- icon_char_swordsman.png    (36x36): 剑士角色徽章（暗铁框 + 剪影剑士与斜切寒光长剑 + 绯红丝带）
- icon_char_locked.png       (36x36): 神秘未解锁角色徽章（暗铁框 + 哥特菱纹封印）
- icon_char_swordsman_w1.png (72x36): 剑士主武器「长剑」32-bit 像素图标
- icon_char_swordsman_w2.png (72x36): 剑士副武器「投刃」32-bit 像素图标
- icon_char_swordsman_w3.png (72x36): 剑士特殊武器「居合斩」32-bit 像素图标
"""

from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
OUT_UI = ROOT / "Assets" / "Sprites" / "UI"
PREVIEW = ROOT / "Tools" / "raw_cache" / "char_select_icons_preview_4x.png"

VOID = (12, 9, 18, 255)
BG_DARK = (22, 18, 32, 255)
BG_MID = (34, 28, 48, 255)

IRON_0 = (32, 34, 48, 255)
IRON_1 = (58, 62, 82, 255)
IRON_2 = (96, 106, 128, 255)
IRON_3 = (156, 170, 194, 255)
IRON_4 = (228, 238, 252, 255)

CRIMSON_0 = (96, 22, 38, 255)
CRIMSON_1 = (168, 38, 62, 255)
CRIMSON_2 = (232, 74, 102, 255)

GOLD_0 = (126, 86, 36, 255)
GOLD_1 = (206, 152, 68, 255)
GOLD_2 = (252, 212, 104, 255)


def add_outline(img: Image.Image, col=VOID) -> Image.Image:
    arr = np.array(img.convert("RGBA"))
    a = arr[:, :, 3] > 128
    dil = a.copy()
    dil[1:, :] |= a[:-1, :]
    dil[:-1, :] |= a[1:, :]
    dil[:, 1:] |= a[:, :-1]
    dil[:, :-1] |= a[:, 1:]
    out = arr.copy()
    out[dil & (~a)] = col
    return Image.fromarray(out, "RGBA")


def make_badge_base(border_hi, border_mid, border_dark) -> Image.Image:
    """36x36 统一暗黑铸铁铆钉头像框（严格匹配 icon_hero_avatar.png 质感）。"""
    img = Image.new("RGBA", (36, 36), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rectangle((1, 1, 34, 34), fill=BG_DARK, outline=VOID)
    # 外边框高光/暗面
    d.rectangle((2, 2, 33, 33), outline=border_mid)
    d.line([(2, 2), (33, 2)], fill=border_hi)
    d.line([(2, 2), (2, 33)], fill=border_hi)
    d.line([(2, 33), (33, 33)], fill=border_dark)
    d.line([(33, 2), (33, 33)], fill=border_dark)
    d.rectangle((3, 3, 32, 32), outline=VOID)
    # 顶部暗格纹底色
    for y in range(4, 14):
        for x in range(4, 32):
            if (x + y) % 2 == 0:
                d.point((x, y), fill=BG_MID)
    # 四角小铆钉
    for rx, ry in ((5, 5), (30, 5), (5, 30), (30, 30)):
        d.rectangle((rx - 1, ry - 1, rx + 1, ry + 1), fill=VOID)
        d.point((rx, ry), fill=border_hi)
    return img


def build_swordsman_avatar() -> Image.Image:
    img = make_badge_base(CRIMSON_2, CRIMSON_1, CRIMSON_0)
    d = ImageDraw.Draw(img)

    # 暗夜剪影女剑士半身像（冷灰银勾边 + 绯红飘带）
    # 后飘马尾剪影
    d.polygon([(7, 18), (13, 12), (17, 15), (12, 24), (7, 25)], fill=IRON_0, outline=VOID)
    d.line([(12, 13), (8, 20)], fill=IRON_1)
    # 头部与高领披肩
    d.ellipse((14, 9, 24, 19), fill=IRON_0, outline=VOID)
    d.arc((14, 9, 24, 19), start=220, end=350, fill=IRON_2)
    # 冷冽绯红目微光
    d.line([(20, 14), (22, 14)], fill=CRIMSON_2)
    # 颈部绯红围带
    d.polygon([(13, 20), (24, 19), (26, 23), (12, 24)], fill=CRIMSON_1, outline=VOID)
    d.line([(14, 20), (23, 20)], fill=CRIMSON_2)
    # 飘向左侧的红丝带尾
    d.polygon([(12, 22), (6, 26), (7, 29), (14, 24)], fill=CRIMSON_1)
    d.line([(12, 22), (6, 26)], fill=CRIMSON_2)
    # 暗铁轻甲双肩
    d.polygon([(10, 31), (13, 23), (24, 23), (28, 31)], fill=IRON_0, outline=VOID)
    d.line([(14, 24), (24, 24)], fill=IRON_2)

    # 贯穿画面的冷银斜切长剑寒光！
    d.line([(9, 30), (29, 7)], fill=IRON_2, width=3)
    d.line([(10, 29), (29, 7)], fill=IRON_4, width=1)
    # 剑格护手
    d.line([(11, 23), (17, 29)], fill=GOLD_1, width=2)
    d.point((29, 7), fill=IRON_4)
    return img


def build_locked_avatar() -> Image.Image:
    img = make_badge_base(IRON_2, IRON_1, IRON_0)
    d = ImageDraw.Draw(img)
    # 哥特菱形暗纹
    d.polygon([(18, 7), (28, 18), (18, 29), (8, 18)], fill=BG_MID, outline=IRON_1)
    d.polygon([(18, 10), (25, 18), (18, 26), (11, 18)], fill=BG_DARK, outline=IRON_0)
    # 清晰极简像素 '?'
    q_pts = [
        (16, 13), (17, 13), (18, 13), (19, 13),
        (15, 14), (20, 14),
        (20, 15), (20, 16),
        (19, 17), (18, 18), (18, 19),
        (18, 21), (18, 22),
    ]
    for x, y in q_pts:
        d.point((x, y), fill=IRON_3)
        d.point((x + 1, y + 1), fill=VOID)
    for x, y in q_pts:
        d.point((x, y), fill=IRON_3)
    return img


def build_longsword_icon() -> Image.Image:
    """72x36 纤细修长哥特长剑。"""
    img = Image.new("RGBA", (72, 36), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # 尾配重球 + 绯红缠柄
    d.rectangle((5, 16, 8, 20), fill=GOLD_1)
    d.point((6, 17), fill=GOLD_2)
    d.rectangle((9, 17, 20, 19), fill=CRIMSON_1)
    for gx in (11, 14, 17):
        d.line([(gx, 17), (gx, 19)], fill=CRIMSON_0)
    # 哥特尖角护手
    d.polygon([(20, 10), (23, 12), (23, 24), (20, 26), (21, 18)], fill=IRON_2)
    d.line([(21, 11), (21, 25)], fill=IRON_4)
    # 修长微弧银刃
    d.polygon([(23, 15), (60, 15), (67, 18), (60, 21), (23, 21)], fill=IRON_2)
    d.polygon([(23, 15), (60, 15), (66, 18), (23, 18)], fill=IRON_3)
    d.line([(24, 18), (58, 18)], fill=IRON_1)  # 中脊血槽
    d.line([(23, 20), (60, 20), (66, 18)], fill=IRON_4)  # 寒光刃口
    return add_outline(img)


def build_throwing_blades_icon() -> Image.Image:
    """72x36 双枚寒光投刃/飞刀。"""
    img = Image.new("RGBA", (72, 36), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    for ox, oy in ((10, 11), (22, 21)):
        # 尾环
        d.ellipse((ox, oy - 2, ox + 5, oy + 3), outline=IRON_3)
        # 红绳柄
        d.rectangle((ox + 5, oy, ox + 13, oy + 2), fill=CRIMSON_1)
        # 菱形投刃
        d.polygon([(ox + 14, oy - 3), (ox + 36, oy + 1), (ox + 14, oy + 5)], fill=IRON_2)
        d.polygon([(ox + 14, oy - 3), (ox + 35, oy + 1), (ox + 14, oy + 1)], fill=IRON_4)
    return add_outline(img)


def build_iai_icon() -> Image.Image:
    """72x36 绯红刀鞘 + 居合出鞘寒光弧。"""
    img = Image.new("RGBA", (72, 36), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # 暗黑绯红刀鞘
    d.polygon([(8, 22), (44, 16), (45, 20), (9, 26)], fill=CRIMSON_0)
    d.line([(9, 22), (44, 16)], fill=CRIMSON_2)
    # 刀柄 + 出鞘寒光
    d.polygon([(45, 16), (57, 14), (58, 17), (46, 19)], fill=IRON_1)
    # 斩击月牙弧光
    d.arc((28, 5, 66, 31), start=300, end=55, fill=CRIMSON_2, width=3)
    d.arc((31, 7, 65, 29), start=305, end=50, fill=IRON_4, width=2)
    return add_outline(img)


def main():
    a_sw = build_swordsman_avatar()
    a_lk = build_locked_avatar()
    w1 = build_longsword_icon()
    w2 = build_throwing_blades_icon()
    w3 = build_iai_icon()

    a_sw.save(OUT_UI / "icon_char_swordsman.png")
    a_lk.save(OUT_UI / "icon_char_locked.png")
    w1.save(OUT_UI / "icon_char_swordsman_w1.png")
    w2.save(OUT_UI / "icon_char_swordsman_w2.png")
    w3.save(OUT_UI / "icon_char_swordsman_w3.png")

    prev = Image.new("RGBA", (240, 100), (22, 18, 30, 255))
    ash = Image.open(OUT_UI / "icon_hero_avatar.png").convert("RGBA").resize((36, 36), Image.NEAREST)
    prev.paste(ash, (10, 10), ash)
    prev.paste(a_sw, (54, 10), a_sw)
    prev.paste(a_lk, (98, 10), a_lk)
    prev.paste(w1, (6, 56), w1)
    prev.paste(w2, (84, 56), w2)
    prev.paste(w3, (162, 56), w3)
    prev.resize((prev.width * 3, prev.height * 3), Image.NEAREST).save(PREVIEW)
    print("OK! Saved char select icons and preview:", PREVIEW)


if __name__ == "__main__":
    main()
