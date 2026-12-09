"""
EmberDown 第二角色「剑士 (Swordsman)」32-bit 像素待机重制版 v2
严格对标老王的两张参考图（杀戮尖塔猎人的连帽垂坠长斗篷+白皙肌肤缠绷带+敏捷微伏宽站姿 × 经典横剑平举胸前起手式）：
- 血红色连帽垂坠长斗篷（兜帽盖顶、双弯羊角穿帽而出、柔软女性胸腹垂坠前襟、高开叉长袍下摆 + 左侧星光拖尾）
- 清透白皙女性肤色 + 疏密有致胡乱交叉缠绕的暖白旧绷带（手臂 / 大腿 / 小腿 / 裹足，彻底告别黑裤衩与铠甲感！）
- 3/4 侧身敏捷宽步微伏立姿 + 双手横握修长冷银长剑平举胸前、剑尖水平直指右前方！
"""

import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
OUT_SHEET = ROOT / "Assets" / "Sprites" / "Player" / "Showcase" / "swordsman_idle6_sheet.png"
OUT_AVATAR = ROOT / "Assets" / "Sprites" / "UI" / "icon_char_swordsman.png"
PREVIEW = ROOT / "Tools" / "raw_cache" / "swordsman_v2_preview_3x.png"

W, H = 96, 96
GROUND_Y = 90

VOID = (16, 11, 22, 255)

# 清透白皙女性肤色（暖象牙白微粉，绝不发黑！）
SKIN_0 = (176, 134, 128, 255)
SKIN_1 = (218, 178, 166, 255)
SKIN_2 = (242, 212, 198, 255)
SKIN_3 = (254, 234, 222, 255)

# 暖米白旧绷带（柔和亚麻色，与白皙肤色自然区分层次！）
BAND_0 = (126, 114, 108, 255)
BAND_1 = (178, 168, 156, 255)
BAND_2 = (224, 216, 202, 255)
BAND_3 = (248, 242, 230, 255)

# 血红连帽长斗篷（柔和暗红 -> 猩红 -> 绯红丝绸感折面，零硬铁感！）
CLOAK_INNER = (36, 12, 26, 255)
CLOAK_0 = (78, 16, 30, 255)
CLOAK_1 = (128, 24, 40, 255)
CLOAK_2 = (182, 38, 52, 255)
CLOAK_3 = (226, 68, 76, 255)

# 苍白羊头骨面具与自然骨质弯角
BONE_0 = (112, 102, 98, 255)
BONE_1 = (168, 158, 148, 255)
BONE_2 = (224, 216, 204, 255)
BONE_3 = (250, 246, 238, 255)
HORN_0 = (68, 54, 48, 255)
HORN_1 = (118, 96, 80, 255)
HORN_2 = (168, 142, 116, 255)

# 冷冽暗银长剑
STEEL_0 = (56, 66, 86, 255)
STEEL_1 = (108, 124, 152, 255)
STEEL_2 = (178, 196, 222, 255)
STEEL_3 = (240, 248, 255, 255)

# 星光微尘拖尾
STAR_WHITE = (250, 252, 255, 255)
STAR_BLUE = (156, 220, 255, 255)
STAR_GOLD = (255, 228, 142, 255)
STAR_PINK = (255, 164, 196, 255)
EYE_GLINT = (255, 76, 108, 255)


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


def bezier(pts, steps=14):
    res = []
    for s in range(steps + 1):
        t = s / float(steps)
        cur = list(pts)
        while len(cur) > 1:
            cur = [
                (cur[i][0] * (1.0 - t) + cur[i + 1][0] * t, cur[i][1] * (1.0 - t) + cur[i + 1][1] * t)
                for i in range(len(cur) - 1)
            ]
        res.append(cur[0])
    return res


def draw_star(d: ImageDraw.ImageDraw, x: int, y: int, r: int, col):
    if not (2 <= x < W - 2 and 2 <= y < H - 2):
        return
    d.point((x, y), fill=STAR_WHITE)
    if r >= 1:
        for dx, dy in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            d.point((x + dx, y + dy), fill=col)
    if r >= 2:
        for dx, dy in ((-2, 0), (2, 0), (0, -2), (0, 2)):
            if 1 <= x + dx < W - 1 and 1 <= y + dy < H - 1:
                d.point((x + dx, y + dy), fill=STAR_BLUE)


def draw_bandaged_leg(d: ImageDraw.ImageDraw, hip, knee, ankle, foot_tip, is_front: bool):
    """画清透白皙肤色 + 疏密有致旧绷带缠绕的纤细女性修长美腿 + 裹足轻履。"""
    s_dark = SKIN_0 if not is_front else SKIN_1
    s_mid = SKIN_1 if not is_front else SKIN_2
    s_hi = SKIN_2 if not is_front else SKIN_3
    b_dark = BAND_0 if not is_front else BAND_1
    b_hi = BAND_1 if not is_front else BAND_2

    hx, hy = hip
    kx, ky = knee
    ax, ay = ankle
    fx, fy = foot_tip

    # 1. 白皙修长的大腿（自然丰润弧线）
    thigh = [
        (hx - 4.5, hy),
        (hx + 4.5, hy),
        (kx + 3.5, ky),
        (kx - 3.5, ky),
    ]
    d.polygon(thigh, fill=s_mid, outline=VOID)
    d.line([(hx + 3, hy + 2), (kx + 2.5, ky - 1)], fill=s_hi, width=2)
    d.line([(hx - 3.5, hy + 2), (kx - 2.5, ky - 1)], fill=s_dark, width=1)

    # 大腿上随意斜缠的 2 道旧绷带（中间露出白皙大腿肌肤！）
    for frac, tilt in ((0.42, 1.5), (0.68, -1.2)):
        mx = hx + (kx - hx) * frac
        my = hy + (ky - hy) * frac
        d.line([(mx - 3.5, my - tilt), (mx + 3.5, my + tilt)], fill=b_dark, width=3)
        d.line([(mx - 3.0, my - tilt - 0.5), (mx + 3.0, my + tilt - 0.5)], fill=b_hi, width=1)

    # 2. 纤细白皙的小腿
    shin = [
        (kx - 3.2, ky),
        (kx + 3.2, ky),
        (ax + 2.4, ay),
        (ax - 2.4, ay),
    ]
    d.polygon(shin, fill=s_mid, outline=VOID)
    d.line([(kx + 2, ky + 1), (ax + 1.5, ay - 1)], fill=s_hi, width=1)

    # 小腿交错缠绕的 3 道绷带（膝下略留白皙肌肤！）
    for frac, tilt in ((0.28, -1.2), (0.55, 1.4), (0.80, -1.0)):
        mx = kx + (ax - kx) * frac
        my = ky + (ay - ky) * frac
        d.line([(mx - 3.0, my - tilt), (mx + 3.0, my + tilt)], fill=b_dark, width=3)
        d.line([(mx - 2.5, my - tilt - 0.5), (mx + 2.5, my + tilt - 0.5)], fill=b_hi, width=1)

    # 3. 轻盈绷带裹足（像杀戮尖塔猎人那样轻快灵动，绝不穿笨重铁靴！）
    foot = [
        (ax - 2.5, ay - 1),
        (ax + 2.5, ay - 1),
        (fx, fy - 2),
        (fx, fy),
        (ax - 3.0, fy),
    ]
    d.polygon(foot, fill=b_hi, outline=VOID)
    d.line([(ax - 2, fy - 1), (fx - 1, fy - 1)], fill=b_dark)
    d.line([(ax + 1, ay), (fx - 1, fy - 2)], fill=BAND_3 if is_front else BAND_2)


def draw_swordsman_v2(f_idx: int, total: int = 6) -> Image.Image:
    """
    96x96 32-bit 羊头连帽血红星光斗篷白皙女剑士 · 经典横剑护胸起手式！
    """
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    phase = (f_idx / float(total)) * math.tau
    breath = math.sin(phase) * 0.9
    wave_a = math.sin(phase) * 2.4
    wave_b = math.sin(phase - 1.0) * 3.2

    cx = 44.0
    torso_y = 43.0 + breath

    # ==========================================================
    # Layer 1: 飘扬的血红大斗篷后片（柔软宽大垂坠，左侧星光拖尾！）
    # ==========================================================
    cape_top = bezier([
        (cx - 4, torso_y - 11),
        (cx - 18, torso_y - 4 + wave_a * 0.4),
        (cx - 32, torso_y + 12 + wave_b * 0.6),
        (cx - 40, torso_y + 26 + wave_b),
    ], 14)
    cape_bot = bezier([
        (cx - 36, torso_y + 39 + wave_b * 0.9),
        (cx - 24, torso_y + 42 + wave_a * 0.6),
        (cx - 10, torso_y + 40 + wave_a * 0.3),
        (cx + 6, torso_y + 34),
    ], 14)

    # 斗篷深暗星空内衬
    inner = [
        (cx - 4, torso_y - 8),
        (cx + 8, torso_y + 6),
        (cx + 6, torso_y + 36),
        (cx - 22, torso_y + 43 + wave_a * 0.5),
        (cx - 36, torso_y + 38 + wave_b * 0.8),
    ]
    d.polygon(inner, fill=CLOAK_INNER, outline=VOID)

    # 血红斗篷外片（柔顺垂坠分片光影）
    d.polygon(cape_top + list(reversed(cape_bot)), fill=CLOAK_1, outline=VOID)
    cape_mid = bezier([
        (cx - 6, torso_y - 9),
        (cx - 19, torso_y + 7 + wave_a * 0.4),
        (cx - 34, torso_y + 28 + wave_b * 0.85),
    ], 12)
    d.polygon(cape_top + list(reversed(cape_mid)), fill=CLOAK_2)
    for k in range(len(cape_top) - 1):
        d.line([cape_top[k], cape_top[k + 1]], fill=CLOAK_3, width=1)
    # 柔和暗褶
    dark_crease = bezier([(cx - 4, torso_y + 2), (cx - 15, torso_y + 22 + wave_a * 0.4), (cx - 24, torso_y + 40 + wave_b * 0.7)], 10)
    for k in range(len(dark_crease) - 1):
        d.line([dark_crease[k], dark_crease[k + 1]], fill=CLOAK_0, width=2)

    # 斗篷内暗夜星尘点缀
    for sx, sy, sp in (
        (cx - 18, torso_y + 24 + wave_a * 0.5, 0),
        (cx - 28, torso_y + 31 + wave_b * 0.8, 2),
        (cx - 12, torso_y + 34 + wave_a * 0.3, 4),
        (cx - 33, torso_y + 23 + wave_b * 0.9, 1),
    ):
        if (f_idx + sp) % 4 != 0:
            d.point((int(sx), int(sy)), fill=STAR_BLUE if sp % 2 == 0 else STAR_GOLD)

    # 垂在身后的细长绑带/辫尾（轻微飘动）
    ribbon = bezier([(cx - 6, torso_y - 16), (cx - 16, torso_y - 13 + wave_a * 0.5), (cx - 26, torso_y - 8 + wave_b * 0.7)], 8)
    for k in range(len(ribbon) - 1):
        d.line([ribbon[k], ribbon[k + 1]], fill=BAND_1, width=2)
        d.point((int(ribbon[k][0]), int(ribbon[k][1])), fill=BAND_2)

    # ==========================================================
    # Layer 2: 杀戮尖塔猎人式敏捷宽步微伏白皙双腿（完全白皙+简洁缠绷带！）
    # ==========================================================
    # 左腿（后蹬承重腿，踩在 x≈28, y=90）
    draw_bandaged_leg(
        d,
        hip=(cx - 5, 56),
        knee=(cx - 12, 71),
        ankle=(cx - 14, 86),
        foot_tip=(cx - 18, GROUND_Y),
        is_front=False,
    )
    # 右腿（前跨微屈蓄势腿，踩在 x≈61, y=90）
    draw_bandaged_leg(
        d,
        hip=(cx + 4, 56),
        knee=(cx + 15, 70),
        ankle=(cx + 14, 86),
        foot_tip=(cx + 21, GROUND_Y),
        is_front=True,
    )

    # ==========================================================
    # Layer 3: 垂坠在两腿间的简洁苍白亚麻裙带 + 开叉血红长袍前摆
    # ==========================================================
    # 苍白垂坠内裙布（类似猎人中间垂落的浅灰白布摆，衬托出白皙大腿！）
    loincloth = [
        (cx - 3, 53),
        (cx + 4, 53),
        (cx + 3, 76 + wave_a * 0.3),
        (cx - 4, 80 + wave_a * 0.4),
        (cx - 7, 74 + wave_a * 0.3),
    ]
    d.polygon(loincloth, fill=BAND_1, outline=VOID)
    d.polygon([(cx - 1, 54), (cx + 3, 54), (cx + 2, 74 + wave_a * 0.3), (cx - 2, 77 + wave_a * 0.3)], fill=BAND_2)
    d.line([(cx + 2, 55), (cx + 2, 73 + wave_a * 0.3)], fill=BAND_3)

    # 左侧垂落的一片长血红斗篷袖/侧摆（柔和飘垂至小腿旁）
    left_drape = [
        (cx - 11, torso_y - 4),
        (cx - 4, torso_y + 2),
        (cx - 9, 77 + wave_a * 0.5),
        (cx - 16, 74 + wave_b * 0.5),
        (cx - 16, torso_y + 12),
    ]
    d.polygon(left_drape, fill=CLOAK_1, outline=VOID)
    d.line([(cx - 15, torso_y + 8), (cx - 15, 72 + wave_b * 0.5)], fill=CLOAK_3)
    d.line([(cx - 10, torso_y + 4), (cx - 11, 74 + wave_a * 0.5)], fill=CLOAK_2)

    # ==========================================================
    # Layer 4: 女性身形躯干（清晰柔和女性胸线 + 白皙细腰缠绷带 + 斜披血红斗篷前襟）
    # ==========================================================
    # 白皙纤细腰腹 + 随意斜缠的旧绷带
    d.polygon([(cx - 5, torso_y + 4), (cx + 5, torso_y + 4), (cx + 6, 55), (cx - 6, 55)], fill=SKIN_2, outline=VOID)
    d.line([(cx + 3, torso_y + 5), (cx + 4, 53)], fill=SKIN_3)
    d.line([(cx - 5, torso_y + 8), (cx + 5, torso_y + 10)], fill=BAND_2, width=2)
    d.line([(cx - 5, torso_y + 11), (cx + 6, torso_y + 12)], fill=BAND_1, width=2)

    # 柔软血红披风前胸垂布（自然勾勒出女性胸部的柔美起伏，零铠甲感！）
    bust_drape = [
        (cx - 8, torso_y - 10),
        (cx + 5, torso_y - 10),
        (cx + 10, torso_y - 3),   # 柔和女性胸部轮廓！
        (cx + 9, torso_y + 3),
        (cx + 3, torso_y + 7),
        (cx - 7, torso_y + 5),
        (cx - 11, torso_y - 3),
    ]
    d.polygon(bust_drape, fill=CLOAK_1, outline=VOID)
    # 胸部柔和受光面 + 斜向丝绸褶皱
    d.polygon([
        (cx - 4, torso_y - 9),
        (cx + 5, torso_y - 9),
        (cx + 9, torso_y - 3),
        (cx + 8, torso_y + 1),
        (cx + 2, torso_y + 3),
        (cx - 4, torso_y - 2),
    ], fill=CLOAK_2)
    d.line([(cx + 4, torso_y - 8), (cx + 9, torso_y - 3), (cx + 8, torso_y + 1)], fill=CLOAK_3)
    d.line([(cx - 5, torso_y + 2), (cx + 5, torso_y + 4)], fill=CLOAK_0)
    # 斜披在右胯前的开叉红袍前片（随微伏姿态优雅垂过前大腿，露出一侧白皙绷带腿！）
    front_flap = [
        (cx - 3, 52),
        (cx + 6, 52),
        (cx + 18, 66 + wave_a * 0.2),
        (cx + 15, 76 + wave_a * 0.3),
        (cx + 4, 67),
    ]
    d.polygon(front_flap, fill=CLOAK_1, outline=VOID)
    d.polygon([(cx, 53), (cx + 6, 53), (cx + 17, 66 + wave_a * 0.2), (cx + 11, 68)], fill=CLOAK_2)
    d.line([(cx + 6, 53), (cx + 17, 66 + wave_a * 0.2)], fill=CLOAK_3)

    # 斜跨胸腰的极简米白绷带束带
    d.line([(cx - 4, torso_y - 8), (cx + 5, torso_y + 6)], fill=BAND_1, width=2)
    d.line([(cx - 3, torso_y - 8), (cx + 5, torso_y + 5)], fill=BAND_2, width=1)

    # ==========================================================
    # Layer 5: 血红兜帽 + 苍白尖削羊头骨面具（不露脸！）+ 双弯羊角穿帽而出！
    # ==========================================================
    hx = cx + 2.0
    hy = torso_y - 17.0

    # 后侧羊角（穿出红色兜帽！）
    h_back = bezier([(hx + 2, hy - 6), (hx - 2, hy - 14), (hx - 10, hy - 16), (hx - 15, hy - 13)], 10)
    for k in range(len(h_back) - 1):
        w_h = max(1, int(3.2 - k * 0.22))
        d.line([h_back[k], h_back[k + 1]], fill=HORN_0, width=w_h + 1)
        d.line([h_back[k], h_back[k + 1]], fill=HORN_1 if k % 2 == 0 else HORN_2, width=w_h)

    # 血红色尖顶兜帽（自然垂落包覆后脑与颈部，跟斗篷浑然一体！）
    hood = [
        (hx - 11, hy - 2),
        (hx - 8, hy - 10),
        (hx + 2, hy - 10),
        (hx + 7, hy - 5),
        (hx + 3, hy + 8),
        (hx - 9, hy + 9),
    ]
    d.polygon(hood, fill=CLOAK_1, outline=VOID)
    d.polygon([(hx - 7, hy - 9), (hx + 2, hy - 9), (hx + 5, hy - 5), (hx - 4, hy - 2), (hx - 9, hy - 2)], fill=CLOAK_2)
    d.line([(hx - 7, hy - 9), (hx + 2, hy - 9)], fill=CLOAK_3)
    # 兜帽后垂尖角
    d.polygon([(hx - 9, hy - 8), (hx - 15, hy - 4), (hx - 10, hy + 1)], fill=CLOAK_1, outline=VOID)

    # 苍白修长尖削羊头骨面具（藏于血红兜帽前口，完全覆盖面部不露脸！）
    skull = [
        (hx - 1, hy - 6),
        (hx + 5, hy - 5),
        (hx + 9, hy),
        (hx + 11, hy + 5),
        (hx + 7, hy + 8),
        (hx + 1, hy + 6),
        (hx - 2, hy + 1),
    ]
    d.polygon(skull, fill=BONE_1, outline=VOID)
    d.polygon([(hx, hy - 5), (hx + 5, hy - 4), (hx + 9, hy), (hx + 10, hy + 4), (hx + 6, hy + 6), (hx + 2, hy + 1)], fill=BONE_2)
    d.line([(hx + 4, hy - 4), (hx + 9, hy), (hx + 10, hy + 4)], fill=BONE_3)
    # 锐利冷酷眼眶 + 绯红微光
    d.polygon([(hx + 2, hy - 2), (hx + 6, hy - 1), (hx + 5, hy + 1), (hx + 2, hy + 1)], fill=VOID)
    d.point((hx + 4, hy), fill=EYE_GLINT if f_idx != 3 else STAR_WHITE)
    d.point((hx + 9, hy + 4), fill=VOID)

    # 前侧标志性弯曲骨角（从红色兜帽顶部优雅穿出！）
    h_front = bezier([(hx - 3, hy - 7), (hx - 8, hy - 15), (hx - 17, hy - 16), (hx - 21, hy - 11)], 12)
    for k in range(len(h_front) - 1):
        w_h = max(1, int(3.6 - k * 0.24))
        d.line([h_front[k], h_front[k + 1]], fill=HORN_0, width=w_h + 2)
        d.line([h_front[k], h_front[k + 1]], fill=HORN_2 if k % 2 == 0 else HORN_1, width=w_h)

    # ==========================================================
    # Layer 6: 绝杀起手式！白皙缠绷带双臂横举修长冷银长剑平指右前方！
    # ==========================================================
    sw_y = torso_y - 3.0 + math.sin(phase) * 0.6  # 剑身水平平举在胸前/肩前高度！
    hilt_x = cx + 10.0

    # 后臂（白皙小臂 + 绷带，抬起辅助扶握剑柄后端）
    d.line([(cx + 5, torso_y - 6), (hilt_x - 3, sw_y + 1)], fill=VOID, width=6)
    d.line([(cx + 5, torso_y - 6), (hilt_x - 3, sw_y + 1)], fill=SKIN_1, width=4)
    d.line([(cx + 6, torso_y - 3), (hilt_x - 3, sw_y + 1)], fill=BAND_1, width=4)

    # 水平笔直指前的修长冷银哥特长剑（剑柄在胸前，锋利剑尖直指右前方 x=92！）
    # 剑柄（从左向右穿出双手）
    d.rectangle((hilt_x - 12, sw_y - 1.5, hilt_x + 3, sw_y + 1.5), fill=CLOAK_0, outline=VOID)
    d.line([(hilt_x - 10, sw_y - 1), (hilt_x + 1, sw_y - 1)], fill=CLOAK_3)
    d.ellipse((hilt_x - 14, sw_y - 2.5, hilt_x - 10, sw_y + 2.5), fill=STEEL_2, outline=VOID)

    # 尖锐哥特护手剑格
    d.polygon([
        (hilt_x + 2, sw_y - 7),
        (hilt_x + 5, sw_y - 4),
        (hilt_x + 5, sw_y + 4),
        (hilt_x + 2, sw_y + 7),
        (hilt_x + 3, sw_y),
    ], fill=STEEL_1, outline=VOID)
    d.line([(hilt_x + 3, sw_y - 6), (hilt_x + 3, sw_y + 6)], fill=STEEL_3)

    # 水平笔直修长剑刃（长度 ~38px，微微上昂 2° 更有凛冽杀气！）
    tip_x = min(W - 3, hilt_x + 39)
    tip_y = sw_y - 1.5
    blade = [
        (hilt_x + 5, sw_y - 2.2),
        (tip_x - 6, tip_y - 1.6),
        (tip_x, tip_y),
        (tip_x - 6, tip_y + 1.8),
        (hilt_x + 5, sw_y + 2.2),
    ]
    d.polygon(blade, fill=STEEL_1, outline=VOID)
    d.polygon([(hilt_x + 5, sw_y - 1.8), (tip_x - 6, tip_y - 1.3), (tip_x - 1, tip_y), (hilt_x + 5, sw_y)], fill=STEEL_2)
    d.line([(hilt_x + 6, sw_y - 1.5), (tip_x - 5, tip_y - 1.1), (tip_x, tip_y)], fill=STEEL_3)

    # 流动剑刃寒芒（逐帧从护手滑至剑尖！）
    gx = int(hilt_x + 9 + (f_idx / float(total)) * 26)
    gy = int(sw_y - 0.5 - (f_idx / float(total)) * 1.2)
    draw_star(d, gx, gy, 1, STAR_WHITE)

    # 前臂（左/外侧纤细白皙手臂 + 随意缠绕暖白绷带，稳稳横握剑柄！）
    elb_x, elb_y = cx - 4, torso_y + 4
    hand_x, hand_y = hilt_x - 1, sw_y + 0.5
    # 露出白皙上臂与手肘肌肤
    d.line([(cx - 6, torso_y - 6), (elb_x, elb_y), (hand_x, hand_y)], fill=VOID, width=6)
    d.line([(cx - 6, torso_y - 6), (elb_x, elb_y)], fill=SKIN_2, width=4)
    d.line([(cx - 5, torso_y - 5), (elb_x + 1, elb_y - 1)], fill=SKIN_3, width=1)
    # 前臂缠绕米白绷带（留一小段白皙手腕肤色对比！）
    d.line([(elb_x, elb_y), (hand_x, hand_y)], fill=SKIN_2, width=4)
    d.line([(elb_x + 2, elb_y - 1), (hand_x - 2, hand_y + 1)], fill=BAND_2, width=4)
    d.line([(elb_x + 3, elb_y - 2), (hand_x - 3, hand_y)], fill=BAND_3, width=1)
    # 缠绷带纤手横握剑柄（双拳前后相护，完美还原横剑起手神韵！）
    d.ellipse((hand_x - 2.5, hand_y - 2.5, hand_x + 2.5, hand_y + 2.5), fill=BAND_2, outline=VOID)
    d.point((int(hand_x), int(hand_y - 1)), fill=BAND_3)
    d.ellipse((hilt_x - 8.5, sw_y - 2.2, hilt_x - 4.0, sw_y + 2.2), fill=BAND_1, outline=VOID)
    d.point((int(hilt_x - 6), int(sw_y - 1)), fill=BAND_2)

    # ==========================================================
    # Layer 7: 血红斗篷尾端流淌闪烁的星光微尘拖尾！
    # ==========================================================
    img = add_outline(img, VOID)
    d2 = ImageDraw.Draw(img)

    trail = [
        (6, 56, 2, STAR_BLUE, 0),
        (13, 44, 1, STAR_GOLD, 1),
        (4, 68, 1, STAR_WHITE, 2),
        (16, 78, 1, STAR_BLUE, 3),
        (9, 63, 2, STAR_GOLD, 4),
        (21, 51, 1, STAR_PINK, 5),
        (5, 48, 1, STAR_BLUE, 2),
        (14, 83, 1, STAR_WHITE, 0),
    ]
    for bx, by, max_r, col, off in trail:
        cyc = (f_idx + off) % total
        dx = int(bx - cyc * 0.9)
        dy = int(by + math.sin(phase + off) * 1.8)
        r = 0 if cyc in (0, 5) else (max_r if cyc in (2, 3) else 1)
        if r == 0:
            if 2 <= dx < W - 2 and 2 <= dy < H - 2:
                d2.point((dx, dy), fill=col)
        else:
            draw_star(d2, dx, dy, r, col)

    return img


def build_hooded_ram_avatar() -> Image.Image:
    """36x36 血红兜帽 + 苍白尖削羊头骨面具 + 双弯角穿帽 + 星尘头像（与新立绘 100% 一致！）。"""
    img = Image.new("RGBA", (36, 36), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rectangle((1, 1, 34, 34), fill=(20, 14, 28, 255), outline=VOID)
    d.rectangle((2, 2, 33, 33), outline=CLOAK_2)
    d.line([(2, 2), (33, 2)], fill=CLOAK_3)
    d.line([(2, 2), (2, 33)], fill=CLOAK_3)
    d.line([(2, 33), (33, 33)], fill=CLOAK_0)
    d.line([(33, 2), (33, 33)], fill=CLOAK_0)
    d.rectangle((3, 3, 32, 32), outline=VOID)
    for rx, ry in ((5, 5), (30, 5), (5, 30), (30, 30)):
        d.rectangle((rx - 1, ry - 1, rx + 1, ry + 1), fill=VOID)
        d.point((rx, ry), fill=CLOAK_3)

    # 微星尘
    for sx, sy, c in ((8, 12, STAR_BLUE), (28, 11, STAR_GOLD), (8, 23, STAR_WHITE)):
        d.point((sx, sy), fill=c)

    # 血红连帽披肩轮廓
    d.polygon([(5, 31), (9, 21), (11, 10), (18, 7), (25, 10), (27, 21), (31, 31)], fill=CLOAK_1, outline=VOID)
    d.polygon([(11, 11), (18, 8), (25, 11), (24, 17), (12, 17)], fill=CLOAK_2)
    d.line([(12, 9), (24, 9)], fill=CLOAK_3)
    d.line([(8, 25), (28, 25)], fill=CLOAK_2)

    # 双弯曲羊角穿出红兜帽！
    for pts in (
        bezier([(14, 10), (9, 5), (5, 8), (6, 15)], 9),
        bezier([(22, 10), (27, 5), (31, 8), (30, 15)], 9),
    ):
        for k in range(len(pts) - 1):
            d.line([pts[k], pts[k + 1]], fill=HORN_0, width=3)
            d.line([pts[k], pts[k + 1]], fill=HORN_2 if k % 2 == 0 else HORN_1, width=2)

    # 兜帽口内的苍白尖削羊头骨面具
    skull = [(13, 12), (23, 12), (25, 17), (20, 27), (16, 27), (11, 17)]
    d.polygon(skull, fill=BONE_1, outline=VOID)
    d.polygon([(15, 13), (22, 13), (23, 17), (19, 26), (17, 26), (13, 17)], fill=BONE_2)
    d.line([(18, 13), (18, 25)], fill=BONE_3)
    d.polygon([(13, 16), (17, 18), (14, 20)], fill=VOID)
    d.polygon([(23, 16), (19, 18), (22, 20)], fill=VOID)
    d.point((15, 18), fill=EYE_GLINT)
    d.point((21, 18), fill=EYE_GLINT)
    return img


def main():
    frames = [draw_swordsman_v2(i, 6) for i in range(6)]
    sheet = Image.new("RGBA", (W * 6, H), (0, 0, 0, 0))
    for i, fr in enumerate(frames):
        sheet.paste(fr, (i * W, 0), fr)
    sheet.save(OUT_SHEET)

    avatar = build_hooded_ram_avatar()
    avatar.save(OUT_AVATAR)

    ash_sheet = Image.open(ROOT / "Assets" / "Sprites" / "Player" / "Showcase" / "ember_hunter_idle6_sheet.png").convert("RGBA")
    ash_f0 = ash_sheet.crop((0, 0, W, H))
    ash_av = Image.open(ROOT / "Assets" / "Sprites" / "UI" / "icon_hero_avatar.png").convert("RGBA").resize((36, 36), Image.NEAREST)

    canvas = Image.new("RGBA", (W * 7, H + 52), (22, 18, 30, 255))
    dr = ImageDraw.Draw(canvas)
    dr.line([(0, GROUND_Y), (W * 7, GROUND_Y)], fill=(78, 56, 92, 255))

    canvas.paste(ash_f0, (0, 0), ash_f0)
    for i, fr in enumerate(frames):
        canvas.paste(fr, ((i + 1) * W, 0), fr)

    canvas.paste(ash_av, (24, H + 8), ash_av)
    canvas.paste(avatar, (74, H + 8), avatar)

    canvas.resize((canvas.width * 2, canvas.height * 2), Image.NEAREST).save(PREVIEW)
    print("OK! Saved Swordsman v2 sheet, avatar, and preview:", PREVIEW)


if __name__ == "__main__":
    main()
