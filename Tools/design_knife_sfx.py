import os
import subprocess
import wave
import numpy as np
from scipy import signal

SR = 44100
FFMPEG = r"C:\Users\ffmpeg-8.1.1-essentials_build\bin\ffmpeg.exe"
PACKS = r"d:\Godot\GodotProject\Assets\AudioPacks"
DESKTOP_DIR = r"C:\Users\Administrator\Desktop\EmberDown_音效试听\04_战术军刀_挥砍"
GAME_SFX_DIR = r"d:\Godot\GodotProject\EmberDown\Assets\Audio\Sfx"


def load_mono(rel_path: str) -> np.ndarray:
    full = os.path.join(PACKS, rel_path)
    raw = subprocess.check_output(
        [FFMPEG, "-v", "error", "-i", full, "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"]
    )
    return np.frombuffer(raw, dtype=np.float32).copy()


def trim_onset(y: np.ndarray, thresh_ratio: float = 0.06, pre_ms: float = 1.0) -> np.ndarray:
    pk = float(np.max(np.abs(y)))
    if pk < 1e-6:
        return y
    idx = np.where(np.abs(y) >= pk * thresh_ratio)[0]
    if len(idx) == 0:
        return y
    start = max(0, int(idx[0]) - int(SR * pre_ms / 1000.0))
    return y[start:]


def resample_speed(y: np.ndarray, speed: float) -> np.ndarray:
    if abs(speed - 1.0) < 1e-3:
        return y
    new_len = max(16, int(len(y) / speed))
    x_old = np.linspace(0.0, 1.0, len(y), endpoint=False)
    x_new = np.linspace(0.0, 1.0, new_len, endpoint=False)
    return np.interp(x_new, x_old, y).astype(np.float32)


def butter_filter(y: np.ndarray, kind: str, cutoff, order: int = 3) -> np.ndarray:
    nyq = SR * 0.5
    wn = [c / nyq for c in cutoff] if isinstance(cutoff, (list, tuple)) else cutoff / nyq
    sos = signal.butter(order, wn, btype=kind, output="sos")
    return signal.sosfilt(sos, y).astype(np.float32)


def peaking_eq(y: np.ndarray, freq: float, gain_db: float, q: float = 1.3) -> np.ndarray:
    A = 10.0 ** (gain_db / 40.0)
    w0 = 2.0 * np.pi * freq / SR
    alpha = np.sin(w0) / (2.0 * q)
    cosw = np.cos(w0)
    b0 = 1.0 + alpha * A
    b1 = -2.0 * cosw
    b2 = 1.0 - alpha * A
    a0 = 1.0 + alpha / A
    a1 = -2.0 * cosw
    a2 = 1.0 - alpha / A
    b = np.array([b0, b1, b2]) / a0
    a = np.array([1.0, a1 / a0, a2 / a0])
    return signal.lfilter(b, a, y).astype(np.float32)


def place(buf: np.ndarray, clip: np.ndarray, delay_ms: float, gain: float):
    start = int(SR * delay_ms / 1000.0)
    if start >= len(buf):
        return
    end = min(len(buf), start + len(clip))
    buf[start:end] += clip[: end - start] * gain


def norm(y: np.ndarray) -> np.ndarray:
    return y / (np.max(np.abs(y)) + 1e-6)


def synth_steel_shing(dur_ms: float, base_freqs, decay_ms: float, rise_ms: float = 18.0, shimmer_hz: float = 16.0) -> np.ndarray:
    """
    Stylized anime/Katana-ZERO cold-steel unsheathe ring ('SHING!'):
    Upward-sliding inharmonic metallic partials + subtle metallic shimmer.
    """
    n = int(SR * dur_ms / 1000.0)
    t = np.arange(n, dtype=np.float32) / SR
    t_ms = t * 1000.0

    # Slight upward slide at the first 18ms mimics blade scraping clear of the sheath!
    pitch_env = 1.0 - 0.055 * np.exp(-t_ms / max(rise_ms, 1.0))

    y = np.zeros(n, dtype=np.float32)
    weights = [0.55, 0.42, 0.34, 0.24, 0.16]
    for idx, (f, w) in enumerate(zip(base_freqs, weights)):
        inst_f = f * pitch_env
        phase = np.cumsum(2.0 * np.pi * inst_f / SR)
        part_decay = decay_ms * (1.0 - 0.12 * idx)
        env = np.minimum(1.0, t_ms / 3.0) * np.exp(-t_ms / max(part_decay, 10.0))
        # Subtle shimmering modulation on higher partials
        mod = 1.0 + (0.14 if idx >= 2 else 0.06) * np.sin(2.0 * np.pi * (shimmer_hz + idx * 4.5) * t)
        y += np.sin(phase) * w * env * mod

    return norm(y).astype(np.float32)


def synth_sweeping_whoosh(dur_ms: float, f_high: float, f_low: float, peak_ms: float, seed: int = 42) -> np.ndarray:
    """
    Stylized high-speed blade arc air-tear ('SHWAA!'):
    Time-varying resonant bandpass noise sweeping downward smoothly with the slash arc.
    """
    n = int(SR * dur_ms / 1000.0)
    rng = np.random.default_rng(seed)
    noise = rng.standard_normal(n).astype(np.float32)
    t_ms = np.arange(n, dtype=np.float32) * (1000.0 / SR)

    # Smooth arc loudness envelope peaking right at the main cleave frame
    rise = np.clip(t_ms / max(peak_ms, 5.0), 0.0, 1.0) ** 1.35
    fall = np.exp(-np.maximum(0.0, t_ms - peak_ms) / max((dur_ms - peak_ms) * 0.36, 8.0))
    env = rise * fall

    # Split into 4 overlapping frequency bands with staggered envelopes to simulate smooth downward Doppler sweep!
    bands = [
        (f_high * 0.72, min(14000.0, f_high * 1.35), 0.0, 0.38, 0.90),
        (f_high * 0.42, f_high * 0.95, 0.18, 0.56, 1.00),
        (f_low * 1.15, f_high * 0.52, 0.34, 0.78, 0.88),
        (max(220.0, f_low * 0.55), f_low * 1.55, 0.48, 1.00, 0.65),
    ]
    out = np.zeros(n, dtype=np.float32)
    u = t_ms / max(dur_ms, 1.0)
    for lo, hi, u0, u1, g in bands:
        if lo >= hi - 50:
            continue
        b = butter_filter(noise, "bandpass", (lo, hi), order=3)
        center = (u0 + u1) * 0.5
        width = max(0.12, (u1 - u0) * 0.55)
        w = np.exp(-0.5 * ((u - center) / width) ** 2).astype(np.float32)
        out += b * w * g

    out *= env
    return norm(out).astype(np.float32)


def master_blade(buf: np.ndarray, out_ms: float, drive: float = 1.55, target_db: float = -1.2) -> np.ndarray:
    y = buf[: int(SR * out_ms / 1000.0)].copy()
    y = butter_filter(y, "highpass", 180, order=2)
    y = peaking_eq(y, 4400, +3.0, q=1.1)
    y = peaking_eq(y, 7600, +2.0, q=1.0)
    # Very tight metallic corridor sheen
    refl = np.zeros_like(y)
    for d_ms, g in [(11.0, 0.28), (23.0, 0.16), (38.0, 0.09)]:
        place(refl, y, d_ms, g)
    refl = butter_filter(refl, "bandpass", (1400, 9500), order=2)
    y = y + refl * 0.22
    y = (np.tanh(y * drive) / np.tanh(drive)).astype(np.float32)
    y -= np.mean(y)
    y = norm(y) * (10.0 ** (target_db / 20.0))
    fade = min(len(y), int(SR * 0.03))
    y[-fade:] *= np.linspace(1.0, 0.0, fade, dtype=np.float32)
    return np.clip(y, -0.999, 0.999).astype(np.float32)


def save_wav(path: str, mono: np.ndarray):
    pcm = (mono * 32767.0).astype(np.int16)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())


def main():
    # Authentic metallic blade draw foley (used to add organic steel scrape texture under the stylized ring)
    draw1 = trim_onset(load_mono(r"Kenney_RPG\Audio\drawKnife1.ogg"))
    draw2 = trim_onset(load_mono(r"Kenney_RPG\Audio\drawKnife2.ogg"))
    draw3 = trim_onset(load_mono(r"Kenney_RPG\Audio\drawKnife3.ogg"))
    mclk = trim_onset(load_mono(r"Kenney_RPG\Audio\metalClick.ogg"))

    def prep_draw(src, speed, dur_ms=140):
        x = resample_speed(src, speed)[: int(SR * dur_ms / 1000.0)]
        x = butter_filter(x, "bandpass", (1900, 12500), order=3)
        fade = min(len(x), int(SR * 0.03))
        x[-fade:] *= np.linspace(1.0, 0.0, fade, dtype=np.float32)
        return norm(x)

    d1 = prep_draw(draw1, 1.38, 130)
    d2 = prep_draw(draw2, 1.32, 135)
    d3 = prep_draw(draw3, 1.45, 120)
    latch = norm(butter_filter(resample_speed(mclk, 1.35)[: int(SR * 0.045)], "highpass", 1800, 3))

    outputs = {}

    # 01: Katana-ZERO style Cold-Steel Unsheathe + Sharp Arc Slash (Primary Game Variant 1)
    b = np.zeros(int(SR * 0.34), dtype=np.float32)
    place(b, latch, 0.0, 0.42)
    place(b, d1, 2.0, 0.72)
    place(b, synth_steel_shing(190, [2980, 4490, 6340, 8720, 10900], decay_ms=68, rise_ms=16), 4.0, 0.62)
    place(b, synth_sweeping_whoosh(185, f_high=6800, f_low=980, peak_ms=42, seed=11), 22.0, 0.88)
    outputs["01_冷钢出鞘疾斩_主推A.wav"] = master_blade(b, out_ms=270, drive=1.6)

    # 02: Crisp Silver-Flash Diagonal Slash (Primary Game Variant 2 — slightly higher shimmer)
    b = np.zeros(int(SR * 0.34), dtype=np.float32)
    place(b, latch, 0.0, 0.38)
    place(b, d2, 2.0, 0.70)
    place(b, synth_steel_shing(185, [3260, 4920, 6890, 9380, 11400], decay_ms=64, rise_ms=14), 3.0, 0.60)
    place(b, synth_sweeping_whoosh(175, f_high=7400, f_low=1150, peak_ms=38, seed=22), 20.0, 0.86)
    outputs["02_银锋破空斜斩_主推B.wav"] = master_blade(b, out_ms=260, drive=1.6)

    # 03: Dark Bloodborne / Heavy Ember Cleave (deeper blade resonance + fiercer air tear)
    b = np.zeros(int(SR * 0.38), dtype=np.float32)
    place(b, latch, 0.0, 0.48)
    place(b, d3, 3.0, 0.75)
    place(b, synth_steel_shing(220, [2240, 3510, 5120, 7280, 9400], decay_ms=82, rise_ms=22), 5.0, 0.56)
    place(b, synth_sweeping_whoosh(220, f_high=5600, f_low=720, peak_ms=52, seed=33), 24.0, 0.96)
    outputs["03_暗黑重刃余烬斩.wav"] = master_blade(b, out_ms=310, drive=1.75)

    # 04: Ultra-Crisp Anime Quick-Draw (strongest crystalline 'SHING!' ring + tight whip)
    b = np.zeros(int(SR * 0.34), dtype=np.float32)
    place(b, latch, 0.0, 0.40)
    place(b, d1, 1.0, 0.58)
    place(b, synth_steel_shing(210, [3520, 5340, 7420, 9950, 12100], decay_ms=78, rise_ms=15), 2.0, 0.78)
    place(b, synth_sweeping_whoosh(155, f_high=8200, f_low=1350, peak_ms=32, seed=44), 18.0, 0.75)
    outputs["04_极致拔刀闪鸣斩.wav"] = master_blade(b, out_ms=260, drive=1.55)

    # Export all 4 to Desktop audition folder for future tweaking
    os.makedirs(DESKTOP_DIR, exist_ok=True)
    for f in os.listdir(DESKTOP_DIR):
        os.remove(os.path.join(DESKTOP_DIR, f))
    for name, data in outputs.items():
        save_wav(os.path.join(DESKTOP_DIR, name), data)

    # Install top 2 stylized variants directly into EmberDown game SFX pool!
    os.makedirs(GAME_SFX_DIR, exist_ok=True)
    save_wav(os.path.join(GAME_SFX_DIR, "knife_01.wav"), outputs["01_冷钢出鞘疾斩_主推A.wav"])
    save_wav(os.path.join(GAME_SFX_DIR, "knife_02.wav"), outputs["02_银锋破空斜斩_主推B.wav"])

    for name, y in outputs.items():
        fft = np.abs(np.fft.rfft(y))
        freqs = np.fft.rfftfreq(len(y), 1.0 / SR)
        p2 = fft ** 2 + 1e-12
        cent = np.sum(freqs * p2) / np.sum(p2)
        print(f"OK {name:24s} dur={len(y)/SR:.2f}s cent={cent:5.0f}Hz")


if __name__ == "__main__":
    main()
