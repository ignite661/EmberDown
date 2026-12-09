"""
EmberDown 敌人 32-bit 美术与动画加工管线（Part 1: CC0 哥特杂兵 + 冥犬 + 死亡魂爆）
来源：d:/Godot/GodotProject/Assets/GothicVaniaCemetery/gothicvania-cemetery-files/Assets/Characters/Enemies/
输出：d:/Godot/GodotProject/EmberDown/Assets/Sprites/Enemies/
  - zombie_melee_walk8.png    (384x56, 8帧 48x56, 默认面朝右, 脚底对齐 y=54)
  - zombie_melee_rise6.png    (288x56, 6帧 48x56, 默认面朝右, 破土重生)
  - skeleton_ranged_fly4.png  (192x68, 4帧 48x68, 默认面朝右, 飘浮提灯灵)
  - hell_hound_run4.png       (384x56, 4帧 96x56, 默认面朝右, 备用地狱冥犬)
  - enemy_death_5f.png        (240x56, 5帧 48x56, 余烬魂爆死亡动画)
"""

from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
SRC_ROOT = Path(
    r"d:\Godot\GodotProject\Assets\GothicVaniaCemetery\gothicvania-cemetery-files\Assets\Characters\Enemies"
)
OUT_DIR = ROOT / "Assets" / "Sprites" / "Enemies"
PREVIEW_DIR = ROOT / "Tools" / "raw_cache"

OUT_DIR.mkdir(parents=True, exist_ok=True)
PREVIEW_DIR.mkdir(parents=True, exist_ok=True)

OUTLINE_COL = (14, 10, 20, 255)


def add_subtle_outline(img: Image.Image, col=OUTLINE_COL) -> Image.Image:
    """为 32-bit 精灵补齐干净的 1px 深黑曜外描边（仅在完全透明边缘添加），确保在暗色血月墓道里轮廓锐利。"""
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


def grade_skeleton_ember(img: Image.Image) -> Image.Image:
    """
    将 skeleton-clothed 调色为「焦炭骸骨 / EmberDown 血月哥特 32-bit」风格：
    - 精准分离原图里的洋红/品红破布披风（G 极低且 R>>G）与暖棕骨头（G 明显高于 B 或 R/G 接近）
    - 骸骨 → 高辨识苍灰古骨（暗部冷黑紫、亮部焦白微暖），在暗色墓道里清晰立体！
    - 破布披风 → 暗血腥红 + 余烬暗橙边，与主角红围巾同世界观！
    """
    arr = np.array(img.convert("RGBA"), dtype=np.float32)
    alpha = arr[:, :, 3]
    mask = alpha > 128
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]

    # 原图披风是纯洋红/绯红（高 R、低 G、且 B >= G - 6）；头骨高光是暖橙棕（G 明显大于 B）
    cloth_mask = mask & (r > 105) & (g < 62) & ((r - g) > 68) & ((b - g) > -8)
    bone_mask = mask & (~cloth_mask)

    out = arr.copy()

    # 1. 骸骨：苍白焦灰骨质（#1a1524 -> #5a5468 -> #b8b2bc -> #ede6dc）
    lum = (0.34 * r + 0.48 * g + 0.18 * b) / 255.0
    t = np.clip((lum - 0.10) / 0.62, 0.0, 1.0)
    br = np.where(t < 0.35, 26 + (t / 0.35) * 64,
         np.where(t < 0.70, 90 + ((t - 0.35) / 0.35) * 94,
                  184 + ((t - 0.70) / 0.30) * 53))
    bg = np.where(t < 0.35, 21 + (t / 0.35) * 63,
         np.where(t < 0.70, 84 + ((t - 0.35) / 0.35) * 94,
                  178 + ((t - 0.70) / 0.30) * 52))
    bb = np.where(t < 0.35, 36 + (t / 0.35) * 68,
         np.where(t < 0.70, 104 + ((t - 0.35) / 0.35) * 84,
                  188 + ((t - 0.70) / 0.30) * 32))

    out[bone_mask, 0] = np.clip(br[bone_mask], 0, 255)
    out[bone_mask, 1] = np.clip(bg[bone_mask], 0, 255)
    out[bone_mask, 2] = np.clip(bb[bone_mask], 0, 255)

    # 2. 破布披风：暗血腥红 -> 炽红 -> 暖橘高光边
    ct = np.clip((r - 100.0) / 140.0, 0.0, 1.0)
    out[cloth_mask, 0] = np.clip(110 + ct[cloth_mask] * 132, 0, 255)
    out[cloth_mask, 1] = np.clip(20 + (ct[cloth_mask] ** 1.7) * 52, 0, 255)
    out[cloth_mask, 2] = np.clip(32 + ct[cloth_mask] * 16, 0, 255)

    out[~mask, 3] = 0
    out[mask, 3] = 255
    return Image.fromarray(out.astype(np.uint8), "RGBA")


def grade_ghost_ember(img: Image.Image) -> Image.Image:
    """
    将 ghost-halo 调色为「灰烬提灯灵」：
    - 保留极具辨识度的苍冷幽魂光环（略收敛刺眼饱和度，偏向哥特幽冥青紫，与血月红背景撞色高亮！）
    - 长袍加深为暗夜哥特黑紫，增加层次对比
    - 手中提灯火焰增强为灼热白金-猩红余烬火芯！
    """
    arr = np.array(img.convert("RGBA"), dtype=np.float32)
    alpha = arr[:, :, 3]
    mask = alpha > 90
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]

    # 亮青蓝鬼火外环 (B 和 G 明显大于 R)
    halo_mask = mask & ((b - r) > 35) & (g > 70)
    # 提灯火苗 (R 高且偏暖红橙)
    lantern_mask = mask & ((r - b) > 40) & (r > 130)
    # 紫袍主体
    robe_mask = mask & (~halo_mask) & (~lantern_mask)

    out = arr.copy()

    # 幽魂外环：柔和暗黑冷冥青（外缘半透明感保持硬像素层次）
    ht = np.clip((g + b) / 480.0, 0.0, 1.0)
    out[halo_mask, 0] = np.clip(32 + ht[halo_mask] * 110, 0, 255)
    out[halo_mask, 1] = np.clip(95 + ht[halo_mask] * 135, 0, 255)
    out[halo_mask, 2] = np.clip(138 + ht[halo_mask] * 112, 0, 255)

    # 长袍：哥特深紫黑 -> 暗紫灰高光
    out[robe_mask, 0] = np.clip(r[robe_mask] * 0.88 + 6, 0, 255)
    out[robe_mask, 1] = np.clip(g[robe_mask] * 0.78 + 4, 0, 255)
    out[robe_mask, 2] = np.clip(b[robe_mask] * 0.96 + 8, 0, 255)

    # 提灯余烬核心：炽亮金红
    lt = np.clip((r - 120) / 135.0, 0.0, 1.0)
    out[lantern_mask, 0] = np.clip(220 + lt[lantern_mask] * 35, 0, 255)
    out[lantern_mask, 1] = np.clip(62 + (lt[lantern_mask] ** 1.3) * 165, 0, 255)
    out[lantern_mask, 2] = np.clip(28 + (lt[lantern_mask] ** 2.0) * 90, 0, 255)

    out[~mask, 3] = 0
    out[mask, 3] = 255
    return Image.fromarray(out.astype(np.uint8), "RGBA")


def grade_hell_hound_ember(img: Image.Image) -> Image.Image:
    """将 hell-gato 调色为「黑曜余烬冥犬」：深暗黑紫躯干 + 猩红利爪双目 + 暗红脊刺。"""
    arr = np.array(img.convert("RGBA"), dtype=np.float32)
    alpha = arr[:, :, 3]
    mask = alpha > 128
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]

    # 眼睛/爪子/耳内红橙高亮
    glow_mask = mask & ((r - g) > 45) & (r > 135)
    body_mask = mask & (~glow_mask)

    out = arr.copy()
    # 躯干压暗转黑曜暗紫，带冷银微光边缘
    out[body_mask, 0] = np.clip(r[body_mask] * 0.78 + 8, 0, 255)
    out[body_mask, 1] = np.clip(g[body_mask] * 0.72 + 6, 0, 255)
    out[body_mask, 2] = np.clip(b[body_mask] * 0.85 + 10, 0, 255)

    # 眼睛与利爪提亮成余烬猩红/炽橙
    gt = np.clip((r - 125) / 130.0, 0.0, 1.0)
    out[glow_mask, 0] = np.clip(215 + gt[glow_mask] * 40, 0, 255)
    out[glow_mask, 1] = np.clip(48 + (gt[glow_mask] ** 1.4) * 125, 0, 255)
    out[glow_mask, 2] = np.clip(32 + gt[glow_mask] * 28, 0, 255)

    out[~mask, 3] = 0
    out[mask, 3] = 255
    return Image.fromarray(out.astype(np.uint8), "RGBA")


def grade_death_ember(img: Image.Image) -> Image.Image:
    """将 EnemyDeath 调色强化为「血月余烬魂爆」：白金核心 -> 炽橙 -> 猩红 -> 暗黑烟尘。"""
    arr = np.array(img.convert("RGBA"), dtype=np.float32)
    alpha = arr[:, :, 3]
    mask = alpha > 110
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
    lum = (0.35 * r + 0.55 * g + 0.10 * b) / 255.0

    out = arr.copy()
    t = np.clip((lum - 0.12) / 0.78, 0.0, 1.0)
    # #2c0d1f -> #c82238 -> #ff7a28 -> #fff4b8
    nr = np.where(t < 0.35, 44 + (t / 0.35) * 156,
         np.where(t < 0.72, 200 + ((t - 0.35) / 0.37) * 55, 255))
    ng = np.where(t < 0.35, 13 + (t / 0.35) * 21,
         np.where(t < 0.72, 34 + ((t - 0.35) / 0.37) * 92,
                  126 + ((t - 0.72) / 0.28) * 124))
    nb = np.where(t < 0.35, 31 + (t / 0.35) * 25,
         np.where(t < 0.72, 56 - ((t - 0.35) / 0.37) * 18,
                  38 + ((t - 0.72) / 0.28) * 165))

    out[mask, 0] = np.clip(nr[mask], 0, 255)
    out[mask, 1] = np.clip(ng[mask], 0, 255)
    out[mask, 2] = np.clip(nb[mask], 0, 255)
    out[~mask, 3] = 0
    out[mask, 3] = 255
    return Image.fromarray(out.astype(np.uint8), "RGBA")


def pack_frames(
    paths,
    frame_w: int,
    frame_h: int,
    flip_h: bool,
    grader,
    align_bottom_y: int | None,
    outline: bool = True,
) -> Image.Image:
    sheet = Image.new("RGBA", (frame_w * len(paths), frame_h), (0, 0, 0, 0))
    for i, p in enumerate(paths):
        im = Image.open(p).convert("RGBA")
        if flip_h:
            im = im.transpose(Image.FLIP_LEFT_RIGHT)
        if grader is not None:
            im = grader(im)
        if outline:
            # 先在足够大的画布里加描边避免边缘裁切
            padded = Image.new("RGBA", (im.width + 4, im.height + 4), (0, 0, 0, 0))
            padded.paste(im, (2, 2))
            im = add_subtle_outline(padded)

        bbox = im.getbbox()
        if bbox is None:
            continue
        crop = im.crop(bbox)
        cw, ch = crop.size
        paste_x = i * frame_w + (frame_w - cw) // 2
        if align_bottom_y is not None:
            paste_y = align_bottom_y - ch
        else:
            paste_y = (frame_h - ch) // 2
        sheet.paste(crop, (paste_x, paste_y), crop)
    return sheet


def build_all_cc0():
    # 1. zombie_melee_walk8 (skeleton-clothed, 原朝左 -> 翻朝右)
    skel_walk_paths = [
        SRC_ROOT / "skeleton" / "Sprites" / "walk-clothed" / f"skeleton-clothed-{i}.png"
        for i in range(1, 9)
    ]
    z_walk = pack_frames(skel_walk_paths, 48, 56, flip_h=True, grader=grade_skeleton_ember, align_bottom_y=54, outline=True)
    z_walk.save(OUT_DIR / "zombie_melee_walk8.png")

    # 2. zombie_melee_rise6 (skeleton-rise-clothed, 原朝左 -> 翻朝右)
    skel_rise_paths = [
        SRC_ROOT / "skeleton" / "skeleton-rise-clothed" / f"skeleton-rise-clothed-{i}.png"
        for i in range(1, 7)
    ]
    z_rise = pack_frames(skel_rise_paths, 48, 56, flip_h=True, grader=grade_skeleton_ember, align_bottom_y=54, outline=True)
    z_rise.save(OUT_DIR / "zombie_melee_rise6.png")

    # 3. skeleton_ranged_fly4 (ghost-halo, 原已朝右, 不需要额外硬黑描边以免破坏鬼火柔光氛围，保持原版利落像素轮廓)
    ghost_paths = [
        SRC_ROOT / "ghost" / "SpritesHalo" / f"ghost-halo-{i}.png"
        for i in range(1, 5)
    ]
    g_fly = pack_frames(ghost_paths, 48, 68, flip_h=False, grader=grade_ghost_ember, align_bottom_y=None, outline=False)
    g_fly.save(OUT_DIR / "skeleton_ranged_fly4.png")

    # 4. hell_hound_run4 (hell-gato, 原朝左 -> 翻朝右)
    hound_paths = [
        SRC_ROOT / "hell-gato" / "Sprites" / f"hell-gato-{i}.png"
        for i in range(1, 5)
    ]
    h_run = pack_frames(hound_paths, 96, 56, flip_h=True, grader=grade_hell_hound_ember, align_bottom_y=54, outline=True)
    h_run.save(OUT_DIR / "hell_hound_run4.png")

    # 5. enemy_death_5f (EnemyDeath 5 帧血焰余烬爆散)
    death_paths = [
        SRC_ROOT / "EnemyDeath" / "Sprites" / f"enemy-death-{i}.png"
        for i in range(1, 6)
    ]
    e_death = pack_frames(death_paths, 48, 56, flip_h=False, grader=grade_death_ember, align_bottom_y=52, outline=False)
    e_death.save(OUT_DIR / "enemy_death_5f.png")

    # 拼一张深暗血月背景的 3x 对比预览图（连同主角第一帧放在一起比对大小和色调！）
    hero_sheet = Image.open(ROOT / "Assets" / "Sprites" / "Player" / "Rig" / "hero_body_idle6.png").convert("RGBA")
    hero_f0 = hero_sheet.crop((0, 0, 96, 96))
    hero_scaled = hero_f0.resize((72, 72), Image.NEAREST)  # 0.75x 实机比例

    canvas = Image.new("RGBA", (420, 260), (26, 21, 34, 255))
    draw = ImageDraw.Draw(canvas)
    # 地面基线
    for row_y in (78, 154, 232):
        draw.line([(10, row_y), (410, row_y)], fill=(65, 48, 72, 255))

    # Row 1: 主角实机比例 vs 焦炭骸骨(1.15x) vs 灰烬提灯灵(0.96x) vs 地狱冥犬(0.92x)
    canvas.paste(hero_scaled, (8, 78 - 69), hero_scaled)

    z0 = z_walk.crop((0, 0, 48, 56))
    z0s = z0.resize((int(48 * 1.15), int(56 * 1.15)), Image.NEAREST)
    canvas.paste(z0s, (92, 78 - int(54 * 1.15)), z0s)

    g0 = g_fly.crop((0, 0, 48, 68))
    g0s = g0.resize((int(48 * 0.96), int(68 * 0.96)), Image.NEAREST)
    canvas.paste(g0s, (162, 78 - 64), g0s)

    h0 = h_run.crop((0, 0, 96, 56))
    h0s = h0.resize((int(96 * 0.90), int(56 * 0.90)), Image.NEAREST)
    canvas.paste(h0s, (222, 78 - int(54 * 0.90)), h0s)

    # Row 2: 焦炭骸骨 8 帧行走展示
    canvas.paste(z_walk, (10, 154 - 54), z_walk)

    # Row 3: 死亡爆散 5 帧 + 破土 3 帧
    canvas.paste(e_death, (10, 232 - 52), e_death)
    for k in range(3):
        rf = z_rise.crop((k * 2 * 48, 0, (k * 2 + 1) * 48, 56))
        canvas.paste(rf, (262 + k * 48, 232 - 54), rf)

    preview = canvas.resize((canvas.width * 3, canvas.height * 3), Image.NEAREST)
    out_prev = PREVIEW_DIR / "cc0_enemies_preview_3x.png"
    preview.save(out_prev)
    print("OK! Saved CC0 enemy sheets and preview:", out_prev)


if __name__ == "__main__":
    build_all_cc0()
