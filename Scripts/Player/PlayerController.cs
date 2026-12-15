using System;
using System.Collections.Generic;
using EmberDown.Autoloads;
using EmberDown.Combat;
using EmberDown.Components;
using EmberDown.Data;
using EmberDown.Enemy;
using EmberDown.UI;
using EmberDown.Utils;
using Godot;

namespace EmberDown.Player;

/// <summary>
/// 2.5D 伪横版主角控制器：
/// - 原点对齐脚底中心（Y-Sort）
/// - 双层挂点架构：1 套通用无手臂 32-bit 素体（6 帧待机 + 8 帧奔跑）+ 独立肩膀武器手臂槽（M9 / M4A1 / 3 帧快刀挥砍）
/// - 射击偏好 A：纯水平左右射击，按住射击时锁定朝向支持“边退边打”
/// - 弹药节奏：消音手枪无限备弹（需换弹）、M4A1 有限备弹（靠掉落补给）、战术快刀常驻零消耗高击退防贴脸
/// </summary>
public partial class PlayerController : CharacterBody2D
{
    [Signal] public delegate void WeaponStateChangedEventHandler(string gunName, int magAmmo, int maxMag, int reserveAmmo, bool isReloading, float reloadProgress);
    [Signal] public delegate void StatusHintEventHandler(string hint);
    [Signal] public delegate void PlayerDiedEventHandler();

    // 与 build_hero_v3.py 零误差同步的每帧肩膀挂点偏移与滞后微倾角（96x96 本地像素空间）
    private static readonly Vector2[] Idle8ArmOffsets =
    {
        new(-5.16f, -10.52f),
        new(-5.10f, -10.50f),
        new(-4.99f, -10.22f),
        new(-4.88f, -9.85f),
        new(-4.83f, -9.59f),
        new(-4.90f, -9.60f),
        new(-5.03f, -9.91f),
        new(-5.13f, -10.29f),
    };

    private static readonly float[] Idle8ArmRotsDeg = { 0.10f, 0.00f, 0.18f, 0.52f, 0.85f, 0.97f, 0.78f, 0.40f };

    private static readonly Vector2[] Run8AimArmOffsets =
    {
        new(+1.69f, -8.09f),
        new(+1.43f, -9.19f),
        new(+0.55f, -10.52f),
        new(+0.29f, -10.36f),
        new(+0.43f, -8.50f),
        new(+0.55f, -9.36f),
        new(+0.99f, -11.03f),
        new(+1.49f, -10.27f),
    };

    private static readonly float[] Run8AimArmRotsDeg = { -0.09f, 0.36f, 0.23f, 0.42f, 0.35f, -0.07f, -0.44f, -0.60f };

    // 士兵 76 式低姿抱枪冲刺：肩甲与大臂 100% 焊死在躯干肩窝零分离，仅保留 ±1.4° 极克制随步微韵！
    private static readonly Vector2[] Run8SprintArmOffsets =
    {
        new(+1.59f, -7.89f),
        new(+1.33f, -8.99f),
        new(+0.45f, -10.32f),
        new(+0.19f, -10.16f),
        new(+0.33f, -8.30f),
        new(+0.45f, -9.16f),
        new(+0.89f, -10.83f),
        new(+1.39f, -10.07f),
    };

    private static readonly float[] Run8SprintArmRotsDeg = { 0.00f, 1.40f, 0.00f, -1.40f, 0.00f, 1.40f, 0.00f, -1.40f };

    private static readonly Vector2[] RunStartArmOffsets =
    {
        new(-1.38f, -8.49f),
        new(+2.35f, -9.76f),
    };

    private static readonly float[] RunStartArmRotsDeg = { 0.00f, 3.40f };

    private static readonly Vector2[] RunStop5ArmOffsets =
    {
        new(-10.45f, -8.35f),
        new(-9.57f, -10.72f),
        new(-7.21f, -11.88f),
        new(-5.81f, -12.70f),
        new(-5.30f, -13.28f),
    };

    private static readonly float[] RunStop5ArmRotsDeg = { -3.99f, -3.36f, -1.05f, 0.50f, 1.18f };

    private static readonly Vector2[] HurtArmOffsets =
    {
        new(-15.01f, -10.29f),
        new(-10.35f, -11.26f),
    };

    private static readonly float[] HurtArmRotsDeg = { -12.75f, -5.25f };

    // 6 帧全身二段挥砍黄金配重：F0 蓄势(42ms) -> F1 巨幅 Smear 爆发(52ms) -> F2 斩透(52ms) -> F3~F5 独立可取消收刀(194ms)
    private const float SlashTotalDuration = 0.340f;
    private const float SlashActiveDuration = 0.146f;
    private static readonly float[] SlashFrameCutoffs = { 0.042f, 0.094f, 0.146f, 0.205f, 0.268f, 0.340f };

    private const float RunStartFrameDuration = 0.048f;
    // 5 帧丝滑急停刹车配重（总 340ms）：充分展示前靴刹地 + 红围巾翻越兜帽再优雅折返回落！随时可被打断！
    private static readonly float[] RunStopFrameCutoffs = { 0.085f, 0.163f, 0.228f, 0.286f, 0.340f };
    private const float HurtAnimDuration = 0.155f;
    private const float CombatAimHoldDuration = 0.38f;

    private enum DustBurstKind
    {
        RunStep,
        RunStart,
        RunSkid
    }

    private static ImageTexture _dustPuffTex;

    private enum LocomotionVisualState
    {
        Idle,
        RunStart,
        RunLoop,
        RunStop,
        Hurt
    }

    // 战术翻滚（灰烬专属）精准帧率、无敌帧与冷却平衡：
    // - 总时长 0.34s（6 帧非等距配重：起跳前扑 -> 团身高速滚过 -> 缓冲着地 -> 起身回位）
    // - 无敌帧 0.195s（仅覆盖前 ~57% 团身滚过核心瞬间；落地与起身阶段无无敌，不纵容乱滚！）
    // - 严格冷却 1.15s（含 0.81s 真实空窗期，彻底杜绝连续翻滚骗无敌帧）
    private const float DodgeDuration = 0.34f;
    private const float DodgeInvulnDuration = 0.195f;
    private const float DodgeCooldownDuration = 1.15f;
    private static readonly float[] RollFrameCutoffs = { 0.045f, 0.100f, 0.165f, 0.225f, 0.280f, 0.340f };

    public HealthComponent Health { get; private set; }
    public bool IsDead => Health.IsDead;
    public bool IsDodging => _dodgeTimer > 0f;
    public bool IsDodgeInvincible => _dodgeInvulnTimer > 0f;
    public bool CombatInputEnabled { get; private set; } = true;

    public float WalkSpeedX { get; set; } = 148f;
    public float WalkSpeedY { get; set; } = 108f;
    public float MinWalkX { get; set; } = 24f;
    public float MaxWalkX { get; set; } = 1500f;
    public float MinWalkY { get; set; } = 156f;
    public float MaxWalkY { get; set; } = 328f;

    public void SetWalkBounds(float minX, float maxX, float minY, float maxY)
    {
        MinWalkX = minX;
        MaxWalkX = maxX;
        MinWalkY = minY;
        MaxWalkY = maxY;
    }

    /// <summary>
    /// 已清房间探索移速加成（+35%），杜绝以撒式回溯跑图枯燥感！
    /// </summary>
    public void SetExplorationSpeedBoost(bool boosted)
    {
        WalkSpeedX = boosted ? 198f : 148f;
        WalkSpeedY = boosted ? 146f : 108f;
    }

    public Node2D CombatRoot { get; set; }
    public StageCamera Camera { get; set; }
    public RelicRuntime Relics { get; set; }

    private const float DecoupledRigScale = 0.62f;
    private const float DecoupledRigOffsetY = -26f;

    private Sprite2D _shadowSprite;
    private Node2D _visualRig;
    private Sprite2D _bodySprite;
    private Sprite2D _weaponArmSprite;
    private Sprite2D _muzzleFlash;
    private AnimatedSprite2D _slashVfx;
    private Sprite2D _fallbackSlashSprite;

    // 贴身沉浸式战斗信息：脚下子弹数/换弹细条/翻滚冷却微条 + 头顶切枪名浮标（挂在 PlayerController 下不随朝向镜像！）
    private Label _footAmmoLabel;
    private ColorRect _footReloadBg;
    private ColorRect _footReloadFill;
    private ColorRect _footDodgeBg;
    private ColorRect _footDodgeFill;
    private float _dodgeReadyFlashTimer;
    private Label _overheadWeaponLabel;
    private float _overheadWeaponTimer;
    private const float FootReloadBarWidth = 30f;
    private const float FootDodgeBarWidth = 24f;

    private Texture2D[] _bodyIdleFrames;
    private Texture2D[] _bodyRunFrames;
    private Texture2D[] _bodyRunStartFrames;
    private Texture2D[] _bodyRunStopFrames;
    private Texture2D[] _bodyHurtFrames;
    private Texture2D[] _bodyRollFrames;
    private Texture2D[] _slashCombo1Frames;
    private Texture2D[] _slashCombo2Frames;
    private Texture2D _armPistolTex;
    private Texture2D _armM4Tex;
    private Texture2D _armPistolSprintTex;
    private Texture2D _armM4SprintTex;
    private Texture2D[] _armKnifeFrames;
    private bool _useDecoupledRig;
    private bool _useFullBodySlash;
    private bool _wasMoving;
    private bool _isBackpedaling;
    private float _combatAimTimer;
    private LocomotionVisualState _locoState = LocomotionVisualState.Idle;
    private float _locoStateTimer;
    private float _continuousRunTime;
    private float _hurtAnimTimer;
    private int _slashComboStep;
    private float _slashComboWindowTimer;
    private bool _slashHitPendingFeedback;
    private bool _slashHitAny;

    // 战术翻滚运行时状态
    private float _dodgeTimer;
    private float _dodgeInvulnTimer;
    private float _dodgeCooldownTimer;
    private float _dodgeAfterimageTimer;
    private bool _dodgeLandDustSpawned;
    private Vector2 _dodgeDir = Vector2.Right;

    private readonly List<GunData> _unlockedGuns = new();
    private readonly Dictionary<string, int> _magAmmo = new();
    private readonly Dictionary<string, int> _reserveAmmo = new();

    private int _currentGunIndex;
    private int _facing = 1; // 1 = 右, -1 = 左
    private int _prevFacing = 1;
    private Vector2 _kineticScale = Vector2.One;
    private float _kineticRotDeg;
    private float _fireCooldown;
    private float _meleeCooldown;
    private bool _isReloading;
    private float _reloadTimer;
    private float _reloadTotal;
    private float _gunRecoilX;
    private float _gunRecoilRotDeg;
    private float _muzzleTimer;
    private float _knifeAnimTimer;
    private bool _knifeVfxTriggered;
    private bool _knifeHadCrit;
    private float _fallbackSlashTimer;
    private float _animTimer;
    private int _animFrame;
    private float _hurtFlashTimer;
    private float _shieldGraceTimer;
    private bool _doubleTapPending;
    private float _doubleTapTimer;
    // 120ms 动作输入缓冲（翻滚 / 快刀 / 半自动点射），彻底根治冷却尾帧“吃键”手感！
    private float _dodgeBufferTimer;
    private float _meleeBufferTimer;
    private float _shootBufferTimer;
    private Vector2 _moveVel;
    private Vector2 _knockbackVel;

    /// <summary>
    /// 肉鸽地牢局内独立成长模式：开局锁定角色原生基础血量与全武器 Lv.1，
    /// 彻底隔绝旧存档局外高强化数值污染，所有强化通过局内篝火与遗物滚雪球获得。
    /// </summary>
    public bool UseRunLocalProgression { get; set; }
    private readonly Dictionary<string, int> _runGunLevels = new();
    private int _runMeleeLevel = 1;

    public GunData CurrentGun => _unlockedGuns[_currentGunIndex];

    public int GetEffectiveGunLevel(string gunId)
    {
        if (UseRunLocalProgression)
            return _runGunLevels.TryGetValue(gunId, out int lv) ? lv : 1;
        return GameManager.Instance.GetGunLevel(gunId);
    }

    public int GetEffectiveMeleeLevel() =>
        UseRunLocalProgression ? _runMeleeLevel : GameManager.Instance.Save.MeleeLevel;

    public int UpgradeGunInRun(string gunId, int delta = 1)
    {
        int next = Math.Max(1, GetEffectiveGunLevel(gunId) + delta);
        _runGunLevels[gunId] = next;
        if (GameCatalog.GunMap.TryGetValue(gunId, out var g))
        {
            int maxRes = g.GetMaxReserve(next);
            if (maxRes > 0 && _reserveAmmo.TryGetValue(gunId, out int cur))
                _reserveAmmo[gunId] = Math.Min(maxRes, cur + g.ReservePerLevel * Math.Max(1, delta));
        }
        EmitWeaponHud();
        return next;
    }

    public int UpgradeMeleeInRun(int delta = 1)
    {
        _runMeleeLevel = Math.Max(1, _runMeleeLevel + delta);
        return _runMeleeLevel;
    }

    public void RefillCurrentMagazineInstant()
    {
        if (_unlockedGuns.Count == 0) return;
        var gun = CurrentGun;
        _magAmmo[gun.Id] = gun.MagazineSize;
        _isReloading = false;
        _reloadTimer = 0f;
        EmitWeaponHud();
    }

    public void ReduceDodgeCooldown(float seconds)
    {
        if (seconds <= 0f) return;
        _dodgeCooldownTimer = MathF.Max(0f, _dodgeCooldownTimer - seconds);
        if (_dodgeCooldownTimer <= 0f)
            _dodgeReadyFlashTimer = 0.16f;
        UpdateFootDodgeBar();
    }

    public override void _Ready()
    {
        AddToGroup("player");
        CollisionLayer = 2; // PlayerBody
        CollisionMask = 0;  // 走廊与锁屏边界由精确坐标钳制，保证丝滑不卡墙

        int initMaxHp = UseRunLocalProgression
            ? Math.Max(1, GameManager.Instance.SelectedCharacter?.BaseMaxHp ?? 6)
            : GameManager.Instance.GetPlayerMaxHp();

        Health = new HealthComponent();
        AddChild(Health);
        Health.Initialize(initMaxHp, 0.65f);
        Health.Damaged += OnDamaged;
        Health.Died += OnDied;

        BuildVisuals();
        LoadUnlockedWeapons();
        EmitWeaponHud();
    }

    public void SetCombatInputEnabled(bool enabled)
    {
        CombatInputEnabled = enabled;
        if (!enabled)
        {
            _isReloading = false;
            _reloadTimer = 0f;
            _dodgeBufferTimer = 0f;
            _meleeBufferTimer = 0f;
            _shootBufferTimer = 0f;
            _moveVel = Vector2.Zero;
            if (IsDodging) FinishDodge();
            if (_knifeAnimTimer > 0f) EndSlashVisual(restoreGunSprite: true);
            _hurtAnimTimer = 0f;
            _continuousRunTime = 0f;
            _wasMoving = false;
            _locoState = LocomotionVisualState.Idle;
            _locoStateTimer = 0f;
            _animFrame = 0;
            if (_useDecoupledRig && _bodyIdleFrames != null && _bodyIdleFrames.Length > 0)
                _bodySprite.Texture = _bodyIdleFrames[0];
        }
    }

    private void BuildVisuals()
    {
        _bodyIdleFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Player/Rig/hero_body_idle8.png", 8)
            ?? PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Player/Rig/hero_body_idle6.png", 6);
        _bodyRunFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Player/Rig/hero_body_run8.png", 8);
        _bodyRunStartFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Player/Rig/hero_body_run_start2.png", 2);
        _bodyRunStopFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Player/Rig/hero_body_run_stop5.png", 5)
            ?? PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Player/Rig/hero_body_run_stop3.png", 3);
        _bodyHurtFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Player/Rig/hero_body_hurt2.png", 2);
        _bodyRollFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Player/Rig/hero_body_roll6.png", 6);
        _slashCombo1Frames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Player/Rig/hero_slash_combo1_6f.png", 6);
        _slashCombo2Frames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Player/Rig/hero_slash_combo2_6f.png", 6);
        _armPistolTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Player/Rig/arm_pistol.png");
        _armM4Tex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Player/Rig/arm_m4a1.png");
        _armPistolSprintTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Player/Rig/arm_pistol_sprint.png") ?? _armPistolTex;
        _armM4SprintTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Player/Rig/arm_m4a1_sprint.png") ?? _armM4Tex;
        _armKnifeFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Player/Rig/arm_knife_slash_3f.png", 3);

        _useFullBodySlash =
            _slashCombo1Frames != null && _slashCombo1Frames.Length == 6 &&
            _slashCombo2Frames != null && _slashCombo2Frames.Length == 6;

        _useDecoupledRig =
            _bodyIdleFrames != null && _bodyIdleFrames.Length >= 6 &&
            _bodyRunFrames != null && _bodyRunFrames.Length == 8 &&
            _armPistolTex != null && _armM4Tex != null &&
            (_useFullBodySlash || (_armKnifeFrames != null && _armKnifeFrames.Length == 3));

        _shadowSprite = new Sprite2D
        {
            Texture = PixelArtFactory.GetShadowTexture(22, 7),
            Position = new Vector2(0, 1),
            Scale = _useDecoupledRig ? new Vector2(1.28f, 1.12f) : new Vector2(1.4f, 1.4f)
        };
        AddChild(_shadowSprite);

        _visualRig = new Node2D
        {
            Position = _useDecoupledRig ? new Vector2(0, DecoupledRigOffsetY) : new Vector2(0, -14),
            Scale = _useDecoupledRig ? new Vector2(DecoupledRigScale, DecoupledRigScale) : new Vector2(1.65f, 1.65f)
        };
        AddChild(_visualRig);

        _bodySprite = new Sprite2D
        {
            Texture = _useDecoupledRig ? _bodyIdleFrames[0] : PixelArtFactory.GetPlayerFrame(0),
            Position = Vector2.Zero,
            TextureFilter = TextureFilterEnum.Nearest
        };
        _visualRig.AddChild(_bodySprite);

        _weaponArmSprite = new Sprite2D
        {
            Texture = _useDecoupledRig ? _armPistolTex : PixelArtFactory.GetGunTexture("pistol"),
            Position = _useDecoupledRig ? Idle8ArmOffsets[0] : new Vector2(7, 1),
            TextureFilter = TextureFilterEnum.Nearest,
            ZIndex = 2
        };
        _visualRig.AddChild(_weaponArmSprite);

        _muzzleFlash = new Sprite2D
        {
            Texture = PixelArtFactory.GetBulletTexture(true, true),
            Position = new Vector2(40, -5),
            Scale = new Vector2(2.0f, 2.8f),
            Visible = false,
            Modulate = new Color("#fff7b2"),
            ZIndex = 3
        };
        _weaponArmSprite.AddChild(_muzzleFlash);

        // 优先加载离线烘焙的高燃 pixelfx 余烬月牙刀光（零启动卡顿，导出自包含）
        if (ResourceLoader.Exists("res://Assets/Sprites/VFX/knife_slash_fx.res"))
        {
            var slashFrames = ResourceLoader.Load<SpriteFrames>("res://Assets/Sprites/VFX/knife_slash_fx.res");
            if (slashFrames != null)
            {
                _slashVfx = new AnimatedSprite2D
                {
                    SpriteFrames = slashFrames,
                    Offset = new Vector2(20f, -33f), // 对齐 origin=(44,92) 到脚底原点（匹配 0.62 缩放）
                    Scale = new Vector2(0.70f, 0.70f),
                    SpeedScale = 2.4f,
                    Visible = false,
                    TextureFilter = TextureFilterEnum.Nearest,
                    ZIndex = 12
                };
                _slashVfx.AnimationFinished += () => _slashVfx.Visible = false;
                AddChild(_slashVfx);
            }
        }

        _fallbackSlashSprite = new Sprite2D
        {
            Texture = PixelArtFactory.GetKnifeSlashTexture(),
            Position = new Vector2(25, -25),
            Scale = new Vector2(2.3f, 2.3f),
            Visible = false,
            ZIndex = 10
        };
        AddChild(_fallbackSlashSprite);

        BuildDiegeticHud();
    }

    private void BuildDiegeticHud()
    {
        // 角色脚下：极简子弹数目（居中贴近地面阴影下方）
        _footAmmoLabel = new Label
        {
            Text = "",
            Position = new Vector2(-36f, 5f),
            Size = new Vector2(72f, 13f),
            HorizontalAlignment = HorizontalAlignment.Center,
            ZIndex = 25,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleLabel(_footAmmoLabel, 9, GothicUiTheme.TextPrimary, 2);
        AddChild(_footAmmoLabel);

        // 换弹时在脚下显示精致细条（替代子弹数字，视线不离角色！）
        _footReloadBg = new ColorRect
        {
            Position = new Vector2(-FootReloadBarWidth * 0.5f - 1f, 8f),
            Size = new Vector2(FootReloadBarWidth + 2f, 5f),
            Color = new Color("#120d1a", 0.90f),
            Visible = false,
            ZIndex = 25,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        AddChild(_footReloadBg);

        _footReloadFill = new ColorRect
        {
            Position = new Vector2(1f, 1f),
            Size = new Vector2(0f, 3f),
            Color = GothicUiTheme.TextGold,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _footReloadBg.AddChild(_footReloadFill);

        // 角色脚下极细翻滚冷却微条（仅冷却中显示，就绪时闪一下即自动隐藏，0 视觉噪音！）
        _footDodgeBg = new ColorRect
        {
            Position = new Vector2(-FootDodgeBarWidth * 0.5f - 1f, 18f),
            Size = new Vector2(FootDodgeBarWidth + 2f, 4f),
            Color = new Color("#100c18", 0.82f),
            Visible = false,
            ZIndex = 25,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        AddChild(_footDodgeBg);

        _footDodgeFill = new ColorRect
        {
            Position = new Vector2(1f, 1f),
            Size = new Vector2(0f, 2f),
            Color = new Color("#7ee7ff"),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _footDodgeBg.AddChild(_footDodgeFill);

        // 角色头顶：切枪瞬间浮现当前枪械名称，优雅上浮淡出！
        _overheadWeaponLabel = new Label
        {
            Text = "",
            Position = new Vector2(-56f, -54f),
            Size = new Vector2(112f, 14f),
            HorizontalAlignment = HorizontalAlignment.Center,
            Visible = false,
            ZIndex = 30,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleLabel(_overheadWeaponLabel, 10, GothicUiTheme.TextGold, 2);
        AddChild(_overheadWeaponLabel);
    }

    private void ShowOverheadWeaponName(string gunName)
    {
        if (_overheadWeaponLabel == null) return;
        _overheadWeaponLabel.Text = gunName;
        _overheadWeaponLabel.Visible = true;
        _overheadWeaponLabel.Modulate = Colors.White;
        _overheadWeaponLabel.Position = new Vector2(-56f, -50f);
        _overheadWeaponTimer = 1.05f;
    }

    private void UpdateDiegeticHud(GunData gun, int mag, int reserve, bool isReloading, float reloadProg)
    {
        if (_footAmmoLabel == null) return;

        if (isReloading)
        {
            _footAmmoLabel.Visible = false;
            _footReloadBg.Visible = true;
            _footReloadFill.Size = new Vector2(FootReloadBarWidth * Mathf.Clamp(reloadProg, 0f, 1f), 3f);
            return;
        }

        _footReloadBg.Visible = false;
        _footAmmoLabel.Visible = true;
        string resStr = reserve < 0 ? "∞" : reserve.ToString();
        _footAmmoLabel.Text = $"{mag}/{resStr}";

        Color col = (mag == 0 && reserve == 0)
            ? GothicUiTheme.TextCrimson
            : (mag <= Math.Max(2, gun.MagazineSize / 4) ? GothicUiTheme.TextEmber : new Color("#efe6d8", 0.92f));
        _footAmmoLabel.AddThemeColorOverride("font_color", col);
    }

    private void LoadUnlockedWeapons()
    {
        _unlockedGuns.Clear();
        _unlockedGuns.AddRange(GameManager.Instance.GetUnlockedGuns());

        string equipped = GameManager.Instance.Save.EquippedGunId;
        _currentGunIndex = 0;

        for (int i = 0; i < _unlockedGuns.Count; i++)
        {
            var g = _unlockedGuns[i];
            if (UseRunLocalProgression && !_runGunLevels.ContainsKey(g.Id))
                _runGunLevels[g.Id] = 1;
            int lv = GetEffectiveGunLevel(g.Id);
            _magAmmo[g.Id] = g.MagazineSize;
            _reserveAmmo[g.Id] = g.GetMaxReserve(lv);
            if (g.Id == equipped)
                _currentGunIndex = i;
        }

        RefreshGunSprite();
    }

    public void SetArenaBounds(float minX, float maxX)
    {
        MinWalkX = minX;
        MaxWalkX = maxX;
    }

    public int RefillAmmo(int m4Amount)
    {
        int gainedTotal = 0;
        foreach (var g in _unlockedGuns)
        {
            int maxRes = g.GetMaxReserve(GetEffectiveGunLevel(g.Id));
            if (maxRes < 0) continue;

            int cur = _reserveAmmo[g.Id];
            int next = Math.Min(maxRes, cur + m4Amount);
            gainedTotal += next - cur;
            _reserveAmmo[g.Id] = next;
        }

        if (gainedTotal > 0)
            EmitWeaponHud();
        return gainedTotal;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsDead) return;

        float dt = (float)delta;
        UpdateTimers(dt);

        if (CombatInputEnabled)
        {
            // 每帧先采集动作输入缓冲（即便处于翻滚末帧或冷却尾帧也不丢键！）
            if (Input.IsActionJustPressed("dodge")) _dodgeBufferTimer = 0.12f;
            if (Input.IsActionJustPressed("melee")) _meleeBufferTimer = 0.12f;
            if (Input.IsActionJustPressed("shoot")) _shootBufferTimer = 0.10f;

            if (IsDodging)
            {
                UpdateDodgeMovement(dt);
            }
            else
            {
                HandleWeaponSwitchInput();
                if (!TryHandleDodgeInput())
                {
                    HandleMovement(dt);
                    HandleCombatInput();
                }
            }
        }
        else
        {
            UpdateIdleOnly(dt);
        }

        if (Camera != null)
            Camera.LookAheadDir = _facing;

        UpdateVisualTransforms(dt);
    }

    private void UpdateIdleOnly(float dt)
    {
        if (!_useDecoupledRig) return;
        _locoState = LocomotionVisualState.Idle;
        _animTimer += dt;
        if (_animTimer >= 0.115f)
        {
            _animTimer = 0f;
            _animFrame = (_animFrame + 1) % _bodyIdleFrames.Length;
            _bodySprite.Texture = _bodyIdleFrames[_animFrame];
        }
    }

    private bool IsFullBodySlashing => _useFullBodySlash && _knifeAnimTimer > 0f;

    private float SlashElapsed => SlashTotalDuration - MathF.Max(0f, _knifeAnimTimer);

    private void EndSlashVisual(bool restoreGunSprite = true)
    {
        _knifeAnimTimer = 0f;
        _slashHitPendingFeedback = false;
        _slashHitAny = false;
        if (!IsDead && !IsDodging)
        {
            _weaponArmSprite.Visible = true;
            if (restoreGunSprite)
                RefreshGunSprite();
            SyncBodyTextureToLocomotion();
        }
    }

    private void SyncBodyTextureToLocomotion()
    {
        if (!_useDecoupledRig || IsDodging || IsFullBodySlashing) return;
        switch (_locoState)
        {
            case LocomotionVisualState.RunStart:
                if (_bodyRunStartFrames != null && _bodyRunStartFrames.Length > 0)
                    _bodySprite.Texture = _bodyRunStartFrames[Math.Clamp(_animFrame, 0, _bodyRunStartFrames.Length - 1)];
                break;
            case LocomotionVisualState.RunLoop:
                _bodySprite.Texture = _bodyRunFrames[Math.Clamp(_animFrame, 0, _bodyRunFrames.Length - 1)];
                break;
            case LocomotionVisualState.RunStop:
                if (_bodyRunStopFrames != null && _bodyRunStopFrames.Length > 0)
                    _bodySprite.Texture = _bodyRunStopFrames[Math.Clamp(_animFrame, 0, _bodyRunStopFrames.Length - 1)];
                break;
            case LocomotionVisualState.Hurt:
                if (_bodyHurtFrames != null && _bodyHurtFrames.Length > 0)
                    _bodySprite.Texture = _bodyHurtFrames[Math.Clamp(_animFrame, 0, _bodyHurtFrames.Length - 1)];
                break;
            default:
                _bodySprite.Texture = _bodyIdleFrames[Math.Clamp(_animFrame, 0, _bodyIdleFrames.Length - 1)];
                break;
        }
    }

    private void UpdateTimers(float dt)
    {
        Relics?.Update(dt);
        if (_shieldGraceTimer > 0f) _shieldGraceTimer = MathF.Max(0f, _shieldGraceTimer - dt);
        if (_dodgeBufferTimer > 0f) _dodgeBufferTimer = MathF.Max(0f, _dodgeBufferTimer - dt);
        if (_meleeBufferTimer > 0f) _meleeBufferTimer = MathF.Max(0f, _meleeBufferTimer - dt);
        if (_shootBufferTimer > 0f) _shootBufferTimer = MathF.Max(0f, _shootBufferTimer - dt);
        if (_fireCooldown > 0f) _fireCooldown = MathF.Max(0f, _fireCooldown - dt);
        if (_meleeCooldown > 0f) _meleeCooldown = MathF.Max(0f, _meleeCooldown - dt);
        if (_slashComboWindowTimer > 0f) _slashComboWindowTimer = MathF.Max(0f, _slashComboWindowTimer - dt);
        if (_hurtAnimTimer > 0f) _hurtAnimTimer = MathF.Max(0f, _hurtAnimTimer - dt);
        if (_combatAimTimer > 0f) _combatAimTimer = MathF.Max(0f, _combatAimTimer - dt);

        if (_doubleTapPending)
        {
            _doubleTapTimer -= dt;
            if (_doubleTapTimer <= 0f)
            {
                _doubleTapPending = false;
                if (CombatInputEnabled && !IsDead && !IsDodging && CurrentGun.Id == "pistol")
                    FireSingleBullet(CurrentGun, isPrimaryTrigger: false);
            }
        }

        if (_dodgeCooldownTimer > 0f)
        {
            _dodgeCooldownTimer = MathF.Max(0f, _dodgeCooldownTimer - dt);
            if (_dodgeCooldownTimer <= 0f)
                _dodgeReadyFlashTimer = 0.16f;
        }
        if (_dodgeReadyFlashTimer > 0f)
            _dodgeReadyFlashTimer = MathF.Max(0f, _dodgeReadyFlashTimer - dt);

        UpdateFootDodgeBar();

        if (_dodgeInvulnTimer > 0f)
        {
            _dodgeInvulnTimer = MathF.Max(0f, _dodgeInvulnTimer - dt);
            if (_dodgeInvulnTimer <= 0f && _hurtFlashTimer <= 0f)
                _bodySprite.Modulate = Colors.White;
        }

        if (_muzzleTimer > 0f)
        {
            _muzzleTimer -= dt;
            if (_muzzleTimer <= 0f) _muzzleFlash.Visible = false;
        }

        if (_knifeAnimTimer > 0f)
        {
            _knifeAnimTimer -= dt;
            float elapsed = SlashElapsed;
            if (_useFullBodySlash)
            {
                int sf = 5;
                for (int i = 0; i < SlashFrameCutoffs.Length; i++)
                {
                    if (elapsed < SlashFrameCutoffs[i])
                    {
                        sf = i;
                        break;
                    }
                }
                var frames = _slashComboStep == 0 ? _slashCombo1Frames : _slashCombo2Frames;
                _bodySprite.Texture = frames[sf];
                _weaponArmSprite.Visible = false;

                // 精准对齐 F1 巨幅 Smear 爆发帧触发卡肉顿帧与暴击大刀光，定格最帅瞬间！
                if (_slashHitPendingFeedback && sf >= 1)
                {
                    _slashHitPendingFeedback = false;
                    if (_knifeHadCrit)
                    {
                        _knifeVfxTriggered = true;
                        TriggerSlashVfx();
                        Camera?.TriggerHitstop(0.050f);
                        Camera?.AddDirectionalKick(new Vector2(_facing, 0f), 5.2f);
                    }
                    else if (_slashHitAny)
                    {
                        Camera?.TriggerHitstop(0.022f);
                        Camera?.AddDirectionalKick(new Vector2(_facing, 0f), 2.8f);
                    }
                }
            }
            else if (_useDecoupledRig && _armKnifeFrames != null && _armKnifeFrames.Length >= 3)
            {
                int kf = elapsed < 0.045f ? 0 : (elapsed < 0.130f ? 1 : 2);
                _weaponArmSprite.Texture = _armKnifeFrames[kf];
                if (!_knifeVfxTriggered && elapsed >= 0.032f)
                {
                    _knifeVfxTriggered = true;
                    TriggerSlashVfx();
                }
            }

            if (_knifeAnimTimer <= 0f)
                EndSlashVisual(restoreGunSprite: true);
        }

        if (_fallbackSlashTimer > 0f)
        {
            _fallbackSlashTimer -= dt;
            _fallbackSlashSprite.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(_fallbackSlashTimer / 0.13f, 0f, 1f));
            if (_fallbackSlashTimer <= 0f) _fallbackSlashSprite.Visible = false;
        }

        if (_hurtFlashTimer > 0f)
        {
            _hurtFlashTimer -= dt;
            Color tint = _hurtFlashTimer > 0f
                ? ((int)(_hurtFlashTimer * 24f) % 2 == 0 ? new Color(1f, 0.35f, 0.35f) : Colors.White)
                : Colors.White;
            _bodySprite.Modulate = tint;
            _weaponArmSprite.Modulate = tint;
        }

        if (_isReloading)
        {
            _reloadTimer -= dt;
            if (_reloadTimer <= 0f)
                FinishReload();
            else
                EmitWeaponHud();
        }

        if (_overheadWeaponTimer > 0f && _overheadWeaponLabel != null)
        {
            _overheadWeaponTimer -= dt;
            // 前 0.15s 轻微上浮弹出，末尾 0.30s 平滑淡出
            float elapsed = 1.05f - MathF.Max(0f, _overheadWeaponTimer);
            float lift = MathF.Min(1f, elapsed / 0.16f) * 6f;
            _overheadWeaponLabel.Position = new Vector2(-56f, -50f - lift);
            if (_overheadWeaponTimer < 0.30f)
                _overheadWeaponLabel.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(_overheadWeaponTimer / 0.30f, 0f, 1f));
            if (_overheadWeaponTimer <= 0f)
                _overheadWeaponLabel.Visible = false;
        }
    }

    private void TriggerSlashVfx()
    {
        if (_slashVfx != null)
        {
            float scaleMult = _knifeHadCrit ? 0.95f : 0.70f;
            _slashVfx.Position = new Vector2(_facing * (_knifeHadCrit ? 8f : 5f), 2f);
            _slashVfx.Scale = new Vector2(_facing * scaleMult, scaleMult);
            _slashVfx.Modulate = _knifeHadCrit ? new Color(1.65f, 1.48f, 1.30f, 1f) : Colors.White;
            _slashVfx.Visible = true;
            _slashVfx.Frame = 0;
            _slashVfx.Play("default");
        }
        else
        {
            _fallbackSlashTimer = 0.13f;
            _fallbackSlashSprite.Visible = true;
            _fallbackSlashSprite.FlipH = _facing < 0;
            _fallbackSlashSprite.Position = new Vector2(_facing * 25f, -24f);
            _fallbackSlashSprite.Modulate = Colors.White;
        }
    }

    private bool TryHandleDodgeInput()
    {
        if (_dodgeBufferTimer <= 0f)
            return false;
        if (IsDodging || _dodgeCooldownTimer > 0f)
            return false;
        _dodgeBufferTimer = 0f;

        Vector2 input = new(
            Input.GetActionStrength("move_right") - Input.GetActionStrength("move_left"),
            Input.GetActionStrength("move_down") - Input.GetActionStrength("move_up")
        );

        _dodgeDir = input.LengthSquared() > 0.04f
            ? input.Normalized()
            : new Vector2(_facing, 0f);

        if (MathF.Abs(_dodgeDir.X) > 0.1f)
            _facing = _dodgeDir.X > 0f ? 1 : -1;

        _dodgeTimer = DodgeDuration;
        _dodgeInvulnTimer = DodgeInvulnDuration;
        _dodgeCooldownTimer = DodgeCooldownDuration;
        _dodgeAfterimageTimer = 0f;
        _dodgeLandDustSpawned = false;

        // 紧急翻滚立刻打断换弹、受击硬直与挥刀，收起持枪外挂手臂
        _isReloading = false;
        _reloadTimer = 0f;
        _knifeAnimTimer = 0f;
        _slashHitPendingFeedback = false;
        _hurtAnimTimer = 0f;
        _continuousRunTime = 0f;
        _muzzleFlash.Visible = false;
        _weaponArmSprite.Visible = false;

        if (_bodyRollFrames != null && _bodyRollFrames.Length > 0)
            _bodySprite.Texture = _bodyRollFrames[0];

        if (_hurtFlashTimer <= 0f)
            _bodySprite.Modulate = new Color(1.16f, 1.24f, 1.38f, 0.86f);

        SpawnRollDust(isLanding: false);
        Relics?.OnDodgeStart(this, GlobalPosition);
        AudioManager.Instance?.PlaySfx("dodge_roll", 0.05f, -4.5f);
        EmitWeaponHud();
        return true;
    }

    private void UpdateDodgeMovement(float dt)
    {
        _dodgeTimer = MathF.Max(0f, _dodgeTimer - dt);
        float elapsed = DodgeDuration - _dodgeTimer;
        float progress = Mathf.Clamp(elapsed / DodgeDuration, 0f, 1f);

        // 非匀速动作曲线：前段爆发加速 -> 中段高速滚过 -> 末尾 28% 落地急停缓冲
        float speedFactor = progress < 0.15f
            ? 1.12f
            : (progress < 0.72f ? 1.02f : Mathf.Lerp(1.0f, 0.26f, (progress - 0.72f) / 0.28f));

        Vector2 rollVel = new(_dodgeDir.X * 355f * speedFactor, _dodgeDir.Y * 245f * speedFactor);
        GlobalPosition += rollVel * dt;
        GlobalPosition = new Vector2(
            Mathf.Clamp(GlobalPosition.X, MinWalkX, MaxWalkX),
            Mathf.Clamp(GlobalPosition.Y, MinWalkY, MaxWalkY)
        );

        // 精确非等距 6 帧匹配
        if (_bodyRollFrames != null && _bodyRollFrames.Length >= 6)
        {
            int rf = 5;
            for (int i = 0; i < RollFrameCutoffs.Length; i++)
            {
                if (elapsed < RollFrameCutoffs[i])
                {
                    rf = i;
                    break;
                }
            }
            _bodySprite.Texture = _bodyRollFrames[rf];

            // 进入 F4 单膝着地缓冲帧时扬起落地尘烟！
            if (!_dodgeLandDustSpawned && rf >= 4)
            {
                _dodgeLandDustSpawned = true;
                SpawnRollDust(isLanding: true);
            }
        }

        // 仅在无敌帧窗口内留出清晰的残影拖尾，让玩家直观感知无敌何时结束！
        if (_dodgeInvulnTimer > 0f)
        {
            _dodgeAfterimageTimer -= dt;
            if (_dodgeAfterimageTimer <= 0f)
            {
                _dodgeAfterimageTimer = 0.052f;
                SpawnDodgeAfterimage();
            }
        }

        if (_dodgeTimer <= 0f)
            FinishDodge();
    }

    private void FinishDodge()
    {
        _dodgeTimer = 0f;
        _dodgeInvulnTimer = 0f;
        _weaponArmSprite.Visible = true;
        RefreshGunSprite();

        if (_hurtFlashTimer <= 0f)
            _bodySprite.Modulate = Colors.White;

        _wasMoving = false;
        _locoState = LocomotionVisualState.Idle;
        _locoStateTimer = 0f;
        _continuousRunTime = 0f;
        _animTimer = 0f;
        _animFrame = 0;
        _kineticScale = new Vector2(1.14f, 0.87f); // 翻滚着地弹性缓冲！
        _kineticRotDeg = _facing * 3.5f;
        if (_useDecoupledRig && _bodyIdleFrames != null && _bodyIdleFrames.Length > 0)
            _bodySprite.Texture = _bodyIdleFrames[0];
    }

    private void SpawnDodgeAfterimage()
    {
        if (CombatRoot == null || _bodySprite?.Texture == null) return;
        var ghost = new Sprite2D
        {
            Texture = _bodySprite.Texture,
            GlobalPosition = GlobalPosition + _visualRig.Position,
            Scale = _visualRig.Scale,
            TextureFilter = TextureFilterEnum.Nearest,
            Modulate = new Color(0.55f, 0.72f, 0.96f, 0.42f),
            ZIndex = -1
        };
        CombatRoot.AddChild(ghost);
        var tw = ghost.CreateTween();
        tw.TweenProperty(ghost, "modulate:a", 0f, 0.17f);
        tw.TweenCallback(Callable.From(() => ghost.QueueFree()));
    }

    private void SpawnRollDust(bool isLanding)
    {
        if (CombatRoot == null) return;
        int count = isLanding ? 4 : 3;
        float backX = -_facing;
        for (int i = 0; i < count; i++)
        {
            var puff = new ColorRect
            {
                Size = new Vector2(isLanding ? 4 : 3, isLanding ? 3 : 2),
                Position = GlobalPosition + new Vector2(backX * (4f + i * 4f) + (isLanding ? _facing * 6f : 0f), -3f),
                Color = new Color("#c8c2d6", 0.68f),
                ZIndex = 2
            };
            CombatRoot.AddChild(puff);
            var tw = puff.CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(puff, "position", puff.Position + new Vector2(backX * (10f + i * 3f), -6f - i * 1.5f), 0.22f);
            tw.TweenProperty(puff, "modulate:a", 0f, 0.22f);
            tw.Chain().TweenCallback(Callable.From(() => puff.QueueFree()));
        }
    }

    private void UpdateFootDodgeBar()
    {
        if (_footDodgeBg == null) return;

        if (_dodgeCooldownTimer > 0f)
        {
            _footDodgeBg.Visible = true;
            _footDodgeBg.Modulate = Colors.White;
            float prog = 1f - Mathf.Clamp(_dodgeCooldownTimer / DodgeCooldownDuration, 0f, 1f);
            _footDodgeFill.Size = new Vector2(FootDodgeBarWidth * prog, 2f);
            _footDodgeFill.Color = new Color("#6bc5e8", 0.90f);
        }
        else if (_dodgeReadyFlashTimer > 0f)
        {
            _footDodgeBg.Visible = true;
            _footDodgeFill.Size = new Vector2(FootDodgeBarWidth, 2f);
            _footDodgeFill.Color = GothicUiTheme.TextGold;
            _footDodgeBg.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(_dodgeReadyFlashTimer / 0.16f, 0f, 1f));
        }
        else
        {
            _footDodgeBg.Visible = false;
        }
    }

    private void HandleMovement(float dt)
    {
        Vector2 input = new(
            Input.GetActionStrength("move_right") - Input.GetActionStrength("move_left"),
            Input.GetActionStrength("move_down") - Input.GetActionStrength("move_up")
        );

        if (input.LengthSquared() > 1f)
            input = input.Normalized();

        // 射击偏好 A：未开火且未挥刀时随水平移动转向；按住射击键时锁定当前朝向，支持风筝边退边打！
        bool holdingShoot = Input.IsActionPressed("shoot");
        if (!holdingShoot && _knifeAnimTimer <= 0f && MathF.Abs(input.X) > 0.1f)
            _facing = input.X > 0f ? 1 : -1;

        if (_facing != _prevFacing)
        {
            _prevFacing = _facing;
            // 转身瞬间横向挤压再弹开，彻底消灭 1 帧“纸片翻面”感！
            _kineticScale = new Vector2(0.68f, 1.13f);
            _kineticRotDeg = _facing * 4.0f;
        }

        float speedMult = Relics?.GetMoveSpeedMultiplier() ?? 1f;
        Vector2 targetVel = new(input.X * WalkSpeedX * speedMult, input.Y * WalkSpeedY * speedMult);
        float response = input.LengthSquared() > 0.04f ? 28f : 32f;
        _moveVel = _moveVel.Lerp(targetVel, MathF.Min(1f, dt * response));
        _knockbackVel = _knockbackVel.Lerp(Vector2.Zero, MathF.Min(1f, dt * 12f));

        GlobalPosition += (_moveVel + _knockbackVel) * dt;
        GlobalPosition = new Vector2(
            Mathf.Clamp(GlobalPosition.X, MinWalkX, MaxWalkX),
            Mathf.Clamp(GlobalPosition.Y, MinWalkY, MaxWalkY)
        );

        bool isMoving = input.LengthSquared() > 0.04f;
        bool backpedaling = isMoving && MathF.Abs(input.X) > 0.1f && MathF.Sign(input.X) != _facing;
        _isBackpedaling = backpedaling;
        if (isMoving)
            _continuousRunTime += dt;

        if (_useDecoupledRig)
        {
            // 全身挥刀期间保持脚步顺滑位移，同时静默同步底层移动状态，收招 1 帧无跳变！
            if (isMoving != _wasMoving)
            {
                _wasMoving = isMoving;
                if (isMoving)
                {
                    _hurtAnimTimer = 0f;
                    _animTimer = 0f;
                    _animFrame = 0;
                    _locoStateTimer = 0f;
                    bool canRunStart = !backpedaling && _bodyRunStartFrames != null && _bodyRunStartFrames.Length >= 2;
                    _locoState = canRunStart ? LocomotionVisualState.RunStart : LocomotionVisualState.RunLoop;
                    if (!IsFullBodySlashing)
                    {
                        _kineticScale = new Vector2(1.06f, 0.94f);
                        SpawnDustBurst(DustBurstKind.RunStart, intensity: 1.0f);
                    }
                }
                else
                {
                    bool triggerSkid = !backpedaling && _continuousRunTime >= 0.095f &&
                                       _bodyRunStopFrames != null && _bodyRunStopFrames.Length >= 3;
                    _continuousRunTime = 0f;
                    _animTimer = 0f;
                    _animFrame = 0;
                    _locoStateTimer = 0f;
                    _locoState = triggerSkid ? LocomotionVisualState.RunStop : LocomotionVisualState.Idle;
                    if (triggerSkid && !IsFullBodySlashing)
                    {
                        _kineticScale = new Vector2(1.05f, 0.95f);
                        SpawnDustBurst(DustBurstKind.RunSkid, intensity: 1.15f);
                    }
                }
                SyncBodyTextureToLocomotion();
            }

            // 未移动且处于受击后仰硬直窗口时，切入受击状态展现吃痛张力！
            if (!isMoving && _hurtAnimTimer > 0f && !IsFullBodySlashing && _bodyHurtFrames != null && _bodyHurtFrames.Length >= 2)
            {
                _locoState = LocomotionVisualState.Hurt;
                float hurtElapsed = HurtAnimDuration - _hurtAnimTimer;
                _animFrame = hurtElapsed < 0.075f ? 0 : 1;
                SyncBodyTextureToLocomotion();
            }
            else if (_locoState == LocomotionVisualState.Hurt)
            {
                _locoState = isMoving ? LocomotionVisualState.RunLoop : LocomotionVisualState.Idle;
                _animFrame = 0;
                _animTimer = 0f;
                SyncBodyTextureToLocomotion();
            }
            else if (_locoState == LocomotionVisualState.RunStart)
            {
                _locoStateTimer += dt;
                int sf = (int)(_locoStateTimer / RunStartFrameDuration);
                if (backpedaling || sf >= 2)
                {
                    _locoState = LocomotionVisualState.RunLoop;
                    _animTimer = 0f;
                    _animFrame = 0;
                }
                else
                {
                    _animFrame = sf;
                }
                SyncBodyTextureToLocomotion();
            }
            else if (_locoState == LocomotionVisualState.RunLoop)
            {
                _animTimer += dt;
                float speedRatio = MathF.Max(0.78f, _moveVel.Length() / 148f);
                float runStep = (backpedaling ? 0.084f : 0.066f) / MathF.Min(1.36f, speedRatio);
                if (_animTimer >= runStep)
                {
                    _animTimer = 0f;
                    // 按住开火倒退风筝时反转奔跑帧序，彻底消灭原地太空步滑冰感！
                    _animFrame = backpedaling
                        ? (_animFrame - 1 + _bodyRunFrames.Length) % _bodyRunFrames.Length
                        : (_animFrame + 1) % _bodyRunFrames.Length;
                    SyncBodyTextureToLocomotion();
                    // 仅在真正蹬离地面（F0 / F4）轻扬 1~2 粒贴地微尘，克制高级绝不刷屏！
                    if (!IsFullBodySlashing && (_animFrame == 0 || _animFrame == 4))
                        SpawnDustBurst(DustBurstKind.RunStep, intensity: 0.9f);
                }
            }
            else if (_locoState == LocomotionVisualState.RunStop)
            {
                _locoStateTimer += dt;
                int stopCount = _bodyRunStopFrames?.Length ?? 3;
                float totalDur = stopCount >= 5 ? RunStopFrameCutoffs[^1] : 0.195f;
                if (_locoStateTimer >= totalDur)
                {
                    _locoState = LocomotionVisualState.Idle;
                    _animTimer = 0f;
                    _animFrame = 0;
                }
                else
                {
                    int kf = stopCount - 1;
                    int limit = Math.Min(stopCount, RunStopFrameCutoffs.Length);
                    for (int i = 0; i < limit; i++)
                    {
                        if (_locoStateTimer < RunStopFrameCutoffs[i])
                        {
                            kf = i;
                            break;
                        }
                    }
                    _animFrame = kf;
                }
                SyncBodyTextureToLocomotion();
            }
            else
            {
                _animTimer += dt;
                if (_animTimer >= 0.115f) // ~8.7 FPS 细腻 8 帧战术呼吸
                {
                    _animTimer = 0f;
                    _animFrame = (_animFrame + 1) % _bodyIdleFrames.Length;
                    SyncBodyTextureToLocomotion();
                }
            }
        }
        else if (isMoving)
        {
            _animTimer += dt;
            if (_animTimer >= 0.14f)
            {
                _animTimer = 0f;
                _animFrame = 1 - _animFrame;
                _bodySprite.Texture = PixelArtFactory.GetPlayerFrame(_animFrame);
            }
        }
        else
        {
            _animTimer = 0f;
            _animFrame = 0;
            _bodySprite.Texture = PixelArtFactory.GetPlayerFrame(0);
        }
    }

    private static ImageTexture GetDustPuffTexture()
    {
        if (_dustPuffTex != null) return _dustPuffTex;
        // 克制精致的 4x3 古墓细石尘粒（柔灰紫调，融进地面质感不突兀！）
        var img = Image.CreateEmpty(4, 3, false, Image.Format.Rgba8);
        img.Fill(new Color(0, 0, 0, 0));
        Color edge = new("#7e7791");
        Color core = new("#b8b1c8");
        string[] pattern =
        {
            ".ee.",
            "ecce",
            ".ee.",
        };
        for (int y = 0; y < 3; y++)
        {
            for (int x = 0; x < 4; x++)
            {
                char ch = pattern[y][x];
                if (ch == 'e') img.SetPixel(x, y, edge);
                else if (ch == 'c') img.SetPixel(x, y, core);
            }
        }
        _dustPuffTex = ImageTexture.CreateFromImage(img);
        return _dustPuffTex;
    }

    private void SpawnDustBurst(DustBurstKind kind, float intensity = 1.0f)
    {
        if (CombatRoot == null) return;

        var tex = GetDustPuffTexture();
        float backX = _moveVel.X != 0f ? -MathF.Sign(_moveVel.X) : -_facing;
        int count = kind switch
        {
            DustBurstKind.RunSkid => 3,
            DustBurstKind.RunStart => 2,
            _ => GD.Randf() < 0.55f ? 2 : 1
        };

        for (int i = 0; i < count; i++)
        {
            float baseScale = (float)GD.RandRange(0.70, 0.95) * (0.88f + intensity * 0.12f);
            float startAlpha = kind switch
            {
                DustBurstKind.RunSkid => (float)GD.RandRange(0.52, 0.65),
                DustBurstKind.RunStart => (float)GD.RandRange(0.46, 0.58),
                _ => (float)GD.RandRange(0.38, 0.52)
            };
            float life = kind == DustBurstKind.RunSkid
                ? (float)GD.RandRange(0.28, 0.36)
                : (float)GD.RandRange(0.22, 0.29);

            Vector2 spawnOffset;
            Vector2 drift;
            if (kind == DustBurstKind.RunSkid)
            {
                // 急停刹车：贴近前靴底铲起 3 粒细微摩擦石尘，柔和淡出
                spawnOffset = new Vector2(
                    _facing * (float)GD.RandRange(6.0, 12.0),
                    (float)GD.RandRange(-1.0, 1.5)
                );
                drift = new Vector2(
                    _facing * (float)GD.RandRange(6.0, 13.0),
                    -(float)GD.RandRange(2.2, 5.2)
                );
            }
            else
            {
                // 奔跑 / 起步：贴近鞋底后缘带起 1~2 粒细小微尘，轻飘即逝
                spawnOffset = new Vector2(
                    backX * (float)GD.RandRange(3.0, 7.5),
                    (float)GD.RandRange(-1.0, 1.5)
                );
                drift = new Vector2(
                    backX * (float)GD.RandRange(5.0, 10.0),
                    -(float)GD.RandRange(2.0, 4.5)
                );
            }

            var puff = new Sprite2D
            {
                Texture = tex,
                TextureFilter = TextureFilterEnum.Nearest,
                Position = GlobalPosition + spawnOffset,
                Scale = new Vector2(baseScale, baseScale),
                Modulate = new Color(1f, 1f, 1f, startAlpha),
                ZIndex = 1
            };
            CombatRoot.AddChild(puff);

            var tw = puff.CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(puff, "position", puff.Position + drift, life)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(puff, "scale", new Vector2(baseScale * 1.18f, baseScale * 1.12f), life)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(puff, "modulate:a", 0f, life)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            tw.Chain().TweenCallback(Callable.From(() => puff.QueueFree()));
        }
    }

    private void HandleWeaponSwitchInput()
    {
        if (Input.IsActionJustPressed("switch_weapon") && _unlockedGuns.Count > 1)
            SwitchGun((_currentGunIndex + 1) % _unlockedGuns.Count);
        else if (Input.IsActionJustPressed("weapon_1"))
            SwitchGun(0);
        else if (Input.IsActionJustPressed("weapon_2") && _unlockedGuns.Count > 1)
            SwitchGun(1);
    }

    private void SwitchGun(int newIndex)
    {
        if (newIndex == _currentGunIndex || newIndex < 0 || newIndex >= _unlockedGuns.Count)
            return;

        _currentGunIndex = newIndex;
        _isReloading = false;
        _reloadTimer = 0f;
        if (_knifeAnimTimer > 0f) EndSlashVisual(restoreGunSprite: false);
        GameManager.Instance.Save.EquippedGunId = CurrentGun.Id;
        RefreshGunSprite();
        Relics?.OnWeaponSwitched(this);
        AudioManager.Instance?.PlaySfx("weapon_switch", 0.06f, -5f);
        ShowOverheadWeaponName(CurrentGun.DisplayName);
        EmitWeaponHud();
    }

    private void RefreshGunSprite()
    {
        if (_useDecoupledRig)
        {
            bool isM4 = CurrentGun.Id == "m4a1";
            _weaponArmSprite.Texture = isM4 ? _armM4Tex : _armPistolTex;
            _muzzleFlash.Position = isM4 ? new Vector2(44f, 0f) : new Vector2(40f, -5f);
            _muzzleFlash.Scale = isM4 ? new Vector2(2.4f, 3.0f) : new Vector2(1.4f, 1.8f); // 消音手枪枪口火光更内敛
            return;
        }

        _weaponArmSprite.Texture = PixelArtFactory.GetGunTexture(CurrentGun.Id);
    }

    private void HandleCombatInput()
    {
        // 战术快刀常驻自带：随时可瞬间拔刀挥砍（带 120ms 输入缓冲），且能直接打断换弹救场！
        if (_meleeBufferTimer > 0f && _meleeCooldown <= 0f)
        {
            _meleeBufferTimer = 0f;
            PerformMelee();
            return;
        }

        if (Input.IsActionJustPressed("reload") && !_isReloading && _knifeAnimTimer <= 0f)
            TryStartReload();

        bool wantShoot = CurrentGun.IsAutomatic
            ? (Input.IsActionPressed("shoot") || _shootBufferTimer > 0f)
            : (_shootBufferTimer > 0f || Input.IsActionPressed("shoot"));

        // 进入 F3 Recovery 收刀阶段（elapsed >= 0.146s）即可被开火无缝取消，实现“快刀断换 -> 急停冷锋连射”！
        bool inSlashRecovery = _knifeAnimTimer <= 0f || SlashElapsed >= SlashActiveDuration;
        if (wantShoot && !_isReloading && inSlashRecovery && _fireCooldown <= 0f)
        {
            _shootBufferTimer = 0f;
            if (_knifeAnimTimer > 0f)
                EndSlashVisual(restoreGunSprite: true);
            TryShoot();
        }
    }

    private void TryShoot()
    {
        var gun = CurrentGun;
        int mag = _magAmmo[gun.Id];
        if (mag <= 0)
        {
            if (!TryStartReload())
            {
                _fireCooldown = 0.25f;
                AudioManager.Instance?.PlaySfx("empty", 0.04f, -6f);
                EmitSignal(SignalName.StatusHint, $"{gun.DisplayName} 弹药耗尽！按 Q 切回手枪或按 K 挥刀");
            }
            return;
        }

        _magAmmo[gun.Id] = mag - 1;
        float rateMult = Relics?.GetFireRateMultiplier() ?? 1f;
        _fireCooldown = 1.0f / MathF.Max(0.5f, gun.FireRate * rateMult);

        FireSingleBullet(gun, isPrimaryTrigger: true);

        if (_magAmmo[gun.Id] == 0)
        {
            Relics?.OnMagazineEmpty(this, _facing);
            TryStartReload();
        }
        else
        {
            EmitWeaponHud();
        }
    }

    private void FireSingleBullet(GunData gun, bool isPrimaryTrigger)
    {
        // 开火瞬间 0 延迟切入端枪平射姿态，停火 0.38s 后奔跑自动切回士兵 76 式低姿抱枪冲刺！
        _combatAimTimer = CombatAimHoldDuration;
        RefreshGunSprite();
        _gunRecoilX = gun.Id == "m4a1" ? 5.2f : 3.8f;
        _gunRecoilRotDeg = gun.Id == "m4a1" ? -3.2f : -5.5f; // 开枪瞬间绕肩膀微上扬
        _kineticScale = gun.Id == "m4a1" ? new Vector2(0.94f, 1.04f) : new Vector2(0.95f, 1.04f);
        _kineticRotDeg -= _facing * (gun.Id == "m4a1" ? 1.8f : 2.6f);
        _muzzleTimer = gun.Id == "m4a1" ? 0.045f : 0.032f;
        _muzzleFlash.Visible = true;

        int lv = GetEffectiveGunLevel(gun.Id);
        int baseDamage = gun.GetDamage(lv);
        bool guaranteedCrit = Relics?.ConsumeGuaranteedGunCrit() ?? false;
        float bonusCrit = Relics?.GetBonusCritChance() ?? 0f;
        bool isCrit = guaranteedCrit || GD.Randf() < (gun.CritChance + bonusCrit);
        int damage = isCrit ? Math.Max(baseDamage + 1, Mathf.RoundToInt(baseDamage * gun.CritMultiplier)) : baseDamage;
        float spreadRad = Mathf.DegToRad((float)GD.RandRange(-gun.SpreadDegrees, gun.SpreadDegrees));
        Vector2 dir = new Vector2(_facing, 0f).Rotated(spreadRad);

        float muzzleOffsetX = _useDecoupledRig
            ? (gun.Id == "m4a1" ? 25.5f : 22.5f)
            : (gun.Id == "m4a1" ? 21f : 15f);
        float muzzleHeight = _useDecoupledRig
            ? (gun.Id == "m4a1" ? 33f : 35.5f)
            : 14f;
        Vector2 muzzleGroundPos = new(GlobalPosition.X + _facing * muzzleOffsetX, GlobalPosition.Y);

        var shootCtx = new ShootContext
        {
            Player = this,
            WeaponId = gun.Id,
            MuzzleGroundPos = muzzleGroundPos,
            MuzzleHeight = muzzleHeight,
            Direction = dir,
            BulletSpeed = gun.BulletSpeed,
            Damage = damage,
            Knockback = gun.KnockbackForce,
            IsCrit = isCrit,
            IsPrimaryTrigger = isPrimaryTrigger,
            MinX = MinWalkX - 180f,
            MaxX = MaxWalkX + 180f
        };
        Relics?.OnShoot(shootCtx);

        var bullet = new Projectile();
        bullet.Initialize(
            muzzleGroundPos,
            muzzleHeight,
            dir,
            gun.BulletSpeed,
            damage,
            gun.KnockbackForce,
            fromPlayer: true,
            isM4: gun.Id == "m4a1",
            minX: MinWalkX - 180f,
            maxX: MaxWalkX + 180f,
            isCrit: isCrit,
            camera: Camera
        );
        bullet.ConfigureSpecial(
            relics: Relics,
            sourceWeaponId: gun.Id,
            pierces: shootCtx.BonusPierces,
            canRicochet: true,
            isExplosive: shootCtx.IsExplosive,
            isHoming: false,
            customTint: shootCtx.BulletTint,
            customScale: shootCtx.BulletScale
        );
        CombatRoot?.AddChild(bullet);

        if (shootCtx.RequestDoubleTap && isPrimaryTrigger)
        {
            _doubleTapPending = true;
            _doubleTapTimer = 0.065f;
        }

        float jitter = gun.Id == "pistol" ? 0.025f : 0.05f;
        float volDb = gun.Id == "m4a1" ? -6.5f : -5.0f;
        AudioManager.Instance?.PlaySfx(gun.ShootSfxName, jitter, volDb);
        Camera?.AddShake(gun.CameraShake);
        SpawnShellCasing(gun.Id == "m4a1", muzzleHeight);
    }

    private void SpawnShellCasing(bool isRifle, float muzzleHeight)
    {
        if (CombatRoot == null) return;

        float backX = -_facing;
        Vector2 startPos = new(
            GlobalPosition.X + _facing * (isRifle ? 10f : 8f),
            GlobalPosition.Y - muzzleHeight + 2f
        );

        var shell = new ColorRect
        {
            Size = isRifle ? new Vector2(3.5f, 1.5f) : new Vector2(2.5f, 1.5f),
            PivotOffset = isRifle ? new Vector2(1.75f, 0.75f) : new Vector2(1.25f, 0.75f),
            Position = startPos,
            Color = isRifle ? new Color("#f5c249") : new Color("#e6b655"),
            ZIndex = 20
        };
        CombatRoot.AddChild(shell);

        float ejectDx = backX * (float)GD.RandRange(14.0, 28.0);
        float peakDy = -(float)GD.RandRange(10.0, 18.0);
        float landY = GlobalPosition.Y + (float)GD.RandRange(-2.0, 3.0);
        float spinDeg = backX * (float)GD.RandRange(280.0, 620.0);
        float airDur = (float)GD.RandRange(0.28, 0.38);

        var tw = shell.CreateTween();
        tw.SetParallel(true);
        tw.TweenProperty(shell, "position:x", startPos.X + ejectDx, airDur + 0.14f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(shell, "position:y", startPos.Y + peakDy, airDur * 0.36f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(shell, "position:y", landY, airDur * 0.64f + 0.14f)
            .SetDelay(airDur * 0.36f)
            .SetTrans(Tween.TransitionType.Bounce).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(shell, "rotation_degrees", spinDeg, airDur + 0.10f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(shell, "modulate:a", 0f, 0.24f)
            .SetDelay(airDur + 0.34f);
        tw.Chain().TweenCallback(Callable.From(() => shell.QueueFree()));
    }

    private bool TryStartReload()
    {
        var gun = CurrentGun;
        if (_isReloading) return false;
        if (_magAmmo[gun.Id] >= gun.MagazineSize) return false;

        int reserve = _reserveAmmo[gun.Id];
        if (reserve == 0) return false;

        _isReloading = true;
        _reloadTotal = gun.ReloadTime;
        _reloadTimer = gun.ReloadTime;
        AudioManager.Instance?.PlaySfx(gun.ReloadSfxName, 0.03f, -4.5f);
        EmitWeaponHud();
        return true;
    }

    private void FinishReload()
    {
        var gun = CurrentGun;
        _isReloading = false;
        int need = gun.MagazineSize - _magAmmo[gun.Id];
        int reserve = _reserveAmmo[gun.Id];

        if (reserve < 0)
        {
            _magAmmo[gun.Id] = gun.MagazineSize;
        }
        else
        {
            int take = Math.Min(need, reserve);
            _magAmmo[gun.Id] += take;
            _reserveAmmo[gun.Id] -= take;
        }

        EmitWeaponHud();
    }

    private void PerformMelee()
    {
        var melee = GameCatalog.DefaultMelee;
        bool canceledReload = _isReloading;
        _meleeCooldown = melee.Cooldown;
        _isReloading = false; // 战术快刀可瞬间打断换弹救场
        _hurtAnimTimer = 0f;
        _muzzleFlash.Visible = false;

        // 二段连斩记忆窗：0.65s 内再次出刀自动交替「正手斜下重斩 ↔ 反手上撩连斩」！
        if (_slashComboWindowTimer > 0f)
            _slashComboStep = 1 - _slashComboStep;
        else
            _slashComboStep = 0;
        _slashComboWindowTimer = 0.65f;

        _knifeAnimTimer = SlashTotalDuration;
        _knifeVfxTriggered = false;
        _knifeHadCrit = false;
        _slashHitPendingFeedback = false;
        _slashHitAny = false;

        if (_useFullBodySlash)
        {
            // 全身挥刀精灵表自带大跨步扭腰与巨幅 Smear，代码仅叠加克制的弹性张力！
            _kineticScale = new Vector2(1.06f, 0.95f);
            _kineticRotDeg = _facing * 2.5f;
            _weaponArmSprite.Visible = false;
            var frames = _slashComboStep == 0 ? _slashCombo1Frames : _slashCombo2Frames;
            _bodySprite.Texture = frames[0];
        }
        else if (_useDecoupledRig && _armKnifeFrames != null && _armKnifeFrames.Length > 0)
        {
            _kineticScale = new Vector2(1.16f, 0.89f);
            _kineticRotDeg = _facing * 9.5f;
            _weaponArmSprite.Texture = _armKnifeFrames[0];
        }

        AudioManager.Instance?.PlaySfx("knife", 0.04f, -4.0f);

        var swingCtx = new MeleeSwingContext
        {
            Player = this,
            Facing = _facing,
            CanceledReload = canceledReload
        };
        Relics?.OnMeleeSwing(swingCtx);

        if (swingCtx.RequestLunge)
        {
            // M9 瞬步背刺：凌厉短距前冲！
            _knockbackVel = new Vector2(_facing * 270f, 0f);
        }

        // M9 军用匕首：高风险短距近战，拥有全游戏最高的暴击期望！
        int baseDmg = melee.GetDamage(GetEffectiveMeleeLevel());
        float bonusCrit = Relics?.GetBonusCritChance() ?? 0f;
        float critMult = Relics?.GetMeleeCritMultiplier(melee.CritMultiplier) ?? melee.CritMultiplier;
        bool hitAny = false;
        var enemies = GetTree().GetNodesInGroup("enemies");
        foreach (Node node in enemies)
        {
            if (node is not EnemyController enemy || enemy.IsDead) continue;

            float signedDx = (enemy.GlobalPosition.X - GlobalPosition.X) * _facing;
            float dy = MathF.Abs(enemy.GlobalPosition.Y - GlobalPosition.Y);
            if (signedDx >= -8f && signedDx <= melee.RangeX + enemy.HitRadiusX && dy <= melee.DepthToleranceY)
            {
                bool isCrit = GD.Randf() < (melee.CritChance + bonusCrit);
                int finalDmg = isCrit ? Math.Max(baseDmg + 1, Mathf.RoundToInt(baseDmg * critMult)) : baseDmg;
                Vector2 kb = new Vector2(_facing, 0f) * melee.KnockbackForce;
                enemy.ReceiveHit(finalDmg, kb, isMelee: true, isCrit: isCrit);
                hitAny = true;
                if (isCrit)
                {
                    _knifeHadCrit = true;
                    Relics?.OnMeleeCrit(enemy, enemy.IsDead, this);
                }
            }
        }

        _slashHitAny = hitAny;
        if (_useFullBodySlash)
        {
            if (hitAny)
            {
                // 砍中瞬间缩短前摇到 22ms 闪电拔刀，紧接跳入 F1 巨幅 Smear 爆发帧同步定格卡肉！
                _knifeAnimTimer = SlashTotalDuration - 0.020f;
                _slashHitPendingFeedback = true;
            }
        }
        else if (_knifeHadCrit)
        {
            _knifeVfxTriggered = true;
            TriggerSlashVfx();
            Camera?.TriggerHitstop(0.050f);
            Camera?.AddDirectionalKick(new Vector2(_facing, 0f), 5.2f);
        }
        else if (hitAny)
        {
            Camera?.TriggerHitstop(0.022f);
            Camera?.AddDirectionalKick(new Vector2(_facing, 0f), 2.8f);
        }

        EmitWeaponHud();
    }

    public void ReceiveHit(int damage, Vector2 knockback)
    {
        if (IsDead || IsDodgeInvincible || _shieldGraceTimer > 0f || Health.IsInvincible) return;

        if (Relics != null && Relics.OnPlayerIncomingDamage(this, ref damage, knockback))
        {
            _shieldGraceTimer = 0.55f;
            return;
        }

        if (!Health.TakeDamage(damage, knockback)) return;

        _knockbackVel = knockback;
        _hurtFlashTimer = 0.45f;
        if (!IsFullBodySlashing)
            _hurtAnimTimer = HurtAnimDuration;
        AudioManager.Instance?.PlaySfx("player_hurt", 0.05f, -4.5f);
        Camera?.TriggerHitstop(0.042f);
        Camera?.AddShake(5.4f);
        if (CombatRoot != null)
            FloatingText.Spawn(CombatRoot, GlobalPosition + new Vector2(0, -30), $"-{damage}", new Color("#ff4d6d"), 12);
    }

    /// <summary>
    /// X 轴胸炮激光专属灼烧帧伤：0.22s 一次独立无敌间隔，翻滚/上下走位可脱离。
    /// </summary>
    public bool ReceiveBeamTick(int damage, Vector2 knockback)
    {
        if (IsDead || IsDodgeInvincible || _shieldGraceTimer > 0f || Health.IsInvincible)
            return false;

        if (Relics != null && Relics.OnPlayerIncomingDamage(this, ref damage, knockback))
        {
            _shieldGraceTimer = 0.55f;
            return false;
        }

        if (!Health.TakeDamage(damage, knockback, invulnOverride: 0.22f))
            return false;

        _knockbackVel = knockback;
        _hurtFlashTimer = 0.24f;
        AudioManager.Instance?.PlaySfx("player_hurt", 0.05f, -5f);
        Camera?.AddShake(3.2f);
        if (CombatRoot != null)
            FloatingText.Spawn(CombatRoot, GlobalPosition + new Vector2(0, -34), "灼烧!", new Color("#ff6b35"), 13);
        return true;
    }

    private void OnDamaged(int amount, Vector2 knockback) { }

    private void OnDied()
    {
        CombatInputEnabled = false;
        _bodySprite.Modulate = new Color(0.45f, 0.25f, 0.25f);
        _weaponArmSprite.Visible = false;
        EmitSignal(SignalName.PlayerDied);
    }

    private bool IsSprintCarrying()
    {
        if (!_useDecoupledRig || IsDodging || IsFullBodySlashing || _isReloading || _knifeAnimTimer > 0f)
            return false;
        if (_combatAimTimer > 0f || Input.IsActionPressed("shoot") || _isBackpedaling)
            return false;
        return _locoState == LocomotionVisualState.RunStart || _locoState == LocomotionVisualState.RunLoop;
    }

    private void GetCurrentShoulderPose(bool sprintCarry, out Vector2 offset, out float rotDeg)
    {
        switch (_locoState)
        {
            case LocomotionVisualState.RunStart:
            {
                int i = Math.Clamp(_animFrame, 0, RunStartArmOffsets.Length - 1);
                offset = RunStartArmOffsets[i];
                rotDeg = RunStartArmRotsDeg[i];
                return;
            }
            case LocomotionVisualState.RunLoop:
            {
                if (sprintCarry)
                {
                    int i = Math.Clamp(_animFrame, 0, Run8SprintArmOffsets.Length - 1);
                    offset = Run8SprintArmOffsets[i];
                    rotDeg = Run8SprintArmRotsDeg[i];
                }
                else
                {
                    int i = Math.Clamp(_animFrame, 0, Run8AimArmOffsets.Length - 1);
                    offset = Run8AimArmOffsets[i];
                    rotDeg = Run8AimArmRotsDeg[i];
                }
                return;
            }
            case LocomotionVisualState.RunStop:
            {
                int i = Math.Clamp(_animFrame, 0, RunStop5ArmOffsets.Length - 1);
                offset = RunStop5ArmOffsets[i];
                rotDeg = RunStop5ArmRotsDeg[i];
                return;
            }
            case LocomotionVisualState.Hurt:
            {
                int i = Math.Clamp(_animFrame, 0, HurtArmOffsets.Length - 1);
                offset = HurtArmOffsets[i];
                rotDeg = HurtArmRotsDeg[i];
                return;
            }
            default:
            {
                int i = Math.Clamp(_animFrame, 0, Idle8ArmOffsets.Length - 1);
                offset = Idle8ArmOffsets[i];
                rotDeg = Idle8ArmRotsDeg[i];
                return;
            }
        }
    }

    private void UpdateVisualTransforms(float dt)
    {
        _gunRecoilX = Mathf.Lerp(_gunRecoilX, 0f, MathF.Min(1f, dt * 22f));
        _gunRecoilRotDeg = Mathf.Lerp(_gunRecoilRotDeg, 0f, MathF.Min(1f, dt * 18f));
        _kineticScale = _kineticScale.Lerp(Vector2.One, MathF.Min(1f, dt * 17f));

        // 精灵表本身已有精准冲刺前倾/刹车后仰/全身劈斩倾角，代码只叠轻量惯性微倾（±2.5°）锦上添花！
        bool suppressLean = IsDodging || IsFullBodySlashing ||
                            _locoState == LocomotionVisualState.RunStop ||
                            _locoState == LocomotionVisualState.Hurt;
        float velLeanDeg = suppressLean ? 0f : Mathf.Clamp(_moveVel.X / 155f, -1f, 1f) * 2.5f;
        _kineticRotDeg = Mathf.Lerp(_kineticRotDeg, velLeanDeg, MathF.Min(1f, dt * 15f));

        if (_useDecoupledRig)
        {
            float sx = _facing * DecoupledRigScale * _kineticScale.X;
            float sy = DecoupledRigScale * _kineticScale.Y;
            float footCompY = MathF.Abs(DecoupledRigOffsetY) * (1f - _kineticScale.Y); // 锁死靴底贴地，挤压拉伸绝不浮空！
            _visualRig.Scale = new Vector2(sx, sy);
            _visualRig.RotationDegrees = IsDodging ? 0f : _kineticRotDeg;
            _visualRig.Position = IsDodging
                ? new Vector2(0f, DecoupledRigOffsetY + footCompY)
                : new Vector2(-_facing * (_gunRecoilX * 0.35f), DecoupledRigOffsetY + footCompY);

            if (IsDodging || IsFullBodySlashing)
                return;

            bool sprintCarry = IsSprintCarrying();
            if (_knifeAnimTimer <= 0f && _unlockedGuns.Count > 0)
            {
                bool isM4 = CurrentGun.Id == "m4a1";
                Texture2D targetArmTex = sprintCarry
                    ? (isM4 ? _armM4SprintTex : _armPistolSprintTex)
                    : (isM4 ? _armM4Tex : _armPistolTex);
                if (_weaponArmSprite.Texture != targetArmTex)
                    _weaponArmSprite.Texture = targetArmTex;
            }

            GetCurrentShoulderPose(sprintCarry, out Vector2 shoulderPos, out float baseRotDeg);

            if (_knifeAnimTimer > 0f)
            {
                _weaponArmSprite.Position = shoulderPos + new Vector2(1.5f, 0f);
                _weaponArmSprite.RotationDegrees = baseRotDeg * 0.4f;
            }
            else
            {
                float reloadTiltDeg = _isReloading ? 18f : 0f;
                float reloadDropY = _isReloading ? 2.5f : 0f;
                _weaponArmSprite.Position = shoulderPos + new Vector2(-_gunRecoilX, reloadDropY);
                _weaponArmSprite.RotationDegrees = baseRotDeg + _gunRecoilRotDeg + reloadTiltDeg;
            }
            return;
        }

        _visualRig.Scale = new Vector2(_facing * 1.65f, 1.65f);
        _weaponArmSprite.Position = new Vector2(7f - _gunRecoilX * 0.5f, 1f);
    }

    private void EmitWeaponHud()
    {
        var gun = CurrentGun;
        float prog = _isReloading && _reloadTotal > 0f
            ? 1f - Mathf.Clamp(_reloadTimer / _reloadTotal, 0f, 1f)
            : 1f;
        UpdateDiegeticHud(gun, _magAmmo[gun.Id], _reserveAmmo[gun.Id], _isReloading, prog);
        EmitSignal(
            SignalName.WeaponStateChanged,
            gun.DisplayName,
            _magAmmo[gun.Id],
            gun.MagazineSize,
            _reserveAmmo[gun.Id],
            _isReloading,
            prog
        );
    }
}
