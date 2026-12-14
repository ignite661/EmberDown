using System.Collections.Generic;
using EmberDown.Utils;
using Godot;

namespace EmberDown.Autoloads;

public partial class AudioManager : Node
{
    public static AudioManager Instance { get; private set; }

    private readonly List<AudioStreamPlayer> _pool = new();
    private int _nextIndex;

    private AudioStreamPlayer _bgmPlayer;
    private string _currentBgmKey = "";
    private Tween _bgmTween;

    // 命运星图等分幕氛围循环声景层（独立淡入淡出，支持无隙循环）
    private AudioStreamPlayer _ambiencePlayer;
    private string _currentAmbienceKey = "";
    private Tween _ambienceTween;

    public float MasterVolume { get; private set; } = 0.85f;

    public override void _Ready()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
        SfxFactory.PrewarmAll();
        for (int i = 0; i < 20; i++)
        {
            var player = new AudioStreamPlayer { VolumeDb = -6f };
            AddChild(player);
            _pool.Add(player);
        }

        _bgmPlayer = new AudioStreamPlayer
        {
            Name = "BgmPlayer",
            VolumeDb = -8f,
            ProcessMode = ProcessModeEnum.Always
        };
        _bgmPlayer.Finished += () =>
        {
            if (!string.IsNullOrEmpty(_currentBgmKey) && _bgmPlayer.Stream != null)
                _bgmPlayer.Play();
        };
        AddChild(_bgmPlayer);

        _ambiencePlayer = new AudioStreamPlayer
        {
            Name = "AmbiencePlayer",
            VolumeDb = -40f,
            ProcessMode = ProcessModeEnum.Always
        };
        _ambiencePlayer.Finished += () =>
        {
            if (!string.IsNullOrEmpty(_currentAmbienceKey) && _ambiencePlayer.Stream != null)
                _ambiencePlayer.Play();
        };
        AddChild(_ambiencePlayer);

        float savedVol = GameManager.Instance?.Save?.SfxVolume ?? 0.85f;
        SetMasterVolume(savedVol, persist: false);
    }

    /// <summary>
    /// 自动从 res://Assets/Audio/Music/{trackName}.{ogg|wav|mp3} 加载并淡入循环播放 BGM。
    /// 放入 title_bgm.ogg/.wav/.mp3 并跑一次 --import 即可自动生效，无文件时静默跳过。
    /// </summary>
    public void PlayBgm(string trackName, float targetVolumeDb = -8f, float fadeSec = 0.8f)
    {
        if (string.IsNullOrEmpty(trackName))
            return;

        if (_currentBgmKey == trackName && _bgmPlayer != null && _bgmPlayer.Playing)
            return;

        AudioStream stream = null;
        foreach (string ext in new[] { "ogg", "wav", "mp3" })
        {
            string path = $"res://Assets/Audio/Music/{trackName}.{ext}";
            if (ResourceLoader.Exists(path))
            {
                stream = ResourceLoader.Load<AudioStream>(path);
                if (stream != null)
                    break;
            }
        }

        if (stream == null)
            return;

        _currentBgmKey = trackName;
        _bgmTween?.Kill();
        _bgmPlayer.Stream = stream;
        _bgmPlayer.VolumeDb = -40f;
        _bgmPlayer.Play();

        _bgmTween = CreateTween();
        _bgmTween.TweenProperty(_bgmPlayer, "volume_db", targetVolumeDb, fadeSec);
    }

    public void StopBgm(float fadeSec = 0.45f)
    {
        _currentBgmKey = "";
        if (_bgmPlayer == null || !_bgmPlayer.Playing)
            return;

        _bgmTween?.Kill();
        _bgmTween = CreateTween();
        _bgmTween.TweenProperty(_bgmPlayer, "volume_db", -45f, fadeSec);
        _bgmTween.TweenCallback(Callable.From(() =>
        {
            if (string.IsNullOrEmpty(_currentBgmKey))
                _bgmPlayer.Stop();
        }));
    }

    public void SetMasterVolume(float linear, bool persist = true)
    {
        MasterVolume = Mathf.Clamp(linear, 0f, 1f);
        int busIdx = AudioServer.GetBusIndex("Master");
        if (busIdx >= 0)
        {
            bool mute = MasterVolume <= 0.005f;
            AudioServer.SetBusMute(busIdx, mute);
            if (!mute)
                AudioServer.SetBusVolumeDb(busIdx, Mathf.LinearToDb(MasterVolume));
        }

        if (persist && GameManager.Instance != null)
        {
            GameManager.Instance.Save.SfxVolume = MasterVolume;
            GameManager.Instance.SaveGame();
        }
    }

    public void PlaySfx(string sfxName, float pitchJitter = 0.06f, float volumeDb = -6f)
    {
        if (_pool.Count == 0) return;

        var player = _pool[_nextIndex];
        _nextIndex = (_nextIndex + 1) % _pool.Count;

        player.Stream = SfxFactory.GetVariant(sfxName);
        player.VolumeDb = volumeDb;
        player.PitchScale = pitchJitter > 0f
            ? (float)GD.RandRange(1.0 - pitchJitter, 1.0 + pitchJitter)
            : 1.0f;
        player.Play();
    }

    /// <summary>
    /// 按精确音阶比例播放音效（供哥特命运星图随列数/章节奏出星辰小调音阶！）。
    /// </summary>
    public void PlaySfxPitched(string sfxName, float exactPitchScale, float volumeDb = -6f)
    {
        if (_pool.Count == 0) return;

        var player = _pool[_nextIndex];
        _nextIndex = (_nextIndex + 1) % _pool.Count;

        player.Stream = SfxFactory.GetVariant(sfxName);
        player.VolumeDb = volumeDb;
        player.PitchScale = Mathf.Clamp(exactPitchScale, 0.45f, 2.2f);
        player.Play();
    }

    /// <summary>
    /// 开启并淡入分幕底层氛围声景（如 Act I 万魔殿地底低风与幽远哀嚎泛音）。
    /// </summary>
    public void StartAmbientLoop(string sfxKey, float targetVolumeDb = -16f, float fadeSec = 0.65f)
    {
        if (string.IsNullOrEmpty(sfxKey) || _ambiencePlayer == null)
            return;

        if (_currentAmbienceKey == sfxKey && _ambiencePlayer.Playing)
        {
            _ambienceTween?.Kill();
            _ambienceTween = CreateTween();
            _ambienceTween.TweenProperty(_ambiencePlayer, "volume_db", targetVolumeDb, fadeSec * 0.5f);
            return;
        }

        var rawWav = SfxFactory.GetVariant(sfxKey);
        if (rawWav == null) return;

        var loopWav = rawWav.Duplicate() as AudioStreamWav ?? rawWav;
        int bytesPerSample = (loopWav.Format == AudioStreamWav.FormatEnum.Format16Bits ? 2 : 1) * (loopWav.Stereo ? 2 : 1);
        int sampleCount = bytesPerSample > 0 && loopWav.Data != null ? loopWav.Data.Length / bytesPerSample : 0;
        if (sampleCount > 0)
        {
            loopWav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            loopWav.LoopBegin = 0;
            loopWav.LoopEnd = sampleCount;
        }

        _currentAmbienceKey = sfxKey;
        _ambienceTween?.Kill();
        _ambiencePlayer.Stream = loopWav;
        _ambiencePlayer.VolumeDb = -42f;
        _ambiencePlayer.Play();

        _ambienceTween = CreateTween();
        _ambienceTween.TweenProperty(_ambiencePlayer, "volume_db", targetVolumeDb, fadeSec);
    }

    public void StopAmbientLoop(float fadeSec = 0.42f)
    {
        _currentAmbienceKey = "";
        if (_ambiencePlayer == null || !_ambiencePlayer.Playing)
            return;

        _ambienceTween?.Kill();
        _ambienceTween = CreateTween();
        _ambienceTween.TweenProperty(_ambiencePlayer, "volume_db", -46f, fadeSec);
        _ambienceTween.TweenCallback(Callable.From(() =>
        {
            if (string.IsNullOrEmpty(_currentAmbienceKey))
                _ambiencePlayer.Stop();
        }));
    }
}
