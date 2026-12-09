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


def trim_onset(y: np.ndarray, thresh_ratio: float = 0.08, pre_ms: float = 1.0) -> np.ndarray:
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


def high_shelf_eq(y: np.ndarray, freq: float, gain_db: float, s: float = 0.85) -> np.ndarray:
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


def smooth_tail_env(n: int, hold_ms: float, decay_ms: float) -> np.ndarray:
    t_ms = np.arange(n, dtype=np.float32) * (1000.0 / SR)
    env = np.ones(n, dtype=np.float32)
    m = t_ms > hold_ms
    env[m] = np.exp(-((t_ms[m] - hold_ms) / max(decay_ms, 1.0)) ** 1.35)
    return env


def norm_clip(y: np.ndarray) -> np.ndarray:
    return y / (np.max(np.abs(y)) + 1e-6)


def master_real_gun(buf: np.ndarray, out_len_ms: float, drive: float = 1.9, crisp_db: float = 3.5, air_db: float = 2.0, box_db: float = -3.0) -> np.ndarray:
    y = buf[: int(SR * out_len_ms / 1000.0)].copy()
    # Keep real gun low-end punch down to 65Hz!
    y = butter_filter(y, "highpass", 65, order=2)
    # Clean boxiness while letting real gunpowder snap & metallic slide shine
    y = peaking_eq(y, 540, box_db, q=1.0)
    y = peaking_eq(y, 3400, crisp_db, q=1.15)
    y = high_shelf_eq(y, 6200, air_db, s=0.85)
    # Warm punchy saturation (preserves gun weight + crisp transient)
    y = (np.tanh(y * drive) / np.tanh(drive)).astype(np.float32)
    y = y - np.mean(y)
    pk = float(np.max(np.abs(y))) + 1e-6
    y *= (10.0 ** (-0.4 / 20.0)) / pk
    fade = min(len(y), int(SR * 0.035))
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
    # 100% REAL RECORDINGS ONLY — ZERO SYNTHETIC OSCILLATORS!
    # Real suppressed gunshots (natural gunpowder + suppressor physics + real acoustic tail)
    f_acr = trim_onset(load_mono(r"Silencers\fesliyan_acr556_suppressed_close.mp3"))
    f_308 = trim_onset(load_mono(r"Silencers\fesliyan_308_suppressed_close.mp3"))

    # Real unsuppressed small-caliber & 9mm gunshots (for authentic gunpowder transient bite & natural tail)
    s22_full = trim_onset(load_mono(r"Snake_Vol1\Snake's Authentic Gun Sounds\Full Sound\.22LR\WAV\22LR Single WAV.wav"))
    s22_iso = trim_onset(load_mono(r"Snake_Vol1\Snake's Authentic Gun Sounds\Isolated\.22LR\WAV\22LR Single Isolated WAV.wav"))
    s9_full = trim_onset(load_mono(r"Snake_Vol2\Snake's SECOND Authentic Gun Sounds\Full Sounds\9mm\WAV\9mm Single.wav"))
    s9_iso = trim_onset(load_mono(r"Snake_Vol2\Snake's SECOND Authentic Gun Sounds\Isolated\9mm\WAV\9mm Single Isolated.wav"))
    ind_pistol = trim_onset(load_mono(r"VD_Firearms_Lite\firearms-guns-sfx-lite\pistol_shot_indoor_01.wav"))

    # Real 9mm pistol steel mechanical action
    dry = trim_onset(load_mono(r"Snake_Vol2\Snake's SECOND Authentic Gun Sounds\& More\Pistol\WAV\9mm Pistol Dry Fire.wav"), 0.14, 0.25)
    slide_rel = trim_onset(load_mono(r"Snake_Vol2\Snake's SECOND Authentic Gun Sounds\& More\Pistol\WAV\9mm Pistol Slide Release.wav"), 0.12, 0.25)
    rack2 = trim_onset(load_mono(r"Snake_Vol2\Snake's SECOND Authentic Gun Sounds\& More\Pistol\WAV\9mm Pistol Rack Part 2.wav"), 0.12, 0.25)

    def prep_mech(src, speed, hpf, dur_ms):
        x = resample_speed(src, speed)[: int(SR * dur_ms / 1000.0)]
        x = butter_filter(x, "highpass", hpf, order=3)
        x *= smooth_tail_env(len(x), 8.0, 22.0)
        return norm_clip(x)

    m_pin = prep_mech(dry, 1.30, 1800, 35)
    m_slide = prep_mech(slide_rel, 1.45, 2000, 55)
    m_rack = prep_mech(rack2, 1.55, 2200, 50)

    def prep_gun_body(src, speed, lpf, hold_ms, decay_ms, dur_ms=480):
        x = resample_speed(src, speed)[: int(SR * dur_ms / 1000.0)]
        if lpf > 0:
            x = butter_filter(x, "lowpass", lpf, order=3)
        x *= smooth_tail_env(len(x), hold_ms, decay_ms)
        return norm_clip(x)

    def prep_gun_crack(src, speed, hpf, lpf, hold_ms, decay_ms, dur_ms=140):
        x = resample_speed(src, speed)[: int(SR * dur_ms / 1000.0)]
        x = butter_filter(x, "bandpass", (hpf, lpf), order=3)
        x *= smooth_tail_env(len(x), hold_ms, decay_ms)
        return norm_clip(x)

    outputs = {}

    # 01: Real Suppressed Gun (Fesliyan ACR 5.56 tightened to handgun size) + .22LR real gunpowder crack + 9mm steel slide
    # Authentic gunshot body + real acoustic tail (~360ms) + CS2 USP-S crisp bite!
    b = np.zeros(int(SR * 0.55), dtype=np.float32)
    place(b, prep_gun_body(f_acr, speed=1.22, lpf=7500, hold_ms=32, decay_ms=135, dur_ms=460), 0.0, 1.00)
    place(b, prep_gun_crack(s22_iso, speed=1.18, hpf=1600, lpf=11000, hold_ms=6, decay_ms=28, dur_ms=130), 0.0, 0.52)
    place(b, m_pin, 0.0, 0.36)
    place(b, m_slide, 6.0, 0.52)
    outputs["01_真枪消音_清脆CS2竞技版.wav"] = master_real_gun(b, out_len_ms=420, drive=1.95, crisp_db=3.8, air_db=2.2, box_db=-3.2)

    # 02: Crisp .22LR Real Handgun Shot (suppressed-sculpted, keeps real open-air gunshot tail!) + 9mm slide clack
    # Feels 100% like a real crisp suppressed tactical pistol firing outdoors in the cemetery!
    b = np.zeros(int(SR * 0.60), dtype=np.float32)
    place(b, prep_gun_body(s22_full, speed=1.12, lpf=4200, hold_ms=26, decay_ms=155, dur_ms=520), 0.0, 0.92)
    place(b, prep_gun_body(f_acr, speed=1.30, lpf=8500, hold_ms=20, decay_ms=95, dur_ms=360), 0.0, 0.55)
    place(b, prep_gun_crack(s22_iso, speed=1.28, hpf=2200, lpf=12000, hold_ms=5, decay_ms=22, dur_ms=110), 0.0, 0.45)
    place(b, m_pin, 0.0, 0.40)
    place(b, m_slide, 5.5, 0.58)
    outputs["02_真枪消音_室外清脆点射版.wav"] = master_real_gun(b, out_len_ms=460, drive=2.0, crisp_db=4.2, air_db=2.5, box_db=-3.5)

    # 03: Heavy .45 USP-S Real Suppressed (Fesliyan .308 suppressed + real 9mm punch & tail + crisp steel slide)
    # Full gunpowder authority + unmistakably suppressed + super clean high-end snap!
    b = np.zeros(int(SR * 0.60), dtype=np.float32)
    place(b, prep_gun_body(f_308, speed=1.28, lpf=6800, hold_ms=30, decay_ms=145, dur_ms=480), 0.0, 0.90)
    place(b, prep_gun_body(s9_full, speed=1.15, lpf=2600, hold_ms=18, decay_ms=95, dur_ms=380), 0.0, 0.58)
    place(b, prep_gun_crack(s9_iso, speed=1.22, hpf=2000, lpf=11000, hold_ms=6, decay_ms=24, dur_ms=120), 0.0, 0.52)
    place(b, m_pin, 0.0, 0.42)
    place(b, m_slide, 6.5, 0.58)
    place(b, m_rack, 12.0, 0.25)
    outputs["03_真枪消音_45重击脆响版.wav"] = master_real_gun(b, out_len_ms=450, drive=2.1, crisp_db=4.0, air_db=2.0, box_db=-3.0)

    # 04: Indoor Tactical Suppressed Pistol (Real indoor pistol crack + real suppressed ACR body + steel slide)
    # Punchy, realistic corridor gunshot reverb with crisp suppressed high-end!
    b = np.zeros(int(SR * 0.60), dtype=np.float32)
    place(b, prep_gun_body(f_acr, speed=1.18, lpf=7000, hold_ms=34, decay_ms=150, dur_ms=500), 0.0, 0.88)
    place(b, prep_gun_body(ind_pistol, speed=1.18, lpf=3400, hold_ms=20, decay_ms=120, dur_ms=440), 0.0, 0.55)
    place(b, prep_gun_crack(ind_pistol, speed=1.25, hpf=2400, lpf=12000, hold_ms=5, decay_ms=24, dur_ms=120), 0.0, 0.45)
    place(b, m_pin, 0.0, 0.38)
    place(b, m_slide, 6.0, 0.55)
    outputs["04_真枪消音_走廊实感爆发版.wav"] = master_real_gun(b, out_len_ms=480, drive=2.05, crisp_db=3.6, air_db=2.2, box_db=-3.5)

    os.makedirs(OUT_DIR, exist_ok=True)
    for f in os.listdir(OUT_DIR):
        os.remove(os.path.join(OUT_DIR, f))

    for name, wav_data in outputs.items():
        save_wav(os.path.join(OUT_DIR, name), wav_data)

    # Four-tap rapid preview of #01 and #02 so user feels REAL gun cadence
    for idx, src_name in [("00A_四连点射预览_01竞技版.wav", "01_真枪消音_清脆CS2竞技版.wav"),
                          ("00B_四连点射预览_02室外脆点.wav", "02_真枪消音_室外清脆点射版.wav")]:
        shot = outputs[src_name]
        tap_buf = np.zeros(int(SR * 1.25), dtype=np.float32)
        for delay_ms, spd in [(15.0, 1.00), (210.0, 1.025), (405.0, 0.98), (600.0, 1.015)]:
            place(tap_buf, resample_speed(shot, spd), delay_ms, 0.92)
        save_wav(os.path.join(OUT_DIR, idx), np.clip(tap_buf, -0.999, 0.999))

    for name, y in outputs.items():
        fft = np.abs(np.fft.rfft(y))
        freqs = np.fft.rfftfreq(len(y), 1.0 / SR)
        p2 = fft ** 2 + 1e-12
        tot = np.sum(p2)
        low = np.sum(p2[(freqs >= 65) & (freqs < 500)]) / tot * 100
        mid = np.sum(p2[(freqs >= 500) & (freqs < 2400)]) / tot * 100
        hi = np.sum(p2[(freqs >= 2400) & (freqs < 14000)]) / tot * 100
        cent = np.sum(freqs * p2) / tot
        cum = np.cumsum(y ** 2)
        t90 = int(np.searchsorted(cum, cum[-1] * 0.90)) / SR * 1000
        tail_db = 20 * np.log10(np.sqrt(np.mean(y[int(SR * 0.12) : int(SR * 0.30)] ** 2)) + 1e-9)
        print(f"{name:28s} L={low:4.1f}% M={mid:4.1f}% H={hi:4.1f}% cent={cent:5.0f}Hz t90={t90:4.0f}ms tail120-300={tail_db:5.1f}dB")


if __name__ == "__main__":
    main()
