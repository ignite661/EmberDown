import os
import subprocess
import wave
import numpy as np
from scipy import signal

SR = 44100
FFMPEG = r"C:\Users\ffmpeg-8.1.1-essentials_build\bin\ffmpeg.exe"
PACKS = r"d:\Godot\GodotProject\Assets\AudioPacks"
OUT_DIR = r"C:\Users\Administrator\Desktop\EmberDown_音效试听\01_手枪_消音_M9"


def load_mono(rel_path: str) -> np.ndarray:
    full = os.path.join(PACKS, rel_path)
    raw = subprocess.check_output(
        [FFMPEG, "-v", "error", "-i", full, "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"]
    )
    return np.frombuffer(raw, dtype=np.float32).copy()


def trim_onset(y: np.ndarray, thresh_ratio: float = 0.10, pre_ms: float = 0.4) -> np.ndarray:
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


def butter_filter(y: np.ndarray, kind: str, cutoff, order: int = 4) -> np.ndarray:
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


def high_shelf_eq(y: np.ndarray, freq: float, gain_db: float, s: float = 0.8) -> np.ndarray:
    A = 10.0 ** (gain_db / 40.0)
    w0 = 2.0 * np.pi * freq / SR
    cosw = np.cos(w0)
    sinw = np.sin(w0)
    alpha = sinw / 2.0 * np.sqrt((A + 1.0 / A) * (1.0 / s - 1.0) + 2.0)
    sqA = 2.0 * np.sqrt(A) * alpha
    b0 = A * ((A + 1.0) + (A - 1.0) * cosw + sqA)
    b1 = -2.0 * A * ((A - 1.0) + (A + 1.0) * cosw)
    b2 = A * ((A + 1.0) + (A - 1.0) * cosw - sqA)
    a0 = (A + 1.0) - (A - 1.0) * cosw + sqA
    a1 = 2.0 * ((A - 1.0) - (A + 1.0) * cosw)
    a2 = (A + 1.0) - (A - 1.0) * cosw - sqA
    b = np.array([b0, b1, b2]) / a0
    a = np.array([1.0, a1 / a0, a2 / a0])
    return signal.lfilter(b, a, y).astype(np.float32)


def place(buf: np.ndarray, clip: np.ndarray, delay_ms: float, gain: float):
    start = int(SR * delay_ms / 1000.0)
    if start >= len(buf):
        return
    end = min(len(buf), start + len(clip))
    buf[start:end] += clip[: end - start] * gain


def exp_env(n: int, attack_ms: float, decay_ms: float, power: float = 1.6) -> np.ndarray:
    t_ms = np.arange(n, dtype=np.float32) * (1000.0 / SR)
    env = np.exp(-np.power(t_ms / max(decay_ms, 0.4), power))
    if attack_ms > 0:
        env *= np.minimum(1.0, t_ms / attack_ms)
    return env.astype(np.float32)


def synth_crisp_baffle(
    real_shot: np.ndarray,
    dur_ms: float,
    f_start: float,
    f_end: float,
    sweep_ms: float,
    decay_ms: float,
    tone_mix: float = 0.28,
    seed: int = 42,
) -> np.ndarray:
    n = int(SR * dur_ms / 1000.0)
    t_ms = np.arange(n, dtype=np.float32) * (1000.0 / SR)

    raw = real_shot[:n].copy() if len(real_shot) >= n else np.pad(real_shot, (0, n - len(real_shot)))
    raw /= np.max(np.abs(raw)) + 1e-6

    # Tighter 6-baffle micro-delay network for sharper, brighter suppressor snap
    baffle = np.zeros(n, dtype=np.float32)
    baffle_taps = [(0.0, 1.00), (0.62, -0.58), (1.30, 0.45), (2.10, -0.32), (3.10, 0.22), (4.30, -0.14)]
    for d_ms, g in baffle_taps:
        place(baffle, raw, d_ms, g)

    # Lean, non-muddy suppressor body (keeps real gun low-mid punch!)
    tube_body = butter_filter(baffle, "bandpass", (130, 2100), order=3)
    tube_body = peaking_eq(tube_body, 260, +3.5, q=1.2)
    tube_body *= exp_env(n, attack_ms=0.25, decay_ms=decay_ms, power=1.6)

    # Crisp high-pressure exit whip (2.2k - 10.5kHz, ultra-short -> razor crisp!)
    rng = np.random.default_rng(seed)
    air = raw * 0.65 + rng.standard_normal(n).astype(np.float32) * 0.35
    air = butter_filter(air, "bandpass", (2200, 10500), order=3)
    air *= exp_env(n, attack_ms=0.18, decay_ms=decay_ms * 0.50, power=1.95)

    # Fast downward-sweep pressure pop (classic CS2 crisp 'pwt!')
    freq = f_end + (f_start - f_end) * np.exp(-t_ms / max(sweep_ms, 0.8))
    phase = np.cumsum(2.0 * np.pi * freq / SR)
    pop = np.tanh((np.sin(phase) + 0.25 * np.sin(2.0 * phase)) * 1.4)
    pop *= exp_env(n, attack_ms=0.2, decay_ms=decay_ms * 0.62, power=1.75)

    tube_body /= np.max(np.abs(tube_body)) + 1e-6
    air /= np.max(np.abs(air)) + 1e-6
    pop /= np.max(np.abs(pop)) + 1e-6

    return (tube_body * 0.72 + air * 0.58 + pop * tone_mix).astype(np.float32)


def synth_crisp_whip(real_shot: np.ndarray, dur_ms: float = 30.0, band=(3200, 13000), decay_ms: float = 7.5, seed: int = 9):
    n = int(SR * dur_ms / 1000.0)
    rng = np.random.default_rng(seed)
    raw = real_shot[:n].copy() if len(real_shot) >= n else np.pad(real_shot, (0, n - len(real_shot)))
    raw /= np.max(np.abs(raw)) + 1e-6
    mix = raw * 0.55 + rng.standard_normal(n).astype(np.float32) * 0.45
    mix = butter_filter(mix, "bandpass", band, order=3)
    mix *= exp_env(n, attack_ms=0.12, decay_ms=decay_ms, power=2.1)
    return (mix / (np.max(np.abs(mix)) + 1e-6)).astype(np.float32)


def add_steel_sparkle(dur_ms: float = 34.0, freqs=(3650.0, 6280.0, 9150.0), decay_ms: float = 8.5) -> np.ndarray:
    n = int(SR * dur_ms / 1000.0)
    t = np.arange(n, dtype=np.float32) / SR
    y = np.zeros(n, dtype=np.float32)
    for f, w in zip(freqs, [0.55, 0.35, 0.25]):
        y += np.sin(2.0 * np.pi * f * t) * w
    y *= exp_env(n, attack_ms=0.12, decay_ms=decay_ms, power=1.85)
    return (y / (np.max(np.abs(y)) + 1e-6)).astype(np.float32)


def add_crisp_room(y: np.ndarray, wet: float = 0.08) -> np.ndarray:
    if wet <= 0:
        return y
    refl = np.zeros_like(y)
    taps = [(8.5, 0.55), (16.2, 0.36), (26.5, 0.20), (39.0, 0.10)]
    for d, g in taps:
        place(refl, y, d, g)
    refl = butter_filter(refl, "bandpass", (900, 7500), order=2)
    return y + refl * wet


def master_crisp(buf: np.ndarray, out_len_ms: float, hpf: float, box_cut_db: float, crisp_boost_db: float, air_shelf_db: float, drive: float, room_wet: float) -> np.ndarray:
    y = buf[: int(SR * out_len_ms / 1000.0)].copy()
    y = butter_filter(y, "highpass", hpf, order=2)
    y = add_crisp_room(y, wet=room_wet)
    # Sculpt away mud, carve razor-sharp CS2 clarity
    y = peaking_eq(y, 520, box_cut_db, q=1.0)
    y = peaking_eq(y, 3800, crisp_boost_db, q=1.2)
    y = high_shelf_eq(y, 6800, air_shelf_db, s=0.85)
    # Tight transient saturation
    y = (np.tanh(y * drive) / np.tanh(drive)).astype(np.float32)
    y = y - np.mean(y)
    pk = float(np.max(np.abs(y))) + 1e-6
    y *= (10.0 ** (-0.4 / 20.0)) / pk
    fade = min(len(y), int(SR * 0.012))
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
    s22 = trim_onset(load_mono(r"Snake_Vol1\Snake's Authentic Gun Sounds\Isolated\.22LR\WAV\22LR Single Isolated WAV.wav"))
    dry = trim_onset(load_mono(r"Snake_Vol2\Snake's SECOND Authentic Gun Sounds\& More\Pistol\WAV\9mm Pistol Dry Fire.wav"), 0.14, 0.25)
    slide_rel = trim_onset(load_mono(r"Snake_Vol2\Snake's SECOND Authentic Gun Sounds\& More\Pistol\WAV\9mm Pistol Slide Release.wav"), 0.12, 0.25)
    rack2 = trim_onset(load_mono(r"Snake_Vol2\Snake's SECOND Authentic Gun Sounds\& More\Pistol\WAV\9mm Pistol Rack Part 2.wav"), 0.12, 0.25)
    metal_clk = trim_onset(load_mono(r"Kenney_RPG\Audio\metalClick.ogg"), 0.12, 0.2)

    def prep_mech(src, speed, hpf, lpf, dur_ms, decay_ms):
        x = resample_speed(src, speed)[: int(SR * dur_ms / 1000.0)]
        x = butter_filter(x, "bandpass", (hpf, lpf), order=3)
        x *= exp_env(len(x), 0.12, decay_ms, 1.95)
        return x / (np.max(np.abs(x)) + 1e-6)

    # Extra-crisp high-speed steel mechanical layers
    m_pin = prep_mech(dry, 1.45, 2400, 13000, 26, 7.5)
    m_slide = prep_mech(slide_rel, 1.65, 2500, 12500, 42, 13.0)
    m_rack = prep_mech(rack2, 1.75, 2800, 13000, 38, 12.0)
    m_click = prep_mech(metal_clk, 1.65, 2800, 13500, 32, 10.0)

    def build_variant(
        f_start, f_end, sweep_ms, body_decay_ms,
        whip_band, whip_decay_ms,
        baffle_g, whip_g, pin_g, slide_g, slide_delay, rack_g, clk_g, spark_g,
        hpf, box_cut, crisp_boost, air_shelf, drive, room_wet, out_ms, seed
    ):
        buf = np.zeros(int(SR * (out_ms + 50) / 1000.0), dtype=np.float32)
        baffle = synth_crisp_baffle(s22, min(140.0, out_ms), f_start, f_end, sweep_ms, body_decay_ms, tone_mix=0.28, seed=seed)
        baffle /= np.max(np.abs(baffle)) + 1e-6
        place(buf, baffle, 0.0, baffle_g)

        whip = synth_crisp_whip(s22, dur_ms=34.0, band=whip_band, decay_ms=whip_decay_ms, seed=seed + 10)
        place(buf, whip, 0.0, whip_g)

        place(buf, m_pin, 0.0, pin_g)
        place(buf, m_slide, slide_delay, slide_g)
        if rack_g > 0:
            place(buf, m_rack, slide_delay + 5.2, rack_g)
        if clk_g > 0:
            place(buf, m_click, 1.0, clk_g)
        if spark_g > 0:
            place(buf, add_steel_sparkle(34.0, (3750.0, 6450.0, 9400.0), 8.0), 0.4, spark_g)

        return master_crisp(buf, out_ms, hpf, box_cut, crisp_boost, air_shelf, drive, room_wet)

    outputs = {}

    # 01: Crisp +1 (Clean upgrade over v2: solid pistol punch + brighter crisp snap)
    outputs["01_USPS_清脆升级版.wav"] = build_variant(
        f_start=1040, f_end=200, sweep_ms=7.2, body_decay_ms=26.0,
        whip_band=(2600, 10800), whip_decay_ms=8.5,
        baffle_g=1.12, whip_g=0.58, pin_g=0.45, slide_g=0.65, slide_delay=4.8,
        rack_g=0.22, clk_g=0.20, spark_g=0.12,
        hpf=115, box_cut=-2.0, crisp_boost=2.5, air_shelf=1.2, drive=2.0, room_wet=0.08, out_ms=195.0, seed=101
    )

    # 02: Crisp +2 (Star recommendation: Iconic CS2 icy-crisp tactical 'T-pwt-k!')
    outputs["02_USPS_冰脆竞技主推.wav"] = build_variant(
        f_start=1220, f_end=230, sweep_ms=6.2, body_decay_ms=22.0,
        whip_band=(3000, 11800), whip_decay_ms=7.5,
        baffle_g=0.98, whip_g=0.68, pin_g=0.55, slide_g=0.78, slide_delay=4.2,
        rack_g=0.28, clk_g=0.28, spark_g=0.16,
        hpf=130, box_cut=-3.0, crisp_boost=3.2, air_shelf=2.0, drive=2.1, room_wet=0.07, out_ms=180.0, seed=202
    )

    # 03: Crisp +3 (Razor Steel Clack: Strong metallic slide bite + tight suppressed snap)
    outputs["03_USPS_冷钢极脆点名.wav"] = build_variant(
        f_start=1320, f_end=250, sweep_ms=5.5, body_decay_ms=19.0,
        whip_band=(3300, 12500), whip_decay_ms=6.8,
        baffle_g=0.86, whip_g=0.68, pin_g=0.66, slide_g=0.92, slide_delay=3.8,
        rack_g=0.38, clk_g=0.38, spark_g=0.22,
        hpf=145, box_cut=-3.8, crisp_boost=3.8, air_shelf=2.5, drive=2.15, room_wet=0.07, out_ms=165.0, seed=303
    )

    # 04: Crisp +4 (Ultra-Dry Air-Snap: Super clean needle-sharp pneumatic tap)
    outputs["04_USPS_极致尖脆速射.wav"] = build_variant(
        f_start=1460, f_end=280, sweep_ms=4.8, body_decay_ms=15.5,
        whip_band=(3600, 13200), whip_decay_ms=5.8,
        baffle_g=0.78, whip_g=0.78, pin_g=0.62, slide_g=0.80, slide_delay=3.2,
        rack_g=0.30, clk_g=0.34, spark_g=0.20,
        hpf=160, box_cut=-4.2, crisp_boost=4.2, air_shelf=3.0, drive=2.05, room_wet=0.04, out_ms=150.0, seed=404
    )

    os.makedirs(OUT_DIR, exist_ok=True)
    for f in os.listdir(OUT_DIR):
        os.remove(os.path.join(OUT_DIR, f))

    for name, wav_data in outputs.items():
        save_wav(os.path.join(OUT_DIR, name), wav_data)

    # Four-tap rapid preview using #02 (the star recommendation)
    shot = outputs["02_USPS_冰脆竞技主推.wav"]
    tap_buf = np.zeros(int(SR * 1.05), dtype=np.float32)
    for delay_ms, spd in [(15.0, 1.00), (195.0, 1.03), (375.0, 0.975), (555.0, 1.015)]:
        place(tap_buf, resample_speed(shot, spd), delay_ms, 0.95)
    save_wav(os.path.join(OUT_DIR, "00_实战四连点射预览_02冰脆主推.wav"), tap_buf)

    for name, y in outputs.items():
        fft = np.abs(np.fft.rfft(y))
        freqs = np.fft.rfftfreq(len(y), 1.0 / SR)
        p2 = fft ** 2 + 1e-12
        tot = np.sum(p2)
        low = np.sum(p2[(freqs >= 90) & (freqs < 500)]) / tot * 100
        mid = np.sum(p2[(freqs >= 500) & (freqs < 2400)]) / tot * 100
        hi = np.sum(p2[(freqs >= 2400) & (freqs < 15000)]) / tot * 100
        cent = np.sum(freqs * p2) / tot
        cum = np.cumsum(y ** 2)
        t90 = int(np.searchsorted(cum, cum[-1] * 0.90)) / SR * 1000
        print(f"{name:26s} L={low:4.1f}% M={mid:4.1f}% H={hi:4.1f}% cent={cent:5.0f}Hz t90={t90:4.0f}ms")


if __name__ == "__main__":
    main()
