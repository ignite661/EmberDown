"""
EmberDown · 命运星图场景化音频与破土大门音效合成工坊（44.1kHz 16-bit PCM WAV）：
- Act I（地狱·万魔殿）星辰音色：暗沉古铜钟磬 + 幽冷水晶泛音（配合代码动态小调音阶移调）
- 精英/首领悬停：低沉血弦震颤 + 铁钟余韵
- 神谕/圣棺悬停：圣堂空灵五度古钟泛音
- 展卷 / 收卷 / 落印定音：古卷微响 + 星盘铜鸣 + 礼拜堂落印共鸣
- Act I 深渊暗涌循环声景（starmap_ambience_hell.wav）：无缝首尾循环的低频地底风鸣 + 极克制远方幽魂泛音共振
- 大门破土升起（door_rise.wav）：石板崩裂 + 地底轰隆 + 铁链拖曳 + 落锁重鸣
"""

import math
import wave
from pathlib import Path

import numpy as np
from scipy.signal import butter, filtfilt, lfilter

SR = 44100
OUT_DIR = Path(r"d:\Godot\GodotProject\EmberDown\Assets\Audio\Sfx")
OUT_DIR.mkdir(parents=True, exist_ok=True)


def bandpass(sig: np.ndarray, low_hz: float, high_hz: float, order: int = 3) -> np.ndarray:
    nyq = 0.5 * SR
    b, a = butter(order, [max(10.0, low_hz) / nyq, min(nyq * 0.96, high_hz) / nyq], btype="band")
    return filtfilt(b, a, sig)


def lowpass(sig: np.ndarray, cutoff_hz: float, order: int = 3) -> np.ndarray:
    nyq = 0.5 * SR
    b, a = butter(order, min(nyq * 0.96, cutoff_hz) / nyq, btype="low")
    return lfilter(b, a, sig)


def highpass(sig: np.ndarray, cutoff_hz: float, order: int = 2) -> np.ndarray:
    nyq = 0.5 * SR
    b, a = butter(order, max(12.0, cutoff_hz) / nyq, btype="high")
    return lfilter(b, a, sig)


def simple_cathedral_reverb(sig: np.ndarray, wet: float = 0.38, decay: float = 0.58) -> np.ndarray:
    """轻量多抽头无金属味石室混响，赋予星辰钟磬深邃教堂空间感。"""
    taps_ms = [29, 47, 73, 113, 167, 239, 331]
    out = sig.copy()
    acc = np.zeros_like(sig)
    for i, ms in enumerate(taps_ms):
        shift = int(SR * ms / 1000.0)
        if shift >= len(sig):
            continue
        gain = (decay ** (i * 0.68)) * (0.42 if i % 2 == 0 else -0.35)
        acc[shift:] += sig[:-shift] * gain
    acc = lowpass(acc, 4200.0, order=2)
    return out * (1.0 - wet * 0.35) + acc * wet


def save_wav(filename: str, samples: np.ndarray, peak: float = 0.86):
    sig = np.nan_to_num(samples.astype(np.float64), nan=0.0, posinf=0.0, neginf=0.0)
    mx = np.max(np.abs(sig))
    if mx > 1e-6:
        sig = sig / mx * peak
    pcm = np.clip(sig * 32767.0, -32768, 32767).astype(np.int16)
    dest = OUT_DIR / filename
    with wave.open(str(dest), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())
    print(f"Wrote {filename} ({len(pcm) / SR:.2f}s)")


def synth_hell_star_chime(base_hz: float, seed: int) -> np.ndarray:
    """Act I 地狱星辰音色：清澈玻璃水晶泛音 + 一抹暗沉古铜钟韵。"""
    dur = 1.15
    t = np.linspace(0.0, dur, int(SR * dur), endpoint=False)
    rng = np.random.default_rng(seed)

    # 钟磬泛音列（含轻微非谐波古铜感：1, 2.0, 2.756, 4.02, 5.4）
    partials = [
        (1.000, 1.00, 2.8),
        (1.500, 0.24, 3.8),  # 暗五度幽远感
        (2.002, 0.42, 4.5),
        (2.756, 0.16, 6.2),
        (4.012, 0.08, 8.8),
    ]
    sig = np.zeros_like(t)
    for ratio, amp, dec in partials:
        f = base_hz * ratio
        vib = 1.0 + 0.0018 * np.sin(2.0 * np.pi * 4.2 * t)
        phase = 2.0 * np.pi * f * np.cumsum(vib) / SR
        env = (1.0 - np.exp(-t / 0.0045)) * np.exp(-t * dec)
        sig += np.sin(phase + rng.uniform(0, 0.3)) * amp * env

    # 极微弱水晶星尘轻敲起音
    noise = rng.standard_normal(len(t))
    spark = bandpass(noise, 3400.0, 7200.0) * np.exp(-t * 58.0) * 0.14
    sig = simple_cathedral_reverb(sig + spark, wet=0.45, decay=0.64)
    # 末尾自然归零
    fade_out = np.clip((dur - t) / 0.08, 0.0, 1.0)
    return sig * fade_out


def synth_star_elite() -> np.ndarray:
    """精英 / Boss 悬停：低沉暗红大提琴擦弦震颤 + 阴沉铁钟。"""
    dur = 1.20
    t = np.linspace(0.0, dur, int(SR * dur), endpoint=False)
    # 低频血弦 D2(73.4) + Eb2(77.8 极阴沉小二度半音张力!)
    f1, f2 = 146.83, 155.56
    env_bow = (1.0 - np.exp(-t / 0.035)) * np.exp(-t * 2.4)
    bow = (
        np.sin(2.0 * np.pi * f1 * t) * 0.60
        + np.sin(2.0 * np.pi * f1 * 2.0 * t) * 0.25
        + np.sin(2.0 * np.pi * f2 * t) * 0.28
        + np.sin(2.0 * np.pi * 73.42 * t) * 0.45
    ) * env_bow

    # 阴沉古铁钟轻击
    bell_env = (1.0 - np.exp(-t / 0.005)) * np.exp(-t * 3.8)
    bell = (
        np.sin(2.0 * np.pi * 440.0 * t) * 0.26
        + np.sin(2.0 * np.pi * 466.16 * t) * 0.16
        + np.sin(2.0 * np.pi * 880.0 * 1.18 * t) * 0.10
    ) * bell_env

    sig = simple_cathedral_reverb(lowpass(bow, 1400.0) + bell, wet=0.48, decay=0.66)
    return sig * np.clip((dur - t) / 0.09, 0.0, 1.0)


def synth_star_oracle() -> np.ndarray:
    """神谕 / 大宝箱悬停：圣洁空灵的哥特古钟 + 金色五度星辉泛音。"""
    dur = 1.55
    t = np.linspace(0.0, dur, int(SR * dur), endpoint=False)
    # D5(587.3) + A5(880.0) + D6(1174.7) + F#6(1480.0) 圣堂空旷大三/五度和鸣
    notes = [
        (587.33, 0.65, 2.0, 0.000),
        (880.00, 0.50, 2.2, 0.032),
        (1174.66, 0.34, 2.6, 0.068),
        (1760.00, 0.16, 3.4, 0.105),
    ]
    sig = np.zeros_like(t)
    for freq, amp, dec, delay in notes:
        ts = np.maximum(0.0, t - delay)
        active = (t >= delay).astype(np.float64)
        env = active * (1.0 - np.exp(-ts / 0.008)) * np.exp(-ts * dec)
        shimmer = 1.0 + 0.0022 * np.sin(2.0 * np.pi * 5.2 * ts)
        phase = 2.0 * np.pi * freq * np.cumsum(shimmer) / SR
        sig += (np.sin(phase) + 0.28 * np.sin(phase * 2.001)) * amp * env

    sig = simple_cathedral_reverb(sig, wet=0.56, decay=0.72)
    return sig * np.clip((dur - t) / 0.12, 0.0, 1.0)


def synth_starmap_open() -> np.ndarray:
    """展卷：羊皮纸与墨雾拂展 + 一声幽远铜星盘低鸣。"""
    dur = 0.92
    t = np.linspace(0.0, dur, int(SR * dur), endpoint=False)
    rng = np.random.default_rng(101)
    # 柔软展卷气流感（先低频后扫过中高频）
    white = rng.standard_normal(len(t))
    whoosh_lo = bandpass(white, 160.0, 520.0) * np.exp(-((t - 0.14) / 0.12) ** 2) * 0.55
    whoosh_hi = bandpass(white, 1100.0, 3200.0) * np.exp(-((t - 0.18) / 0.10) ** 2) * 0.28

    # 星盘低鸣（D3 146.8 + A3 220 + D4 293.7）
    ts = np.maximum(0.0, t - 0.05)
    env = (t >= 0.05) * (1.0 - np.exp(-ts / 0.04)) * np.exp(-ts * 3.1)
    tone = (
        np.sin(2.0 * np.pi * 146.83 * ts) * 0.50
        + np.sin(2.0 * np.pi * 220.0 * ts) * 0.34
        + np.sin(2.0 * np.pi * 587.33 * ts) * 0.14 * np.exp(-ts * 3.8)
    ) * env

    sig = simple_cathedral_reverb(whoosh_lo + whoosh_hi + tone, wet=0.45, decay=0.62)
    return sig * np.clip((dur - t) / 0.08, 0.0, 1.0)


def synth_starmap_close() -> np.ndarray:
    """收卷：轻柔墨雾合拢。"""
    dur = 0.42
    t = np.linspace(0.0, dur, int(SR * dur), endpoint=False)
    rng = np.random.default_rng(102)
    white = rng.standard_normal(len(t))
    sweep = bandpass(white, 240.0, 1600.0) * np.exp(-((t - 0.11) / 0.09) ** 2) * 0.55
    thump = np.sin(2.0 * np.pi * (170.0 - 70.0 * t / dur) * t) * np.exp(-t * 14.0) * 0.35
    return (sweep + thump) * np.clip((dur - t) / 0.05, 0.0, 1.0)


def synth_starmap_select_hell() -> np.ndarray:
    """点击锁定星图节点：厚重礼拜堂古铜落印 + 星火泛音上升尾音。"""
    dur = 1.45
    t = np.linspace(0.0, dur, int(SR * dur), endpoint=False)
    rng = np.random.default_rng(103)

    # 瞬间封印落定重击
    seal_sub = np.sin(2.0 * np.pi * (128.0 * np.exp(-t * 7.5) + 54.0) * t) * np.exp(-t * 8.5) * 0.72
    # 铜印主钟（D4 + A4 + F5 暗黑庄严小三和弦）
    bell_env = (1.0 - np.exp(-t / 0.006)) * np.exp(-t * 2.1)
    bell = (
        np.sin(2.0 * np.pi * 293.66 * t) * 0.56
        + np.sin(2.0 * np.pi * 440.00 * t) * 0.38
        + np.sin(2.0 * np.pi * 698.46 * t) * 0.22 * np.exp(-t * 1.4)
        + np.sin(2.0 * np.pi * 880.00 * t) * 0.16 * np.exp(-t * 2.2)
    ) * bell_env
    # 细碎星尘回响
    spark = bandpass(rng.standard_normal(len(t)), 2800.0, 6800.0) * np.exp(-((t - 0.07) / 0.09) ** 2) * 0.18

    sig = simple_cathedral_reverb(seal_sub + bell + spark, wet=0.52, decay=0.68)
    return sig * np.clip((dur - t) / 0.12, 0.0, 1.0)


def synth_starmap_ambience_hell() -> np.ndarray:
    """Act I 地狱星图底层循环声景（6 秒无缝循环）：地底低风 + 熔岩暗涌 + 若隐若现的远方幽魂和声。"""
    dur = 6.0
    n = int(SR * dur)
    t = np.linspace(0.0, dur, n, endpoint=False)
    rng = np.random.default_rng(666)

    # 生成 8 秒原始信号再做首尾 2 秒等功率交叉淡化，确保 100% 无缝零爆音循环！
    pad = int(SR * 2.0)
    n_ext = n + pad
    t_ext = np.linspace(0.0, n_ext / SR, n_ext, endpoint=False)
    noise = rng.standard_normal(n_ext)

    # 1. 地底深渊慢风（55~210Hz 随正弦慢呼吸）
    wind_lfo = 0.65 + 0.35 * np.sin(2.0 * np.pi * t_ext / dur + 0.4)
    abyss_wind = bandpass(noise, 48.0, 195.0, order=2) * wind_lfo * 1.8

    # 2. 极远方幽怨空灵人声共振峰（多雷受难灵魂哀嚎氛围——极克制、如风中叹息！）
    # 用周期对齐的基频 + 两个低饱和共振峰带通，制造“仿佛有遥远哀叹但绝不吓人/吵耳”的电影感
    wail_lfo1 = 0.5 + 0.5 * np.sin(2.0 * np.pi * 1.0 * t_ext / dur + 0.2)
    wail_lfo2 = 0.5 + 0.5 * np.sin(2.0 * np.pi * 2.0 * t_ext / dur + 2.1)
    ghost_src = (
        bandpass(noise, 330.0, 520.0, order=3) * wail_lfo1 * 0.55
        + bandpass(noise, 640.0, 920.0, order=3) * wail_lfo2 * 0.28
    )
    # 叠加极轻的暗调长音底垫（D2 73.4Hz + A2 110Hz，微弱颤音）
    drone = (
        np.sin(2.0 * np.pi * 73.416 * t_ext + 0.8 * np.sin(2.0 * np.pi * t_ext / dur)) * 0.16
        + np.sin(2.0 * np.pi * 110.0 * t_ext + 0.5 * np.cos(2.0 * np.pi * t_ext / dur)) * 0.08
    ) * (0.72 + 0.28 * np.sin(2.0 * np.pi * t_ext / dur))

    raw = abyss_wind + ghost_src + drone
    raw = lowpass(raw, 1500.0, order=2)

    # 首尾 2 秒余弦交叉混合实现 100% 无缝循环
    head = raw[:n].copy()
    tail = raw[n : n + pad]
    xf = 0.5 * (1.0 - np.cos(np.linspace(0.0, math.pi, pad)))
    head[:pad] = head[:pad] * xf + tail * (1.0 - xf)
    return head


def synth_door_rise() -> np.ndarray:
    """实体哥特大门破土升起：石板开裂 -> 地底重石轰隆推升 -> 铁链摩擦 -> 落地重震。"""
    dur = 1.25
    t = np.linspace(0.0, dur, int(SR * dur), endpoint=False)
    rng = np.random.default_rng(303)
    white = rng.standard_normal(len(t))

    # 0.00s: 石板初裂脆响 + 地底脉冲
    crack = bandpass(white, 420.0, 2600.0) * np.exp(-t * 24.0) * 0.55
    crack_sub = np.sin(2.0 * np.pi * (95.0 * np.exp(-t * 9.0) + 42.0) * t) * np.exp(-t * 10.0) * 0.65

    # 0.06~0.95s: 巨石破土上升轰鸣 + 碎石滚落
    rise_env = np.clip(t / 0.12, 0.0, 1.0) * np.clip((0.98 - t) / 0.14, 0.0, 1.0)
    rumble = lowpass(white, 155.0, order=2) * rise_env * 1.45
    gravel = bandpass(white, 850.0, 2900.0) * rise_env * (0.20 + 0.15 * np.sin(2.0 * np.pi * 17.0 * t))

    # 0.88s: 巨门就位重锤落锁 + 幽暗金属回响
    ts = np.maximum(0.0, t - 0.86)
    lock_act = (t >= 0.86).astype(np.float64)
    thud = lock_act * np.sin(2.0 * np.pi * (110.0 * np.exp(-ts * 12.0) + 46.0) * ts) * np.exp(-ts * 7.5) * 0.88
    clang = lock_act * (
        np.sin(2.0 * np.pi * 246.94 * ts) * 0.25
        + np.sin(2.0 * np.pi * 369.99 * ts) * 0.16
        + np.sin(2.0 * np.pi * 587.33 * ts) * 0.10
    ) * np.exp(-ts * 5.2)

    sig = simple_cathedral_reverb(crack + crack_sub + rumble + gravel + thud + clang, wet=0.35, decay=0.55)
    return sig * np.clip((dur - t) / 0.08, 0.0, 1.0)


if __name__ == "__main__":
    # Act I 星辰悬停 3 变体（D 小调音核，运行时再按列数移调！）
    save_wav("starmap_star_hell_01.wav", synth_hell_star_chime(587.33, 11), peak=0.80)
    save_wav("starmap_star_hell_02.wav", synth_hell_star_chime(659.25, 12), peak=0.80)
    save_wav("starmap_star_hell_03.wav", synth_hell_star_chime(698.46, 13), peak=0.80)
    save_wav("starmap_star_elite.wav", synth_star_elite(), peak=0.82)
    save_wav("starmap_star_oracle.wav", synth_star_oracle(), peak=0.84)
    save_wav("starmap_open.wav", synth_starmap_open(), peak=0.80)
    save_wav("starmap_close.wav", synth_starmap_close(), peak=0.72)
    save_wav("starmap_select_hell.wav", synth_starmap_select_hell(), peak=0.86)
    save_wav("starmap_ambience_hell.wav", synth_starmap_ambience_hell(), peak=0.62)
    save_wav("door_rise.wav", synth_door_rise(), peak=0.88)
