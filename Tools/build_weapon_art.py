"""
EmberDown 军械图鉴级高辨识 32-bit 像素图标工坊 (72x36)：
- icon_knife.png : 军用 M9 Bayonet 刺刀（锯齿刀背 + 血槽 + 剪线孔 + 护手套环 + 军绿罗纹握柄 + 卡榫尾盖）
- icon_pistol.png: HK USP-S 战术消音手枪（长圆柱滚花消音器 + 方正厚重套筒 + 高脚准星 + 方形扳机护圈 + 战术握把）
- icon_m4a1.png  : M4A1 突击步枪（伸缩枪托 + 上下机匣 + 红点/导轨 + 经典三角 A 型前准星 + 鸟笼消焰器 + 30发弧形弹匣）
"""

from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
OUT_UI = ROOT / "Assets" / "Sprites" / "UI"
PREVIEW = ROOT / "Tools" / "raw_cache" / "weapons_preview_4x.png"

# Dark Tactical 32-bit Metallic Palette
VOID = (14, 11, 20, 255)
STEEL_0 = (28, 32, 42, 255)
STEEL_1 = (46, 52, 66, 255)
STEEL_2 = (74, 84, 102, 255)
STEEL_3 = (118, 130, 150, 255)
STEEL_4 = (176, 190, 210, 255)
STEEL_5 = (232, 242, 252, 255)

POLY_0 = (24, 24, 30, 255)
POLY_1 = (38, 40, 48, 255)
POLY_2 = (56, 60, 72, 255)

OD_0 = (36, 46, 36, 255)      # Military Olive Drab dark (M9 grip)
OD_1 = (58, 74, 54, 255)      # Military Olive Drab mid
OD_2 = (86, 106, 78, 255)     # Military Olive Drab highlight

BRASS = (212, 162, 68, 255)
RED_DOT = (255, 68, 82, 255)
EMBER = (242, 118, 36, 255)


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


def paint_m9_bayonet() -> Image.Image:
    """72x36 经典军用 M9 Bayonet 刺刀（横向微昂 0°，结构 100% 清晰锐利！）"""
    img = Image.new("RGBA", (72, 36), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # 1. 尾部钢制卡榫尾盖 (Pommel Latch, x=4..9, y=14..23)
    d.rectangle((5, 15, 9, 22), fill=STEEL_1)
    d.rectangle((4, 16, 5, 21), fill=STEEL_0)
    d.line([(5, 15), (9, 15)], fill=STEEL_3)
    d.point((6, 18), fill=STEEL_0)  # 锁扣槽

    # 2. 标志性军用橄榄绿罗纹防滑圆筒握柄 (x=10..24, y=14..23)
    d.rectangle((10, 15, 24, 22), fill=OD_1)
    d.line([(10, 15), (24, 15)], fill=OD_2)
    d.line([(10, 16), (24, 16)], fill=OD_2)
    d.line([(10, 21), (24, 21)], fill=OD_0)
    d.line([(10, 22), (24, 22)], fill=OD_0)
    # 经典 5 道环形防滑凹槽（M9 手柄灵魂！）
    for rx in (12, 15, 18, 21):
        d.line([(rx, 15), (rx, 22)], fill=OD_0)
        d.line([(rx + 1, 16), (rx + 1, 20)], fill=OD_2)

    # 3. 标志性 M9 护手 + 上端枪口套环 (Crossguard & Muzzle Ring, x=25..29)
    # 主护手挡片
    d.rectangle((25, 11, 28, 26), fill=STEEL_1)
    d.line([(25, 12), (25, 25)], fill=STEEL_3)
    d.line([(28, 12), (28, 25)], fill=STEEL_0)
    # 上方标志性圆环（枪口套环孔！）
    d.rectangle((25, 7, 29, 11), fill=STEEL_2)
    d.rectangle((26, 8, 28, 10), fill=(0, 0, 0, 0))  # 镂空套环洞！
    d.line([(25, 7), (29, 7)], fill=STEEL_4)
    # 下方护手微钩
    d.rectangle((24, 25, 27, 27), fill=STEEL_0)

    # 4. 宽阔厚实的 M9 刺刀刀身 (x=29..67, y=13..24)
    # Clip-point 鲍伊式斜削刀尖 + 弧形主刃
    blade_poly = [
        (29, 13), (52, 13),  # 刀背直线（准备刻锯齿）
        (60, 16), (67, 18),  # 标志性 Clip-point 假刃斜削至刀尖！
        (63, 21), (56, 23), (29, 23),  # 弧形主刃线
    ]
    d.polygon(blade_poly, fill=STEEL_2)

    # 上半段暗钢背脊 + 下半段亮钢开刃斜面（Bevel）
    d.polygon([(29, 13), (52, 13), (60, 16), (66, 18), (54, 18), (29, 18)], fill=STEEL_1)
    # 锋利反光主刃面（Bottom Bevel）
    d.polygon([(29, 20), (58, 20), (66, 18), (63, 21), (56, 23), (29, 23)], fill=STEEL_4)
    # 最底沿 1px 极亮寒光刃口
    d.line([(29, 22), (56, 22)], fill=STEEL_5)
    d.line([(56, 22), (63, 20)], fill=STEEL_5)
    d.line([(63, 20), (67, 18)], fill=STEEL_5)
    # Clip-point 假刃高光
    d.line([(53, 14), (60, 16)], fill=STEEL_4)
    d.line([(60, 16), (66, 18)], fill=STEEL_5)

    # 5. 标志性 M9 刀背锯齿 (Sawback Teeth, 6 颗清清楚楚的钢齿！)
    for tx in range(32, 50, 3):
        d.rectangle((tx, 11, tx + 1, 13), fill=STEEL_3)
        d.point((tx, 11), fill=STEEL_5)
        d.point((tx + 2, 13), fill=STEEL_0)

    # 6. 经典深凹血槽 (Fuller, x=32..50, y=16..18)
    d.rectangle((32, 16, 49, 18), fill=STEEL_0)
    d.line([(33, 18), (49, 18)], fill=STEEL_3)  # 血槽下沿反光

    # 7. 经典 M9 剪铁丝网长圆孔 (Wire-Cutter Slot, x=53..57, y=17..18)
    d.rectangle((53, 17, 57, 18), fill=(0, 0, 0, 0))  # 真实镂空！
    d.point((53, 19), fill=STEEL_5)
    d.point((57, 19), fill=STEEL_5)

    return add_outline(img)


def paint_usps_pistol() -> Image.Image:
    """72x36 经典 HK USP-S 战术消音手枪（一眼认出 CS2 USP-S！）"""
    img = Image.new("RGBA", (72, 36), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # 1. 标志性加长圆柱战术消音器 (Suppressor, x=41..68, y=7..14)
    d.rectangle((41, 8, 67, 13), fill=STEEL_1)
    d.line([(41, 8), (67, 8)], fill=STEEL_3)   # 圆柱顶高光脊
    d.line([(41, 9), (67, 9)], fill=STEEL_4)   # 金属柱镜面高光带
    d.line([(41, 12), (67, 12)], fill=STEEL_0) # 底部暗影
    d.line([(41, 13), (67, 13)], fill=POLY_0)
    # 消音器接驳螺纹环 + 尾部滚花纹理 + 枪口收口
    d.rectangle((39, 9, 41, 12), fill=STEEL_0)  # 螺纹接口
    for kx in (43, 45, 47):
        d.line([(kx, 8), (kx, 13)], fill=STEEL_0)
    d.rectangle((66, 9, 68, 12), fill=STEEL_0)  # 消音器口端盖
    d.point((67, 9), fill=STEEL_3)

    # 2. HK USP 方正厚重金属套筒 (Boxy Slide, x=11..39, y=6..14)
    d.rectangle((11, 7, 39, 13), fill=STEEL_2)
    d.line([(12, 7), (38, 7)], fill=STEEL_4)    # 套筒顶部切面高光
    d.line([(12, 8), (38, 8)], fill=STEEL_3)
    d.line([(11, 13), (39, 13)], fill=STEEL_0)  # 套筒底缝
    # 抛壳窗 (Ejection Port, x=24..31, y=7..10)
    d.rectangle((24, 7, 31, 10), fill=STEEL_0)
    d.line([(25, 8), (30, 8)], fill=STEEL_4)    # 银钢枪管膛块反光！
    # 尾部防滑斜纹锯齿 (Slide Serrations)
    for sx in (13, 15, 17, 19):
        d.line([(sx, 8), (sx, 12)], fill=STEEL_0)
        d.line([(sx + 1, 8), (sx + 1, 12)], fill=STEEL_3)
    # 高脚消音机械照门与准星 (Suppressor-Height Iron Sights!)
    d.rectangle((12, 5, 15, 7), fill=STEEL_1)
    d.point((13, 5), fill=STEEL_5)
    d.rectangle((36, 5, 38, 7), fill=STEEL_1)
    d.point((37, 5), fill=STEEL_5)
    # 外露击锤 (Hammer)
    d.polygon([(9, 8), (11, 7), (11, 11), (8, 11)], fill=STEEL_3)

    # 3. 聚合物下机匣 + 战术导轨 (Polymer Frame, x=12..38, y=14..18)
    d.rectangle((13, 14, 38, 17), fill=POLY_1)
    d.line([(14, 14), (37, 14)], fill=POLY_2)
    d.line([(14, 17), (37, 17)], fill=POLY_0)
    # 套筒释放杆 & 保险杆细节
    d.rectangle((17, 14, 23, 15), fill=STEEL_3)
    d.point((14, 15), fill=RED_DOT)  # HK 标志性红色保险点！

    # 4. 标志性 HK 方形大扳机护圈 + 扳机 (Squared Trigger Guard, x=21..30, y=17..23)
    d.rectangle((21, 17, 30, 23), fill=POLY_1)
    d.rectangle((23, 18, 28, 21), fill=(0, 0, 0, 0))  # 镂空护圈！
    d.line([(22, 22), (29, 22)], fill=POLY_0)
    # 弧形扳机
    d.line([(25, 18), (24, 20)], fill=STEEL_4)
    d.point((25, 21), fill=STEEL_3)

    # 5. 倾斜战术握把 + 防滑点阵 + 外露弹匣底托 (Grip & Mag Baseplate)
    grip_poly = [(12, 17), (22, 17), (19, 31), (8, 31)]
    d.polygon(grip_poly, fill=POLY_1)
    d.line([(12, 18), (9, 30)], fill=POLY_2)
    d.line([(21, 18), (18, 30)], fill=POLY_0)
    # 防滑颗粒区
    for gy in range(20, 29, 2):
        for gx in range(12, 19, 2):
            shift = (gy - 20) // 3
            d.point((gx - shift, gy), fill=POLY_0)
            d.point((gx - shift + 1, gy), fill=POLY_2)
    # 底部加厚弹匣底盖
    d.polygon([(7, 31), (19, 31), (20, 33), (7, 33)], fill=STEEL_1)
    d.line([(8, 31), (19, 31)], fill=STEEL_3)

    return add_outline(img)


def paint_m4a1_rifle() -> Image.Image:
    """72x36 经典军用 M4A1 卡宾步枪（伸缩托 + 红点瞄具 + 三角 A 型准星 + 30发弧形弹匣 + 鸟笼消焰器！）"""
    img = Image.new("RGBA", (72, 36), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # 1. 经典 M4 伸缩枪托 + 缓冲管 (Collapsible Stock, x=3..20, y=10..21)
    d.rectangle((14, 11, 21, 15), fill=STEEL_1)   # Buffer Tube 缓冲管
    d.line([(14, 11), (21, 11)], fill=STEEL_3)
    stock_poly = [(3, 10), (15, 11), (15, 17), (11, 19), (6, 21), (3, 21)]
    d.polygon(stock_poly, fill=POLY_1)
    d.line([(4, 11), (14, 11)], fill=POLY_2)
    d.line([(3, 11), (3, 20)], fill=POLY_0)        # 橡胶托底垫
    d.rectangle((7, 15, 11, 17), fill=(0, 0, 0, 0))  # 枪托镂空调节窗！
    d.rectangle((10, 17, 13, 19), fill=STEEL_2)      # 调节卡扣

    # 2. 上下机匣 (Upper & Lower Receiver, x=21..39, y=10..18)
    d.rectangle((21, 10, 39, 17), fill=STEEL_1)
    d.line([(21, 10), (39, 10)], fill=STEEL_4)  # 顶部导轨亮边
    d.line([(21, 14), (39, 14)], fill=STEEL_0)  # 上下机匣分界线
    d.rectangle((28, 11, 34, 13), fill=STEEL_0) # 抛壳窗与防尘盖
    d.line([(29, 12), (33, 12)], fill=STEEL_4)  # 银亮枪机反光
    d.rectangle((22, 10, 24, 11), fill=STEEL_3) # 拉机柄 Charging Handle
    d.point((25, 13), fill=STEEL_3)             # 辅助推机柄 Forward Assist

    # 3. 顶部战术红点全息瞄具 + 后折照门 (Optic + Flip Rear Sight, x=23..35, y=5..10)
    d.rectangle((22, 8, 24, 10), fill=STEEL_2)  # 后折叠照门
    d.rectangle((26, 6, 35, 10), fill=POLY_1)   # 战术红点/EOTech 瞄具框
    d.line([(27, 6), (34, 6)], fill=STEEL_3)
    d.rectangle((28, 7, 33, 9), fill=STEEL_0)   # 镜窗内腔
    d.point((31, 8), fill=RED_DOT)              # 标志性猩红全息点！
    d.point((30, 8), fill=EMBER)

    # 4. A2 手枪握把 + 扳机护圈 (Pistol Grip & Trigger, x=20..31, y=17..27)
    d.polygon([(22, 17), (27, 17), (24, 27), (19, 26)], fill=POLY_1)
    d.line([(22, 18), (20, 25)], fill=POLY_2)
    d.line([(26, 18), (23, 26)], fill=POLY_0)
    # 扳机护圈
    d.rectangle((26, 17, 32, 21), fill=STEEL_1)
    d.rectangle((27, 18, 30, 20), fill=(0, 0, 0, 0))
    d.point((29, 19), fill=STEEL_4)

    # 5. 标志性 30 发弧形 STANAG 步枪弹匣 (Curved 30-rd Mag, x=32..41, y=17..30)
    d.rectangle((32, 17, 38, 20), fill=STEEL_1)  # 弹匣井
    mag_poly = [(33, 19), (38, 19), (41, 29), (35, 30)]
    d.polygon(mag_poly, fill=STEEL_2)
    d.line([(34, 20), (36, 29)], fill=STEEL_3)
    d.line([(36, 20), (38, 29)], fill=STEEL_0)   # 弹匣加强筋槽
    d.line([(38, 20), (40, 28)], fill=STEEL_1)
    d.line([(35, 30), (41, 29)], fill=STEEL_4)   # 弹匣底盖

    # 6. M4A1 RIS 导轨护木 (Handguard, x=39..54, y=10..16)
    d.rectangle((39, 10, 54, 16), fill=POLY_1)
    d.line([(39, 10), (54, 10)], fill=STEEL_3)
    d.line([(39, 16), (54, 16)], fill=POLY_0)
    # 散热孔 + 导轨刻度（极具机械精密感！）
    for hx in range(41, 53, 2):
        d.point((hx, 10), fill=STEEL_5)
        d.line([(hx, 12), (hx, 14)], fill=POLY_0)
        d.point((hx + 1, 13), fill=STEEL_2)
    # 下挂短前握把 (Tactical Foregrip)
    d.rectangle((45, 16, 48, 22), fill=POLY_1)
    d.line([(45, 17), (45, 21)], fill=POLY_2)
    d.line([(48, 17), (48, 21)], fill=POLY_0)

    # 7. 极其标志性的 M4A1 三角形 A 型前准星 (A-Frame Front Sight Post, x=54..59, y=6..15)
    d.polygon([(54, 14), (56, 6), (58, 6), (59, 14)], fill=STEEL_2)
    d.line([(56, 6), (55, 13)], fill=STEEL_4)
    d.rectangle((56, 9, 57, 11), fill=(0, 0, 0, 0))  # 三角准星中间标志性镂空洞！

    # 8. 缩颈卡宾枪管 + 鸟笼式消焰器 (Carbine Barrel & Birdcage Flash Hider, x=59..69, y=11..14)
    d.rectangle((59, 12, 65, 13), fill=STEEL_2)
    d.line([(59, 12), (65, 12)], fill=STEEL_4)
    d.point((62, 13), fill=STEEL_0)  # M4 经典枪管榴弹挂槽缩颈
    # 鸟笼消焰器
    d.rectangle((65, 11, 69, 14), fill=STEEL_1)
    d.line([(65, 11), (69, 11)], fill=STEEL_3)
    d.point((67, 12), fill=STEEL_0)  # 消焰开槽

    return add_outline(img)


def main():
    OUT_UI.mkdir(parents=True, exist_ok=True)
    m9 = paint_m9_bayonet()
    usp = paint_usps_pistol()
    m4 = paint_m4a1_rifle()

    m9.save(OUT_UI / "icon_knife.png")
    usp.save(OUT_UI / "icon_pistol.png")
    m4.save(OUT_UI / "icon_m4a1.png")

    # 生成 5x 放大检视板，星喵亲眼放大 500% 验收！
    zoom = 5
    pw, ph = 72 * zoom, 36 * zoom
    board = Image.new("RGBA", (pw, ph * 3 + 24), (24, 20, 34, 255))
    bd = ImageDraw.Draw(board)
    items = [
        ("M9 Bayonet (72x36)", m9),
        ("USP-S Silenced (72x36)", usp),
        ("M4A1 Carbine (72x36)", m4),
    ]
    for i, (title, im) in enumerate(items):
        y0 = i * ph + 8
        z = im.resize((pw, ph), Image.Resampling.NEAREST)
        board.alpha_composite(z, (0, y0))
        bd.text((10, y0 + 6), title, fill=(254, 224, 96, 255))
        bd.line([(0, y0 + ph), (pw, y0 + ph)], fill=(70, 62, 96, 160), width=1)
    PREVIEW.parent.mkdir(parents=True, exist_ok=True)
    board.save(PREVIEW)
    print(f"OK generated 72x36 weapons -> {OUT_UI} and preview -> {PREVIEW}")


if __name__ == "__main__":
    main()
