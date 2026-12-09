"""
EmberDown 自机「灰烬」32-bit 战术翻滚 6 帧精灵表工坊 v2 (hero_body_roll6.png, 576x96)
精修版亮点：
- 严格还原原版主角的「双条平滑猩红余烬飘带」（16 点平滑曲线 + 双飘带 + 尾端余烬分叉火星），告别折角！
- 去掉笨重圆盘底，改为贴合躯干折叠的紧凑风衣弧背，F1/F2/F3 呈现真正的硬核特工团身滚翻剪影！
- 严格控制脚底与风衣不穿出地面基线 y=90，与 run8 / idle6 零割裂无缝衔接！
"""

import math
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
LAYERS_RUN = ROOT / "Tools" / "raw_cache" / "hero_v2_layers" / "run8"
OUT_SHEET = ROOT / "Assets" / "Sprites" / "Player" / "Rig" / "hero_body_roll6.png"
PREVIEW = ROOT / "Tools" / "raw_cache" / "hero_roll_preview_4x.png"

W, H = 96, 96
GROUND_Y = 90

COL_OUTLINE = (16, 13, 22, 255)
COL_SCARF_DARK = (96, 23, 28, 255)
COL_SCARF_MID = (158, 34, 38, 255)
COL_SCARF_LIGHT = (206, 56, 44, 255)
COL_EMBER_ORANGE = (236, 112, 34, 255)
COL_EMBER_GOLD = (252, 198, 64, 255)

COL_COAT_DARK = (24, 30, 40, 255)
COL_COAT_MID = (42, 52, 66, 255)
COL_COAT_HIGH = (68, 84, 102, 255)

COL_DUST_0 = (122, 128, 146, 165)
COL_DUST_1 = (176, 184, 202, 210)


def load_layer(folder: Path, name: str) -> Image.Image:
    return Image.open(folder / name).convert("RGBA")


def xform(
    img: Image.Image,
    pivot: tuple[float, float],
    dx: float = 0.0,
    dy: float = 0.0,
    angle_deg: float = 0.0,
    sx: float = 1.0,
    sy: float = 1.0,
) -> Image.Image:
    px, py = pivot
    rad = math.radians(angle_deg)
    ca, sa = math.cos(rad), math.sin(rad)
    tx, ty = px + dx, py + dy
    inv_sx = 1.0 / sx
    inv_sy = 1.0 / sy
    a = ca * inv_sx
    b = sa * inv_sx
    c = px - a * tx - b * ty
    d = -sa * inv_sy
    e = ca * inv_sy
    f = py - d * tx - e * ty
    return img.transform((W, H), Image.Transform.AFFINE, (a, b, c, d, e, f), resample=Image.Resampling.NEAREST)


def add_outline(img: Image.Image, col=COL_OUTLINE) -> Image.Image:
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


def sample_bezier(ctrl_pts: list[tuple[float, float]], steps: int = 16) -> list[tuple[float, float]]:
    """De Casteljau 任意阶平滑贝塞尔采样，彻底消除多边形折角！"""
    out = []
    for s in range(steps + 1):
        t = s / float(steps)
        pts = list(ctrl_pts)
        while len(pts) > 1:
            pts = [
                (pts[i][0] * (1.0 - t) + pts[i + 1][0] * t, pts[i][1] * (1.0 - t) + pts[i + 1][1] * t)
                for i in range(len(pts) - 1)
            ]
        out.append(pts[0])
    return out


def draw_single_ribbon(
    layer: Image.Image,
    ctrl_pts: list[tuple[float, float]],
    w_start: float,
    w_end: float,
):
    pts = sample_bezier(ctrl_pts, steps=16)
    d = ImageDraw.Draw(layer)
    n = len(pts)
    top_pts, bot_pts = [], []

    for i in range(n):
        t = i / max(1, n - 1)
        if i == 0:
            tx, ty = pts[1][0] - pts[0][0], pts[1][1] - pts[0][1]
        elif i == n - 1:
            tx, ty = pts[-1][0] - pts[-2][0], pts[-1][1] - pts[-2][1]
        else:
            tx, ty = pts[i + 1][0] - pts[i - 1][0], pts[i + 1][1] - pts[i - 1][1]
        length = max(1e-4, math.hypot(tx, ty))
        nx, ny = -ty / length, tx / length
        hw = (w_start * (1.0 - t) + w_end * t) * 0.5
        top_pts.append((pts[i][0] + nx * hw, pts[i][1] + ny * hw))
        bot_pts.append((pts[i][0] - nx * hw, pts[i][1] - ny * hw))

    for i in range(n - 1):
        t = i / max(1, n - 2)
        quad = [top_pts[i], top_pts[i + 1], bot_pts[i + 1], bot_pts[i]]
        if t >= 0.80:
            fill, hi, lo = COL_EMBER_GOLD, COL_EMBER_GOLD, COL_EMBER_ORANGE
        elif t >= 0.62:
            fill, hi, lo = COL_EMBER_ORANGE, COL_EMBER_GOLD, COL_SCARF_LIGHT
        else:
            fill, hi, lo = COL_SCARF_MID, COL_SCARF_LIGHT, COL_SCARF_DARK
        d.polygon(quad, fill=fill)
        d.line([top_pts[i], top_pts[i + 1]], fill=hi)
        d.line([bot_pts[i], bot_pts[i + 1]], fill=lo)

    # 尾端炽焰火星碎点
    ex, ey = int(pts[-1][0]), int(pts[-1][1])
    for ox, oy, col in ((-3, -1, COL_EMBER_GOLD), (-5, 2, COL_EMBER_ORANGE)):
        if 2 <= ex + ox < W - 2 and 2 <= ey + oy < H - 2:
            d.point((ex + ox, ey + oy), fill=col)


def draw_dual_scarf(
    canvas: Image.Image,
    main_ctrl: list[tuple[float, float]],
    sub_ctrl: list[tuple[float, float]],
):
    """还原主角标志性「双飘带余烬围巾」（一主一副 + 干净统一描边）！"""
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    draw_single_ribbon(layer, sub_ctrl, w_start=4.5, w_end=2.2)
    draw_single_ribbon(layer, main_ctrl, w_start=5.6, w_end=2.6)
    layer = add_outline(layer, COL_OUTLINE)
    canvas.alpha_composite(layer)


def draw_dust(canvas: Image.Image, puffs: list[tuple[int, int, int, int]]):
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    for x, y, rw, rh in puffs:
        d.ellipse((x - rw, y - rh, x + rw, y + rh), fill=COL_DUST_0)
        d.ellipse((x - max(1, rw - 1), y - max(1, rh - 1), x + max(1, rw - 2), y + max(1, rh - 2)), fill=COL_DUST_1)
    canvas.alpha_composite(layer)


def draw_tuck_roll(
    head_src: Image.Image,
    torso_src: Image.Image,
    coat_src: Image.Image,
    leg_src: Image.Image,
    center: tuple[float, float],
    angle_deg: float,
    squash_x: float,
    squash_y: float,
    scarf_main: list[tuple[float, float]],
    scarf_sub: list[tuple[float, float]],
    dust_puffs: list[tuple[int, int, int, int]],
) -> Image.Image:
    """紧凑无圆盘的真实 32-bit 团身前滚核心帧（贴合躯干曲线包裹风衣与护膝）。"""
    local = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    cx, cy = 48.0, 50.0

    # 1. 仅在躯干中心填极小暗核（防止四肢折叠处漏出 1px 透洞，绝不突出成圆盘！）
    ld = ImageDraw.Draw(local)
    ld.ellipse((cx - 10, cy - 9, cx + 10, cy + 9), fill=COL_COAT_DARK)

    # 2. 紧贴脊背卷起的风衣下摆弧线
    coat_wrap = xform(coat_src, pivot=(44, 58), dx=6, dy=-12, angle_deg=-52, sx=0.72, sy=0.78)
    local.alpha_composite(coat_wrap)

    # 3. 双腿紧抱缩进腹前
    leg_tuck = xform(leg_src, pivot=(46, 56), dx=1, dy=-10, angle_deg=-64, sx=0.84, sy=0.76)
    local.alpha_composite(leg_tuck)

    # 4. 拱起肩背的战术胸甲
    torso_tuck = xform(torso_src, pivot=(46, 44), dx=-2, dy=4, angle_deg=32, sx=0.96, sy=0.86)
    local.alpha_composite(torso_tuck)

    # 5. 低扣兜帽头盔（护目镜反光清晰！）
    head_tuck = xform(head_src, pivot=(48, 26), dx=8, dy=15, angle_deg=50, sx=0.96, sy=0.96)
    local.alpha_composite(head_tuck)

    rotated = xform(
        local,
        pivot=(cx, cy),
        dx=center[0] - cx,
        dy=center[1] - cy,
        angle_deg=angle_deg,
        sx=squash_x,
        sy=squash_y,
    )
    rotated = add_outline(rotated, COL_OUTLINE)

    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    draw_dust(canvas, dust_puffs)
    canvas.alpha_composite(rotated)
    draw_dual_scarf(canvas, scarf_main, scarf_sub)
    return canvas


def build_roll_sheet():
    head = load_layer(LAYERS_RUN, "Head_f00.png")
    torso = load_layer(LAYERS_RUN, "Torso_f00.png")
    coat = load_layer(LAYERS_RUN, "CoatTail_f00.png")
    fleg_run = load_layer(LAYERS_RUN, "FrontLeg_f00.png")
    bleg_run = load_layer(LAYERS_RUN, "BackLeg_f00.png")
    fleg_tuck = load_layer(LAYERS_RUN, "FrontLeg_f03.png")
    fleg_land = load_layer(LAYERS_RUN, "FrontLeg_f01.png")
    bleg_land = load_layer(LAYERS_RUN, "BackLeg_f01.png")

    frames = []

    # F0: 蓄势低姿前扑（衣摆严守 y<=89，双飘带高扬！）
    f0 = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    draw_dust(f0, [(22, 88, 5, 2), (14, 87, 3, 2)])
    f0.alpha_composite(xform(coat, (44, 58), dx=-6, dy=6, angle_deg=-30, sx=1.02, sy=0.88))
    f0.alpha_composite(xform(bleg_run, (46, 56), dx=-7, dy=9, angle_deg=14, sx=0.98, sy=0.86))
    f0.alpha_composite(xform(fleg_run, (48, 56), dx=2, dy=11, angle_deg=-10, sx=0.95, sy=0.84))
    f0.alpha_composite(xform(torso, (46, 44), dx=6, dy=12, angle_deg=34, sx=1.0, sy=0.94))
    f0.alpha_composite(xform(head, (48, 26), dx=16, dy=18, angle_deg=26))
    draw_dual_scarf(
        f0,
        main_ctrl=[(52, 43), (36, 36), (20, 32), (6, 34)],
        sub_ctrl=[(50, 46), (34, 43), (19, 44), (9, 48)],
    )
    frames.append(add_outline(f0))

    # F1: 团身扣肩入滚
    frames.append(draw_tuck_roll(
        head, torso, coat, fleg_tuck,
        center=(52, 69),
        angle_deg=92,
        squash_x=1.08,
        squash_y=0.92,
        scarf_main=[(54, 55), (38, 44), (20, 48), (11, 64)],
        scarf_sub=[(50, 58), (34, 52), (20, 60), (16, 74)],
        dust_puffs=[(34, 89, 5, 2), (24, 88, 3, 2)],
    ))

    # F2: 倒悬背滚峰值（双飘带化作炽烈余烬旋弧！）
    frames.append(draw_tuck_roll(
        head, torso, coat, fleg_tuck,
        center=(50, 71),
        angle_deg=194,
        squash_x=1.12,
        squash_y=0.88,
        scarf_main=[(62, 62), (56, 44), (26, 44), (20, 76)],
        scarf_sub=[(58, 65), (48, 52), (30, 56), (28, 82)],
        dust_puffs=[(46, 89, 6, 2), (31, 88, 4, 2)],
    ))

    # F3: 滚转翻正展腿
    frames.append(draw_tuck_roll(
        head, torso, coat, fleg_tuck,
        center=(50, 68),
        angle_deg=288,
        squash_x=1.03,
        squash_y=0.97,
        scarf_main=[(44, 55), (30, 56), (18, 68), (10, 80)],
        scarf_sub=[(46, 59), (34, 65), (24, 76), (18, 84)],
        dust_puffs=[(54, 89, 5, 2), (39, 89, 3, 2)],
    ))

    # F4: 战术单膝缓冲着地
    f4 = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    draw_dust(f4, [(64, 89, 6, 2), (72, 88, 3, 2), (34, 89, 4, 2)])
    f4.alpha_composite(xform(coat, (44, 58), dx=-5, dy=7, angle_deg=-24, sx=1.04, sy=0.88))
    f4.alpha_composite(xform(bleg_run, (46, 56), dx=-9, dy=10, angle_deg=18, sx=0.96, sy=0.84))
    f4.alpha_composite(xform(fleg_run, (48, 56), dx=6, dy=11, angle_deg=-14, sx=0.96, sy=0.82))
    f4.alpha_composite(xform(torso, (46, 44), dx=3, dy=12, angle_deg=20, sx=1.0, sy=0.94))
    f4.alpha_composite(xform(head, (48, 26), dx=8, dy=14, angle_deg=12))
    draw_dual_scarf(
        f4,
        main_ctrl=[(48, 44), (32, 46), (18, 54), (6, 62)],
        sub_ctrl=[(47, 48), (33, 54), (21, 63), (12, 70)],
    )
    frames.append(add_outline(f4))

    # F5: 起身顺势回位戒备（稳稳踩平地面基线 y=90！）
    f5 = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    draw_dust(f5, [(65, 89, 3, 2)])
    f5.alpha_composite(xform(coat, (44, 58), dx=-2, dy=2, angle_deg=-10, sx=1.02, sy=0.96))
    f5.alpha_composite(xform(bleg_land, (46, 56), dx=-5, dy=-2, angle_deg=12, sx=1.0, sy=0.96))
    f5.alpha_composite(xform(fleg_land, (48, 56), dx=4, dy=-2, angle_deg=-6, sx=1.0, sy=0.96))
    f5.alpha_composite(xform(torso, (46, 44), dx=1, dy=3, angle_deg=7))
    f5.alpha_composite(xform(head, (48, 26), dx=3, dy=4, angle_deg=4))
    draw_dual_scarf(
        f5,
        main_ctrl=[(44, 36), (30, 39), (17, 45), (6, 48)],
        sub_ctrl=[(43, 39), (30, 45), (18, 53), (9, 57)],
    )
    frames.append(add_outline(f5))

    sheet = Image.new("RGBA", (W * len(frames), H), (0, 0, 0, 0))
    for i, fr in enumerate(frames):
        sheet.paste(fr, (i * W, 0), fr)
    sheet.save(OUT_SHEET)

    run_sheet = Image.open(ROOT / "Assets" / "Sprites" / "Player" / "Rig" / "hero_body_run8.png").convert("RGBA")
    idle_sheet = Image.open(ROOT / "Assets" / "Sprites" / "Player" / "Rig" / "hero_body_idle6.png").convert("RGBA")

    strip = Image.new("RGBA", (W * 8, H + 10), (24, 20, 34, 255))
    dr = ImageDraw.Draw(strip)
    dr.line([(0, GROUND_Y), (W * 8, GROUND_Y)], fill=(86, 62, 98, 255))
    strip.paste(run_sheet.crop((0, 0, W, H)), (0, 0), run_sheet.crop((0, 0, W, H)))
    for i, fr in enumerate(frames):
        strip.paste(fr, ((i + 1) * W, 0), fr)
    strip.paste(idle_sheet.crop((0, 0, W, H)), (7 * W, 0), idle_sheet.crop((0, 0, W, H)))

    strip.resize((strip.width * 2, strip.height * 2), Image.NEAREST).save(PREVIEW)
    print("OK! Saved refined hero_body_roll6.png and preview:", PREVIEW)


if __name__ == "__main__":
    build_roll_sheet()
