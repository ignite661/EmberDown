"""
EmberDown Act I 古墓庭院 32-bit 精雕玄武石砖与周边石材资产正式生产脚本（Style B1 定版）：
全部资产统一采用冷峻玄武黑曜 8 阶色板（严格对齐背景 graveyard / mountains，低饱和稳重不抢战斗焦点）：
1. road_25d_tile.png (512x232): 水平无缝 2.5D 古墓宽大石板地坪（阶梯岩层剥落、横向沉积肌理、阴刻残框、崩裂纹、碎石崩坑）
2. road_25d_normal.png (512x232): 配套高精度像素法线图（绑定 CanvasTexture 联动 4 盏摇曳 PointLight2D 火盆实时照明）
3. iron_fence_tile.png (128x46): 北缘风化哥特矮石墙 + 雕刻石柱 + 熟铁尖矛围栏
4. side_wall_tile.png (26x232): 庭院左右自然阶梯砌石侧壁（彻底替代纯色 ColorRect）
5. brazier_stand.png (36x14): 低矮厚实的 32-bit 哥特玄武石火盆台座（专供承接 brazier_flame.res 自带三脚铜铁火盆）
6. lock_gate.png (24x196): 同色板重型余烬铁艺尖刺栅栏门（兼容经典走廊模式）
7. floor_decal_0..3.png: 4 种房间种子随机地表贴花（碎石小堆、风化星形裂纹、暗青枯苔簇、残破焦土小坑）
"""

import math
import random
from pathlib import Path
import numpy as np
from scipy.ndimage import gaussian_filter
from PIL import Image

OUT_DIR = Path(r"d:\Godot\GodotProject\EmberDown\Assets\Sprites\Environment\Cemetery")
OUT_DIR.mkdir(parents=True, exist_ok=True)


def hex2rgb(h: str):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


BAYER4 = (
    np.array(
        [
            [0, 8, 2, 10],
            [12, 4, 14, 6],
            [3, 11, 1, 9],
            [15, 7, 13, 5],
        ],
        dtype=np.float32,
    )
    / 16.0
    - 0.5
)

# Style B1 · 精雕玄武石板定版色板
C_GROUT = hex2rgb("#040416")
SOIL_RAMP = [
    hex2rgb("#070818"),
    hex2rgb("#0f1226"),
    hex2rgb("#181e36"),
    hex2rgb("#242c48"),
]
STONE_RAMP = [
    hex2rgb("#0c0f22"),  # 0: 最深石影
    hex2rgb("#141930"),  # 1: 深玄武暗面
    hex2rgb("#1d2440"),  # 2: 主石暗中调
    hex2rgb("#273052"),  # 3: 主石中调
    hex2rgb("#344068"),  # 4: 迎光凿面 / 磨损亮面
    hex2rgb("#475582"),  # 5: 石缘倒角 / 剥落亮刃
    hex2rgb("#6273a0"),  # 6: 锐利冷银崩口 / 路缘高光
    hex2rgb("#8598c4"),  # 7: 极少 1px 冰冷晶面反光点睛
]
MOSS_RAMP = [
    hex2rgb("#0a1922"),
    hex2rgb("#112830"),
    hex2rgb("#1a3a3d"),
    hex2rgb("#29504c"),
]
IRON_RAMP = [
    hex2rgb("#070816"),
    hex2rgb("#151a2e"),
    hex2rgb("#2e3654"),
    hex2rgb("#56648a"),
]
EMBER_LO = (166, 38, 22, 255)
EMBER_MID = (232, 92, 30, 255)
EMBER_HI = (255, 198, 72, 255)


def make_wrap_noise(h: int, w: int, sigma_y: float, sigma_x: float, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    raw = rng.standard_normal((h, w)).astype(np.float32)
    sm = gaussian_filter(raw, sigma=(sigma_y, sigma_x), mode=("reflect", "wrap"))
    mn, mx = sm.min(), sm.max()
    if mx - mn < 1e-6:
        return np.full((h, w), 0.5, dtype=np.float32)
    return (sm - mn) / (mx - mn)


def make_road_25d_and_normal(seed: int = 202612):
    W, H = 512, 232
    rng = random.Random(seed)

    n_macro = make_wrap_noise(H, W, 8.5, 15.0, seed + 1)
    n_flake = make_wrap_noise(H, W, 2.2, 4.4, seed + 11)
    n_strata = make_wrap_noise(H, W, 1.3, 5.2, seed + 17)
    n_grain = make_wrap_noise(H, W, 1.6, 2.0, seed + 22)
    n_micro = make_wrap_noise(H, W, 0.80, 0.95, seed + 33)
    n_moss = make_wrap_noise(H, W, 2.8, 4.0, seed + 44)
    bayer_tiled = np.tile(BAYER4, (H // 4 + 1, W // 4 + 1))[:H, :W]

    sr = STONE_RAMP
    mr = MOSS_RAMP

    height = np.zeros((H, W), dtype=np.float32)
    rgb = np.zeros((H, W, 3), dtype=np.uint8)
    is_slab = np.zeros((H, W), dtype=bool)
    slab_id_map = np.full((H, W), -1, dtype=np.int32)

    # 1. 底层深色焦土底床
    soil_val = n_flake * 2.1 + n_micro * 0.9 + bayer_tiled * 0.32
    soil_idx = np.clip(np.round(soil_val).astype(np.int32), 0, 3)
    for idx in range(4):
        rgb[soil_idx == idx] = SOIL_RAMP[idx]
    height[:, :] = 0.08 + n_flake * 0.14

    # 2. 2.5D 宽大透视古墓石板排布（完美覆盖 228px 宽庭院 + 4px 缓冲，零竖向穿帮）
    rows = [
        {"y0": 0,   "y1": 12,  "w_choices": [36, 48, 40, 56], "is_curb": True,  "is_south": False},
        {"y0": 16,  "y1": 31,  "w_choices": [36, 46, 56, 42], "is_curb": False, "is_south": False},
        {"y0": 31,  "y1": 49,  "w_choices": [42, 54, 66, 48], "is_curb": False, "is_south": False},
        {"y0": 49,  "y1": 70,  "w_choices": [50, 62, 76, 56], "is_curb": False, "is_south": False},
        {"y0": 70,  "y1": 94,  "w_choices": [56, 70, 84, 62], "is_curb": False, "is_south": False},
        {"y0": 94,  "y1": 121, "w_choices": [64, 78, 94, 70], "is_curb": False, "is_south": False},
        {"y0": 121, "y1": 151, "w_choices": [70, 86, 104, 76],"is_curb": False, "is_south": False},
        {"y0": 151, "y1": 184, "w_choices": [76, 94, 114, 84],"is_curb": False, "is_south": False},
        {"y0": 184, "y1": 218, "w_choices": [84, 104, 124, 92],"is_curb": False, "is_south": False},
        {"y0": 218, "y1": 228, "w_choices": [56, 72, 64, 48], "is_curb": False, "is_south": True},
    ]

    ruin_centers = [
        (114, 43, 30, 14),
        (378, 156, 38, 17),
        (246, 198, 32, 14),
    ]

    def ruin_factor(px, py):
        best = 0.0
        for cx, cy, rx, ry in ruin_centers:
            dx = min(abs(px - cx), W - abs(px - cx)) / float(max(1, rx))
            dy = abs(py - cy) / float(max(1, ry))
            d = 0.55 * (dx + dy) + 0.45 * max(dx, dy)
            if d < 1.0:
                best = max(best, 1.0 - d)
        return best

    row_top_jitter = {}
    for r_idx, r in enumerate(rows):
        if r["is_curb"] or r["is_south"]:
            row_top_jitter[r_idx] = np.zeros(W, dtype=np.int32)
        else:
            wave = np.round((n_macro[min(H - 1, r["y0"]), :] - 0.5) * 1.5).astype(np.int32)
            row_top_jitter[r_idx] = np.clip(wave, -1, 1)

    slab_meta = []
    cur_slab_id = 0
    flaking_strength = 0.72

    for r_idx, r in enumerate(rows):
        y0_base, y1_base = r["y0"], r["y1"]
        rh = y1_base - y0_base

        widths = []
        rem = W
        choices = r["w_choices"]
        while rem > 0:
            if rem <= max(choices) + min(choices) // 2:
                if rem >= min(choices):
                    widths.append(rem)
                    rem = 0
                else:
                    widths[-1] += rem
                    rem = 0
            else:
                cw = rng.choice(choices)
                if rem - cw < min(choices):
                    cw = rem // 2
                widths.append(cw)
                rem -= cw

        cur_x = (r_idx * 37 + rng.randint(0, 19)) % W

        for sw in widths:
            sid = cur_slab_id
            cur_slab_id += 1

            sub_split_x = -1
            if not r["is_curb"] and not r["is_south"] and sw >= 76 and rng.random() < 0.36:
                sub_split_x = rng.randint(sw // 3, (sw * 2) // 3)

            depth_t = (y0_base + y1_base) * 0.5 / H
            vignette = -0.52 * ((depth_t - 0.48) / 0.52) ** 2 + 0.16
            slab_bias = rng.uniform(-0.38, 0.38) + vignette
            if r["is_curb"]:
                slab_bias = rng.uniform(0.25, 0.55)
            elif r["is_south"]:
                slab_bias = rng.uniform(-0.42, -0.05)

            chip_tl = rng.choices([1, 2, 3, 4], weights=[3, 4, 2, 1])[0]
            chip_tr = rng.choices([1, 2, 3, 4], weights=[3, 4, 2, 1])[0]
            chip_bl = rng.choices([1, 2, 3], weights=[4, 4, 2])[0]
            chip_br = rng.choices([1, 2, 3], weights=[4, 4, 2])[0]
            if r["is_curb"]:
                chip_tl = min(chip_tl, 2)
                chip_tr = min(chip_tr, 2)

            top_notches = []
            if not r["is_south"]:
                for _ in range(rng.randint(1, 2)):
                    nx_p = rng.randint(6, max(7, sw - 8))
                    nw_p = rng.randint(2, 5)
                    nd_p = rng.choice([1, 1, 2])
                    top_notches.append((nx_p, nx_p + nw_p, nd_p))

            hi_segments = np.zeros(sw, dtype=bool)
            if r["is_curb"]:
                hi_segments[:] = True
                for _ in range(2):
                    bx = rng.randint(2, max(3, sw - 5))
                    hi_segments[bx:bx + rng.randint(2, 5)] = False
            else:
                for _ in range(rng.randint(2, 4)):
                    bx = rng.randint(2, max(3, sw - 6))
                    bw = rng.randint(max(5, sw // 6), max(9, sw // 3))
                    hi_segments[bx:min(sw - 2, bx + bw)] = True

            v_shift_l, v_shift_r = [0] * (rh + 4), [0] * (rh + 4)
            cl_v, cr_v = 0, 0
            for k in range(rh + 4):
                if rng.random() < 0.22:
                    cl_v = rng.choice([0, 1])
                if rng.random() < 0.22:
                    cr_v = rng.choice([-1, 0])
                v_shift_l[k], v_shift_r[k] = cl_v, cr_v

            flake_lo = rng.uniform(0.28, 0.37)
            flake_hi = rng.uniform(0.66, 0.76)
            has_inlay = (not r["is_curb"] and not r["is_south"] and rh >= 18 and sw >= 48 and rng.random() < 0.38)
            inlay_keep_top = (rng.randint(4, sw // 2), rng.randint(sw // 2, sw - 5))
            inlay_keep_bot = (rng.randint(4, sw // 2), rng.randint(sw // 2, sw - 5))
            inlay_keep_l = rng.random() < 0.55
            inlay_keep_r = rng.random() < 0.45

            for ly in range(-1, rh + 2):
                py = y0_base + ly
                if py < 0 or py >= H:
                    continue
                for lx in range(0, sw):
                    px = (cur_x + lx) % W
                    top_j = row_top_jitter[r_idx][px]
                    bot_j = row_top_jitter[r_idx + 1][px] if (r_idx + 1) in row_top_jitter else 0
                    eff_y0 = y0_base + top_j + (0 if r["is_curb"] else 1)
                    eff_y1 = y1_base + bot_j
                    eff_x0 = 1 + v_shift_l[max(0, min(len(v_shift_l) - 1, ly + 1))]
                    eff_x1 = sw - 1 + v_shift_r[max(0, min(len(v_shift_r) - 1, ly + 1))]

                    for n0, n1, nd in top_notches:
                        if n0 <= lx < n1:
                            eff_y0 += nd

                    if py < eff_y0 or py >= eff_y1 or lx < eff_x0 or lx >= eff_x1:
                        continue

                    if not r["is_curb"] and not r["is_south"]:
                        rf = ruin_factor(px, py)
                        if rf > 0.0 and (rf + (n_flake[py, px] - 0.44) * 0.78) > 0.47:
                            continue

                    if sub_split_x > 0:
                        split_wiggle = int(round((n_micro[py, px] - 0.5) * 2.0))
                        if lx == sub_split_x + split_wiggle:
                            rgb[py, px] = C_GROUT
                            height[py, px] = 0.12
                            continue

                    dy_top = py - eff_y0
                    dy_bot = (eff_y1 - 1) - py
                    dx_l = lx - eff_x0
                    dx_r = (eff_x1 - 1) - lx

                    if dx_l + dy_top < chip_tl or dx_r + dy_top < chip_tr:
                        continue
                    if dx_l + dy_bot < chip_bl or dx_r + dy_bot < chip_br:
                        continue

                    fv = n_flake[py, px]
                    fv_above = n_flake[max(0, py - 1), px]
                    fv_below = n_flake[min(H - 1, py + 1), px]
                    gv = (n_grain[py, px] - 0.5) * 1.10
                    mc = (n_macro[py, px] - 0.5) * 1.05
                    mi = (n_micro[py, px] - 0.5) * 0.55
                    dith = bayer_tiled[py, px] * 0.18

                    layer_delta = 0.0
                    h_layer = 0.74
                    if fv < flake_lo:
                        layer_delta = -0.82 * flaking_strength
                        h_layer = 0.56
                        if fv_above >= flake_lo:
                            layer_delta -= 0.75 * flaking_strength
                            h_layer -= 0.12
                    elif fv > flake_hi:
                        layer_delta = 0.58 * flaking_strength
                        h_layer = 0.86
                        if fv_above <= flake_hi:
                            layer_delta += 0.95 * flaking_strength
                            h_layer -= 0.08
                        elif fv_below <= flake_hi:
                            layer_delta -= 0.68 * flaking_strength
                    else:
                        if fv_above < flake_lo:
                            layer_delta += 0.88 * flaking_strength
                            h_layer -= 0.08

                    strata_d = (n_strata[py, px] - 0.5) * 0.95
                    speck = 0.48 if (n_micro[py, px] > 0.80 and n_grain[py, px] > 0.55) else (-0.42 if (n_micro[py, px] < 0.18 and n_grain[py, px] < 0.46) else 0.0)

                    level = 2.35 + slab_bias + layer_delta + mc * 0.72 + gv * 0.65 + strata_d * 0.55 + mi * 0.35 + speck + dith
                    h_val = h_layer + gv * 0.06 + strata_d * 0.04 + mi * 0.04

                    is_corner_bevel = (
                        (dx_l + dy_top == chip_tl and chip_tl >= 2)
                        or (dx_r + dy_top == chip_tr and chip_tr >= 2)
                    )
                    if dy_top == 0:
                        if r["is_curb"]:
                            level += 2.25 if hi_segments[lx] else 0.70
                            h_val -= 0.22
                        else:
                            level += 1.55 if hi_segments[lx] else 0.28
                            h_val -= 0.16
                        if hi_segments[lx] and n_micro[py, px] > 0.78 and (lx % 3 == 0):
                            level += 1.05
                    elif dy_top == 1 and hi_segments[lx] and (r["is_curb"] or n_grain[py, px] > 0.52):
                        level += 0.62
                        h_val -= 0.07
                    elif dy_bot == 0:
                        level -= 1.15 if not r["is_curb"] else 1.50
                        h_val -= 0.20
                    elif dy_bot == 1 and rh >= 22 and n_grain[py, px] < 0.45:
                        level -= 0.42

                    if is_corner_bevel:
                        level += 1.10
                        h_val -= 0.14

                    if dx_l == 0 and dy_top > 0 and dy_bot > 0:
                        level += 0.65 if n_micro[py, px] > 0.40 else 0.18
                        h_val -= 0.10
                    elif dx_r == 0 and dy_bot > 0:
                        level -= 0.78
                        h_val -= 0.14

                    if has_inlay and not is_corner_bevel:
                        in_pad = 3 if rh < 24 else 4
                        on_top_groove = (dy_top == in_pad and inlay_keep_top[0] <= lx <= inlay_keep_top[1] and dx_l >= in_pad and dx_r >= in_pad)
                        on_bot_groove = (dy_bot == in_pad and inlay_keep_bot[0] <= lx <= inlay_keep_bot[1] and dx_l >= in_pad and dx_r >= in_pad)
                        on_l_groove = (inlay_keep_l and dx_l == in_pad and in_pad <= dy_top <= rh - in_pad - 3 and (py % 5 != 0))
                        on_r_groove = (inlay_keep_r and dx_r == in_pad and in_pad <= dy_top <= rh - in_pad - 3 and (py % 4 != 0))
                        if on_top_groove or on_bot_groove or on_l_groove or on_r_groove:
                            level -= 1.35
                            h_val -= 0.26
                        elif (dy_top == in_pad + 1 and inlay_keep_top[0] <= lx <= inlay_keep_top[1] and dx_l >= in_pad and dx_r >= in_pad) or (
                            dy_bot == in_pad - 1 and inlay_keep_bot[0] <= lx <= inlay_keep_bot[1] and dx_l >= in_pad and dx_r >= in_pad
                        ):
                            level += 0.72

                    max_idx = 7 if (r["is_curb"] or dy_top == 0 or is_corner_bevel) else 5
                    idx = max(0, min(max_idx, int(round(level))))
                    rgb[py, px] = sr[idx]
                    height[py, px] = max(0.22, min(1.0, h_val))
                    is_slab[py, px] = True
                    slab_id_map[py, px] = sid

            slab_meta.append((sid, cur_x, sw, y0_base + 2, y1_base - 2, r["is_curb"], r["is_south"]))
            cur_x = (cur_x + sw) % W

    # 3. 石板缝隙暗影收口
    slab_dil = (
        np.roll(is_slab, 1, axis=0)
        | np.roll(is_slab, -1, axis=0)
        | np.roll(is_slab, 1, axis=1)
        | np.roll(is_slab, -1, axis=1)
    )
    seam_mask = (~is_slab) & slab_dil
    rgb[seam_mask] = C_GROUT
    height[seam_mask] = 0.03

    # 4. 北墙路缘下方立面 + 墙根投影
    for px in range(W):
        rgb[12, px] = sr[1] if n_flake[12, px] > 0.45 else sr[0]
        height[12, px] = 0.36
        rgb[13, px] = C_GROUT
        height[13, px] = 0.05
        rgb[14, px] = C_GROUT if n_flake[14, px] < 0.62 else SOIL_RAMP[1]
        height[14, px] = 0.06
        rgb[15, px] = SOIL_RAMP[2] if n_micro[15, px] > 0.58 else (SOIL_RAMP[1] if n_flake[15, px] > 0.42 else C_GROUT)
        height[15, px] = 0.10

    # 5. 南沿深暗收边
    for py in range(227, H):
        rgb[py, :] = C_GROUT
        height[py, :] = 0.02

    # 6. 风化裂纹 + 下沿迎光亮刃
    for (sid, sx, sw, cy0, cy1, is_curb, is_south) in slab_meta:
        if is_south or cy1 <= cy0 + 3:
            continue
        if rng.random() > (0.58 if is_curb else 0.46):
            continue

        is_star = (not is_curb and sw >= 60 and rng.random() < 0.24)
        branches = []
        if is_star:
            cx0 = sx + rng.randint(10, sw - 10)
            cy_mid = rng.randint(cy0 + 3, max(cy0 + 4, cy1 - 4))
            for ddx, ddy in [(-1, -1), (1, 0), (0, 1), (-1, 1)][:rng.randint(3, 4)]:
                branches.append((cx0, cy_mid, ddx, ddy, rng.randint(4, 9)))
        else:
            from_top = rng.random() < 0.62
            cx0 = sx + rng.randint(5, max(6, sw - 6))
            cy_start = cy0 if from_top else cy1 - 1
            dy_dir = 1 if from_top else -1
            dx_dir = rng.choice([-1, 1])
            branches.append((cx0, cy_start, dx_dir, dy_dir, rng.randint(6, min(20, (cy1 - cy0) + 8))))

        pts = []
        for (bx, by, ddx, ddy, steps) in branches:
            cx, cy = bx, by
            for st in range(steps):
                wx = cx % W
                if cy0 <= cy < cy1 and slab_id_map[cy, wx] == sid:
                    pts.append((wx, cy))
                    if not is_star and st == steps // 2 and rng.random() < 0.45:
                        fx, fy = (cx - ddx) % W, cy + ddy
                        for _ in range(rng.randint(2, 5)):
                            if cy0 <= fy < cy1 and slab_id_map[fy, fx] == sid:
                                pts.append((fx, fy))
                            fx = (fx + rng.choice([-1, 0, 1])) % W
                            fy += ddy if rng.random() < 0.65 else 0
                if rng.random() < 0.68:
                    cx += ddx
                if rng.random() < 0.60:
                    cy += ddy

        for (wx, wy) in pts:
            if wy + 1 < H and slab_id_map[wy + 1, wx] == sid:
                cur_c = tuple(rgb[wy + 1, wx])
                if cur_c in sr:
                    ci = sr.index(cur_c)
                    rgb[wy + 1, wx] = sr[min(6, ci + 1)]
        for (wx, wy) in pts:
            rgb[wy, wx] = C_GROUT if rng.random() < 0.78 else sr[0]
            height[wy, wx] = 0.10

    # 7. 立体多面体崩碎石块与小石砾
    def draw_pebble(px0, py0, pw, ph):
        for dy_p in range(ph):
            for dx_p in range(pw):
                tx = (px0 + dx_p) % W
                ty = py0 + dy_p
                if ty <= 12 or ty >= H - 6:
                    continue
                if dy_p == 0 and dx_p == 0:
                    rgb[ty, tx] = sr[5]
                elif dy_p == 0:
                    rgb[ty, tx] = sr[4]
                elif dy_p == ph - 1 and dx_p == pw - 1:
                    rgb[ty, tx] = sr[0]
                else:
                    rgb[ty, tx] = sr[2]
                height[ty, tx] = 0.62 if dy_p == 0 else 0.42
        if py0 + ph < H - 5:
            for dx_p in range(pw):
                tx = (px0 + dx_p) % W
                if not is_slab[py0 + ph, tx]:
                    rgb[py0 + ph, tx] = C_GROUT

    for cx, cy, rx, ry in ruin_centers:
        for _ in range(11):
            px = (cx + rng.randint(-rx + 3, rx - 3)) % W
            py = max(18, min(H - 12, cy + rng.randint(-ry + 2, ry - 2)))
            if not is_slab[py, px]:
                draw_pebble(px, py, rng.randint(2, 5), rng.randint(2, 3))
        for _ in range(8):
            px = (cx + rng.randint(-rx - 6, rx + 6)) % W
            py = max(18, min(H - 10, cy + rng.randint(-ry - 4, ry + 4)))
            rgb[py, px] = sr[5]
            if py + 1 < H:
                rgb[py + 1, px] = sr[0]
            height[py, px] = 0.88

    for _ in range(22):
        px = rng.randint(0, W - 1)
        py = rng.randint(15, 26) if rng.random() < 0.55 else rng.randint(28, H - 14)
        if not is_slab[py, px]:
            draw_pebble(px, py, rng.randint(2, 3), 2)

    # 8. 克制的暗青枯苔
    moss_dens = 0.22
    for py in range(1, H - 5):
        edge_bias = 0.0
        if py < 34:
            edge_bias = (34 - py) / 34.0 * 0.42
        elif py > 198:
            edge_bias = (py - 198) / 32.0 * 0.22
        for px in range(W):
            rf = ruin_factor(px, py)
            near_gap = (not is_slab[py, px]) or (not is_slab[max(0, py - 1), px])
            if not near_gap and rf < 0.30:
                continue
            m_val = n_moss[py, px] + edge_bias + rf * 0.22 - (1.0 - moss_dens) * 0.28
            if m_val > 0.80:
                mc = mr[3] if (m_val > 0.96 and n_micro[py, px] > 0.56) else (mr[2] if m_val > 0.89 else (mr[1] if m_val > 0.84 else mr[0]))
                rgb[py, px] = mc
                height[py, px] = max(height[py, px], 0.44)

    # 9. 生成 Godot 4 2D NormalMap (RGB Tangent Space，注意 Godot 2D Y 向上为正时顶部斜坡受北墙火光需正确朝向)
    # Godot 4 CanvasTexture NormalMap: +X=右(R>128), +Y=下(G<128表示法线朝上/北墙火盆方向!), +Z=屏外(B>128)
    h_smooth = gaussian_filter(height, sigma=0.45, mode=("reflect", "wrap"))
    dx = (np.roll(h_smooth, -1, axis=1) - np.roll(h_smooth, 1, axis=1)) * 0.5
    dy = np.zeros_like(h_smooth)
    dy[1:-1, :] = (h_smooth[2:, :] - h_smooth[:-2, :]) * 0.5
    strength = 3.2
    nx = -dx * strength
    ny = -dy * strength
    nz = np.ones_like(h_smooth)
    nlen = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    nmap = np.zeros((H, W, 3), dtype=np.uint8)
    nmap[:, :, 0] = np.clip((nx / nlen * 0.5 + 0.5) * 255.0, 0, 255).astype(np.uint8)
    nmap[:, :, 1] = np.clip((ny / nlen * 0.5 + 0.5) * 255.0, 0, 255).astype(np.uint8)
    nmap[:, :, 2] = np.clip((nz / nlen * 0.5 + 0.5) * 255.0, 0, 255).astype(np.uint8)

    Image.fromarray(rgb, mode="RGB").convert("RGBA").save(OUT_DIR / "road_25d_tile.png")
    Image.fromarray(nmap, mode="RGB").convert("RGBA").save(OUT_DIR / "road_25d_normal.png")


def make_iron_fence():
    W, H = 128, 46
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    px = img.load()
    sr, ir = STONE_RAMP, IRON_RAMP
    outline = C_GROUT + (255,)
    rng = random.Random(707)

    def put(x, y, c):
        if 0 <= x < W and 0 <= y < H:
            px[x, y] = c if len(c) == 4 else c + (255,)

    wall_rows = [(31, 37, [16, 20, 14, 18, 22, 16, 22], 0), (38, 45, [20, 16, 22, 14, 18, 20, 18], 8)]
    for (y0, y1, ws, off) in wall_rows:
        cx = off
        for bw in ws:
            base_i = rng.choice([1, 2, 2, 3])
            for y in range(y0, y1 + 1):
                for lx in range(bw):
                    x = (cx + lx) % W
                    if y == y0 or y == y1 or lx == 0:
                        put(x, y, outline)
                    elif y == y0 + 1:
                        put(x, y, sr[6] if (lx % 6 == 1) else (sr[5] if (lx % 5 != 0) else sr[3]))
                    elif y == y1 - 1:
                        put(x, y, sr[0])
                    elif lx == 1:
                        put(x, y, sr[min(5, base_i + 2)])
                    elif lx == bw - 1:
                        put(x, y, sr[max(0, base_i - 1)])
                    else:
                        put(x, y, sr[base_i + (1 if (lx + y) % 5 == 0 else 0)])
            if rng.random() < 0.55:
                kx = (cx + rng.randint(4, max(5, bw - 4))) % W
                for ky in range(y0 + 1, min(y1, y0 + 5)):
                    put((kx + (ky % 2)) % W, ky, outline)
                    put((kx + (ky % 2) + 1) % W, ky, sr[4])
            cx = (cx + bw) % W

    for y_bar in (15, 26):
        for x in range(W):
            put(x, y_bar - 1, outline)
            put(x, y_bar, ir[2] if (x % 7 != 0) else ir[3])
            put(x, y_bar + 1, ir[1])
            put(x, y_bar + 2, outline)

    for x in range(16, W - 4, 12):
        for y in range(9, 32):
            put(x - 1, y, outline)
            put(x, y, ir[2] if (y % 4 != 0) else ir[1])
            put(x + 1, y, ir[0])
            put(x + 2, y, outline)
        spear = [
            (0, 1, ir[3]),
            (-1, 2, outline), (0, 2, ir[3]), (1, 2, outline),
            (-1, 3, ir[2]), (0, 3, ir[3]), (1, 3, ir[1]),
            (-2, 4, outline), (-1, 4, ir[2]), (0, 4, ir[3]), (1, 4, ir[1]), (2, 4, outline),
            (-2, 5, ir[1]), (-1, 5, ir[2]), (0, 5, ir[2]), (1, 5, ir[1]), (2, 5, outline),
            (-1, 6, outline), (0, 6, ir[2]), (1, 6, ir[0]),
            (-1, 7, ir[1]), (0, 7, ir[2]), (1, 7, ir[0]),
            (-2, 8, outline), (-1, 8, ir[2]), (0, 8, ir[3]), (1, 8, ir[1]), (2, 8, outline),
        ]
        for dx, dy, col in spear:
            put(x + dx, dy, col)

    for y in range(8, H):
        for x in range(0, 14):
            if x == 0 or x == 13:
                put(x, y, outline)
            elif x == 1:
                put(x, y, sr[5] if y % 3 != 0 else sr[4])
            elif x == 2:
                put(x, y, sr[6] if y % 5 == 0 else sr[5])
            elif x in (3, 4):
                put(x, y, sr[3] if (y + x) % 4 != 0 else sr[2])
            elif x in (5, 6, 7):
                put(x, y, sr[2] if y % 3 != 0 else sr[1])
            elif x in (8, 9, 10):
                put(x, y, sr[1])
            else:
                put(x, y, sr[0])
    for sy in (18, 28, 37):
        for x in range(1, 13):
            put(x, sy, outline)
            put(x, sy + 1, sr[5] if x < 5 else sr[2])
    for y in range(2, 9):
        x_pad = 0 if y in (4, 5) else (1 if y in (3, 6, 7) else 2)
        for x in range(x_pad, 14 - x_pad):
            if y == 2 or y == 8 or x == x_pad or x == 13 - x_pad:
                put(x, y, outline)
            elif y == 3:
                put(x, y, sr[7] if x < 5 else sr[5])
            elif y == 4:
                put(x, y, sr[5] if x < 5 else sr[3])
            elif y == 5:
                put(x, y, sr[3] if x < 7 else sr[1])
            else:
                put(x, y, sr[1] if x < 8 else sr[0])

    img.save(OUT_DIR / "iron_fence_tile.png")


def make_side_wall():
    W, H = 26, 232
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    px = img.load()
    sr = STONE_RAMP
    outline = C_GROUT + (255,)
    rng = random.Random(303)

    y = 0
    row_i = 0
    while y < H:
        bh = rng.randint(15, 24)
        y1 = min(H, y + bh)
        wall_edge = 17 + (row_i % 2) * 2 + rng.choice([-1, 0, 0, 1])
        base_i = rng.choice([1, 2, 2, 3])
        for py in range(y, y1):
            for x in range(0, W):
                if x < wall_edge:
                    if py == y or py == y1 - 1 or x == wall_edge - 1:
                        px[x, py] = outline
                    elif x == wall_edge - 2:
                        px[x, py] = sr[6] if (py - y) < 3 else sr[4]
                    elif x == wall_edge - 3:
                        px[x, py] = sr[3]
                    elif py == y + 1:
                        px[x, py] = sr[min(6, base_i + 2)] if x > 5 else sr[min(4, base_i + 1)]
                    elif x < 4:
                        px[x, py] = sr[0]
                    else:
                        v = base_i + (1 if ((x // 3 + py // 4) % 3 == 0 and x > 6) else 0)
                        px[x, py] = sr[max(0, min(4, v))] + (255,)
                elif x < wall_edge + 6:
                    alpha = int(185 * (1.0 - (x - wall_edge) / 6.0))
                    px[x, py] = C_GROUT + (alpha,)
        y = y1
        row_i += 1
    img.save(OUT_DIR / "side_wall_tile.png")


def make_brazier():
    """生成 36x14 低矮厚实的 32-bit 玄武石火盆石墩基座（专供承接 brazier_flame.res 自带的三脚铜铁火盆，绝不叠第二个碗！）。"""
    W, H = 36, 14
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    px = img.load()
    sr = STONE_RAMP
    out = C_GROUT + (255,)

    def put(x, y, c):
        if 0 <= x < W and 0 <= y < H:
            px[x, y] = c if len(c) == 4 else c + (255,)

    # 1. 底部贴地接触阴影 (y=11..13)
    for x in range(2, 34):
        put(x, 12, C_GROUT + (155,))
        if 4 <= x < 32:
            put(x, 13, C_GROUT + (90,))

    # 2. 下层宽玄武石座 (y=6..11, x=3..32)
    for y in range(6, 12):
        for x in range(3, 33):
            if y in (6, 11) or x in (3, 32):
                put(x, y, out)
            elif y == 7:
                put(x, y, sr[5] if x < 18 else sr[4])
            elif y == 10:
                put(x, y, sr[0])
            elif x < 8:
                put(x, y, sr[3])
            elif x > 27:
                put(x, y, sr[1])
            elif x in (11, 24) and y in (8, 9):
                # 阴刻石雕竖槽细节
                put(x, y, sr[0])
            else:
                put(x, y, sr[2] if (x + y) % 3 != 0 else sr[1])

    # 3. 上层承脚石台面 (y=1..6, x=6..29)
    for y in range(1, 7):
        for x in range(6, 30):
            if y in (1, 6) or x in (6, 29):
                put(x, y, out)
            elif y == 2:
                put(x, y, sr[6] if (x < 17 and x % 4 != 0) else sr[4])
            elif y == 3:
                put(x, y, sr[3] if x < 21 else sr[2])
            elif y == 5:
                put(x, y, sr[0])
            else:
                put(x, y, sr[2] if x < 22 else sr[1])

    # 顶部中央极微弱被火焰映暖的余烬反射石面，让上层铜铁火盆自然融入
    for x in range(12, 24):
        if x % 2 == 0:
            put(x, 2, sr[5])

    img.save(OUT_DIR / "brazier_stand.png")


def make_lock_gate():
    W, H = 24, 196
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    px = img.load()
    ir = IRON_RAMP
    out = C_GROUT + (255,)

    def rect(x0, y0, x1, y1, col):
        for y in range(max(0, y0), min(H, y1 + 1)):
            for x in range(max(0, x0), min(W, x1 + 1)):
                px[x, y] = col if len(col) == 4 else col + (255,)

    rect(2, 0, 6, H - 1, out)
    rect(3, 0, 5, H - 1, ir[1])
    rect(3, 0, 3, H - 1, ir[2])
    rect(17, 0, 21, H - 1, out)
    rect(18, 0, 20, H - 1, ir[1])
    rect(18, 0, 18, H - 1, ir[2])
    rect(9, 0, 14, H - 1, out)
    rect(10, 0, 13, H - 1, ir[1])
    rect(11, 0, 11, H - 1, ir[3])

    for y in range(18, H - 14, 32):
        rect(1, y, 22, y + 5, out)
        rect(2, y + 1, 21, y + 4, ir[2])
        rect(2, y + 1, 21, y + 1, ir[3])
        rect(10, y + 1, 13, y + 4, EMBER_MID)
        rect(11, y + 2, 12, y + 3, EMBER_HI)

    img.save(OUT_DIR / "lock_gate.png")


def make_floor_decals():
    """生成 4 张房间种子随机地表贴花（碎石小堆、风化裂纹、暗青枯苔、风化崩石），彻底打破平铺重复！"""
    sr = STONE_RAMP
    mr = MOSS_RAMP
    out = C_GROUT + (225,)

    # Decal 0: 散落崩碎玄武石块堆 (36x18)
    d0 = Image.new("RGBA", (36, 18), (0, 0, 0, 0))
    px = d0.load()
    rocks = [(5, 7, 5, 3), (12, 10, 4, 3), (18, 6, 6, 4), (25, 11, 4, 2), (10, 4, 3, 2), (28, 7, 3, 2)]
    for rx, ry, rw, rh in rocks:
        for dy in range(rh):
            for dx in range(rw):
                c = sr[5] if (dy == 0 and dx == 0) else (sr[4] if dy == 0 else (sr[0] if dy == rh - 1 and dx == rw - 1 else sr[2]))
                px[rx + dx, ry + dy] = c + (235,)
        for dx in range(rw):
            if ry + rh < 18:
                px[rx + dx, ry + rh] = C_GROUT + (155,)
    d0.save(OUT_DIR / "floor_decal_0.png")

    # Decal 1: 放射状踩碎星形裂纹 (40x22)
    d1 = Image.new("RGBA", (40, 22), (0, 0, 0, 0))
    px = d1.load()
    lines = [
        [(20, 11), (18, 10), (16, 9), (13, 9), (11, 8), (9, 7)],
        [(20, 11), (22, 10), (25, 10), (28, 9), (31, 8), (33, 9)],
        [(20, 11), (19, 13), (17, 15), (15, 16), (13, 17)],
        [(20, 11), (22, 12), (24, 14), (27, 15), (30, 16)],
        [(20, 11), (20, 9), (21, 7), (22, 5), (21, 3)],
        [(16, 9), (15, 11), (13, 12)],
        [(25, 10), (26, 12), (28, 13)],
    ]
    for path in lines:
        for i in range(len(path) - 1):
            x0, y0 = path[i]
            x1, y1 = path[i + 1]
            steps = max(abs(x1 - x0), abs(y1 - y0), 1)
            for s in range(steps + 1):
                x = int(round(x0 + (x1 - x0) * s / steps))
                y = int(round(y0 + (y1 - y0) * s / steps))
                if y + 1 < 22:
                    px[x, y + 1] = sr[5] + (150,)
                px[x, y] = out
    d1.save(OUT_DIR / "floor_decal_1.png")

    # Decal 2: 砖缝暗青枯苔小丛 (34x16)
    d2 = Image.new("RGBA", (34, 16), (0, 0, 0, 0))
    px = d2.load()
    rng = random.Random(512)
    blobs = [(10, 8, 7, 4), (17, 7, 8, 4), (24, 9, 6, 3)]
    for y in range(16):
        for x in range(34):
            val = 0.0
            for bx, by, rx, ry in blobs:
                d = ((x - bx) / rx) ** 2 + ((y - by) / ry) ** 2
                if d < 1.0:
                    val = max(val, 1.0 - d)
            if val > 0.25 and rng.random() < val + 0.15:
                ci = 3 if (val > 0.78 and y < 8) else (2 if val > 0.55 else (1 if val > 0.38 else 0))
                px[x, y] = mr[ci] + (210,)
    d2.save(OUT_DIR / "floor_decal_2.png")

    # Decal 3: 风化凹蚀石坑 + 零星石碴 (32x16)
    d3 = Image.new("RGBA", (32, 16), (0, 0, 0, 0))
    px = d3.load()
    for y in range(2, 14):
        for x in range(3, 29):
            dx = abs(x - 16) / 12.0
            dy = abs(y - 8) / 5.5
            d = 0.55 * (dx + dy) + 0.45 * max(dx, dy)
            if d < 0.85:
                if dy > 0.55 and y > 8:
                    px[x, y] = sr[4] + (145,)
                elif d > 0.68:
                    px[x, y] = C_GROUT + (185,)
                else:
                    px[x, y] = SOIL_RAMP[1 if (x + y) % 3 != 0 else 2] + (195,)
    for sx, sy in [(11, 7), (18, 9), (21, 6), (14, 10)]:
        px[sx, sy] = sr[4] + (220,)
        px[sx + 1, sy] = sr[2] + (210,)
        px[sx, sy + 1] = C_GROUT + (165,)
    d3.save(OUT_DIR / "floor_decal_3.png")


if __name__ == "__main__":
    make_road_25d_and_normal()
    make_iron_fence()
    make_side_wall()
    make_brazier()
    make_lock_gate()
    make_floor_decals()
    print("Generated B1 chiseled obsidian cemetery road, normal map, fence, side wall, gothic brazier, lock gate & floor decals!")
