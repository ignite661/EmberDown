"""
EmberDown 32-bit 暗黑哥特铸铁像素 UI 资产工坊：
生成与血月墓道 & 暗黑余烬猎人 100% 同色域的高级 UI 贴图（全部支持 Godot StyleBoxTexture 9-Slice 无损拉伸）：
- panel_gothic_9slice.png / panel_ember_9slice.png / panel_dark_card_9slice.png (48x48, margin=12)
- btn_normal / btn_hover / btn_pressed / btn_disabled (32x32, margin=8)
- hp_frame_9slice.png (32x16, margin=5)
- icon_hero_avatar.png (32x32，直接从高清定妆原画精准裁出兜帽+发光护目镜特写！)
- icon_pistol.png / icon_m4a1.png / icon_knife.png / icon_armor.png / icon_coin.png / icon_stage_skull.png
"""

from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
RAW_IDLE = ROOT / "Tools" / "raw_cache" / "raw_hero_idle_qwen.png"
OUT = ROOT / "Assets" / "Sprites" / "UI"
OUT.mkdir(parents=True, exist_ok=True)

# 暗黑哥特铸铁 + 血月余烬 统一色板
C_VOID = (10, 8, 16, 255)
C_BG_PANEL = (19, 15, 30, 232)
C_BG_CARD = (26, 21, 40, 236)
C_BG_CARD_EMBER = (42, 22, 30, 240)
C_IRON_DARK = (24, 20, 36, 255)
C_IRON_MID = (52, 46, 72, 255)
C_IRON_HIGH = (94, 86, 122, 255)
C_IRON_SHINE = (138, 128, 168, 255)
C_BRONZE_DARK = (92, 54, 34, 255)
C_BRONZE_MID = (158, 96, 48, 255)
C_EMBER = (232, 92, 34, 255)
C_GOLD = (252, 206, 78, 255)
C_CRIMSON = (176, 36, 48, 255)


def draw_beveled_9slice(size: int, bg, border_outer, border_mid, border_hi, corner_gem, rivet=True, dither=True):
    w = h = size
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # 3px 阶梯像素切角外轮廓（更浓郁的复古像素铁框感）
    poly_outer = [(3, 0), (w - 4, 0), (w - 1, 3), (w - 1, h - 4), (w - 4, h - 1), (3, h - 1), (0, h - 4), (0, 3)]
    d.polygon(poly_outer, fill=border_outer)

    # 主金属框体（加厚 2px 实体像素边）
    d.rectangle((1, 3, w - 2, h - 4), fill=border_mid)
    d.rectangle((3, 1, w - 4, h - 2), fill=border_mid)
    d.rectangle((2, 2, w - 3, h - 3), fill=border_mid)

    # 锐利像素双阶高光（左上）+ 深影（右下）
    d.line([(3, 1), (w - 4, 1)], fill=border_hi)
    d.line([(1, 3), (1, h - 4)], fill=border_hi)
    d.point((2, 2), fill=border_hi)
    d.line([(3, h - 2), (w - 4, h - 2)], fill=C_VOID)
    d.line([(w - 2, 3), (w - 2, h - 4)], fill=C_VOID)
    d.line([(4, h - 3), (w - 5, h - 3)], fill=C_IRON_DARK)
    d.line([(w - 3, 4), (w - 3, h - 5)], fill=C_IRON_DARK)

    # 内嵌细暗线 + 面板底色
    d.rectangle((3, 3, w - 4, h - 4), fill=C_VOID)
    d.rectangle((4, 4, w - 5, h - 5), fill=bg)

    # 经典像素游戏棋盘格抖动阴影渐变（顶部微亮 + 底部暗纹 Dithering！）
    if dither:
        light_dot = (min(255, bg[0] + 15), min(255, bg[1] + 12), min(255, bg[2] + 22), bg[3])
        dark_dot = (max(0, bg[0] - 8), max(0, bg[1] - 7), max(0, bg[2] - 11), bg[3])
        for x in range(5, w - 5):
            if x % 2 == 0:
                img.putpixel((x, 5), light_dot)
                img.putpixel((x, h - 6), dark_dot)
            else:
                img.putpixel((x, 6), light_dot)
                img.putpixel((x, h - 7), dark_dot)
            img.putpixel((x, h - 5), dark_dot)

    # 四角像素级哥特护角与高光铆钉
    if rivet:
        corners = [(3, 3), (w - 7, 3), (3, h - 7), (w - 7, h - 7)]
        for cx, cy in corners:
            d.rectangle((cx, cy, cx + 3, cy + 3), fill=border_outer)
            d.rectangle((cx + 1, cy + 1, cx + 2, cy + 2), fill=border_mid)
            d.point((cx + 1, cy + 1), fill=corner_gem)
        # 边中装饰像素小凸点（让边框绝不单调）
        if size >= 40:
            mid = w // 2
            d.rectangle((mid - 2, 1, mid + 1, 2), fill=border_hi)
            d.point((mid - 1, 1), fill=corner_gem)
            d.rectangle((mid - 2, h - 3, mid + 1, h - 2), fill=border_mid)

    return img


def make_panels():
    # 主面板（暗黑铸铁 + 古铜铆钉）
    draw_beveled_9slice(48, C_BG_PANEL, C_VOID, C_IRON_MID, C_IRON_HIGH, C_BRONZE_MID, rivet=True).save(
        OUT / "panel_gothic_9slice.png"
    )
    # 内部卡片面板（精简优雅）
    draw_beveled_9slice(32, C_BG_CARD, C_VOID, C_IRON_DARK, C_IRON_MID, C_IRON_HIGH, rivet=True).save(
        OUT / "panel_card_9slice.png"
    )
    # 余烬高光卡片/弹窗（暗红金边，专用于 M4A1 解锁卡与胜利结算弹窗）
    draw_beveled_9slice(48, C_BG_CARD_EMBER, C_VOID, C_BRONZE_DARK, C_EMBER, C_GOLD, rivet=True).save(
        OUT / "panel_ember_9slice.png"
    )


def make_buttons():
    # Normal：深锻铁底 + 冷钢高光
    draw_beveled_9slice(32, (34, 29, 52, 255), C_VOID, C_IRON_MID, C_IRON_HIGH, C_BRONZE_MID, rivet=True).save(
        OUT / "btn_normal_9slice.png"
    )
    # Hover：灼热余烬橙金边框 + 暖红暗底，悬停反馈极爽！
    draw_beveled_9slice(32, (58, 32, 36, 255), C_VOID, C_EMBER, C_GOLD, C_GOLD, rivet=True).save(
        OUT / "btn_hover_9slice.png"
    )
    # Pressed：深沉下压感
    draw_beveled_9slice(32, (24, 15, 22, 255), C_VOID, C_BRONZE_DARK, C_EMBER, C_EMBER, rivet=False).save(
        OUT / "btn_pressed_9slice.png"
    )
    # Disabled：冷暗灰黑封印态
    draw_beveled_9slice(32, (20, 18, 28, 210), C_VOID, (32, 29, 44, 220), (44, 40, 58, 220), (44, 40, 58, 220), rivet=False).save(
        OUT / "btn_disabled_9slice.png"
    )


def make_hp_frame():
    w, h = 32, 16
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rectangle((0, 0, w - 1, h - 1), fill=C_VOID)
    d.rectangle((1, 1, w - 2, h - 2), fill=C_IRON_MID)
    d.line([(1, 1), (w - 2, 1)], fill=C_IRON_SHINE)
    d.line([(1, h - 2), (w - 2, h - 2)], fill=C_IRON_DARK)
    # 镂空内部放血条填充
    d.rectangle((3, 3, w - 4, h - 4), fill=(12, 9, 18, 220))
    # 四个小铆钉
    for x, y in [(2, 2), (w - 3, 2), (2, h - 3), (w - 3, h - 3)]:
        d.point((x, y), fill=C_GOLD)
    img.save(OUT / "hp_frame_9slice.png")


def make_hero_avatar():
    """从主美高清定妆原画精准截取兜帽+发光护目镜特写，装进 36x36 铸铁头像框！"""
    frame = draw_beveled_9slice(36, (24, 18, 38, 255), C_VOID, C_BRONZE_DARK, C_EMBER, C_GOLD, rivet=True)
    if RAW_IDLE.exists():
        raw = Image.open(RAW_IDLE).convert("RGBA")
        # 兜帽头+红围巾领部精确区域
        crop = raw.crop((375, 92, 595, 312))
        thumb = crop.resize((28, 28), Image.Resampling.LANCZOS)
        arr = np.array(thumb)
        arr[arr[:, :, 3] < 110] = [0, 0, 0, 0]
        arr[arr[:, :, 3] >= 110, 3] = 255
        thumb = Image.fromarray(arr, "RGBA")
        frame.alpha_composite(thumb, (4, 4))
    frame.save(OUT / "icon_hero_avatar.png")


def draw_outlined_icon(w, h, painter):
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    painter(ImageDraw.Draw(img))
    arr = np.array(img)
    alpha = arr[:, :, 3] > 128
    dil = alpha.copy()
    dil[1:, :] |= alpha[:-1, :]
    dil[:-1, :] |= alpha[1:, :]
    dil[:, 1:] |= alpha[:, :-1]
    dil[:, :-1] |= alpha[:, 1:]
    out = arr.copy()
    out[dil & (~alpha)] = C_VOID
    return Image.fromarray(out, "RGBA")


def make_icons():
    # 1. 消音 M9 手枪图标 (32x20)
    def paint_pistol(d):
        # 消音器 + 套筒
        d.rectangle((4, 5, 20, 9), fill=C_IRON_HIGH)
        d.line([(4, 5), (20, 5)], fill=C_IRON_SHINE)
        d.rectangle((21, 6, 29, 8), fill=C_IRON_MID)
        d.line([(21, 6), (29, 6)], fill=C_IRON_HIGH)
        # 枪身下框 + 余烬金色导轨点缀
        d.rectangle((5, 9, 19, 11), fill=C_IRON_DARK)
        d.line([(12, 9), (17, 9)], fill=C_GOLD)
        # 扳机护圈 + 握把
        d.rectangle((11, 11, 14, 13), fill=C_IRON_MID)
        d.polygon([(5, 11), (10, 11), (8, 17), (3, 17)], fill=C_BRONZE_DARK)
        d.line([(5, 12), (4, 16)], fill=C_BRONZE_MID)
    draw_outlined_icon(32, 20, paint_pistol).save(OUT / "icon_pistol.png")

    # 2. M4A1 突击步枪图标 (38x20)
    def paint_m4a1(d):
        # 枪托
        d.polygon([(2, 7), (10, 8), (10, 12), (2, 14)], fill=C_IRON_DARK)
        d.line([(3, 8), (9, 8)], fill=C_IRON_MID)
        # 机匣 + 提把/红点瞄具
        d.rectangle((10, 7, 22, 12), fill=C_IRON_MID)
        d.line([(10, 7), (22, 7)], fill=C_IRON_SHINE)
        d.rectangle((13, 4, 19, 6), fill=C_IRON_HIGH)
        d.point((16, 5), fill=C_EMBER)
        # 护木 + 导轨 + 长枪管 + 消焰器
        d.rectangle((22, 8, 30, 11), fill=C_IRON_DARK)
        d.line([(23, 8), (29, 8)], fill=C_GOLD)
        d.rectangle((30, 9, 36, 10), fill=C_IRON_HIGH)
        # 标志性弯曲 30 发大弹匣 + 握把
        d.polygon([(17, 12), (21, 12), (23, 17), (19, 17)], fill=C_BRONZE_DARK)
        d.line([(18, 13), (20, 16)], fill=C_BRONZE_MID)
        d.polygon([(11, 12), (14, 12), (12, 16), (9, 16)], fill=C_IRON_DARK)
    draw_outlined_icon(38, 20, paint_m4a1).save(OUT / "icon_m4a1.png")

    # 3. 战术小刀图标 (28x20)
    def paint_knife(d):
        # 斜向利刃 + 余烬刃光
        d.polygon([(11, 11), (24, 3), (25, 5), (14, 14)], fill=C_IRON_HIGH)
        d.line([(12, 11), (24, 3)], fill=(235, 240, 250, 255))
        d.line([(17, 11), (23, 6)], fill=C_EMBER)
        # 护手 + 战术握柄
        d.line([(9, 9), (15, 15)], fill=C_GOLD, width=2)
        d.polygon([(4, 15), (10, 11), (12, 13), (6, 17)], fill=C_CRIMSON)
    draw_outlined_icon(28, 20, paint_knife).save(OUT / "icon_knife.png")

    # 4. 地牢防护甲图标 (24x22)
    def paint_armor(d):
        d.polygon([(12, 2), (21, 5), (19, 15), (12, 20), (5, 15), (3, 5)], fill=C_IRON_MID)
        d.polygon([(12, 4), (19, 6), (17, 14), (12, 18), (7, 14), (5, 6)], fill=C_IRON_DARK)
        d.line([(12, 4), (12, 18)], fill=C_IRON_HIGH)
        d.rectangle((10, 8, 14, 12), fill=C_EMBER)
        d.rectangle((11, 9, 13, 11), fill=C_GOLD)
    draw_outlined_icon(24, 22, paint_armor).save(OUT / "icon_armor.png")

    # 5. 余烬金币图标 (14x14)
    def paint_coin(d):
        d.ellipse((2, 2, 11, 11), fill=C_BRONZE_MID)
        d.ellipse((3, 3, 10, 10), fill=C_GOLD)
        d.ellipse((5, 4, 8, 9), fill=C_EMBER)
        d.point((5, 4), fill=(255, 250, 210, 255))
    draw_outlined_icon(14, 14, paint_coin).save(OUT / "icon_coin.png")


if __name__ == "__main__":
    make_panels()
    make_buttons()
    make_hp_frame()
    make_hero_avatar()
    make_icons()
    print("Generated complete 32-bit Gothic Iron UI Asset Pack!")
