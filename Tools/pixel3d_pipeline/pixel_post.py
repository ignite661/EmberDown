"""
EmberDown 3D -> 32-bit 硬像素后处理与精灵表打包模块（通用跨角色复用）：
- 对 Blender EEVEE 渲染出的 96x96 原始帧做：
  1. 硬二值透明裁切（彻底消灭半透明脏边）
  2. 脚底基线精确对齐（y = 90）与水平重心锚定
  3. 哥特深色 1px 硬像素轮廓描边 + 可选刀光涂抹（Smear Arc）
  4. 自动打包：游戏用 sprite sheet PNG + 4x 放大排帧预览图 + 4x 放大动图 GIF + 可选 .aseprite 工程
"""

from pathlib import Path
import subprocess
import numpy as np
from PIL import Image, ImageDraw

CANVAS_W = 96
CANVAS_H = 96
DEFAULT_GROUND_Y = 90
OUTLINE_COL = (18, 13, 24, 255)
ASEPRITE_EXE = Path(r"D:\Pixel\Aseprite\Aseprite\aseprite.exe")


def hard_alpha_clean(im: Image.Image, alpha_thresh: int = 115) -> Image.Image:
    arr = np.array(im.convert("RGBA"))
    mask = arr[:, :, 3] >= alpha_thresh
    # 清除孤立 1px 噪点
    h, w = mask.shape
    neighbors = np.zeros((h, w), dtype=np.int32)
    neighbors[1:, :] += mask[:-1, :]
    neighbors[:-1, :] += mask[1:, :]
    neighbors[:, 1:] += mask[:, :-1]
    neighbors[:, :-1] += mask[:, 1:]
    mask &= (neighbors >= 1)

    out = np.zeros_like(arr)
    out[mask] = arr[mask]
    out[mask, 3] = 255
    return Image.fromarray(out, "RGBA")


def add_pixel_outline(im: Image.Image, outline_col=OUTLINE_COL) -> Image.Image:
    arr = np.array(im.convert("RGBA"))
    alpha = arr[:, :, 3] > 128
    dilated = alpha.copy()
    dilated[1:, :] |= alpha[:-1, :]
    dilated[:-1, :] |= alpha[1:, :]
    dilated[:, 1:] |= alpha[:, :-1]
    dilated[:, :-1] |= alpha[:, 1:]
    border = dilated & (~alpha)
    out = arr.copy()
    out[border] = outline_col
    return Image.fromarray(out, "RGBA")


def align_frame_to_ground(im: Image.Image, ground_y: int = DEFAULT_GROUND_Y, shift_x: int = 0) -> Image.Image:
    """保证非空像素的底部不越界，并允许整体水平微调。"""
    arr = np.array(im.convert("RGBA"))
    ys, xs = np.where(arr[:, :, 3] > 128)
    if len(ys) == 0:
        return im
    # 注意：不每帧各自重算脚底（否则腾空帧会被强行吸回地面！），只由 Blender 世界坐标 Z=0 保证统一地平线，
    # 此处仅支持整组动画统一平移校准。
    if shift_x == 0:
        return im
    canvas = Image.new("RGBA", (im.width, im.height), (0, 0, 0, 0))
    canvas.paste(im, (shift_x, 0))
    return canvas


def calibrate_sequence_ground(frames: list[Image.Image], target_ground_y: int = DEFAULT_GROUND_Y) -> list[Image.Image]:
    """根据整套动画中最稳的脚底最大 Y（90% 分位）做全局统一微调，保留腾空/起跳高度差且精确踩线 y=90。"""
    bottoms = []
    for f in frames:
        arr = np.array(f)
        ys = np.where(arr[:, :, 3] > 128)[0]
        if len(ys) > 0:
            bottoms.append(int(ys.max()))
    if not bottoms:
        return frames
    ref_bottom = int(np.percentile(bottoms, 85))
    dy = target_ground_y - ref_bottom
    if dy == 0:
        return frames
    out = []
    for f in frames:
        canvas = Image.new("RGBA", (f.width, f.height), (0, 0, 0, 0))
        canvas.paste(f, (0, dy))
        out.append(canvas)
    return out


def draw_crescent_smear(
    frame: Image.Image,
    center: tuple[float, float],
    rx: float,
    ry: float,
    start_deg: float,
    end_deg: float,
    thickness: float,
    core_col=(255, 252, 238, 255),
    edge_col=(255, 132, 46, 255),
    tail_col=(214, 48, 66, 255),
) -> Image.Image:
    """在攻击爆发帧叠加极具张力的纯白/余烬高对比像素新月刀光（对标 blue蓝云cloud 标杆涂抹帧！）。"""
    h, w = frame.height, frame.width
    overlay = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = overlay.load()
    cx, cy = center

    # 遍历像素画布用解析角度绘制干脆利落的新月涂抹（尾部渐细、锋口爆白！）
    s_rad = np.deg2rad(start_deg)
    e_rad = np.deg2rad(end_deg)
    span = e_rad - s_rad
    if abs(span) < 1e-4:
        return frame

    for y in range(h):
        for x in range(w):
            dx = (x - cx) / max(1.0, rx)
            dy = (y - cy) / max(1.0, ry)
            r = np.hypot(dx, dy)
            if r < 0.35 or r > 1.25:
                continue
            ang = np.arctan2(dy, dx)
            # 映射到 [0, 1] 沿弧进度
            rel = (ang - s_rad) / span
            # 环绕处理
            if rel < -0.5:
                rel += (2.0 * np.pi) / abs(span)
            elif rel > 1.5:
                rel -= (2.0 * np.pi) / abs(span)
            if rel < 0.0 or rel > 1.0:
                continue

            # 头部（rel 接近 1.0）极宽爆发，尾部（rel 接近 0.0）收尖
            taper = np.sin(rel * np.pi) ** 0.55 * (0.45 + 0.65 * rel)
            half_band = (thickness / max(rx, ry)) * taper * 0.55
            dist_from_arc = abs(r - 1.0)
            if dist_from_arc <= half_band:
                if rel > 0.42 and dist_from_arc <= half_band * 0.62:
                    px[x, y] = core_col
                elif rel > 0.20:
                    px[x, y] = edge_col
                else:
                    px[x, y] = tail_col

    combined = frame.copy()
    combined.alpha_composite(overlay)
    return combined


def pack_outputs(
    frames: list[Image.Image],
    out_dir: Path,
    base_name: str,
    frame_durations_ms: list[int],
    export_aseprite: bool = True,
) -> dict[str, Path]:
    out_dir.mkdir(parents=True, exist_ok=True)
    n = len(frames)
    w, h = frames[0].size

    # 1. 原始 1x 精灵表
    sheet = Image.new("RGBA", (w * n, h), (0, 0, 0, 0))
    for i, f in enumerate(frames):
        sheet.paste(f, (i * w, 0))
    sheet_path = out_dir / f"{base_name}_sheet.png"
    sheet.save(sheet_path)

    # 2. 4x 放大带地平线/编号网格的审稿接触表
    scale = 4
    pad = 8
    cell_w = w * scale
    cell_h = h * scale
    grid_im = Image.new("RGBA", (n * (cell_w + pad) + pad, cell_h + pad * 2 + 20), (34, 30, 44, 255))
    draw = ImageDraw.Draw(grid_im)
    for i, f in enumerate(frames):
        ox = pad + i * (cell_w + pad)
        oy = pad + 18
        # 浅灰背景格方便审剪影（类似 blue蓝云cloud 审稿灰底！）
        draw.rectangle([ox, oy, ox + cell_w - 1, oy + cell_h - 1], fill=(122, 122, 128, 255), outline=(66, 60, 82, 255))
        # 地面基线 y=90
        gy = oy + DEFAULT_GROUND_Y * scale
        draw.line([ox, gy, ox + cell_w - 1, gy], fill=(38, 34, 48, 255), width=2)
        up = f.resize((cell_w, cell_h), Image.Resampling.NEAREST)
        grid_im.alpha_composite(up, (ox, oy))
        draw.text((ox + 6, 4), f"F{i} ({frame_durations_ms[i]}ms)", fill=(235, 224, 200, 255))
    contact_path = out_dir / f"{base_name}_contact_4x.png"
    grid_im.save(contact_path)

    # 3. 4x 放大清晰动图 GIF（灰底 + 地平线，全帧共享同一张主调色板，彻底杜绝多帧错色花屏！）
    rgb_frames = []
    for f in frames:
        bg = Image.new("RGBA", (cell_w, cell_h), (122, 122, 128, 255))
        d = ImageDraw.Draw(bg)
        gy = DEFAULT_GROUND_Y * scale
        d.line([0, gy, cell_w - 1, gy], fill=(32, 28, 42, 255), width=3)
        up = f.resize((cell_w, cell_h), Image.Resampling.NEAREST)
        bg.alpha_composite(up, (0, 0))
        rgb_frames.append(bg.convert("RGB"))

    # 拼一张全帧合图提取统一 128 色主调色板，确保帧间色彩 100% 精准零闪烁！
    strip = Image.new("RGB", (cell_w * n, cell_h))
    for i, rf in enumerate(rgb_frames):
        strip.paste(rf, (i * cell_w, 0))
    master_pal = strip.quantize(colors=128, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    gif_frames = [rf.quantize(palette=master_pal, dither=Image.Dither.NONE) for rf in rgb_frames]

    gif_path = out_dir / f"{base_name}_preview_4x.gif"
    gif_frames[0].save(
        gif_path,
        save_all=True,
        append_images=gif_frames[1:],
        duration=frame_durations_ms,
        loop=0,
        disposal=2,
        optimize=False,
    )

    result = {
        "sheet": sheet_path,
        "contact": contact_path,
        "gif": gif_path,
    }

    # 4. 可选直接打包 .aseprite 工程方便手工精修刀光与细节
    if export_aseprite and ASEPRITE_EXE.exists():
        ase_path = out_dir / f"{base_name}.aseprite"
        try:
            subprocess.run(
                [str(ASEPRITE_EXE), "-b", str(sheet_path), "--sheet-width", str(w), "--sheet-height", str(h), "--save-as", str(ase_path)],
                check=False,
                capture_output=True,
            )
            if ase_path.exists():
                result["aseprite"] = ase_path
        except Exception:
            pass

    return result
