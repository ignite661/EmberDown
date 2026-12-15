"""
EmberDown 怪物动图图鉴生成器
遵循 PROGRESS.md Pillow GIF 铁律：
  - 将每张动图的全部帧拼接后构建单一全局 128 色 MEDIANCUT 主调色板；
  - quantize 关闭抖动 (dither=Image.Dither.NONE)，保存 optimize=False，杜绝逐帧调色板花屏；
  - 全部帧叠加于实机 Style B1 玄武石板地面 + 柔和接触阴影 + 真实实机缩放比例与帧间隔，所见即所得！
"""

from pathlib import Path
import math
from PIL import Image, ImageDraw

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
ENEMY_DIR = ROOT / "Assets" / "Sprites" / "Enemies"
PLAYER_DIR = ROOT / "Assets" / "Sprites" / "Player" / "Rig"
ROAD_PATH = ROOT / "Assets" / "Sprites" / "Environment" / "Cemetery" / "road_25d_tile.png"

ARTIFACT_MEDIA = Path(
    r"C:\Users\Administrator\.gemini\antigravity\brain\d8f6c191-88f5-47b1-a117-b36ffb51027e\bestiary_media"
)
CACHE_MEDIA = ROOT / "Tools" / "raw_cache" / "bestiary"
ARTIFACT_MEDIA.mkdir(parents=True, exist_ok=True)
CACHE_MEDIA.mkdir(parents=True, exist_ok=True)


def load_strip(path: Path, count: int) -> list[Image.Image]:
    sheet = Image.open(path).convert("RGBA")
    fw = sheet.width // count
    fh = sheet.height
    return [sheet.crop((i * fw, 0, (i + 1) * fw, fh)) for i in range(count)]


def make_shadow(w: int, h: int, alpha_scale: float = 1.0) -> Image.Image:
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = im.load()
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5
    rx, ry = w * 0.48, h * 0.48
    for y in range(h):
        for x in range(w):
            dx = (x - cx) / rx
            dy = (y - cy) / ry
            d = dx * dx + dy * dy
            if d <= 1.0:
                a = int((132 if d < 0.55 else 72) * alpha_scale)
                px[x, y] = (8, 6, 14, a)
    return im


def make_stage_bg(road: Image.Image, w: int, h: int, floor_y: int, src_x: int = 32, src_y: int = 36) -> Image.Image:
    bg = Image.new("RGBA", (w, h), (18, 15, 24, 255))
    # 宽幅同框图超过单张石板宽度时横向平铺，保证整条基线铺满；单图窄画布行为保持不变
    tile = road.crop((src_x, src_y, road.width, min(road.height, src_y + h)))
    x = 0
    while tile.width > 0 and x < w:
        piece = tile.crop((0, 0, min(tile.width, w - x), tile.height))
        bg.paste(piece, (x, 0))
        x += tile.width
    # 轻微暗角边框，让每张图鉴卡片质感沉稳
    draw = ImageDraw.Draw(bg)
    draw.line([(0, floor_y), (w, floor_y)], fill=(195, 165, 110, 48))
    draw.rectangle([(0, 0), (w - 1, h - 1)], outline=(58, 48, 72, 255))
    return bg


def save_clean_gif(frames_rgb: list[Image.Image], durations_ms: list[int], out_name: str):
    """严格遵循全局 128 色 MEDIANCUT 主调色板 + 无抖动 + optimize=False 铁律，彻底杜绝花屏。"""
    w, h = frames_rgb[0].size
    strip = Image.new("RGB", (w * len(frames_rgb), h))
    for i, f in enumerate(frames_rgb):
        strip.paste(f, (i * w, 0))
    master_pal = strip.quantize(colors=128, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    p_frames = [f.quantize(palette=master_pal, dither=Image.Dither.NONE) for f in frames_rgb]

    for folder in (ARTIFACT_MEDIA, CACHE_MEDIA):
        p_frames[0].save(
            folder / out_name,
            save_all=True,
            append_images=p_frames[1:],
            duration=durations_ms,
            loop=0,
            disposal=2,
            optimize=False,
        )


def render_single_anim_gif(
    road: Image.Image,
    frames: list[Image.Image],
    scale: float,
    foot_y_in_src: float,
    canvas_w: int,
    canvas_h: int,
    floor_y: int,
    frame_ms: int,
    out_name: str,
    zoom: int = 3,
    shadow_wh: tuple[int, int] = (24, 7),
    floating: bool = False,
    pause_end_ms: int = 0,
    highlight_frame: int = -1,
):
    bg_base = make_stage_bg(road, canvas_w, canvas_h, floor_y)
    shadow = make_shadow(shadow_wh[0], shadow_wh[1], alpha_scale=0.72 if floating else 1.0)

    out_frames = []
    durations = []
    n = len(frames)
    for i, fr in enumerate(frames):
        canvas = bg_base.copy()
        # 脚底接触阴影
        sh_x = canvas_w // 2 - shadow.width // 2
        sh_y = floor_y - shadow.height // 2 + 1
        canvas.paste(shadow, (sh_x, sh_y), shadow)

        nw = max(1, round(fr.width * scale))
        nh = max(1, round(fr.height * scale))
        spr = fr.resize((nw, nh), Image.NEAREST)
        fy = round(foot_y_in_src * scale)
        float_dy = round(math.sin((i / max(1, n)) * math.tau) * 1.8) - 2 if floating else 0
        px = canvas_w // 2 - nw // 2
        py = floor_y - fy + float_dy
        canvas.paste(spr, (px, py), spr)

        # 如果是精准伤害/发射触发帧，右上角点一颗极小猩红触发指示像素点便于核对节奏
        if i == highlight_frame:
            d = ImageDraw.Draw(canvas)
            d.rectangle([(canvas_w - 7, 4), (canvas_w - 4, 7)], fill=(255, 92, 68, 255))

        zoomed = canvas.resize((canvas_w * zoom, canvas_h * zoom), Image.NEAREST).convert("RGB")
        out_frames.append(zoomed)
        durations.append(frame_ms)

    if pause_end_ms > 0:
        # 结尾多补一帧纯石板呼吸缓冲（仅用于死亡/受击方便循环看清起止）
        if "death" in out_name:
            blank = bg_base.resize((canvas_w * zoom, canvas_h * zoom), Image.NEAREST).convert("RGB")
            out_frames.append(blank)
            durations.append(pause_end_ms)
        else:
            durations[-1] += pause_end_ms

    save_clean_gif(out_frames, durations, out_name)


def render_lineup_gif(road: Image.Image):
    """
    全员实机同框比例与步态对比动图（按实际已落盘精灵表自动入列，统一踩在 y=156 玄武石板基线上）：
    Ash | 血墓剑骸（未就绪回退旧骸骨） | 吊钟苦刑徒 | 衔火殉道笼 | 千眼裂骸鞭魔 | 灰烬死灵 | 血月狂战魔 | 守棺苦行王（未就绪回退旧屠夫）
    """
    sh_s = make_shadow(22, 7)
    sh_f = make_shadow(22, 7, 0.72)
    sh_b = make_shadow(54, 13)
    sh_wide_f = make_shadow(34, 7, 0.72)

    # 每个元素：(帧列表, 缩放, 源脚底 y, 阴影, 是否浮空, 步态倍速)
    entries = []

    ash_path = PLAYER_DIR / "hero_body_idle8.png"
    if ash_path.exists():
        entries.append((load_strip(ash_path, 8), 0.62, 90, sh_s, False, 1.0))

    if (ENEMY_DIR / "reaper_skel_walk8.png").exists():
        entries.append((load_strip(ENEMY_DIR / "reaper_skel_walk8.png", 8), 0.88, 72, sh_s, False, 1.0))
    elif (ENEMY_DIR / "zombie_melee_walk8.png").exists():
        entries.append((load_strip(ENEMY_DIR / "zombie_melee_walk8.png", 8), 0.95, 54, sh_s, False, 1.0))

    if (ENEMY_DIR / "bell_penitent_walk8.png").exists():
        entries.append((load_strip(ENEMY_DIR / "bell_penitent_walk8.png", 8), 0.86, 82, sh_s, False, 0.85))
    if (ENEMY_DIR / "cinder_cage_walk8.png").exists():
        entries.append((load_strip(ENEMY_DIR / "cinder_cage_walk8.png", 8), 0.92, 72, sh_s, False, 1.45))
    if (ENEMY_DIR / "flayer_seraph_walk8.png").exists():
        entries.append((load_strip(ENEMY_DIR / "flayer_seraph_walk8.png", 8), 0.86, 80, sh_wide_f, True, 1.0))

    if (ENEMY_DIR / "necro_move8.png").exists():
        entries.append((load_strip(ENEMY_DIR / "necro_move8.png", 8), 0.85, 108, sh_f, True, 1.0))
    if (ENEMY_DIR / "nightborne_run6.png").exists():
        entries.append((load_strip(ENEMY_DIR / "nightborne_run6.png", 6), 1.25, 64, sh_s, False, 1.3))
    if (ENEMY_DIR / "coffin_king_p1_walk8.png").exists():
        entries.append((load_strip(ENEMY_DIR / "coffin_king_p1_walk8.png", 8), 0.84, 148, sh_b, False, 0.95))
    elif (ENEMY_DIR / "brute_boss_walk6.png").exists():
        entries.append((load_strip(ENEMY_DIR / "brute_boss_walk6.png", 6), 0.83, 92, sh_b, False, 0.85))

    if not entries:
        return

    # 画布随实际入列者自动加宽，按显示宽度依次排布并留出统一间隔，全员共用同一条脚底基线
    margin, gap = 30, 18
    widths = [max(1, round(e[0][0].width * e[1])) for e in entries]
    content_w = margin * 2 + sum(widths) + gap * max(0, len(entries) - 1)
    # 新 Boss 224x168 以 0.84x 展示约 188x141px，抬高画布与统一站位基线保证零裁边
    cw, ch, floor_y = max(440, content_w), 180, 156
    bg_base = make_stage_bg(road, cw, ch, floor_y, src_x=12, src_y=52)

    cursor = margin + (cw - content_w) * 0.5
    actors = []
    for (frames, scale, foot_y, sh, floating, spd), fw in zip(entries, widths):
        cx = round(cursor + fw * 0.5)
        actors.append((frames, scale, foot_y, cx, sh, floating, spd))
        cursor += fw + gap

    total_steps = 24
    tick_ms = 85
    out_frames = []
    for step in range(total_steps):
        canvas = bg_base.copy()
        for frames, scale, foot_y, cx, sh, floating, spd in actors:
            canvas.paste(sh, (cx - sh.width // 2, floor_y - sh.height // 2 + 1), sh)
            idx = int(step * spd) % len(frames)
            fr = frames[idx]
            nw, nh = max(1, round(fr.width * scale)), max(1, round(fr.height * scale))
            spr = fr.resize((nw, nh), Image.NEAREST)
            fy = round(foot_y * scale)
            float_dy = round(math.sin((step / total_steps) * math.tau * 2) * 1.8) - 2 if floating else 0
            canvas.paste(spr, (cx - nw // 2, floor_y - fy + float_dy), spr)

        zoomed = canvas.resize((cw * 2, ch * 2), Image.NEAREST).convert("RGB")
        out_frames.append(zoomed)

    save_clean_gif(out_frames, [tick_ms] * total_steps, "lineup_scale_motion.gif")


def main():
    road = Image.open(ROAD_PATH).convert("RGBA")
    bell_ready = (ENEMY_DIR / "bell_penitent_walk8.png").exists()
    cage_ready = (ENEMY_DIR / "cinder_cage_walk8.png").exists()
    flayer_ready = (ENEMY_DIR / "flayer_seraph_walk8.png").exists()
    coffin_p1_ready = (ENEMY_DIR / "coffin_king_p1_idle8.png").exists()
    coffin_p2_ready = (ENEMY_DIR / "coffin_king_p2_idle8.png").exists()
    coffin_turret_ready = (ENEMY_DIR / "coffin_turret_idle6.png").exists()
    coffin_any_ready = coffin_p1_ready or coffin_p2_ready or coffin_turret_ready

    # 0. 全员同框比例与步态对比总览动图
    render_lineup_gif(road)

    # 1. 灰烬死灵 (skeleton_ranged) — 新版 5 态完整动作
    necro_box = (104, 108, 94)  # w, h, floor_y (留足高举星芒高度)
    render_single_anim_gif(road, load_strip(ENEMY_DIR / "necro_idle8.png", 8), 0.85, 108, *necro_box, 110, "necro_idle.gif", zoom=2, floating=True)
    render_single_anim_gif(road, load_strip(ENEMY_DIR / "necro_move8.png", 8), 0.85, 108, *necro_box, 95, "necro_move.gif", zoom=2, floating=True)
    render_single_anim_gif(road, load_strip(ENEMY_DIR / "necro_attack13.png", 13), 0.85, 108, *necro_box, 58, "necro_attack.gif", zoom=2, floating=True, pause_end_ms=260, highlight_frame=8)
    render_single_anim_gif(road, load_strip(ENEMY_DIR / "necro_hurt5.png", 5), 0.85, 108, *necro_box, 55, "necro_hurt.gif", zoom=2, floating=True, pause_end_ms=340)
    render_single_anim_gif(road, load_strip(ENEMY_DIR / "necro_death9.png", 9), 0.85, 108, *necro_box, 78, "necro_death.gif", zoom=2, floating=True, pause_end_ms=420)

    # 2. 血月狂战魔 (hell_hound) — 新版 5 态完整动作
    nb_box = (112, 108, 86)  # w, h, floor_y (宽留足巨幅 Smear 刀光和核爆云团)
    render_single_anim_gif(road, load_strip(ENEMY_DIR / "nightborne_idle9.png", 9), 1.25, 64, *nb_box, 95, "nightborne_idle.gif", zoom=2)
    render_single_anim_gif(road, load_strip(ENEMY_DIR / "nightborne_run6.png", 6), 1.25, 64, *nb_box, 72, "nightborne_run.gif", zoom=2)
    render_single_anim_gif(road, load_strip(ENEMY_DIR / "nightborne_attack12.png", 12), 1.25, 64, *nb_box, 56, "nightborne_attack.gif", zoom=2, pause_end_ms=280, highlight_frame=9)
    render_single_anim_gif(road, load_strip(ENEMY_DIR / "nightborne_hurt5.png", 5), 1.25, 64, *nb_box, 55, "nightborne_hurt.gif", zoom=2, pause_end_ms=340)
    render_single_anim_gif(road, load_strip(ENEMY_DIR / "nightborne_death23.png", 23), 1.25, 64, *nb_box, 50, "nightborne_death.gif", zoom=2, pause_end_ms=460, highlight_frame=12)

    # 3. 血墓剑骸 (zombie_melee) — 新版 5 态完整动作；新表未就绪时保留旧骸骨回退图
    reaper_ready = (ENEMY_DIR / "reaper_skel_walk8.png").exists()
    if reaper_ready:
        reaper_box = (108, 96, 80)  # w, h, floor_y (留足 96x84 阔剑刀光空间)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "reaper_skel_idle8.png", 8), 0.88, 72, *reaper_box, 110, "reaper_skel_idle.gif", zoom=2)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "reaper_skel_walk8.png", 8), 0.88, 72, *reaper_box, 92, "reaper_skel_walk.gif", zoom=2)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "reaper_skel_attack12.png", 12), 0.88, 72, *reaper_box, 56, "reaper_skel_attack.gif", zoom=2, pause_end_ms=260, highlight_frame=7)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "reaper_skel_hurt5.png", 5), 0.88, 72, *reaper_box, 52, "reaper_skel_hurt.gif", zoom=2, pause_end_ms=340)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "reaper_skel_death12.png", 12), 0.88, 72, *reaper_box, 62, "reaper_skel_death.gif", zoom=2, pause_end_ms=420)
    else:
        z_box = (88, 92, 78)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "zombie_melee_walk8.png", 8), 0.95, 54, *z_box, 105, "zombie_walk.gif", zoom=2)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "zombie_melee_rise6.png", 6), 0.95, 54, *z_box, 110, "zombie_rise.gif", zoom=2, pause_end_ms=350)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "enemy_death_5f.png", 5), 1.05, 52, *z_box, 75, "enemy_death_fallback.gif", zoom=2, pause_end_ms=420)

    # 3a. 吊钟苦刑徒 (bell_penitent) — 5 态完整动作，F8 巨钟砸地重击
    if bell_ready:
        bell_box = (124, 108, 88)  # w, h, floor_y (112x96 契约帧，留足声波 Smear 余量)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "bell_penitent_idle8.png", 8), 0.86, 82, *bell_box, 115, "bell_penitent_idle.gif", zoom=2)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "bell_penitent_walk8.png", 8), 0.86, 82, *bell_box, 105, "bell_penitent_walk.gif", zoom=2)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "bell_penitent_attack14.png", 14), 0.86, 82, *bell_box, 58, "bell_penitent_attack.gif", zoom=2, pause_end_ms=280, highlight_frame=8)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "bell_penitent_hurt5.png", 5), 0.86, 82, *bell_box, 55, "bell_penitent_hurt.gif", zoom=2, pause_end_ms=340)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "bell_penitent_death12.png", 12), 0.86, 82, *bell_box, 62, "bell_penitent_death.gif", zoom=2, pause_end_ms=440)

    # 3b. 衔火殉道笼 (cinder_cage) — 5 态完整动作，F8 腾跃砸地，死亡 F5 撑爆殉爆
    if cage_ready:
        cage_box = (112, 104, 86)  # w, h, floor_y (96x88 契约帧)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "cinder_cage_idle8.png", 8), 0.92, 72, *cage_box, 95, "cinder_cage_idle.gif", zoom=2)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "cinder_cage_walk8.png", 8), 0.92, 72, *cage_box, 68, "cinder_cage_walk.gif", zoom=2)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "cinder_cage_attack12.png", 12), 0.92, 72, *cage_box, 54, "cinder_cage_attack.gif", zoom=2, pause_end_ms=240, highlight_frame=8)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "cinder_cage_hurt5.png", 5), 0.92, 72, *cage_box, 50, "cinder_cage_hurt.gif", zoom=2, pause_end_ms=320)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "cinder_cage_death14.png", 14), 0.92, 72, *cage_box, 52, "cinder_cage_death.gif", zoom=2, pause_end_ms=460, highlight_frame=5)

    # 3c. 千眼裂骸鞭魔 (flayer_seraph) — 5 态完整动作，宽画布容纳 208px 跨屏骨鞭，F7 抽击
    if flayer_ready:
        flayer_box = (188, 96, 80)  # w, h, floor_y (契约指定宽画布，不裁边)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "flayer_seraph_idle8.png", 8), 0.86, 80, *flayer_box, 110, "flayer_seraph_idle.gif", zoom=2, floating=True)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "flayer_seraph_walk8.png", 8), 0.86, 80, *flayer_box, 95, "flayer_seraph_walk.gif", zoom=2, floating=True)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "flayer_seraph_attack14.png", 14), 0.86, 80, *flayer_box, 56, "flayer_seraph_attack.gif", zoom=2, floating=True, pause_end_ms=280, highlight_frame=7)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "flayer_seraph_hurt5.png", 5), 0.86, 80, *flayer_box, 52, "flayer_seraph_hurt.gif", zoom=2, floating=True, pause_end_ms=340)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "flayer_seraph_death12.png", 12), 0.86, 80, *flayer_box, 60, "flayer_seraph_death.gif", zoom=2, floating=True, pause_end_ms=430)

    # 4. Act I 关底「守棺苦行王」双形态 + 悬浮十字青铜棺炮台 / 西撒墓碑（新表未就绪回退旧熔炉屠夫）
    if coffin_any_ready:
        # P1 守棺苦行王：224x168 宽画布按 0.84x 居中展示，224x168 画布零裁边
        coffin_box = (224, 168, 138)  # w, h, floor_y
        if coffin_p1_ready:
            render_single_anim_gif(road, load_strip(ENEMY_DIR / "coffin_king_p1_idle8.png", 8), 0.84, 148, *coffin_box, 115, "coffin_king_p1_idle.gif", zoom=2, shadow_wh=(54, 13))
            render_single_anim_gif(road, load_strip(ENEMY_DIR / "coffin_king_p1_walk8.png", 8), 0.84, 148, *coffin_box, 105, "coffin_king_p1_walk.gif", zoom=2, shadow_wh=(54, 13))
            render_single_anim_gif(road, load_strip(ENEMY_DIR / "coffin_king_p1_cleave12.png", 12), 0.84, 148, *coffin_box, 62, "coffin_king_p1_cleave.gif", zoom=2, shadow_wh=(54, 13), pause_end_ms=260, highlight_frame=7)
            render_single_anim_gif(road, load_strip(ENEMY_DIR / "coffin_king_p1_slam12.png", 12), 0.84, 148, *coffin_box, 66, "coffin_king_p1_slam.gif", zoom=2, shadow_wh=(54, 13), pause_end_ms=280, highlight_frame=7)
            render_single_anim_gif(road, load_strip(ENEMY_DIR / "coffin_king_p1_break10.png", 10), 0.84, 148, *coffin_box, 100, "coffin_king_p1_break.gif", zoom=2, shadow_wh=(54, 13), pause_end_ms=360)

        # P2 破棺秽渊：同规格宽画布，F6/F9 双判定的 gif 标出首次 F6 触发
        if coffin_p2_ready:
            render_single_anim_gif(road, load_strip(ENEMY_DIR / "coffin_king_p2_idle8.png", 8), 0.84, 148, *coffin_box, 105, "coffin_king_p2_idle.gif", zoom=2, shadow_wh=(54, 13))
            render_single_anim_gif(road, load_strip(ENEMY_DIR / "coffin_king_p2_lash12.png", 12), 0.84, 148, *coffin_box, 56, "coffin_king_p2_lash.gif", zoom=2, shadow_wh=(54, 13), pause_end_ms=280, highlight_frame=6)
            render_single_anim_gif(road, load_strip(ENEMY_DIR / "coffin_king_p2_beam_charge8.png", 8), 0.84, 148, *coffin_box, 90, "coffin_king_p2_beam_charge.gif", zoom=2, shadow_wh=(54, 13))
            render_single_anim_gif(road, load_strip(ENEMY_DIR / "coffin_king_p2_beam_fire6.png", 6), 0.84, 148, *coffin_box, 65, "coffin_king_p2_beam_fire.gif", zoom=2, shadow_wh=(54, 13), pause_end_ms=260)

        # 悬浮十字青铜棺炮台 / F7 永久定格的西撒式天降墓碑
        if coffin_turret_ready:
            turret_box = (136, 148, 128)  # w, h, floor_y (128x144 契约帧按 0.86x 展示)
            render_single_anim_gif(road, load_strip(ENEMY_DIR / "coffin_turret_idle6.png", 6), 0.86, 128, *turret_box, 110, "coffin_turret_idle.gif", zoom=2, shadow_wh=(34, 9))
            render_single_anim_gif(road, load_strip(ENEMY_DIR / "coffin_turret_tomb_slam8.png", 8), 0.86, 128, *turret_box, 75, "coffin_turret_tomb_slam.gif", zoom=2, shadow_wh=(34, 9), pause_end_ms=380)
    else:
        b_box = (116, 108, 94)
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "brute_boss_walk6.png", 6), 0.83, 92, *b_box, 115, "boss_walk.gif", zoom=2, shadow_wh=(44, 12))
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "brute_boss_telegraph4.png", 4), 0.83, 92, *b_box, 100, "boss_telegraph.gif", zoom=2, shadow_wh=(44, 12))
        render_single_anim_gif(road, load_strip(ENEMY_DIR / "brute_boss_charge4.png", 4), 0.83, 92, *b_box, 65, "boss_charge.gif", zoom=2, shadow_wh=(44, 12))

    # 5. 参考标尺：主角 Ash 待机 / 疾跑 / 二段连斩（让王直接同图鉴对比风格基线！）
    p_box = (96, 92, 78)
    render_single_anim_gif(road, load_strip(PLAYER_DIR / "hero_body_idle8.png", 8), 0.62, 90, *p_box, 115, "ash_idle.gif", zoom=2)
    render_single_anim_gif(road, load_strip(PLAYER_DIR / "hero_body_run8.png", 8), 0.62, 90, *p_box, 66, "ash_run.gif", zoom=2)
    render_single_anim_gif(road, load_strip(PLAYER_DIR / "hero_slash_combo1_6f.png", 6), 0.62, 90, *p_box, 55, "ash_slash.gif", zoom=2, pause_end_ms=260, highlight_frame=1)

    if coffin_any_ready:
        boss_gif_count = (5 if coffin_p1_ready else 0) + (4 if coffin_p2_ready else 0) + (2 if coffin_turret_ready else 0)
    else:
        boss_gif_count = 3
    gif_count = 14 + boss_gif_count + (5 if reaper_ready else 3) + 5 * sum((bell_ready, cage_ready, flayer_ready))
    print(f"OK! Generated {gif_count} bestiary GIFs in:", ARTIFACT_MEDIA)


if __name__ == "__main__":
    main()
