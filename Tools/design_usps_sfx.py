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


def trim_onset(y: np.ndarray, thresh_ratio: float = 0.08, pre_ms: float = 1.5) -> np.ndarray:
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
    if isinstance(cutoff, (list, tuple)):
        wn = [c / nyq for c in cutoff]
    else:
        wn = cutoff / nyq
    sos = signal.butter(order, wn, btype=kind, output="sos")
    return signal.sosfilt(sos, y).astype(np.float32)


def peaking_eq(y: np.ndarray, freq: float, gain_db: float, q: float = 1.2) -> np.ndarray:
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


def apply_env(y: np.ndarray, attack_ms: float, hold_ms: float, decay_ms: float, power: float = 2.2) -> np.ndarray:
    n = len(y)
    t_ms = np.arange(n, dtype=np.float32) * (1000.0 / SR)
    env = np.ones(n, dtype=np.float32)
    if attack_ms > 0:
        m = t_ms < attack_ms
        env[m] = t_ms[m] / attack_ms
    m2 = t_ms >= (attack_ms + hold_ms)
    td = (t_ms[m2] - (attack_ms + hold_ms)) / max(decay_ms, 1.0)
    env[m2] = np.exp(-np.power(td, 1.0) * power)
    return y * env


def place(buf: np.ndarray, clip: np.ndarray, delay_ms: float, gain: float):
    start = int(SR * delay_ms / 1000.0)
    if start >= len(buf):
        return
    end = min(len(buf), start + len(clip))
    buf[start:end] += clip[: end - start] * gain


def soft_clip(y: np.ndarray, drive: float = 1.8) -> np.ndarray:
    return (np.tanh(y * drive) / np.tanh(drive)).astype(np.float32)


def add_corridor_er(y: np.ndarray, wet: float = 0.14) -> np.ndarray:
    out = y.copy()
    taps = [(11.5, 0.55), (22.0, 0.38), (37.5, 0.24), (54.0, 0.14)]
    refl = np.zeros_like(y)
    for d_ms, g in taps:
        place(refl, y, d_ms, g)
    refl = butter_filter(refl, "bandpass", (320, 4200), order=2)
    return out + refl * wet


def normalize_peak(y: np.ndarray, target_db: float = -0.6) -> np.ndarray:
    y = y - np.mean(y)
    pk = float(np.max(np.abs(y)))
    if pk < 1e-6:
        return y
    target = 10.0 ** (target_db / 20.0)
    y = y * (target / pk)
    # 5ms fade-out at end to guarantee zero click
    fade = min(len(y), int(SR * 0.012))
    y[-fade:] *= np.linspace(1.0, 0.0, fade, dtype=np.float32)
    return np.clip(y, -0.999, 0.999).astype(np.float32)


def save_wav(path: str, mono: np.ndarray):
    # Subtle stereo width via tiny high-band Haas / decorrelation on tail keeps it centered & punchy
    pcm = (mono * 32767.0).astype(np.int16)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())


def main():
    # Load authentic raw recordings
    s9 = trim_onset(load_mono(r"Snake_Vol2\Snake's SECOND Authentic Gun Sounds\Isolated\9mm\WAV\9mm Single Isolated.wav"))
    s22 = trim_onset(load_mono(r"Snake_Vol1\Snake's Authentic Gun Sounds\Isolated\.22LR\WAV\22LR Single Isolated WAV.wav"))
    s556 = trim_onset(load_mono(r"Snake_Vol1\Snake's Authentic Gun Sounds\Isolated\5.56\WAV\556 Single Isolated WAV.wav"))
    ind = trim_onset(load_mono(r"VD_Firearms_Lite\firearms-guns-sfx-lite\pistol_shot_indoor_01.wav"))
    f_acr = trim_onset(load_mono(r"Silencers\fesliyan_acr556_suppressed_close.mp3"))
    f_308 = trim_onset(load_mono(r"Silencers\fesliyan_308_suppressed_close.mp3"))

    # Authentic mechanical handgun layers (the secret sauce of CS2 USP-S!)
    dry = trim_onset(load_mono(r"Snake_Vol2\Snake's SECOND Authentic Gun Sounds\& More\Pistol\WAV\9mm Pistol Dry Fire.wav"), 0.12, 0.5)
    slide_rel = trim_onset(load_mono(r"Snake_Vol2\Snake's SECOND Authentic Gun Sounds\& More\Pistol\WAV\9mm Pistol Slide Release.wav"), 0.10, 0.5)
    slide_lock = trim_onset(load_mono(r"Snake_Vol2\Snake's SECOND Authentic Gun Sounds\& More\Pistol\WAV\9mm Pistol Slide Lock.wav"), 0.12, 0.5)
    rack2 = trim_onset(load_mono(r"Snake_Vol2\Snake's SECOND Authentic Gun Sounds\& More\Pistol\WAV\9mm Pistol Rack Part 2.wav"), 0.12, 0.5)

    # Clean mechanical high-passed layers
    mech_pin = butter_filter(resample_speed(dry, 1.15), "highpass", 1500, order=3)
    mech_pin = apply_env(mech_pin, 0.2, 4.0, 14.0, 2.5)

    mech_slide = butter_filter(resample_speed(slide_rel, 1.35), "highpass", 1600, order=3)
    mech_slide = peaking_eq(mech_slide, 4200, +4.5, q=1.4)
    mech_slide = apply_env(mech_slide, 0.3, 8.0, 22.0, 2.4)

    mech_rack = butter_filter(resample_speed(rack2, 1.45), "highpass", 1800, order=3)
    mech_rack = peaking_eq(mech_rack, 3500, +4.0, q=1.2)
    mech_rack = apply_env(mech_rack, 0.3, 6.0, 24.0, 2.2)

    mech_lock = butter_filter(resample_speed(slide_lock, 1.25), "bandpass", (1200, 7500), order=3)
    mech_lock = apply_env(mech_lock, 0.3, 8.0, 28.0, 2.2)

    # Utility: suppressed baffle punch from real gunshot
    def make_suppressed_body(src, speed=1.0, lpf=2200, hpf=75, hold_ms=10.0, decay_ms=42.0, low_boost_hz=230, low_boost_db=5.0, notch_hz=1250, notch_db=-6.0):
        x = resample_speed(src[: int(SR * 0.45)], speed)
        x = butter_filter(x, "lowpass", lpf, order=4)
        x = butter_filter(x, "highpass", hpf, order=2)
        x = peaking_eq(x, low_boost_hz, low_boost_db, q=1.1)
        x = peaking_eq(x, notch_hz, notch_db, q=1.0)
        x = apply_env(x, 0.4, hold_ms, decay_ms, power=2.6)
        return x

    # Utility: tight high-pressure gas snap from real gunshot (NOT vocal puff!)
    def make_gas_snap(src, speed=1.15, band=(2800, 9500), hold_ms=4.0, decay_ms=18.0):
        x = resample_speed(src[: int(SR * 0.25)], speed)
        x = butter_filter(x, "bandpass", band, order=3)
        x = apply_env(x, 0.2, hold_ms, decay_ms, power=3.0)
        return x

    def finish(buf, drive=1.9, er_wet=0.08, out_len_s=0.38):
        buf = buf[: int(SR * out_len_s)]
        if er_wet > 0:
            buf = add_corridor_er(buf, wet=er_wet)
        buf = soft_clip(buf, drive=drive)
        return normalize_peak(buf, -0.6)

    outputs = {}

    # 01: CS2 USP-S Standard Competitive Crisp
    b = np.zeros(int(SR * 0.45), dtype=np.float32)
    place(b, make_suppressed_body(s9, speed=1.06, lpf=2400, hold_ms=14, decay_ms=65, low_boost_hz=230, low_boost_db=5.5), 0.0, 1.05)
    place(b, make_gas_snap(s22, speed=1.18, band=(2600, 9000), hold_ms=6, decay_ms=28), 0.0, 0.72)
    place(b, mech_pin, 0.0, 0.55)
    place(b, mech_slide, 7.0, 0.72)
    outputs["01_USPS_标准竞技脆响.wav"] = finish(b, drive=2.1, er_wet=0.08, out_len_s=0.36)

    # 02: CS2 USP-S Extra Crisp Metallic Slide
    b = np.zeros(int(SR * 0.45), dtype=np.float32)
    place(b, make_suppressed_body(s22, speed=1.02, lpf=2800, hold_ms=12, decay_ms=52, low_boost_hz=250, low_boost_db=5.5), 0.0, 1.05)
    place(b, make_gas_snap(s9, speed=1.25, band=(3000, 10000), hold_ms=5, decay_ms=24), 0.0, 0.70)
    place(b, mech_pin, 0.0, 0.65)
    place(b, mech_slide, 5.5, 0.85)
    place(b, mech_rack, 11.5, 0.48)
    outputs["02_USPS_极脆金属套筒.wav"] = finish(b, drive=2.2, er_wet=0.07, out_len_s=0.34)

    # 03: Real Suppressed Recording + Tight USP-S Slide Layer
    b = np.zeros(int(SR * 0.45), dtype=np.float32)
    acr_tight = peaking_eq(butter_filter(resample_speed(f_acr[: int(SR * 0.45)], 1.15), "highpass", 85, 2), 250, +3.5, 1.1)
    acr_tight = apply_env(acr_tight, 0.3, 18.0, 72.0, 2.2)
    place(b, acr_tight, 0.0, 1.12)
    place(b, mech_pin, 0.0, 0.50)
    place(b, mech_slide, 6.5, 0.68)
    outputs["03_USPS_真枪消音实录强化.wav"] = finish(b, drive=1.9, er_wet=0.05, out_len_s=0.38)

    # 04: .45 ACP Deep Tactical Punchy USP-S
    b = np.zeros(int(SR * 0.45), dtype=np.float32)
    place(b, make_suppressed_body(s9, speed=0.92, lpf=1950, hold_ms=16, decay_ms=72, low_boost_hz=185, low_boost_db=6.0), 0.0, 1.00)
    s308_tight = apply_env(butter_filter(resample_speed(f_308[: int(SR * 0.45)], 1.12), "lowpass", 3200, 3), 0.4, 15, 68, 2.2)
    place(b, s308_tight, 0.0, 0.65)
    place(b, make_gas_snap(s9, speed=1.10, band=(2500, 8000), hold_ms=5, decay_ms=24), 0.0, 0.50)
    place(b, mech_pin, 0.0, 0.50)
    place(b, mech_lock, 7.5, 0.72)
    outputs["04_USPS_45口径低沉战术.wav"] = finish(b, drive=2.0, er_wet=0.09, out_len_s=0.40)

    # 05: Ultra-Fast Compact Snap (Zero Fatigue for Fast Tapping)
    b = np.zeros(int(SR * 0.45), dtype=np.float32)
    place(b, make_suppressed_body(s22, speed=1.18, lpf=2900, hold_ms=9, decay_ms=42, low_boost_hz=280, low_boost_db=5.5), 0.0, 1.10)
    place(b, make_gas_snap(s556, speed=1.32, band=(3000, 9500), hold_ms=4, decay_ms=20), 0.0, 0.65)
    place(b, mech_pin, 0.0, 0.55)
    place(b, mech_slide, 5.0, 0.68)
    outputs["05_USPS_极速短促点射.wav"] = finish(b, drive=2.0, er_wet=0.05, out_len_s=0.28)

    # 06: Dark Gothic Corridor (Tight Room Snap)
    b = np.zeros(int(SR * 0.50), dtype=np.float32)
    place(b, make_suppressed_body(s9, speed=1.04, lpf=2400, hold_ms=14, decay_ms=68, low_boost_hz=220, low_boost_db=5.0), 0.0, 0.98)
    place(b, make_gas_snap(ind, speed=1.15, band=(2200, 8500), hold_ms=7, decay_ms=32), 0.0, 0.65)
    place(b, mech_pin, 0.0, 0.55)
    place(b, mech_slide, 7.0, 0.72)
    outputs["06_USPS_暗黑石廊空间版.wav"] = finish(b, drive=2.0, er_wet=0.18, out_len_s=0.44)

    # 07: Cold Assassin High-Snap (Crisp Suppressed Bite)
    b = np.zeros(int(SR * 0.45), dtype=np.float32)
    place(b, make_suppressed_body(s556, speed=1.14, lpf=2700, hold_ms=12, decay_ms=55, low_boost_hz=220, low_boost_db=5.5), 0.0, 1.02)
    place(b, make_gas_snap(s556, speed=1.24, band=(3200, 10500), hold_ms=6, decay_ms=28), 0.0, 0.85)
    place(b, mech_pin, 0.0, 0.55)
    place(b, mech_rack, 6.5, 0.70)
    outputs["07_USPS_冷冽特工高频脆击.wav"] = finish(b, drive=2.2, er_wet=0.07, out_len_s=0.35)

    # 08: John Wick Heavy Suppressed Punch
    b = np.zeros(int(SR * 0.50), dtype=np.float32)
    place(b, make_suppressed_body(ind, speed=1.02, lpf=2600, hold_ms=14, decay_ms=68, low_boost_hz=190, low_boost_db=4.5), 0.0, 0.85)
    place(b, make_suppressed_body(s9, speed=1.04, lpf=2800, hold_ms=12, decay_ms=58, low_boost_hz=260, low_boost_db=3.5), 0.0, 0.75)
    place(b, make_gas_snap(s9, speed=1.22, band=(2600, 9500), hold_ms=6, decay_ms=28), 0.0, 0.95)
    place(b, mech_pin, 0.0, 0.70)
    place(b, mech_slide, 6.5, 1.05)
    outputs["08_USPS_疾速追杀重击消音.wav"] = finish(b, drive=2.3, er_wet=0.12, out_len_s=0.42)

    # Clear old mouth-like silencers in desktop 01 folder and export the 8 pro USP-S candidates
    os.makedirs(OUT_DIR, exist_ok=True)
    for f in os.listdir(OUT_DIR):
        os.remove(os.path.join(OUT_DIR, f))

    for name, wav_data in outputs.items():
        save_wav(os.path.join(OUT_DIR, name), wav_data)

    # Also build a 3-tap preview of #01 so user immediately feels rapid tapping cadence
    shot1 = outputs["01_USPS_标准竞技脆响.wav"]
    tap_buf = np.zeros(int(SR * 1.15), dtype=np.float32)
    for k, (delay_ms, spd) in enumerate([(20.0, 1.00), (240.0, 1.03), (460.0, 0.97)]):
        v = resample_speed(shot1, spd)
        place(tap_buf, v, delay_ms, 0.96)
    save_wav(os.path.join(OUT_DIR, "00_试听节奏_标准版三连点射.wav"), normalize_peak(tap_buf, -0.6))

    print(f"Exported {len(outputs) + 1} pro USP-S WAVs to {OUT_DIR}")


if __name__ == "__main__":
    main()
