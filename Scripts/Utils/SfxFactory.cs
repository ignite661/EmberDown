using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Godot;

namespace EmberDown.Utils;

/// <summary>
/// 统一音效工厂：
/// - 启动时预加载 res://Assets/Audio/Sfx/*.wav 真实音频，并自动将 xxx_01.wav / xxx_02.wav 归组为多变体随机池
/// - 零导入缓存依赖（直读标准 PCM WAV），方便随时替换音频文件即刻生效
/// - 若某个键未找到外部 WAV，自动回退至内置程序合成音效兜底
/// </summary>
public static class SfxFactory
{
    private const int SampleRate = 22050;
    private static readonly Dictionary<string, List<AudioStreamWav>> Pools = new();
    private static readonly Dictionary<string, int> LastPlayedIndex = new();
    private static readonly Random Rng = new();
    private static bool _prewarmed;

    public static void PrewarmAll()
    {
        if (_prewarmed) return;
        _prewarmed = true;

        LoadExternalWavDirectory("res://Assets/Audio/Sfx");

        string[] requiredKeys =
        {
            "pistol", "m4a1", "crit_headshot", "crit_melee",
            "reload", "reload_pistol", "reload_m4a1", "weapon_switch", "empty",
            "knife", "melee_hit", "dodge_roll", "hit", "player_hurt", "enemy_die", "enemy_shoot",
            "coin", "pickup", "stage_clear", "buy",
            "ui_hover", "ui_click"
        };
        foreach (string key in requiredKeys)
            GetVariant(key);
    }

    public static AudioStreamWav Get(string name) => GetVariant(name);

    public static AudioStreamWav GetVariant(string name)
    {
        if (!Pools.TryGetValue(name, out var list) || list.Count == 0)
        {
            // 别名回退：reload -> reload_pistol
            if (name == "reload" && Pools.TryGetValue("reload_pistol", out var reloadList) && reloadList.Count > 0)
            {
                list = reloadList;
            }
            else
            {
                list = new List<AudioStreamWav> { GenerateFallback(name) };
                Pools[name] = list;
            }
        }

        if (list.Count == 1)
            return list[0];

        int last = LastPlayedIndex.TryGetValue(name, out int idx) ? idx : -1;
        int pick = Rng.Next(list.Count);
        if (pick == last)
            pick = (pick + 1 + Rng.Next(list.Count - 1)) % list.Count;

        LastPlayedIndex[name] = pick;
        return list[pick];
    }

    private static readonly string[] KnownWavFiles =
    {
        "buy.wav", "coin_01.wav", "coin_02.wav", "crit_headshot.wav", "crit_melee.wav", "dodge_roll.wav", "door_rise.wav", "empty.wav",
        "enemy_die_01.wav", "enemy_die_02.wav", "enemy_shoot.wav",
        "hit_01.wav", "hit_02.wav", "hit_03.wav",
        "knife_01.wav", "knife_02.wav",
        "m4a1_01.wav", "m4a1_02.wav", "m4a1_03.wav",
        "melee_hit_01.wav", "melee_hit_02.wav",
        "pickup.wav",
        "pistol_01.wav", "pistol_02.wav", "pistol_03.wav",
        "player_hurt_01.wav", "player_hurt_02.wav",
        "reload_m4a1.wav", "reload_pistol.wav",
        "stage_clear.wav",
        "starmap_ambience_hell.wav", "starmap_close.wav", "starmap_open.wav", "starmap_select_hell.wav",
        "starmap_star_elite.wav", "starmap_star_hell_01.wav", "starmap_star_hell_02.wav", "starmap_star_hell_03.wav", "starmap_star_oracle.wav",
        "ui_click.wav", "ui_hover.wav", "weapon_switch.wav"
    };

    private static void LoadExternalWavDirectory(string resDir)
    {
        var fileNames = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var dir = DirAccess.Open(resDir))
        {
            if (dir != null)
            {
                dir.ListDirBegin();
                string entry = dir.GetNext();
                while (!string.IsNullOrEmpty(entry))
                {
                    if (!dir.CurrentIsDir())
                    {
                        if (entry.EndsWith(".wav.import", StringComparison.OrdinalIgnoreCase))
                            fileNames.Add(entry.Substring(0, entry.Length - ".import".Length));
                        else if (entry.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
                            fileNames.Add(entry);
                    }
                    entry = dir.GetNext();
                }
                dir.ListDirEnd();
            }
        }

        // 兜底补充已知核心音频，防止部分导出包目录枚举遗漏
        foreach (string known in KnownWavFiles)
            fileNames.Add(known);

        var variantSuffix = new Regex(@"_\d+$", RegexOptions.Compiled);
        foreach (string fileName in fileNames)
        {
            string resPath = $"{resDir.TrimEnd('/')}/{fileName}";
            var wav = LoadWavResourceOrBytes(resPath);
            if (wav == null) continue;

            string stem = fileName.Substring(0, fileName.Length - 4).ToLowerInvariant();
            string groupKey = variantSuffix.Replace(stem, "");

            if (!Pools.TryGetValue(groupKey, out var list))
            {
                list = new List<AudioStreamWav>();
                Pools[groupKey] = list;
            }
            list.Add(wav);
        }
    }

    private static AudioStreamWav LoadWavResourceOrBytes(string resPath)
    {
        if (ResourceLoader.Exists(resPath))
        {
            var loaded = ResourceLoader.Load<AudioStreamWav>(resPath);
            if (loaded != null) return loaded;
        }

        if (FileAccess.FileExists(resPath))
        {
            byte[] raw = FileAccess.GetFileAsBytes(resPath);
            return LoadPcmWavBytes(raw, resPath);
        }

        return null;
    }

    private static AudioStreamWav LoadPcmWavBytes(byte[] raw, string debugPath)
    {
        try
        {
            if (raw == null || raw.Length < 44) return null;
            if (Encoding.ASCII.GetString(raw, 0, 4) != "RIFF" || Encoding.ASCII.GetString(raw, 8, 4) != "WAVE")
                return null;

            int pos = 12;
            ushort audioFormat = 1;
            ushort channels = 1;
            int sampleRate = 44100;
            ushort bitsPerSample = 16;
            byte[] pcmData = null;

            while (pos + 8 <= raw.Length)
            {
                string chunkId = Encoding.ASCII.GetString(raw, pos, 4);
                int chunkSize = BitConverter.ToInt32(raw, pos + 4);
                int dataStart = pos + 8;
                if (chunkSize < 0 || dataStart + chunkSize > raw.Length)
                    break;

                if (chunkId == "fmt " && chunkSize >= 16)
                {
                    audioFormat = BitConverter.ToUInt16(raw, dataStart);
                    channels = BitConverter.ToUInt16(raw, dataStart + 2);
                    sampleRate = BitConverter.ToInt32(raw, dataStart + 4);
                    bitsPerSample = BitConverter.ToUInt16(raw, dataStart + 14);
                }
                else if (chunkId == "data")
                {
                    pcmData = new byte[chunkSize];
                    Buffer.BlockCopy(raw, dataStart, pcmData, 0, chunkSize);
                    break;
                }

                pos = dataStart + chunkSize + (chunkSize % 2);
            }

            if (pcmData == null || audioFormat != 1 || (bitsPerSample != 16 && bitsPerSample != 8))
                return null;

            return new AudioStreamWav
            {
                Data = pcmData,
                Format = bitsPerSample == 16 ? AudioStreamWav.FormatEnum.Format16Bits : AudioStreamWav.FormatEnum.Format8Bits,
                MixRate = sampleRate,
                Stereo = channels >= 2
            };
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[SfxFactory] Failed to load WAV {debugPath}: {ex.Message}");
            return null;
        }
    }

    private static AudioStreamWav GenerateFallback(string name)
    {
        return name switch
        {
            "pistol" => GenerateGunshot(0.11f, 240f, 55f, 0.72f),
            "m4a1" => GenerateGunshot(0.085f, 340f, 80f, 0.68f),
            "crit_headshot" => GenerateArpeggio(new[] { 1567.98f, 2093.0f }, 0.045f, 0.65f),
            "knife" => GenerateNoiseSweep(0.10f, 0.55f, true),
            "dodge_roll" => GenerateNoiseSweep(0.18f, 0.45f, false),
            "melee_hit" => GenerateGunshot(0.08f, 140f, 40f, 0.65f),
            "reload" or "reload_pistol" or "reload_m4a1" or "weapon_switch" => GenerateDoubleClick(),
            "empty" or "ui_hover" or "ui_click" => GenerateTone(0.045f, 650f, 500f, 0.35f, false),
            "hit" => GenerateGunshot(0.065f, 160f, 45f, 0.52f),
            "enemy_shoot" => GenerateNoiseSweep(0.08f, 0.35f, false),
            "player_hurt" => GenerateTone(0.18f, 190f, 75f, 0.65f, true),
            "enemy_die" => GenerateTone(0.20f, 260f, 48f, 0.62f, true),
            "coin" => GenerateArpeggio(new[] { 987.77f, 1318.51f }, 0.055f, 0.42f),
            "pickup" => GenerateArpeggio(new[] { 523.25f, 659.25f, 783.99f }, 0.055f, 0.45f),
            "stage_clear" => GenerateArpeggio(new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.09f, 0.50f),
            "buy" => GenerateArpeggio(new[] { 659.25f, 880f, 1174.66f }, 0.05f, 0.45f),
            _ => GenerateTone(0.06f, 440f, 440f, 0.3f, false)
        };
    }

    private static AudioStreamWav BuildWav(float[] samples)
    {
        byte[] bytes = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            short pcm = (short)(Math.Clamp(samples[i], -1f, 1f) * short.MaxValue);
            bytes[i * 2] = (byte)(pcm & 0xFF);
            bytes[i * 2 + 1] = (byte)((pcm >> 8) & 0xFF);
        }

        return new AudioStreamWav
        {
            Data = bytes,
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = SampleRate,
            Stereo = false
        };
    }

    private static AudioStreamWav GenerateGunshot(float duration, float startFreq, float endFreq, float volume)
    {
        int count = (int)(SampleRate * duration);
        float[] samples = new float[count];
        var rng = new Random(101);
        float phase = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)count;
            float env = MathF.Pow(1f - t, 2.2f);
            float freq = Mathf.Lerp(startFreq, endFreq, t);
            phase += freq / SampleRate;
            float tone = MathF.Sin(phase * MathF.Tau);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            samples[i] = (noise * 0.65f + tone * 0.45f) * env * volume;
        }
        return BuildWav(samples);
    }

    private static AudioStreamWav GenerateNoiseSweep(float duration, float volume, bool sharp)
    {
        int count = (int)(SampleRate * duration);
        float[] samples = new float[count];
        var rng = new Random(202);
        float prev = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)count;
            float env = MathF.Sin(t * MathF.PI) * (1f - t * 0.4f);
            float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
            float highPass = raw - prev * (sharp ? 0.8f : 0.4f);
            prev = raw;
            samples[i] = highPass * env * volume;
        }
        return BuildWav(samples);
    }

    private static AudioStreamWav GenerateTone(float duration, float startFreq, float endFreq, float volume, bool square)
    {
        int count = (int)(SampleRate * duration);
        float[] samples = new float[count];
        float phase = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)count;
            float env = 1f - t;
            float freq = Mathf.Lerp(startFreq, endFreq, t);
            phase += freq / SampleRate;
            float s = MathF.Sin(phase * MathF.Tau);
            if (square) s = s >= 0f ? 0.7f : -0.7f;
            samples[i] = s * env * volume;
        }
        return BuildWav(samples);
    }

    private static AudioStreamWav GenerateDoubleClick()
    {
        int count = (int)(SampleRate * 0.16f);
        float[] samples = new float[count];
        var rng = new Random(303);
        for (int i = 0; i < count; i++)
        {
            float sec = i / (float)SampleRate;
            float env = 0f;
            if (sec < 0.03f) env = 1f - sec / 0.03f;
            else if (sec > 0.09f && sec < 0.13f) env = 1f - (sec - 0.09f) / 0.04f;
            float n = (float)(rng.NextDouble() * 2.0 - 1.0);
            float tone = MathF.Sin(sec * 950f * MathF.Tau);
            samples[i] = (n * 0.4f + tone * 0.6f) * env * 0.4f;
        }
        return BuildWav(samples);
    }

    private static AudioStreamWav GenerateArpeggio(float[] freqs, float noteDuration, float volume)
    {
        int perNote = (int)(SampleRate * noteDuration);
        float[] samples = new float[perNote * freqs.Length];
        for (int n = 0; n < freqs.Length; n++)
        {
            float freq = freqs[n];
            for (int i = 0; i < perNote; i++)
            {
                float t = i / (float)perNote;
                float env = MathF.Pow(1f - t, 1.3f);
                float wave = MathF.Sin((i / (float)SampleRate) * freq * MathF.Tau) >= 0f ? 0.6f : -0.6f;
                samples[n * perNote + i] = wave * env * volume;
            }
        }
        return BuildWav(samples);
    }
}
