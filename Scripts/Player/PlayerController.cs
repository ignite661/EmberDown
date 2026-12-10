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

    // 与 build_hero_arms.py 零误差同步的每帧肩膀挂点偏移与滞后微倾角（96x96 本地像素空间）
    private static readonly Vector2[] IdleArmOffsets =
    {
        new(-6.20f, -13.30f),
        new(-6.20f, -13.30f),
        new(-6.20f, -12.90f),
        new(-6.20f, -12.30f),
        new(-6.20f, -12.30f),
        new(-6.20f, -12.90f),
    };

    private static readonly float[] IdleArmRotsDeg = { 0.00f, 0.00f, 0.32f, 0.80f, 0.80f, 0.32f };

    private static readonly Vector2[] RunArmOffsets =
    {
        new(-1.30f, -12.80f),
        new(-0.43f, -10.72f),
        new(-1.71f, -10.27f),
        new(-3.33f, -12.21f),
        new(-3.10f, -12.80f),
        new(-1.70f, -10.72f),
        new(-1.71f, -10.27f),
        new(-2.06f, -12.21f),
    };

    private static readonly float[] RunArmRotsDeg = { -1.30f, -0.33f, 1.95f, 0.65f, -1.30f, -0.33f, 1.95f, 0.65f };

    private const float KnifeAnimDuration = 0.21f;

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
    private Texture2D[] _bodyRollFrames;
    private Texture2D _armPistolTex;
    private Texture2D _armM4Tex;
    private Texture2D[] _armKnifeFrames;
    private bool _useDecoupledRig;
    private bool _wasMoving;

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
            if (IsDodging) FinishDodge();
            _wasMoving = false;
            _animFrame = 0;
            if (_useDecoupledRig && _bodyIdleFrames != null && _bodyIdleFrames.Length > 0)
                _bodySprite.Texture = _bodyIdleFrames[0];
        }
    }

    private void BuildVisuals()
    {
        _bodyIdleFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Player/Rig/hero_body_idle6.png", 6);
        _bodyRunFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Player/Rig/hero_body_run8.png", 8);
        _bodyRollFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Player/Rig/hero_body_roll6.png", 6);
        _armPistolTex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Player/Rig/arm_pistol.png");
        _armM4Tex = PixelArtFactory.LoadExternalTexture("res://Assets/Sprites/Player/Rig/arm_m4a1.png");
        _armKnifeFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Player/Rig/arm_knife_slash_3f.png", 3);

        _useDecoupledRig =
            _bodyIdleFrames != null && _bodyIdleFrames.Length == 6 &&
            _bodyRunFrames != null && _bodyRunFrames.Length == 8 &&
            _armPistolTex != null && _armM4Tex != null &&
            _armKnifeFrames != null && _armKnifeFrames.Length == 3;

        _shadowSprite = new Sprite2D
        {
            Texture = PixelArtFactory.GetShadowTexture(22, 7),
            Position = new Vector2(0, 1),
            Scale = _useDecoupledRig ? new Vector2(1.55f, 1.35f) : new Vector2(1.4f, 1.4f)
        };
        AddChild(_shadowSprite);

        _visualRig = new Node2D
        {
            Position = _useDecoupledRig ? new Vector2(0, -31) : new Vector2(0, -14),
            Scale = _useDecoupledRig ? new Vector2(0.75f, 0.75f) : new Vector2(1.65f, 1.65f)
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
            Position = _useDecoupledRig ? IdleArmOffsets[0] : new Vector2(7, 1),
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
                    Offset = new Vector2(24f, -40f), // 对齐 origin=(44,92) 到脚底原点
                    Scale = new Vector2(0.85f, 0.85f),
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
            Position = new Vector2(30, -30),
            Scale = new Vector2(2.8f, 2.8f),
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
            Position = new Vector2(-56f, -66f),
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
        _overheadWeaponLabel.Position = new Vector2(-56f, -60f);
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

        UpdateVisualTransforms(dt);
    }

    private void UpdateIdleOnly(float dt)
    {
        if (!_useDecoupledRig) return;
        _animTimer += dt;
        if (_animTimer >= 0.13f)
        {
            _animTimer = 0f;
            _animFrame = (_animFrame + 1) % _bodyIdleFrames.Length;
            _bodySprite.Texture = _bodyIdleFrames[_animFrame];
        }
    }

    private void UpdateTimers(float dt)
    {
        Relics?.Update(dt);
        if (_shieldGraceTimer > 0f) _shieldGraceTimer = MathF.Max(0f, _shieldGraceTimer - dt);
        if (_fireCooldown > 0f) _fireCooldown = MathF.Max(0f, _fireCooldown - dt);
        if (_meleeCooldown > 0f) _meleeCooldown = MathF.Max(0f, _meleeCooldown - dt);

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
            float elapsed = KnifeAnimDuration - MathF.Max(0f, _knifeAnimTimer);
            if (_useDecoupledRig)
            {
                int kf = elapsed < 0.045f ? 0 : (elapsed < 0.130f ? 1 : 2);
                _weaponArmSprite.Texture = _armKnifeFrames[kf];
            }
            // 在进入 Frame 1 主劈斩帧时精准点亮高燃月牙刀光！
            if (!_knifeVfxTriggered && elapsed >= 0.032f)
            {
                _knifeVfxTriggered = true;
                TriggerSlashVfx();
            }
            if (_knifeAnimTimer <= 0f)
            {
                _knifeAnimTimer = 0f;
                RefreshGunSprite();
            }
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
            _overheadWeaponLabel.Position = new Vector2(-56f, -60f - lift);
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
            float scaleMult = _knifeHadCrit ? 1.15f : 0.85f;
            _slashVfx.Position = new Vector2(_facing * (_knifeHadCrit ? 10f : 6f), 2f);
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
            _fallbackSlashSprite.Position = new Vector2(_facing * 30f, -28f);
            _fallbackSlashSprite.Modulate = Colors.White;
        }
    }

    private bool TryHandleDodgeInput()
    {
        if (!Input.IsActionJustPressed("dodge"))
            return false;
        if (IsDodging || _dodgeCooldownTimer > 0f)
            return false;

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

        // 紧急翻滚立刻打断换弹与挥刀，收起持枪外挂手臂
        _isReloading = false;
        _reloadTimer = 0f;
        _knifeAnimTimer = 0f;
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
        _animTimer = 0f;
        _animFrame = 0;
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

        float speedMult = Relics?.GetMoveSpeedMultiplier() ?? 1f;
        Vector2 moveVel = new(input.X * WalkSpeedX * speedMult, input.Y * WalkSpeedY * speedMult);
        _knockbackVel = _knockbackVel.Lerp(Vector2.Zero, MathF.Min(1f, dt * 12f));

        GlobalPosition += (moveVel + _knockbackVel) * dt;
        GlobalPosition = new Vector2(
            Mathf.Clamp(GlobalPosition.X, MinWalkX, MaxWalkX),
            Mathf.Clamp(GlobalPosition.Y, MinWalkY, MaxWalkY)
        );

        bool isMoving = input.LengthSquared() > 0.04f;
        if (_useDecoupledRig)
        {
            if (isMoving != _wasMoving)
            {
                _wasMoving = isMoving;
                _animTimer = 0f;
                _animFrame = 0;
                _bodySprite.Texture = isMoving ? _bodyRunFrames[0] : _bodyIdleFrames[0];
            }

            _animTimer += dt;
            if (isMoving)
            {
                if (_animTimer >= 0.075f) // ~13.3 FPS 流畅 8 帧奔跑
                {
                    _animTimer = 0f;
                    _animFrame = (_animFrame + 1) % _bodyRunFrames.Length;
                    _bodySprite.Texture = _bodyRunFrames[_animFrame];
                }
            }
            else
            {
                if (_animTimer >= 0.13f) // ~7.7 FPS 呼吸 + 围巾飘动 + 护目镜流光
                {
                    _animTimer = 0f;
                    _animFrame = (_animFrame + 1) % _bodyIdleFrames.Length;
                    _bodySprite.Texture = _bodyIdleFrames[_animFrame];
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
        _knifeAnimTimer = 0f;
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
        // 战术快刀常驻自带：随时可瞬间拔刀挥砍，且能直接打断换弹救场！
        if (Input.IsActionJustPressed("melee") && _meleeCooldown <= 0f)
        {
            PerformMelee();
            return;
        }

        if (Input.IsActionJustPressed("reload") && !_isReloading && _knifeAnimTimer <= 0f)
            TryStartReload();

        bool wantShoot = CurrentGun.IsAutomatic
            ? Input.IsActionPressed("shoot")
            : (Input.IsActionJustPressed("shoot") || Input.IsActionPressed("shoot"));

        if (wantShoot && !_isReloading && _knifeAnimTimer <= 0f && _fireCooldown <= 0f)
            TryShoot();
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
        _gunRecoilX = gun.Id == "m4a1" ? 5.2f : 3.8f;
        _gunRecoilRotDeg = gun.Id == "m4a1" ? -3.2f : -5.5f; // 开枪瞬间绕肩膀微上扬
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
            ? (gun.Id == "m4a1" ? 31f : 27f)
            : (gun.Id == "m4a1" ? 21f : 15f);
        float muzzleHeight = _useDecoupledRig
            ? (gun.Id == "m4a1" ? 40f : 43f)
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
            GlobalPosition.X + _facing * (isRifle ? 12f : 10f),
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
        _muzzleFlash.Visible = false;
        _knifeAnimTimer = KnifeAnimDuration;
        _knifeVfxTriggered = false;
        _knifeHadCrit = false;

        if (_useDecoupledRig)
            _weaponArmSprite.Texture = _armKnifeFrames[0];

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

        if (_knifeHadCrit)
        {
            // 50ms 卡肉微顿帧 + 定向猛震 + 立即引爆白金炽焰强化刀光！
            _knifeVfxTriggered = true;
            TriggerSlashVfx();
            Camera?.TriggerHitstop(0.050f);
            Camera?.AddDirectionalKick(new Vector2(_facing, 0f), 5.2f);
        }
        else if (hitAny)
        {
            Camera?.AddShake(3.0f);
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
        _hurtFlashTimer = 0.42f;
        AudioManager.Instance?.PlaySfx("player_hurt", 0.05f, -5f);
        Camera?.AddShake(4.5f);
        if (CombatRoot != null)
            FloatingText.Spawn(CombatRoot, GlobalPosition + new Vector2(0, -30), $"-{damage}", new Color("#ff4d6d"), 12);
    }

    private void OnDamaged(int amount, Vector2 knockback) { }

    private void OnDied()
    {
        CombatInputEnabled = false;
        _bodySprite.Modulate = new Color(0.45f, 0.25f, 0.25f);
        _weaponArmSprite.Visible = false;
        EmitSignal(SignalName.PlayerDied);
    }

    private void UpdateVisualTransforms(float dt)
    {
        _gunRecoilX = Mathf.Lerp(_gunRecoilX, 0f, MathF.Min(1f, dt * 22f));
        _gunRecoilRotDeg = Mathf.Lerp(_gunRecoilRotDeg, 0f, MathF.Min(1f, dt * 18f));

        if (_useDecoupledRig)
        {
            _visualRig.Scale = new Vector2(_facing * 0.75f, 0.75f);
            _visualRig.Position = IsDodging
                ? new Vector2(0f, -31f)
                : new Vector2(-_facing * (_gunRecoilX * 0.35f), -31f);

            if (IsDodging)
                return;

            int fIdx = _wasMoving
                ? Math.Clamp(_animFrame, 0, RunArmOffsets.Length - 1)
                : Math.Clamp(_animFrame, 0, IdleArmOffsets.Length - 1);

            Vector2 shoulderPos = _wasMoving ? RunArmOffsets[fIdx] : IdleArmOffsets[fIdx];
            float baseRotDeg = _wasMoving ? RunArmRotsDeg[fIdx] : IdleArmRotsDeg[fIdx];

            if (_knifeAnimTimer > 0f)
            {
                // 快刀挥砍时手臂严格贴紧肩膀，微向前倾增强劈砍力量感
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
