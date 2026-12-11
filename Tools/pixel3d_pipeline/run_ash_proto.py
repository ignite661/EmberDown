"""
一键运行 EmberDown 3D -> 硬像素管线验证：
1. 无头调用 Blender 5.2.4 渲染 96x96 原始赛璐珞帧
2. 调用 pixel_post.py 自动去杂边、统一脚底对齐 y=90、补 1px 哥特轮廓描边、在挥刀爆发帧叠加高对比纯白/余烬新月刀光
3. 打包生成精灵表 PNG、4x 审稿排帧图、4x 清晰动图 GIF 与 .aseprite 工程，并同步一份预览到对话产物目录！
"""

import shutil
import subprocess
import sys
from pathlib import Path
from PIL import Image

THIS_DIR = Path(__file__).resolve().parent
sys.path.insert(0, str(THIS_DIR))

from pixel_post import (
    add_pixel_outline,
    calibrate_sequence_ground,
    draw_crescent_smear,
    hard_alpha_clean,
    pack_outputs,
)

BLENDER_EXE = Path(r"D:\soft\blender-5.2.4-windows-x64\blender.exe")
ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
RAW_TMP = ROOT / "Tools" / "raw_cache" / "pixel3d_proto_raw"
OUT_DIR = ROOT / "Tools" / "raw_cache" / "pixel3d_proto_out"
ARTIFACT_DIR = Path(r"C:\Users\Administrator\.gemini\antigravity\brain\6d0227ae-0f29-43d5-ad62-4382b2ac1073")


def process_sequence(raw_subdir: Path, name: str, durations_ms: list[int], smear_cfg=None):
    files = sorted(raw_subdir.glob("*.png"))
    assert len(files) > 0, f"No frames in {raw_subdir}"

    frames = []
    for f in files:
        im = Image.open(f)
        im = hard_alpha_clean(im, alpha_thresh=110)
        im = add_pixel_outline(im)
        frames.append(im)

    frames = calibrate_sequence_ground(frames, target_ground_y=90)

    if smear_cfg:
        for idx, cfg in smear_cfg.items():
            if 0 <= idx < len(frames):
                frames[idx] = draw_crescent_smear(frames[idx], **cfg)

    outputs = pack_outputs(frames, OUT_DIR, name, durations_ms, export_aseprite=True)
    print(f"[{name}] packed ->", {k: str(v) for k, v in outputs.items()})
    return outputs


def main():
    if RAW_TMP.exists():
        shutil.rmtree(RAW_TMP)
    RAW_TMP.mkdir(parents=True, exist_ok=True)

    cmd = [
        str(BLENDER_EXE),
        "--background",
        "--factory-startup",
        "--python",
        str(THIS_DIR / "build_ash_3d_proto.py"),
        "--",
        str(RAW_TMP),
    ]
    print("Running Blender 5.2.4 headless render...")
    res = subprocess.run(cmd, capture_output=True, text=True)
    if res.returncode != 0 or "BLENDER_PROTO_RENDER_OK" not in res.stdout:
        print("STDOUT:", res.stdout[-1200:])
        print("STDERR:", res.stderr[-1200:])
        sys.exit(1)
    print("Blender render complete!")

    run_out = process_sequence(
        RAW_TMP / "run_6f",
        "ash3d_run_6f",
        durations_ms=[78, 72, 82, 78, 72, 82],
    )
    slash_out = process_sequence(
        RAW_TMP / "slash_8f",
        "ash3d_slash_8f",
        # 非匀速节奏（对标 blue蓝云cloud！）：蓄势 65ms -> 爆发涂抹 48ms -> 斩过 55ms -> 定格 95ms -> 4帧收招 65/65/70/80ms
        durations_ms=[65, 48, 55, 95, 65, 65, 70, 80],
        smear_cfg={
            1: dict(center=(57, 50), rx=34, ry=28, start_deg=-108, end_deg=54, thickness=12.0),
            2: dict(
                center=(58, 53), rx=33, ry=27, start_deg=-42, end_deg=66, thickness=6.5,
                core_col=(255, 228, 160, 235), edge_col=(240, 100, 42, 205), tail_col=(180, 34, 54, 165),
            ),
        },
    )

    # 拷贝 4x 审稿图与 GIF 到 artifact 目录方便展示与核验
    for key in ("contact", "gif"):
        shutil.copy2(run_out[key], ARTIFACT_DIR / run_out[key].name)
        shutil.copy2(slash_out[key], ARTIFACT_DIR / slash_out[key].name)
    print("ALL_DONE")


if __name__ == "__main__":
    main()
