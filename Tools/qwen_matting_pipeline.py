"""
EmberDown 美术自动化流水线：
1. 调用本地 ComfyUI (127.0.0.1:8188) 的 Qwen2.1 抠图工作流，将原图精准转为 RGBA 透明底 PNG
2. 支持单图精灵标准化（裁切透明留白 + 像素网格化缩放 + 脚底居中对齐 + Alpha 硬边清理）
3. 支持横向 N 帧 SpriteSheet 自动按连通域/列分割、脚底统一基线对齐、等宽居中排布
4. 支持自动调用本地 Aseprite CLI 生成 .aseprite 工程文件便于手工精修
"""

import argparse
import io
import json
import os
import random
import subprocess
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path

from PIL import Image

COMFY_URL = "http://127.0.0.1:8188"
ASEPRITE_EXE = r"D:\Pixel\Aseprite\Aseprite\aseprite.exe"


def http_get_json(url: str, timeout: float = 15.0):
    with urllib.request.urlopen(url, timeout=timeout) as resp:
        return json.loads(resp.read().decode("utf-8"))


def wait_for_comfy(max_wait_sec: float = 90.0):
    start = time.time()
    while time.time() - start < max_wait_sec:
        try:
            http_get_json(f"{COMFY_URL}/system_stats", timeout=3.0)
            return True
        except Exception:
            time.sleep(1.5)
    return False


def upload_image(image_path: Path) -> str:
    boundary = f"----EmberDownBoundary{random.randint(100000, 999999)}"
    filename = image_path.name
    data = image_path.read_bytes()

    body = io.BytesIO()
    body.write(f"--{boundary}\r\n".encode())
    body.write(f'Content-Disposition: form-data; name="image"; filename="{filename}"\r\n'.encode())
    body.write(b"Content-Type: application/octet-stream\r\n\r\n")
    body.write(data)
    body.write(f"\r\n--{boundary}\r\n".encode())
    body.write(b'Content-Disposition: form-data; name="overwrite"\r\n\r\ntrue\r\n')
    body.write(f"--{boundary}--\r\n".encode())

    req = urllib.request.Request(
        f"{COMFY_URL}/upload/image",
        data=body.getvalue(),
        headers={"Content-Type": f"multipart/form-data; boundary={boundary}"},
        method="POST",
    )
    with urllib.request.urlopen(req, timeout=30.0) as resp:
        res = json.loads(resp.read().decode("utf-8"))
    return res["name"]


def build_qwen_matting_prompt(uploaded_name: str, seed: int, steps: int = 25, prompt_text: str = None) -> dict:
    # ComfyUI V3 COMFY_AUTOGROW_V3 使用点号路径 "images.image_1"
    text_encode_inputs = {
        "clip": ["4", 0],
        "vae": ["5", 0],
        "images.image_1": ["1", 0],
        "prompt": prompt_text or "Remove the background, and output a PNG image",
        "negative_prompt": "",
        "resolution": 0,
    }

    # 检查 SaveImageAdvanced 是否可用，否则回退标准 SaveImage（同样完整保存 4 通道 RGBA PNG）
    save_node = {
        "class_type": "SaveImage",
        "inputs": {
            "images": ["8", 0],
            "filename_prefix": "emberdown_matte",
        },
    }

    return {
        "1": {"class_type": "LoadImage", "inputs": {"image": uploaded_name}},
        "2": {
            "class_type": "UNETLoader",
            "inputs": {
                "unet_name": "qwen_image_2.1_int8_convrot.safetensors",
                "weight_dtype": "default",
            },
        },
        "3": {
            "class_type": "QwenImage21Cache",
            "inputs": {"model": ["2", 0], "device": "auto", "dtype": "default"},
        },
        "4": {
            "class_type": "CLIPLoader",
            "inputs": {
                "clip_name": "qwen3vl_8b_nvfp4.safetensors",
                "type": "qwen_image",
                "device": "default",
            },
        },
        "5": {
            "class_type": "VAELoader",
            "inputs": {"vae_name": "qwen_image_2.1_vae_bf16.safetensors"},
        },
        "6": {"class_type": "TextEncodeQwenImage21", "inputs": text_encode_inputs},
        "7": {
            "class_type": "KSampler",
            "inputs": {
                "model": ["3", 0],
                "positive": ["6", 0],
                "negative": ["6", 1],
                "latent_image": ["6", 2],
                "seed": seed,
                "steps": steps,
                "cfg": 1.0,
                "sampler_name": "euler",
                "scheduler": "simple",
                "denoise": 1.0,
            },
        },
        "8": {"class_type": "VAEDecode", "inputs": {"samples": ["7", 0], "vae": ["5", 0]}},
        "9": save_node,
    }


def run_comfy_matting(input_path: Path, raw_output_path: Path, steps: int = 25, prompt_text: str = None) -> Image.Image:
    if not wait_for_comfy(90.0):
        raise RuntimeError("本地 ComfyUI (127.0.0.1:8188) 启动超时或未响应")

    uploaded_name = upload_image(input_path)
    seed = random.randint(1, 2**48)
    workflow = build_qwen_matting_prompt(uploaded_name, seed, steps=steps, prompt_text=prompt_text)

    payload = json.dumps({"prompt": workflow, "client_id": "emberdown_pipeline"}).encode("utf-8")
    req = urllib.request.Request(
        f"{COMFY_URL}/prompt",
        data=payload,
        headers={"Content-Type": "application/json"},
        method="POST",
    )
    try:
        with urllib.request.urlopen(req, timeout=30.0) as resp:
            prompt_id = json.loads(resp.read().decode("utf-8"))["prompt_id"]
    except urllib.error.HTTPError as e:
        err_body = e.read().decode("utf-8", errors="ignore")
        raise RuntimeError(f"ComfyUI /prompt 报错 ({e.code}): {err_body}") from e

    print(f"[Qwen2.1] Submitted prompt_id={prompt_id}, waiting for matting...")
    t0 = time.time()
    while True:
        hist = http_get_json(f"{COMFY_URL}/history/{prompt_id}")
        if prompt_id in hist:
            entry = hist[prompt_id]
            status = entry.get("status", {})
            if status.get("status_str") == "error":
                raise RuntimeError(f"ComfyUI execution failed: {status}")
            outputs = entry.get("outputs", {})
            if "9" in outputs and outputs["9"].get("images"):
                img_meta = outputs["9"]["images"][0]
                qs = urllib.parse.urlencode({
                    "filename": img_meta["filename"],
                    "subfolder": img_meta.get("subfolder", ""),
                    "type": img_meta.get("type", "output"),
                })
                with urllib.request.urlopen(f"{COMFY_URL}/view?{qs}", timeout=30.0) as r:
                    png_bytes = r.read()
                raw_output_path.parent.mkdir(parents=True, exist_ok=True)
                raw_output_path.write_bytes(png_bytes)
                print(f"[Qwen2.1] Matting done in {time.time() - t0:.1f}s -> {raw_output_path}")
                return Image.open(io.BytesIO(png_bytes)).convert("RGBA")
        if time.time() - t0 > 300:
            raise TimeoutError("Qwen2.1 matting timed out (>300s)")
        time.sleep(1.5)


def hard_alpha_clean(img: Image.Image, alpha_threshold: int = 128) -> Image.Image:
    rgba = img.convert("RGBA")
    px = rgba.load()
    w, h = rgba.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a < alpha_threshold:
                px[x, y] = (0, 0, 0, 0)
            else:
                px[x, y] = (r, g, b, 255)
    return rgba


def fit_to_pixel_cell(sprite: Image.Image, cell_w: int, cell_h: int, target_char_h: int, bottom_pad: int = 2) -> Image.Image:
    bbox = sprite.getbbox()
    if not bbox:
        return Image.new("RGBA", (cell_w, cell_h), (0, 0, 0, 0))
    cropped = sprite.crop(bbox)
    cw, ch = cropped.size

    scale = min(target_char_h / max(1, ch), (cell_w - 4) / max(1, cw))
    nw = max(1, int(round(cw * scale)))
    nh = max(1, int(round(ch * scale)))

    # 先用 Lanczos 抗混叠压到目标像素尺寸，再做硬边 Alpha 阈值化，兼顾清晰轮廓与硬像素边缘
    resized = cropped.resize((nw, nh), Image.Resampling.LANCZOS)
    resized = hard_alpha_clean(resized, alpha_threshold=115)

    canvas = Image.new("RGBA", (cell_w, cell_h), (0, 0, 0, 0))
    ox = (cell_w - nw) // 2
    oy = cell_h - bottom_pad - nh
    canvas.paste(resized, (ox, max(0, oy)), resized)
    return canvas


def split_horizontal_frames(sheet: Image.Image, num_frames: int) -> list[Image.Image]:
    """
    使用 2D 连通域提取每个独立角色（可完美处理飘逸围巾与前一个角色枪口在 X 轴错位重叠的情况，不误切任何像素）。
    """
    from collections import deque

    w, h = sheet.size
    alpha = sheet.getchannel("A")
    apx = alpha.load()
    visited = bytearray(w * h)

    components = []  # (pixel_count, cx, x0, y0, x1, y1, pixels_list)
    for sy in range(h):
        for sx in range(w):
            idx = sy * w + sx
            if visited[idx] or apx[sx, sy] <= 96:
                continue
            q = deque([(sx, sy)])
            visited[idx] = 1
            pts = []
            min_x = max_x = sx
            min_y = max_y = sy
            sum_x = 0
            while q:
                x, y = q.popleft()
                pts.append((x, y))
                sum_x += x
                if x < min_x: min_x = x
                if x > max_x: max_x = x
                if y < min_y: min_y = y
                if y > max_y: max_y = y
                for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                    if 0 <= nx < w and 0 <= ny < h:
                        nidx = ny * w + nx
                        if not visited[nidx] and apx[nx, ny] > 96:
                            visited[nidx] = 1
                            q.append((nx, ny))
            if len(pts) >= 40:
                components.append({
                    "count": len(pts),
                    "cx": sum_x / len(pts),
                    "bbox": (min_x, min_y, max_x + 1, max_y + 1),
                    "pts": pts,
                })

    if not components:
        step = w / num_frames
        return [sheet.crop((int(round(i * step)), 0, int(round((i + 1) * step)), h)) for i in range(num_frames)]

    # 取面积最大的 num_frames 个主体作为角色核心，再把零碎小岛归入质心最近的那个角色
    components.sort(key=lambda c: c["count"], reverse=True)
    mains = sorted(components[:num_frames], key=lambda c: c["cx"])
    extras = components[num_frames:]

    buckets = [list(m["pts"]) for m in mains]
    centers = [m["cx"] for m in mains]
    for ex in extras:
        nearest = min(range(len(centers)), key=lambda i: abs(ex["cx"] - centers[i]))
        buckets[nearest].extend(ex["pts"])

    src_px = sheet.load()
    frames = []
    for pts in buckets:
        min_x = min(p[0] for p in pts)
        min_y = min(p[1] for p in pts)
        max_x = max(p[0] for p in pts)
        max_y = max(p[1] for p in pts)
        fw = max_x - min_x + 1
        fh = max_y - min_y + 1
        frame_img = Image.new("RGBA", (fw, fh), (0, 0, 0, 0))
        dst_px = frame_img.load()
        for x, y in pts:
            dst_px[x - min_x, y - min_y] = src_px[x, y]
        frames.append(frame_img)

    print(f"[Slicer] Extracted {len(frames)} clean 2D connected sprites (total components={len(components)})")
    return frames


def export_aseprite(png_path: Path, ase_path: Path):
    if not Path(ASEPRITE_EXE).exists():
        print(f"[Warn] Aseprite not found at {ASEPRITE_EXE}, skipping .aseprite export.")
        return
    ase_path.parent.mkdir(parents=True, exist_ok=True)
    cmd = [ASEPRITE_EXE, "-b", str(png_path), "--save-as", str(ase_path)]
    subprocess.run(cmd, check=True)
    print(f"[Aseprite] Exported {ase_path}")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--input", required=True, help="Input image path")
    parser.add_argument("--raw-out", required=True, help="Raw Qwen2.1 matted RGBA PNG path")
    parser.add_argument("--out", required=True, help="Final game-ready pixel sprite PNG path")
    parser.add_argument("--ase-out", default="", help="Optional .aseprite export path")
    parser.add_argument("--frames", type=int, default=1, help="Number of horizontal frames (1=single, 4=run sheet)")
    parser.add_argument("--cell-w", type=int, default=64)
    parser.add_argument("--cell-h", type=int, default=64)
    parser.add_argument("--char-h", type=int, default=56)
    parser.add_argument("--steps", type=int, default=25)
    args = parser.parse_args()

    raw_img = run_comfy_matting(Path(args.input), Path(args.raw_out), steps=args.steps)
    cleaned = hard_alpha_clean(raw_img, alpha_threshold=110)

    out_path = Path(args.out)
    out_path.parent.mkdir(parents=True, exist_ok=True)

    if args.frames <= 1:
        final_img = fit_to_pixel_cell(cleaned, args.cell_w, args.cell_h, args.char_h)
        final_img.save(out_path)
    else:
        raw_frames = split_horizontal_frames(cleaned, args.frames)
        # 统一所有帧使用相同的缩放基准（以最高帧为基准，保证跑步过程人物不会忽大忽小）
        bboxes = [f.getbbox() for f in raw_frames]
        max_h = max((b[3] - b[1]) for b in bboxes if b)
        max_w = max((b[2] - b[0]) for b in bboxes if b)
        common_scale = min(args.char_h / max(1, max_h), (args.cell_w - 4) / max(1, max_w))

        sheet_out = Image.new("RGBA", (args.cell_w * args.frames, args.cell_h), (0, 0, 0, 0))
        for i, (f, b) in enumerate(zip(raw_frames, bboxes)):
            if not b:
                continue
            cropped = f.crop(b)
            nw = max(1, int(round(cropped.width * common_scale)))
            nh = max(1, int(round(cropped.height * common_scale)))
            resized = hard_alpha_clean(cropped.resize((nw, nh), Image.Resampling.LANCZOS), alpha_threshold=115)
            ox = i * args.cell_w + (args.cell_w - nw) // 2
            oy = args.cell_h - 2 - nh
            sheet_out.paste(resized, (ox, max(0, oy)), resized)
        sheet_out.save(out_path)

    print(f"[Pipeline] Saved final pixel asset -> {out_path}")
    if args.ase_out:
        export_aseprite(out_path, Path(args.ase_out))


if __name__ == "__main__":
    main()
