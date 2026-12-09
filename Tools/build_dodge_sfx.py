"""
EmberDown 战术翻滚专属音效工坊 (Assets/Audio/Sfx/dodge_roll.wav)
44.1kHz 16-bit Mono PCM WAV：
  Layer 1: 起身前扑的战术风衣疾风扫掠（带通扫频过滤噪声，干脆利落不刺耳）
  Layer 2: 中段团身擦过石板地的低频厚重磨擦感
  Layer 3: 0.23s 处战术靴着地缓冲的一声轻闷实踏（赋予动作真实物理重量！）
"""

from pathlib import Path
import wave
import numpy as np
from scipy.signal import butter, lfilter

ROOT = Path(r"d:\Godot\GodotProject\EmberDown")
OUT_WAV = ROOT / "Assets" / "Audio" / "Sfx" / "dodge_roll.wav"

SR = 44100
DUR = 0.34


def bp_filter(sig, low, high, order=2):
    b, a = butter(order, [low / (SR * 0.5), high / (SR * 0.5)], btype="band")
    return lfilter(b, a, sig)


def lp_filter(sig, cutoff, order=2):
    b, a = butter(order, cutoff / (SR * 0.5), btype="low")
    return lfilter(b, a, sig)


def build_dodge_roll():
    n = int(SR * DUR)
    t = np.linspace(0.0, DUR, n, endpoint=False)
    rng = np.random.default_rng(707)

    # Layer 1: 起手衣料疾风扫掠 (0.00 ~ 0.24s)
    raw_whoosh = rng.normal(0.0, 1.0, n)
    cloth_hi = bp_filter(raw_whoosh, 550, 2600, order=2)
    cloth_lo = bp_filter(raw_whoosh, 180, 680, order=2)
    env_whoosh = np.sin(np.clip(t / 0.23, 0.0, 1.0) * np.pi) ** 1.15
    env_whoosh[t > 0.23] = 0.0
    whoosh = (cloth_hi * 0.52 + cloth_lo * 0.85) * env_whoosh

    # Layer 2: 0.015s 起跳蹬地轻低频冲击
    t_push = np.maximum(0.0, t - 0.012)
    push_env = np.exp(-t_push * 42.0) * (t >= 0.012)
    push_freq = 125.0 * np.exp(-t_push * 14.0) + 48.0
    push_phase = 2.0 * np.pi * np.cumsum(push_freq) / SR
    push_thump = np.sin(push_phase) * push_env * 0.42

    # Layer 3: 0.225s 战术单膝缓冲着地轻闷踏响 + 细沙石摩擦
    t_land = np.maximum(0.0, t - 0.225)
    land_mask = (t >= 0.225).astype(np.float64)
    land_env = np.exp(-t_land * 34.0) * land_mask
    land_freq = 110.0 * np.exp(-t_land * 18.0) + 42.0
    land_phase = 2.0 * np.pi * np.cumsum(land_freq) / SR
    land_thump = np.sin(land_phase) * land_env * 0.48
    grit = bp_filter(rng.normal(0.0, 1.0, n), 900, 3400, order=2) * np.exp(-t_land * 26.0) * land_mask * 0.20

    mix = whoosh * 0.72 + push_thump + land_thump + grit
    mix = lp_filter(mix, 6200, order=2)

    # 平滑尾端淡出防爆音 + 峰值归一化至 -1.5 dB
    fade_n = int(SR * 0.018)
    mix[-fade_n:] *= np.linspace(1.0, 0.0, fade_n)
    peak = np.max(np.abs(mix)) + 1e-9
    mix = mix / peak * 0.84

    pcm = np.clip(mix * 32767.0, -32768, 32767).astype(np.int16)
    with wave.open(str(OUT_WAV), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())

    print(f"OK! Saved tactical roll SFX: {OUT_WAV} ({len(pcm)} samples)")


if __name__ == "__main__":
    build_dodge_roll()
