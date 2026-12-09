import os
import subprocess
import wave
import numpy as np

SR = 44100
FFMPEG = r"C:\Users\ffmpeg-8.1.1-essentials_build\bin\ffmpeg.exe"
PACKS = r"d:\Godot\GodotProject\Assets\AudioPacks"
DESKTOP_USP = r"C:\Users\Administrator\Desktop\EmberDown_音效试听\01_手枪_消音_M9"
XINA_HEADSHOT = r"C:\Users\Administrator\.gemini\antigravity\brain\161750fd-f07f-40c1-b6c0-fdd64c9d9398\.user_uploaded\uploaded_media_1796654449156.wav"
OUT_DIR = r"d:\Godot\GodotProject\EmberDown\Assets\Audio\Sfx"


def export_wav(src_abs: str, out_name: str, target_db: float = -1.5, trim_lead: bool = True, max_dur: float = 0.0, speed: float = 1.0):
    if not os.path.exists(src_abs):
        raise FileNotFoundError(f"Missing audio source: {src_abs}")

    # Load as mono float32 via ffmpeg
    raw = subprocess.check_output(
        [FFMPEG, "-v", "error", "-i", src_abs, "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"]
    )
    y = np.frombuffer(raw, dtype=np.float32).copy()

    if trim_lead and len(y) > 0:
        pk = float(np.max(np.abs(y)))
        if pk > 1e-5:
            idx = np.where(np.abs(y) >= pk * 0.04)[0]
            if len(idx) > 0:
                start = max(0, int(idx[0]) - int(SR * 0.002))
                y = y[start:]

    if abs(speed - 1.0) > 1e-3 and len(y) > 32:
        new_len = max(32, int(len(y) / speed))
        x_old = np.linspace(0.0, 1.0, len(y), endpoint=False)
        x_new = np.linspace(0.0, 1.0, new_len, endpoint=False)
        y = np.interp(x_new, x_old, y).astype(np.float32)

    if max_dur > 0.0:
        max_n = int(SR * max_dur)
        if len(y) > max_n:
            y = y[:max_n]

    # Gentle fade-out at tail to guarantee zero pop/click
    fade_n = min(len(y), int(SR * 0.025))
    if fade_n > 8:
        y[-fade_n:] *= np.linspace(1.0, 0.0, fade_n, dtype=np.float32)

    # Normalize peak to consistent mastering level
    y = y - np.mean(y)
    pk = float(np.max(np.abs(y)))
    if pk > 1e-6:
        y *= (10.0 ** (target_db / 20.0)) / pk
    y = np.clip(y, -0.999, 0.999)

    out_path = os.path.join(OUT_DIR, out_name)
    pcm = (y * 32767.0).astype(np.int16)
    with wave.open(out_path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())

    dur = len(y) / float(SR)
    print(f"OK {out_name:24s} ({dur:.2f}s, peak={target_db:+.1f}dB)")


def p(rel: str) -> str:
    return os.path.join(PACKS, rel)


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    for f in os.listdir(OUT_DIR):
        if f.endswith(".wav"):
            os.remove(os.path.join(OUT_DIR, f))

    # 1. Suppressed Pistol (temporary v4 real-gun crisp suppressed until Xina finishes her USP-S!)
    export_wav(os.path.join(DESKTOP_USP, "01_真枪消音_清脆CS2竞技版.wav"), "pistol_01.wav", target_db=-1.0, trim_lead=True, max_dur=0.42)
    export_wav(os.path.join(DESKTOP_USP, "02_真枪消音_室外清脆点射版.wav"), "pistol_02.wav", target_db=-1.0, trim_lead=True, max_dur=0.45)

    # 2. M4A1 Assault Rifle (Real 5.56mm Snake recordings — crisp isolated + room variation)
    export_wav(p(r"Snake_Vol1\Snake's Authentic Gun Sounds\Isolated\5.56\WAV\556 Single Isolated WAV.wav"), "m4a1_01.wav", target_db=-1.5, trim_lead=True, max_dur=0.55)
    export_wav(p(r"Snake_Vol1\Snake's Authentic Gun Sounds\Full Sound\5.56\WAV\556 Single WAV.wav"), "m4a1_02.wav", target_db=-2.0, trim_lead=True, max_dur=0.65)
    export_wav(p(r"VD_Firearms_Lite\firearms-guns-sfx-lite\rifle_shot_02.wav"), "m4a1_03.wav", target_db=-2.0, trim_lead=True, max_dur=0.55)

    # 3. Xina's CS-style Headshot Crit SFX! (Prominent & crisp!)
    export_wav(XINA_HEADSHOT, "crit_headshot.wav", target_db=-0.3, trim_lead=True, max_dur=1.10)

    # 4. Reloads, Weapon Switch & Empty Dry Fire
    export_wav(p(r"Snake_Vol2\Snake's SECOND Authentic Gun Sounds\& More\Pistol\WAV\9mm Pistol Reload 1.wav"), "reload_pistol.wav", target_db=-2.5, trim_lead=True, max_dur=0.95, speed=1.12)
    export_wav(p(r"Snake_Vol1\Snake's Authentic Gun Sounds\Reloads, Cycling & More\WAV\AR Reload Full WAV.wav"), "reload_m4a1.wav", target_db=-2.5, trim_lead=True, max_dur=1.35, speed=1.22)
    export_wav(p(r"Snake_Vol2\Snake's SECOND Authentic Gun Sounds\& More\Pistol\WAV\9mm Pistol Slide Release.wav"), "weapon_switch.wav", target_db=-3.0, trim_lead=True, max_dur=0.35)
    export_wav(p(r"Snake_Vol2\Snake's SECOND Authentic Gun Sounds\& More\Pistol\WAV\9mm Pistol Dry Fire.wav"), "empty.wav", target_db=-2.5, trim_lead=True, max_dur=0.25)

    # 5. Tactical Knife Swing & Melee Hit
    export_wav(p(r"Kenney_RPG\Audio\knifeSlice.ogg"), "knife_01.wav", target_db=-2.0, trim_lead=True, max_dur=0.35)
    export_wav(p(r"Kenney_RPG\Audio\knifeSlice2.ogg"), "knife_02.wav", target_db=-2.0, trim_lead=True, max_dur=0.35)
    export_wav(p(r"Kenney_RPG\Audio\chop.ogg"), "melee_hit_01.wav", target_db=-1.5, trim_lead=True, max_dur=0.30)
    export_wav(p(r"Kenney_Impact\Audio\impactPunch_heavy_000.ogg"), "melee_hit_02.wav", target_db=-1.5, trim_lead=True, max_dur=0.30)

    # 6. Bullet Flesh Hit (subtle punchy thuds so headshot crit really pops!)
    export_wav(p(r"Kenney_Impact\Audio\impactPunch_medium_000.ogg"), "hit_01.wav", target_db=-3.5, trim_lead=True, max_dur=0.22, speed=1.15)
    export_wav(p(r"Kenney_Impact\Audio\impactPunch_medium_001.ogg"), "hit_02.wav", target_db=-3.5, trim_lead=True, max_dur=0.22, speed=1.15)
    export_wav(p(r"Kenney_Impact\Audio\impactPunch_medium_002.ogg"), "hit_03.wav", target_db=-3.5, trim_lead=True, max_dur=0.22, speed=1.15)

    # 7. Player Hurt & Enemy Die & Enemy Ranged Shoot
    export_wav(p(r"Kenney_Impact\Audio\impactPlate_heavy_000.ogg"), "player_hurt_01.wav", target_db=-1.5, trim_lead=True, max_dur=0.38)
    export_wav(p(r"Kenney_Impact\Audio\impactPlate_heavy_001.ogg"), "player_hurt_02.wav", target_db=-1.5, trim_lead=True, max_dur=0.38)
    export_wav(p(r"Kenney_Impact\Audio\impactSoft_heavy_002.ogg"), "enemy_die_01.wav", target_db=-2.0, trim_lead=True, max_dur=0.40)
    export_wav(p(r"Kenney_Impact\Audio\impactSoft_heavy_003.ogg"), "enemy_die_02.wav", target_db=-2.0, trim_lead=True, max_dur=0.40)
    export_wav(p(r"Kenney_RPG\Audio\cloth4.ogg"), "enemy_shoot.wav", target_db=-4.0, trim_lead=True, max_dur=0.25, speed=1.35)

    # 8. Loot Coins, Pickups, Shop Buy, Stage Clear, UI
    export_wav(p(r"Kenney_RPG\Audio\handleCoins.ogg"), "coin_01.wav", target_db=-3.5, trim_lead=True, max_dur=0.32)
    export_wav(p(r"Kenney_RPG\Audio\handleCoins2.ogg"), "coin_02.wav", target_db=-3.5, trim_lead=True, max_dur=0.32)
    export_wav(p(r"Kenney_RPG\Audio\metalLatch.ogg"), "pickup.wav", target_db=-3.0, trim_lead=True, max_dur=0.35)
    export_wav(p(r"Kenney_Interface\Audio\confirmation_002.ogg"), "buy.wav", target_db=-2.5, trim_lead=True, max_dur=0.45)
    export_wav(p(r"Kenney_Interface\Audio\bong_001.ogg"), "stage_clear.wav", target_db=-1.5, trim_lead=True, max_dur=0.90)
    export_wav(p(r"Kenney_Interface\Audio\click_001.ogg"), "ui_hover.wav", target_db=-6.0, trim_lead=False, max_dur=0.12)
    export_wav(p(r"Kenney_Interface\Audio\click_003.ogg"), "ui_click.wav", target_db=-4.0, trim_lead=False, max_dur=0.15)


if __name__ == "__main__":
    main()
