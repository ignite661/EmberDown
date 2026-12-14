"""
EmberDown · 本地 GPU (Qwen-Image 2.1) 哥特铜版/古铜金箔星徽批量炼制与纯净去黑底抠图管线：
- 全程调用本地 ComfyUI (http://127.0.0.1:8188/) 运行 Qwen-Image 2.1 (qwen_image_2.1_int8_convrot.safetensors)
- 严格统一 16 世纪多雷铜版蚀刻 + 古铜金箔 + 羊皮骨白 + 干涸暗血的低饱和哥特神学/炼金纹章画风，
  彻底淘汰塑料圆形底座、糖果色与程序几何多边形！
- 在纯黑 #000000 虚空底上出图，随后用平滑去黑底 + 自动紧裁居中 + 柔和暗影托底导出 160x160 / 224x224 高清透明 PNG。
"""

import json
import time
import urllib.parse
import urllib.request
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import binary_fill_holes, gaussian_filter

API_BASE = "http://127.0.0.1:8188"
PROJECT_DIR = Path(r"d:\Godot\GodotProject\EmberDown")
RAW_OUT = PROJECT_DIR / "Tools" / "raw_cache" / "starmap_crests_v2"
RAW_OUT.mkdir(parents=True, exist_ok=True)
GAME_OUT = PROJECT_DIR / "Assets" / "Sprites" / "UI" / "StarMap"
GAME_OUT.mkdir(parents=True, exist_ok=True)
SCRATCH_DIR = Path(
    r"C:\Users\Administrator\.gemini\antigravity\brain\34ede8de-2f04-458d-aff2-f4f36b3a998a\scratch"
)
SCRATCH_DIR.mkdir(parents=True, exist_ok=True)

STYLE_PREFIX = (
    "Single isolated medieval dark-fantasy gothic engraving emblem on a completely flat, pure solid pitch-black #000000 background. "
    "16th-century Gustave Dore copperplate etching and tarnished antique bronze gold-leaf ink illustration, "
    "fine weathered hand-inked crosshatching and delicate filigree, Blasphemous and Elden Ring relic icon aesthetic, "
    "muted dignified palette of tarnished antique gold, aged bone ivory, and subtle dried oxblood crimson. "
    "Strictly NO circular border, NO ring frame, NO coin disc, NO shield backdrop, NO glowing mist, NO fog, NO smoke clouds, "
    "NO text, NO letters, NO words, NO watermark. Centered with generous empty pure-black #000000 margin on all four sides, "
    "bold unmistakable silhouette readable at small map icon scale. "
)

CREST_SPECS = [
    (
        "icon_node_combat.png",
        160,
        401101,
        "Subject: Two weathered medieval gothic longswords crossed diagonally in an X, tarnished bone-silver blades with delicate etched fullers and ornate antique bronze crossguards entwined with a small dark iron thorn twig.",
    ),
    (
        "icon_node_bloodtide.png",
        160,
        401202,
        "Subject: A razor-slender antique tarnished-gold crescent moon cradling three delicate falling teardrops of dried dark crimson blood, gothic woodcut engraving style with fine filigree stars.",
    ),
    (
        "icon_node_elite.png",
        168,
        401303,
        "Subject: A sinister narrow gothic horned demon skull in weathered bone-ivory and dried-crimson ink, sweeping curved goat horns tangled in sharp dark thorns, hollow shadowed eye sockets with tiny glowing ember pinpoints.",
    ),
    (
        "icon_node_campfire.png",
        160,
        401404,
        "Subject: An ancient medieval wrought-iron gothic brazier bowl resting on crossed charred logs, with graceful sinuous hand-inked tongues of tarnished amber-gold fire rising upward and a few tiny ember sparks.",
    ),
    (
        "icon_node_shop.png",
        160,
        401505,
        "Subject: An ornate antique gothic merchant balance scale hanging from a slender wrought-iron crescent hook, tarnished brass beams and delicate silver-tinted weighing pans holding tiny ancient coins.",
    ),
    (
        "icon_node_treasure.png",
        176,
        401606,
        "Subject: A regal medieval ironbound gothic reliquary treasure chest seen straight-on, antique hammered gold filigree straps, tiny cathedral crown clasp in the center, and delicate engraved starlight rays above its lid.",
    ),
    (
        "icon_node_event.png",
        160,
        401707,
        "Subject: An ornate hand-drawn medieval calligraphic gothic question mark symbol sculpted in weathered antique silver-bronze, gently entwined with slender thorny vines and a tiny four-point star diamond dot underneath.",
    ),
    (
        "icon_node_oracle.png",
        180,
        401808,
        "Subject: A solemn medieval occult All-Seeing Eye suspended inside a slender elongated gothic four-point cathedral cross-star, tarnished antique gold leaf with delicate etched astronomical rays and slender crescent arcs.",
    ),
    (
        "icon_node_boss.png",
        224,
        401909,
        "Subject: A colossal ominous horned iron-crowned furnace demon skull emblem, jagged antique bronze gothic iron crown, fierce curved ram horns, vertical iron furnace-grate lower jaw visor, tiny molten amber eye slits, weathered dried crimson and blackened bronze engraving.",
    ),
    (
        "icon_node_start.png",
        160,
        401010,
        "Subject: An antique gothic pointed cathedral archway with a single small glowing pilgrim lantern flame suspended inside the open arch, tarnished bronze and weathered bone-ivory copperplate linework.",
    ),
]


def submit_qwen_job(prompt_text: str, seed: int, prefix: str, size: int = 768) -> str:
    graph = {
        "1": {
            "class_type": "UNETLoader",
            "inputs": {
                "unet_name": "qwen_image_2.1_int8_convrot.safetensors",
                "weight_dtype": "default",
            },
        },
        "2": {
            "class_type": "CLIPLoader",
            "inputs": {
                "clip_name": "qwen3vl_8b_nvfp4.safetensors",
                "type": "qwen_image",
                "device": "default",
            },
        },
        "3": {
            "class_type": "VAELoader",
            "inputs": {
                "vae_name": "qwen_image_2.1_vae_bf16.safetensors",
            },
        },
        "4": {
            "class_type": "TextEncodeQwenImage21",
            "inputs": {
                "clip": ["2", 0],
                "prompt": prompt_text,
                "negative_prompt": "",
                "resolution": size,
            },
        },
        "5": {
            "class_type": "EmptyLatentImage",
            "inputs": {
                "width": size,
                "height": size,
                "batch_size": 1,
            },
        },
        "6": {
            "class_type": "KSampler",
            "inputs": {
                "model": ["1", 0],
                "positive": ["4", 0],
                "negative": ["4", 1],
                "latent_image": ["5", 0],
                "seed": seed,
                "steps": 22,
                "cfg": 1.0,
                "sampler_name": "euler",
                "scheduler": "simple",
                "denoise": 1.0,
            },
        },
        "7": {
            "class_type": "VAEDecode",
            "inputs": {
                "samples": ["6", 0],
                "vae": ["3", 0],
            },
        },
        "8": {
            "class_type": "SaveImage",
            "inputs": {
                "images": ["7", 0],
                "filename_prefix": f"emberdown_starmap/{prefix}",
            },
        },
    }
    payload = json.dumps({"prompt": graph}).encode("utf-8")
    req = urllib.request.Request(
        f"{API_BASE}/prompt",
        data=payload,
        headers={"Content-Type": "application/json"},
    )
    with urllib.request.urlopen(req, timeout=20) as resp:
        res = json.loads(resp.read().decode("utf-8"))
    return res["prompt_id"]


def wait_and_download(prompt_id: str, dest_path: Path) -> Path:
    t0 = time.time()
    while time.time() - t0 < 240:
        with urllib.request.urlopen(f"{API_BASE}/history/{prompt_id}", timeout=15) as r:
            hist = json.loads(r.read().decode("utf-8"))
        if prompt_id in hist:
            entry = hist[prompt_id]
            status = entry.get("status", {})
            if status.get("status_str") == "error":
                raise RuntimeError(f"ComfyUI error on {prompt_id}: {status}")
            outputs = entry.get("outputs", {})
            if "8" in outputs and outputs["8"].get("images"):
                img_info = outputs["8"]["images"][0]
                qs = urllib.parse.urlencode(
                    {
                        "filename": img_info["filename"],
                        "subfolder": img_info.get("subfolder", ""),
                        "type": img_info.get("type", "output"),
                    }
                )
                with urllib.request.urlopen(f"{API_BASE}/view?{qs}", timeout=20) as vr:
                    dest_path.write_bytes(vr.read())
                return dest_path
        time.sleep(1.0)
    raise TimeoutError(f"Timeout waiting for ComfyUI job {prompt_id}")


def extract_clean_crest_png(raw_path: Path, out_path: Path, out_size: int) -> Image.Image:
    """
    将纯黑 #000000 虚空底上的手绘铜版纹章纯净去黑底，保留内部深暗雕纹、去除边缘黑边，
    自动紧裁居中并叠一层极克制的暖黑墨晕（确保浮在《万魔殿》任何明暗区域上都锐利自然！）。
    """
    img = Image.open(raw_path).convert("RGB")
    arr = np.asarray(img, dtype=np.float32) / 255.0
    H, W, _ = arr.shape

    # 估计四周角落的背景基准亮度（处理偶尔极微弱的暗灰底色）
    border = np.concatenate(
        [
            arr[:24, :, :].reshape(-1, 3),
            arr[-24:, :, :].reshape(-1, 3),
            arr[:, :24, :].reshape(-1, 3),
            arr[:, -24:, :].reshape(-1, 3),
        ],
        axis=0,
    )
    bg_rgb = np.percentile(border, 85, axis=0)

    # 计算相对纯黑底的色差强度（兼容古铜暗金与暗血红细节！）
    diff = np.maximum(arr - bg_rgb[None, None, :], 0.0)
    strength = np.maximum(np.max(diff, axis=2), 0.299 * diff[:, :, 0] + 0.587 * diff[:, :, 1] + 0.114 * diff[:, :, 2])

    # 软过渡提取前景 Alpha（完全不留死黑底，同时保护纤细蚀刻线条）
    raw_alpha = np.clip((strength - 0.045) / 0.175, 0.0, 1.0)
    raw_alpha = np.power(raw_alpha, 0.85)

    # 填充纹章闭合轮廓内部（例如骷髅眼窝、胸甲缝隙里的真实暗部墨色！）
    solid_mask = strength > 0.11
    filled_interior = binary_fill_holes(solid_mask)
    # 仅保留真正被雕纹围住的小面积内部暗洞，避免误填
    interior_only = filled_interior & (~solid_mask)
    interior_alpha = gaussian_filter(interior_only.astype(np.float32), sigma=1.2) * 0.88
    alpha = np.maximum(raw_alpha, interior_alpha)

    # 去黑底反预乘，避免半透明边缘发黑脏边
    unpremult = np.clip(diff / np.maximum(alpha[:, :, None], 0.18), 0.0, 1.0)
    # 内部暗部保持深暖黑曜色
    rgb = np.where(
        (raw_alpha < 0.25)[:, :, None] & (interior_alpha > 0.25)[:, :, None],
        np.array([0.055, 0.045, 0.068], dtype=np.float32)[None, None, :],
        unpremult,
    )

    # 统一微调成温和古铜高级色调（杜绝个别图偏刺眼亮黄或过冷死白）
    rgb = np.power(np.clip(rgb, 0.0, 1.0), 0.94)

    # 按有效 Alpha 紧裁外接框，留 12% 优雅呼吸边距
    ys, xs = np.where(alpha > 0.18)
    if len(xs) > 30 and len(ys) > 30:
        x0, x1 = int(xs.min()), int(xs.max())
        y0, y1 = int(ys.min()), int(ys.max())
        bw, bh = x1 - x0 + 1, y1 - y0 + 1
        side = int(max(bw, bh) * 1.24)
        cx, cy = (x0 + x1) * 0.5, (y0 + y1) * 0.5
        nx0 = int(round(cx - side * 0.5))
        ny0 = int(round(cy - side * 0.5))

        crop_rgb = np.zeros((side, side, 3), dtype=np.float32)
        crop_a = np.zeros((side, side), dtype=np.float32)

        sx0, sy0 = max(0, nx0), max(0, ny0)
        sx1, sy1 = min(W, nx0 + side), min(H, ny0 + side)
        dx0, dy0 = sx0 - nx0, sy0 - ny0
        crop_rgb[dy0 : dy0 + (sy1 - sy0), dx0 : dx0 + (sx1 - sx0)] = rgb[sy0:sy1, sx0:sx1]
        crop_a[dy0 : dy0 + (sy1 - sy0), dx0 : dx0 + (sx1 - sx0)] = alpha[sy0:sy1, sx0:sx1]
    else:
        crop_rgb, crop_a = rgb, alpha

    # 叠一层极克制的深暗底晕阴影（让镂空纹章浮在《万魔殿》任何亮火柱或暗云上都宛如实物浮雕！）
    shadow_a = gaussian_filter(crop_a, sigma=max(2.0, crop_a.shape[0] * 0.026)) * 0.88
    sh_rgb = np.zeros_like(crop_rgb)
    sh_rgb[:, :, 0] = 0.025
    sh_rgb[:, :, 1] = 0.018
    sh_rgb[:, :, 2] = 0.036

    fg_a = crop_a[:, :, None]
    out_rgb = sh_rgb * (1.0 - fg_a) + crop_rgb * fg_a
    out_a = np.clip(shadow_a * (1.0 - crop_a) + crop_a, 0.0, 1.0)

    rgba = np.concatenate([out_rgb, out_a[:, :, None]], axis=2)
    final = Image.fromarray((np.clip(rgba, 0.0, 1.0) * 255.0).astype(np.uint8), mode="RGBA")
    final = final.resize((out_size, out_size), Image.Resampling.LANCZOS)
    final.save(out_path)
    return final


def main():
    extracted = []
    for idx, (filename, out_size, seed, subj) in enumerate(CREST_SPECS, start=1):
        stem = filename[:-4]
        raw_path = RAW_OUT / f"{stem}_raw.png"
        if not raw_path.exists():
            t0 = time.time()
            pid = submit_qwen_job(STYLE_PREFIX + subj, seed, stem, size=768)
            wait_and_download(pid, raw_path)
            print(f"[{idx:02d}/{len(CREST_SPECS)}] Generated {filename} in {time.time() - t0:.1f}s")
        else:
            print(f"[{idx:02d}/{len(CREST_SPECS)}] Reusing cached {raw_path.name}")

        crest_img = extract_clean_crest_png(raw_path, GAME_OUT / filename, out_size)
        extracted.append((filename, crest_img))

    # 拼一张真画布底（直接叠在《万魔殿》局部底色上！）的 5x2 验收接触表，检验零黑边与融画质感！
    bg = Image.open(GAME_OUT / "starmap_act1_bg.png").convert("RGBA").resize((1200, 520), Image.Resampling.LANCZOS)
    sheet = bg.copy()
    for i, (name, im) in enumerate(extracted):
        col = i % 5
        row = i // 5
        cx = 120 + col * 240
        cy = 135 + row * 250
        thumb = im.resize((164, 164), Image.Resampling.LANCZOS)
        sheet.paste(thumb, (cx - 82, cy - 82), thumb)
    preview_path = SCRATCH_DIR / "starmap_crests_v2_contact.png"
    sheet.convert("RGB").save(preview_path)
    print(f"Saved v2 GPU crests contact sheet -> {preview_path}")


if __name__ == "__main__":
    main()
