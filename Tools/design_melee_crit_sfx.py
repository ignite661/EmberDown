import os
import subprocess
import wave
import numpy as np
from scipy import signal

SR = 44100
FFMPEG = r"C:\Users\ffmpeg-8.1.1-essentials_build\bin\ffmpeg.exe"
PACKS = r"d:\Godot\GodotProject\Assets\AudioPacks"
GAME_SFX = r"d:\Godot\GodotProject\EmberDown\Assets\Audio\Sfx"
OUT_DIR = r"C:\Users\Administrator\Desktop\EmberDown_音效试听\06_近战刀暴击"


def load_mono(full_path: str) -> np.ndarray:
    raw = subprocess.check_output(
        [FFMPEG, "-v", "error", "-i", full_path, "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"]
    )
    return np.frombuffer(raw, dtype=np.float32).copy()


def p(rel: str) -> str:
    return os.path.join(PACKS, rel)


def trim_onset(y: np.ndarray, thresh: float = 0.06, pre_ms: float = 0.8) -> np.ndarray:
    pk = float(np.max(np.abs(y)))
    if pk < 1e-6:
        return y
    idx = np.where(np.abs(y) >= pk * thresh)[0]
    if len(idx) == 0:
        return y
    return y[max(0, int(idx[0]) - int(SR * pre_ms / 1000.0)) :]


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


def exp_env(n: int, attack_ms: float, decay_ms: float, power: float = 1.5) -> np.ndarray:
    t_ms = np.arange(n, dtype=np.float32) * (1000.0 / SR)
    env = np.exp(-np.power(t_ms / max(decay_ms, 0.5), power))
    if attack_ms > 0:
        env *= np.minimum(1.0, t_ms / attack_ms)
    return env.astype(np.float32)


def place(buf: np.ndarray, clip: np.ndarray, delay_ms: float, gain: float):
    start = int(SR * delay_ms / 1000.0)
    if start >= len(buf):
        return
    end = min(len(buf), start + len(clip))
    buf[start:end] += clip[: end - start] * gain


def norm(y: np.ndarray) -> np.ndarray:
    return y / (np.max(np.abs(y)) + 1e-6)


def synth_sub_drop(dur_ms: float, f0: float, f1: float, sweep_ms: float, decay_ms: float) -> np.ndarray:
    n = int(SR * dur_ms / 1000.0)
    t_ms = np.arange(n, dtype=np.float32) * (1000.0 / SR)
    freq = f1 + (f0 - f1) * np.exp(-t_ms / max(sweep_ms, 1.0))
    phase = np.cumsum(2.0 * np.pi * freq / SR)
    y = np.tanh(np.sin(phase) * 1.35) * exp_env(n, 1.2, decay_ms, 1.45)
    return norm(y)


def synth_steel_snap(dur_ms: float, freqs, decay_ms: float) -> np.ndarray:
    n = int(SR * dur_ms / 1000.0)
    t = np.arange(n, dtype=np.float32) / SR
    t_ms = t * 1000.0
    y = np.zeros(n, dtype=np.float32)
    for idx, f in enumerate(freqs):
        w = 0.65 * (0.74 ** idx)
        env = np.minimum(1.0, t_ms / 0.8) * np.exp(-t_ms / max(decay_ms * (0.85 ** idx), 8.0))
        y += np.sin(2.0 * np.pi * f * t) * w * env
    return norm(y)


def master(buf: np.ndarray, out_ms: float, drive: float = 1.8, hpf: float = 48.0, target_db: float = -0.8) -> np.ndarray:
    y = buf[: int(SR * out_ms / 1000.0)].copy()
    y = butter_filter(y, "highpass", hpf, order=2)
    y = (np.tanh(y * drive) / np.tanh(drive)).astype(np.float32)
    y -= np.mean(y)
    y = norm(y) * (10.0 ** (target_db / 20.0))
    fade = min(len(y), int(SR * 0.032))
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
    # Real recorded Foley building blocks (all CC0 / free commercial)
    chop = norm(trim_onset(load_mono(p(r"Kenney_RPG\Audio\chop.ogg"))))
    kslice = norm(trim_onset(load_mono(p(r"Kenney_RPG\Audio\knifeSlice.ogg"))))
    kslice2 = norm(trim_onset(load_mono(p(r"Kenney_RPG\Audio\knifeSlice2.ogg"))))
    draw2 = norm(trim_onset(load_mono(p(r"Kenney_RPG\Audio\drawKnife2.ogg"))))
    punch_h = norm(trim_onset(load_mono(p(r"Kenney_Impact\Audio\impactPunch_heavy_000.ogg"))))
    punch_h2 = norm(trim_onset(load_mono(p(r"Kenney_Impact\Audio\impactPunch_heavy_002.ogg"))))
    soft_h = norm(trim_onset(load_mono(p(r"Kenney_Impact\Audio\impactSoft_heavy_000.ogg"))))
    metal_l = norm(trim_onset(load_mono(p(r"Kenney_Impact\Audio\impactMetal_light_000.ogg"))))
    metal_h = norm(trim_onset(load_mono(p(r"Kenney_Impact\Audio\impactMetal_heavy_001.ogg"))))
    bell_h = norm(trim_onset(load_mono(p(r"Kenney_Impact\Audio\impactBell_heavy_000.ogg"))))
    glass_l = norm(trim_onset(load_mono(p(r"Kenney_Impact\Audio\impactGlass_light_001.ogg"))))
    fire_shot = norm(trim_onset(load_mono(p(r"Snake_Vol1\Snake's Authentic Gun Sounds\Isolated\5.56\WAV\556 Single Isolated WAV.wav"))))

    outputs = {}

    # 01: CS Backstab Heavy Stab ('CH-SHK-THUNK!' — brutal, visceral, ultra-tight, iconic FPS knife kill!)
    b = np.zeros(int(SR * 0.40), dtype=np.float32)
    # Razor entry rip (0-35ms)
    rip = norm(butter_filter(resample_speed(kslice, 1.35)[: int(SR * 0.085)], "bandpass", (1600, 11500), 3))
    place(b, rip, 0.0, 0.72)
    # Visceral flesh/armor stab core (tight chop + heavy punch)
    stab_core = norm(peaking_eq(resample_speed(chop, 1.08), 2200, +4.0, 1.2))
    place(b, stab_core, 5.0, 0.95)
    body_thump = norm(butter_filter(resample_speed(punch_h, 0.92), "lowpass", 1800, 3))
    place(b, body_thump, 8.0, 0.92)
    # Subtle armor-piercing crisp snap at impact peak (gives unmistakable CRIT distinction!)
    pierce = norm(butter_filter(resample_speed(metal_l, 1.55)[: int(SR * 0.09)], "highpass", 2400, 3))
    place(b, pierce, 6.0, 0.45)
    # Tight visceral punch drop
    place(b, synth_sub_drop(125, 165, 58, 22, 48), 6.0, 0.52)
    outputs["01_CS背刺重捅_狠辣贯穿.wav"] = master(b, out_ms=280, drive=2.15, hpf=50)

    # 02: Katana ZERO Cold-Steel Iai Break ('SHING-KRACK!' — razor anime/indie critical steel cleave)
    b = np.zeros(int(SR * 0.45), dtype=np.float32)
    steel_hit = norm(butter_filter(resample_speed(metal_l, 1.25)[: int(SR * 0.16)], "highpass", 1500, 3))
    place(b, steel_hit, 0.0, 0.78)
    place(b, synth_steel_snap(240, [3050, 4680, 6720, 9150], decay_ms=72), 2.0, 0.72)
    slash_bite = norm(butter_filter(resample_speed(kslice2, 1.25)[: int(SR * 0.14)], "bandpass", (2200, 12500), 3))
    place(b, slash_bite, 10.0, 0.65)
    place(b, norm(resample_speed(chop, 1.20)), 6.0, 0.58)
    place(b, synth_sub_drop(110, 210, 72, 18, 42), 4.0, 0.42)
    outputs["02_武士零_冷钢居合断斩.wav"] = master(b, out_ms=320, drive=1.85, hpf=65)

    # 03: Bloodborne / Darkest Gothic Visceral Rend (heavy gothic execution boom + wet blade rend + dark bell echo)
    b = np.zeros(int(SR * 0.56), dtype=np.float32)
    place(b, norm(resample_speed(chop, 0.85)), 0.0, 0.85)
    place(b, norm(resample_speed(soft_h, 0.80)), 8.0, 0.88)
    place(b, norm(butter_filter(resample_speed(punch_h2, 0.78), "lowpass", 1400, 3)), 10.0, 0.82)
    # Very dark gothic iron bell undertone (low-mixed for haunting Bloodborne vibe)
    dark_bell = norm(butter_filter(resample_speed(bell_h, 0.65)[: int(SR * 0.45)], "bandpass", (320, 3600), 2))
    place(b, dark_bell, 4.0, 0.34)
    # Deep visceral sub drop
    place(b, synth_sub_drop(260, 140, 42, 38, 110), 6.0, 0.78)
    # Sharp steel bite on top so it stays readable in combat
    place(b, norm(butter_filter(resample_speed(metal_h, 1.35)[: int(SR * 0.10)], "highpass", 2200, 3)), 2.0, 0.42)
    outputs["03_血源暗黑_要害重裂闷震.wav"] = master(b, out_ms=460, drive=2.05, hpf=38)

    # 04: Ember Flash — Cold Steel Break + Igniting Ember Burst (tailored for EmberDown's orange flame slash!)
    b = np.zeros(int(SR * 0.48), dtype=np.float32)
    # Sharp steel cut + ember crackle spark
    place(b, norm(butter_filter(resample_speed(metal_l, 1.38)[: int(SR * 0.14)], "highpass", 1800, 3)), 0.0, 0.72)
    place(b, norm(resample_speed(chop, 1.12)), 4.0, 0.78)
    # Igniting flame burst sculpted from real 5.56 gunpowder crackle + glass-like ember sparks
    flame_burst = fire_shot[: int(SR * 0.30)].copy()
    flame_burst = butter_filter(flame_burst, "bandpass", (280, 6200), 2)
    flame_burst *= exp_env(len(flame_burst), 4.0, 110.0, 1.3)
    place(b, norm(flame_burst), 8.0, 0.82)
    sparks = norm(butter_filter(resample_speed(glass_l, 1.7)[: int(SR * 0.12)], "highpass", 3500, 3))
    place(b, sparks, 6.0, 0.34)
    place(b, synth_steel_snap(180, [3400, 5200, 7600], decay_ms=52), 2.0, 0.44)
    place(b, synth_sub_drop(150, 180, 54, 24, 65), 8.0, 0.56)
    outputs["04_余烬一闪_冷锋灼炎爆裂.wav"] = master(b, out_ms=370, drive=2.0, hpf=50)

    os.makedirs(OUT_DIR, exist_ok=True)
    for f in os.listdir(OUT_DIR):
        os.remove(os.path.join(OUT_DIR, f))

    for name, wav_data in outputs.items():
        save_wav(os.path.join(OUT_DIR, name), wav_data)

    # Build combo previews: current game knife_01 swing -> +38ms melee crit hit!
    knife_swing = load_mono(os.path.join(GAME_SFX, "knife_01.wav"))
    for idx, (tag, key) in enumerate([
        ("00A_连招预览_挥刀接01_CS背刺.wav", "01_CS背刺重捅_狠辣贯穿.wav"),
        ("00B_连招预览_挥刀接04_余烬一闪.wav", "04_余烬一闪_冷锋灼炎爆裂.wav"),
    ]):
        combo = np.zeros(int(SR * 0.55), dtype=np.float32)
        place(combo, knife_swing, 0.0, 0.72)
        place(combo, outputs[key], 38.0, 0.95)
        save_wav(os.path.join(OUT_DIR, tag), np.clip(combo, -0.999, 0.999))

    for name, y in outputs.items():
        fft = np.abs(np.fft.rfft(y))
        freqs = np.fft.rfftfreq(len(y), 1.0 / SR)
        p2 = fft ** 2 + 1e-12
        cent = np.sum(freqs * p2) / np.sum(p2)
        print(f"OK {name:26s} dur={len(y)/SR:.2f}s cent={cent:5.0f}Hz")


if __name__ == "__main__":
    main()
