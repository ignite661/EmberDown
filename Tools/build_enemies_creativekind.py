"""
EmberDown 敌人 32-bit 美术与动画加工管线（Part 2: CreativeKind 死灵法师 & 血月狂战魔）
来源：d:/Godot/GodotProject/Assets/CreativeKind/
  - Necromancer_creativekind-Sheet.png (2720x896, 160x128 单元, 默认朝右)
  - NightBorne/NightBorne.png          (1840x400, 80x80 单元, 默认朝右)
输出：d:/Godot/GodotProject/EmberDown/Assets/Sprites/Enemies/
  [死灵法师 / skeleton_ranged] 单帧 112x116, 脚底基线 y=108, 角色中心 x=56, 默认朝右
  - necro_idle8.png      (8 帧)
  - necro_move8.png      (8 帧)
  - necro_attack13.png   (13 帧, F8 猩红十字星芒施法发射点)
  - necro_hurt5.png      (5 帧)
  - necro_death9.png     (9 帧, 余烬化灰消散)

  [血月狂战魔 / hell_hound] 单帧 84x80, 脚底基线 y=64, 角色中心 x=42, 默认朝右
  - nightborne_idle9.png    (9 帧)
  - nightborne_run6.png     (6 帧)
  - nightborne_attack12.png (12 帧, F9 巨幅余烬炽金 Smear 劈斩判定点)
  - nightborne_hurt5.png    (5 帧)
  - nightborne_death23.png  (23 帧, F10 黑洞坍缩 -> F11 猩红炽金爆裂)
"""

from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
SRC_ROOT = Path(r"d:\Godot\GodotProject\Assets\CreativeKind")
OUT_DIR = ROOT / "Assets" / "Sprites" / "Enemies"
PREVIEW_DIR = ROOT / "Tools" / "raw_cache"

OUT_DIR.mkdir(parents=True, exist_ok=True)
PREVIEW_DIR.mkdir(parents=True, exist_ok=True)

OUTLINE_COL = (12, 9, 18, 255)


def add_body_outline(img: Image.Image, alpha_thresh: int = 180, skip_bright_glow: bool = True) -> Image.Image:
    """
    为实体暗黑甲胄/长袍补齐极锐利的 1px 黑曜外描边，保证在深蓝玄武石板上层次分明；
    若 skip_bright_glow=True，则不给高亮光效像素（如刀光/星芒/火焰外缘）包死黑硬边，保持通透炽烈感。
    """
    arr = np.array(img.convert("RGBA"))
    a = arr[:, :, 3] > alpha_thresh
    r = arr[:, :, 0].astype(np.int32)
    g = arr[:, :, 1].astype(np.int32)
    b = arr[:, :, 2].astype(np.int32)

    if skip_bright_glow:
        # 高亮余烬/白金/猩红发光像素不做外框扩张，仅对暗部躯干实体加框
        is_glow = ((r > 195) & (g > 110)) | ((r > 215) & (r - b > 120)) | ((r > 235) & (g > 235) & (b > 210))
        solid = a & (~is_glow)
    else:
        solid = a

    dil = solid.copy()
    dil[1:, :] |= solid[:-1, :]
    dil[:-1, :] |= solid[1:, :]
    dil[:, 1:] |= solid[:, :-1]
    dil[:, :-1] |= solid[:, 1:]

    out = arr.copy()
    edge = dil & (arr[:, :, 3] <= 30)
    out[edge] = OUTLINE_COL
    return Image.fromarray(out, "RGBA")


def grade_necro_ember(img: Image.Image) -> Image.Image:
    """
    保留死灵法师原汁原味的黑骨长袍 + 猩红法杖，同时针对 Style B1 深蓝玄武石板做微调：
    - 适度提亮黑甲/黑袍的中调与冷银骨灰边缘高光，避免角色在深蓝石板上过暗融背景；
    - 强化猩红法杖与施法星芒的余烬炽热层次，让亮部带一点熔金微光。
    """
    arr = np.array(img.convert("RGBA"), dtype=np.float32)
    a = arr[:, :, 3]
    mask = a > 12
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]

    out = arr.copy()

    # 1. 白色/亮骨骷髅与受击闪白保留（略微暖骨化）
    white_mask = mask & (r > 230) & (g > 220) & (b > 205)
    # 2. 猩红法杖与血焰（R 显著高于 G 和 B）
    red_mask = mask & (~white_mask) & ((r - g) > 42) & ((r - b) > 35) & (r > 75)
    # 3. 暖骨头手捧骷髅（R>G>B 且中等偏亮）
    bone_mask = mask & (~white_mask) & (~red_mask) & (r > 115) & (g > 65) & ((r - b) > 15)
    # 4. 暗黑长袍与骨铠主体
    robe_mask = mask & (~white_mask) & (~red_mask) & (~bone_mask)

    # 长袍提亮冷铁灰紫层次（让原 RGB(19,17,34)/(33,35,53)/(65,61,91) 在暗石板上更立体）
    lum = (0.30 * r + 0.50 * g + 0.20 * b) / 255.0
    rt = np.clip((lum - 0.03) / 0.26, 0.0, 1.0)
    out[robe_mask, 0] = np.clip(22 + (rt[robe_mask] ** 0.92) * 84, 0, 255)
    out[robe_mask, 1] = np.clip(19 + (rt[robe_mask] ** 0.95) * 76, 0, 255)
    out[robe_mask, 2] = np.clip(32 + (rt[robe_mask] ** 0.90) * 96, 0, 255)

    # 猩红法杖与星芒：深血红 -> 炽猩红 -> 余烬橘金亮芯
    red_t = np.clip((r - 85.0) / 165.0, 0.0, 1.0)
    out[red_mask, 0] = np.clip(138 + red_t[red_mask] * 117, 0, 255)
    out[red_mask, 1] = np.clip(18 + (red_t[red_mask] ** 1.65) * 118, 0, 255)
    out[red_mask, 2] = np.clip(24 + (red_t[red_mask] ** 2.20) * 44, 0, 255)

    # 手捧骷髅略微提清苍骨质感
    out[bone_mask, 0] = np.clip(r[bone_mask] * 1.04 + 6, 0, 255)
    out[bone_mask, 1] = np.clip(g[bone_mask] * 1.02 + 4, 0, 255)
    out[bone_mask, 2] = np.clip(b[bone_mask] * 1.00 + 4, 0, 255)

    # 保持清晰硬像素 Alpha（保留原版半透明灰烬边缘，仅清理极低噪点）
    out[a <= 12, 3] = 0
    return Image.fromarray(out.astype(np.uint8), "RGBA")


def grade_nightborne_ember(img: Image.Image) -> Image.Image:
    """
    将 NightBorne 精准重绘为「血月猩红 / 炽金余烬」配色（与 Ash 围巾及熔炉屠夫 100% 同世界观）：
    - 紫色魔剑/双目/巨幅 Smear 劈斩/23 帧黑洞核爆 -> 暗血红 -> 炽猩红 -> 熔金炽橙 -> 白金余烬核；
    - 深墨绿暗影躯干 -> 冷锻铁黑曜甲 + 清晰的冷银灰轮廓高光（在玄武石板上绝不发糊融底）；
    - 纯黑坍缩黑洞球体保留极邃黑曜质感。
    """
    arr = np.array(img.convert("RGBA"), dtype=np.float32)
    a = arr[:, :, 3]
    mask = a > 12
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]

    out = arr.copy()

    # 1. 纯白/极亮白核（刀光芯、受击闪白帧）-> 耀眼暖白金
    white_mask = mask & (r > 235) & (g > 235) & (b > 235)
    # 2. 极白粉紫高亮（如 RGB(247,206,247)）-> 炽亮白金余烬
    pale_purp = mask & (~white_mask) & (r > 215) & (b > 215) & (g > 165)
    # 3. 紫色魔焰色系（高蓝紫且 B 显著大于 G，覆盖 RGB(85,47,135)/(159,81,247)/(220,139,247)）
    purp_mask = mask & (~white_mask) & (~pale_purp) & ((b - g) > 16) & (b > 75) & (r > 45)
    # 4. 暗黑甲胄躯干（剩余像素，原 RGB(29,48,59)/(15,26,37)/(5,9,15)/(0,0,0)）
    body_mask = mask & (~white_mask) & (~pale_purp) & (~purp_mask)

    # 暖白金刀光核心
    out[white_mask, 0] = 255
    out[white_mask, 1] = 247
    out[white_mask, 2] = 222

    # 极亮白金余烬过渡层
    out[pale_purp, 0] = 255
    out[pale_purp, 1] = 216
    out[pale_purp, 2] = 124

    # 紫焰 -> 血月猩红 -> 熔金炽橙渐变（主紫 RGB(159,81,247) 稳稳落在浓郁血月猩红，高光粉紫 RGB(220,139,247) 跃升炽金橙）
    energy = (0.55 * r + 0.45 * b) / 255.0
    et = np.clip((energy - 0.34) / 0.57, 0.0, 1.0)
    nr = np.where(et < 0.62, 128 + (et / 0.62) * 96, 224 + ((et - 0.62) / 0.38) * 31)
    ng = np.where(et < 0.62, 16 + (et / 0.62) * 30, 46 + ((et - 0.62) / 0.38) * 124)
    nb = np.where(et < 0.62, 28 + (et / 0.62) * 18, 46 + ((et - 0.62) / 0.38) * 10)
    out[purp_mask, 0] = np.clip(nr[purp_mask], 0, 255)
    out[purp_mask, 1] = np.clip(ng[purp_mask], 0, 255)
    out[purp_mask, 2] = np.clip(nb[purp_mask], 0, 255)

    # 暗黑甲胄躯干：纯黑(0,0,0)保深邃黑曜，中亮墨绿转为高对比冷锻铁灰（与 Ash 盔甲同调！）
    lum = (0.25 * r + 0.45 * g + 0.30 * b) / 255.0
    pure_black = body_mask & (lum < 0.015)
    armor = body_mask & (~pure_black)

    out[pure_black, 0] = 10
    out[pure_black, 1] = 8
    out[pure_black, 2] = 14

    bt = np.clip((lum - 0.02) / 0.18, 0.0, 1.0)
    out[armor, 0] = np.clip(20 + (bt[armor] ** 0.88) * 76, 0, 255)
    out[armor, 1] = np.clip(18 + (bt[armor] ** 0.90) * 72, 0, 255)
    out[armor, 2] = np.clip(28 + (bt[armor] ** 0.86) * 88, 0, 255)

    out[a <= 12, 3] = 0
    return Image.fromarray(out.astype(np.uint8), "RGBA")


def slice_and_pack(
    sheet: Image.Image,
    row: int,
    frame_count: int,
    src_w: int,
    src_h: int,
    dst_w: int,
    dst_h: int,
    offset_x: int,
    offset_y: int,
    grader,
    add_outline: bool,
) -> Image.Image:
    out_sheet = Image.new("RGBA", (dst_w * frame_count, dst_h), (0, 0, 0, 0))
    for c in range(frame_count):
        cell = sheet.crop((c * src_w, row * src_h, (c + 1) * src_w, (row + 1) * src_h)).convert("RGBA")
        # 先放到目标尺寸画布内保持全局统一锚点，再调色与描边，绝不裁边也不抖动！
        frame = Image.new("RGBA", (dst_w, dst_h), (0, 0, 0, 0))
        frame.paste(cell, (offset_x, offset_y), cell)
        if grader is not None:
            frame = grader(frame)
        if add_outline:
            frame = add_body_outline(frame, alpha_thresh=160, skip_bright_glow=True)
        out_sheet.paste(frame, (c * dst_w, 0), frame)
    return out_sheet


def build_all():
    necro_src = Image.open(SRC_ROOT / "Necromancer_creativekind-Sheet.png").convert("RGBA")
    nb_src = Image.open(SRC_ROOT / "NightBorne" / "NightBorne.png").convert("RGBA")

    # 1. Necromancer: 160x128 -> 112x116 (cx=80->56 => dx=-24; foot=114->108 => dy=-6)
    necro_specs = [
        ("necro_idle8.png", 0, 8, True),
        ("necro_move8.png", 1, 8, True),
        ("necro_attack13.png", 2, 13, True),
        ("necro_hurt5.png", 5, 5, True),
        ("necro_death9.png", 6, 9, False),  # 化灰飘散不加硬黑边
    ]
    necro_sheets = {}
    for fname, row, cnt, outline in necro_specs:
        sh = slice_and_pack(
            necro_src, row, cnt,
            src_w=160, src_h=128,
            dst_w=112, dst_h=116,
            offset_x=-24, offset_y=-6,
            grader=grade_necro_ember,
            add_outline=outline,
        )
        sh.save(OUT_DIR / fname)
        necro_sheets[fname] = sh

    # 2. NightBorne: 80x80 -> 84x80 (cx=38->42 => dx=+4; foot=63->64 => dy=+1)
    nb_specs = [
        ("nightborne_idle9.png", 0, 9, True),
        ("nightborne_run6.png", 1, 6, True),
        ("nightborne_attack12.png", 2, 12, True),
        ("nightborne_hurt5.png", 3, 5, True),
        ("nightborne_death23.png", 4, 23, False),  # 23帧坍缩核爆保持炽烈通透光效
    ]
    nb_sheets = {}
    for fname, row, cnt, outline in nb_specs:
        sh = slice_and_pack(
            nb_src, row, cnt,
            src_w=80, src_h=80,
            dst_w=84, dst_h=80,
            offset_x=4, offset_y=1,
            grader=grade_nightborne_ember,
            add_outline=outline,
        )
        sh.save(OUT_DIR / fname)
        nb_sheets[fname] = sh

    # 3. 拼一张实机玄武石板暗底全动作验收预览图（3x 放大无锯齿）
    road = Image.open(ROOT / "Assets" / "Sprites" / "Environment" / "Cemetery" / "road_25d_tile.png").convert("RGBA")
    ash_f0 = Image.open(ROOT / "Assets" / "Sprites" / "Player" / "Rig" / "hero_body_idle8.png").convert("RGBA").crop((0, 0, 96, 96))
    boss_f0 = Image.open(ROOT / "Assets" / "Sprites" / "Enemies" / "brute_boss_walk6.png").convert("RGBA").crop((0, 0, 112, 96))

    cw, ch = 512, 232
    canvas = Image.new("RGBA", (cw, ch), (20, 16, 26, 255))
    canvas.paste(road.crop((0, 0, cw, ch)), (0, 0))
    draw = ImageDraw.Draw(canvas)

    row1_y = 104
    row2_y = 208
    draw.line([(0, row1_y), (cw, row1_y)], fill=(255, 220, 120, 75))
    draw.line([(0, row2_y), (cw, row2_y)], fill=(255, 220, 120, 75))

    def paste_s(im, scale, foot_y, x_center, floor_y):
        nw, nh = max(1, round(im.width * scale)), max(1, round(im.height * scale))
        s = im.resize((nw, nh), Image.NEAREST)
        canvas.paste(s, (x_center - nw // 2, floor_y - round(foot_y * scale)), s)

    # Row 1: 主角 Ash + Necro (Idle, Move, Cast F8, Death F5) + Boss
    paste_s(ash_f0, 0.62, 90, 44, row1_y)
    paste_s(necro_sheets["necro_idle8.png"].crop((0, 0, 112, 116)), 0.85, 108, 118, row1_y)
    paste_s(necro_sheets["necro_move8.png"].crop((3 * 112, 0, 4 * 112, 116)), 0.85, 108, 192, row1_y)
    paste_s(necro_sheets["necro_attack13.png"].crop((8 * 112, 0, 9 * 112, 116)), 0.85, 108, 272, row1_y)
    paste_s(necro_sheets["necro_death9.png"].crop((4 * 112, 0, 5 * 112, 116)), 0.85, 108, 352, row1_y)
    paste_s(boss_f0, 0.83, 92, 446, row1_y)

    # Row 2: NightBorne 血月猩红/炽金全套关键帧 (Idle, Run F2, Attack Windup F6, Smear F9, Blackhole F10, Explosion F12)
    paste_s(nb_sheets["nightborne_idle9.png"].crop((0, 0, 84, 80)), 1.25, 64, 48, row2_y)
    paste_s(nb_sheets["nightborne_run6.png"].crop((2 * 84, 0, 3 * 84, 80)), 1.25, 64, 124, row2_y)
    paste_s(nb_sheets["nightborne_attack12.png"].crop((6 * 84, 0, 7 * 84, 80)), 1.25, 64, 200, row2_y)
    paste_s(nb_sheets["nightborne_attack12.png"].crop((9 * 84, 0, 10 * 84, 80)), 1.25, 64, 286, row2_y)
    paste_s(nb_sheets["nightborne_death23.png"].crop((10 * 84, 0, 11 * 84, 80)), 1.25, 64, 370, row2_y)
    paste_s(nb_sheets["nightborne_death23.png"].crop((12 * 84, 0, 13 * 84, 80)), 1.25, 64, 456, row2_y)

    prev_path = PREVIEW_DIR / "creativekind_ember_preview_3x.png"
    canvas.resize((cw * 3, ch * 3), Image.NEAREST).save(prev_path)
    print("OK! Built 10 ember enemy sheets & preview:", prev_path)


if __name__ == "__main__":
    build_all()
