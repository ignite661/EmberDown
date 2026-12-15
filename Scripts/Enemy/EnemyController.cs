using System;
using EmberDown.Autoloads;
using EmberDown.Combat;
using EmberDown.Components;
using EmberDown.Data;
using EmberDown.Player;
using EmberDown.Utils;
using Godot;

namespace EmberDown.Enemy;

public partial class EnemyController : CharacterBody2D
{
    private enum CoffinBossAction
    {
        None,
        P1Cleave,
        P1Slam,
        P1ChargeWarn,
        P1ChargeDash,
        P1Break,
        P2Lash,
        P2BeamCharge,
        P2BeamFire,
        P2Recover
    }

    private enum EnemyAnimState
    {
        Idle,
        Move,
        Telegraph,
        Charge,
        Attack,
        Hurt
    }

    [Signal] public delegate void EnemyDiedEventHandler(EnemyController enemy);

    public EnemyData Data { get; private set; }
    public HealthComponent Health { get; private set; }
    public bool IsDead => Health.IsDead;
    public float HitRadiusX => Data == null
        ? 14f
        : Data.IsBoss
            ? (Data.AiType == EnemyAiType.CoffinKingBoss ? 28f : 24f)
            : Data.Id switch
            {
                "bell_penitent" => 18f,
                "cinder_cage" or "flayer_seraph" or "hell_hound" => 16f,
                _ => 14f
            };

    public Node2D CombatRoot { get; set; }
    public StageCamera Camera { get; set; }
    public AttackTokenPool TokenPool { get; set; }
    public Action<int> OnCoinPickedCallback { get; set; }
    public float MinWalkX { get; set; } = 24f;
    public float MaxWalkX { get; set; } = 1600f;
    public float MinWalkY { get; set; } = 156f;
    public float MaxWalkY { get; set; } = 328f;
    public bool IsEliteVariant { get; private set; }
    public bool IsBossPhaseTwo => _bossPhaseTwo;
    public float CoinDropMultiplier { get; set; } = 1f;

    private static SpriteFrames _meleeCritFrames;
    private static bool _meleeCritFramesLoaded;
    private static SpriteFrames _deathBurstFrames;
    private static bool _deathBurstFramesLoaded;

    private Sprite2D _shadowSprite;
    private Sprite2D _bodySprite;
    private ColorRect _hpBg;
    private ColorRect _hpFill;
    private Label _telegraphGlint;

    // 多状态 32-bit 精灵表配置（按怪物类型数据驱动，支持原生 Idle/Move/Attack/Hurt/Death 全套帧）
    private Texture2D[] _idleFrames;
    private Texture2D[] _walkFrames;
    private Texture2D[] _telegraphFrames;
    private Texture2D[] _chargeFrames;
    private Texture2D[] _attackFrames;
    private Texture2D[] _hurtFrames;
    private Texture2D[] _deathFrames;
    private bool _use32BitSprites;
    private bool _hasFullAttackAnim;
    private bool _deathIsExplosive;
    private float _baseVisualScale = 1f;
    private float _baseBodyOffsetY = -28f;
    private float _idleFrameInterval = 0.11f;
    private float _walkFrameInterval = 0.10f;
    private float _attackFrameInterval = 0.06f;
    private float _hurtFrameInterval = 0.055f;
    private float _deathFrameInterval = 0.065f;
    private int _attackTriggerFrame = -1;
    private float _hitCenterY = -24f;
    private float _floatTextY = -52f;
    private float _hpBarY = -47f;
    private bool _isFloating;
    private float _floatPhase;

    // 清晰动画状态机状态
    private EnemyAnimState _animState = EnemyAnimState.Idle;
    private float _animTimer;
    private int _animFrame;

    // 完整手绘攻击状态（Necromancer 13f 施法 / NightBorne 12f 巨幅 Smear 斩击）
    private bool _inFullAttack;
    private bool _fullAttackIsRanged;
    private bool _fullAttackTriggered;
    private int _attackFacing = -1;

    // 独立受击硬直与防连发僵直韧性冷却
    private float _hurtAnimTimer;
    private float _hurtAnimCooldown;
    private float _hurtFlashTimer;
    // 吊钟苦刑徒破防计时：>0 时铁钟失衡，正面不再格挡且所受伤害 +1
    private float _bellBrokenTimer = 0f;

    // 移动、朝向防鬼畜滞回与破土登场
    private int _scaledDamage;
    private float _attackCooldown;
    private Vector2 _currentVel;
    private Vector2 _knockbackVel;
    private float _spawnEmergeTimer;
    private int _facing = -1; // 1 = 右, -1 = 左
    private float _facingLockTimer;
    private float _hitShakeTimer;
    private float _hitShakeAmp;

    // 冲锋 / 疾跑突进 / 旧近战前摇与令牌包抄状态
    private float _chargeCooldown = 3.2f;
    private float _chargeTelegraphTimer;
    private float _chargeActiveTimer;
    private float _chargeDustTimer;
    private Vector2 _chargeDir;

    private float _meleeWindupTimer;
    private float _rangedWindupTimer;
    private float _rangedAimDir = -1f;
    private float _flankSide = 1f;
    private float _flankYOffset;
    private float _flankPhase;
    private float _tokenRetryTimer;
    private bool _bossPhaseTwo;
    private bool _bossPressureClaimed;
    private Color _baseTint = Colors.White;

    // 守棺苦行王（brute_boss）双形态 6 技能状态机
    private Texture2D[] _p1IdleFrames;
    private Texture2D[] _p1WalkFrames;
    private Texture2D[] _p1CleaveFrames;
    private Texture2D[] _p1SlamFrames;
    private Texture2D[] _p1ChargeFrames;
    private Texture2D[] _p1BreakFrames;
    private Texture2D[] _p2IdleFrames;
    private Texture2D[] _p2MoveFrames;
    private Texture2D[] _p2LashFrames;
    private Texture2D[] _p2BeamChargeFrames;
    private Texture2D[] _p2BeamFireFrames;
    private Texture2D[] _p2CollapseFrames;
    private Texture2D[] _bossActiveFrames;
    private string _bossAnimName = string.Empty;
    private int _bossAnimFrame;
    private float _bossAnimTimer;
    private float _bossFrameInterval = 0.1f;
    private bool _bossAnimLoop = true;
    private CoffinBossAction _bossAction = CoffinBossAction.None;
    private float _bossActionTimer;
    private int _bossActionHits;
    private int _bossLastSkill = -1;
    private float _bossSlamCooldown = 1.6f;
    private float _bossChargeCooldown = 2.4f;
    private float _bossLashCooldown = 0.9f;
    private float _bossBeamCooldown = 2.2f;
    private float _bossTransitionTimer;
    private bool _bossTransitionSummoned;
    private BossChestBeam _activeChestBeam;
    private BossCoffinTurret _bossTurret;

    public void Initialize(
        EnemyData data,
        float hpMult,
        float dmgMult,
        Node2D combatRoot,
        float minX,
        float maxX,
        Action<int> onCoinPicked)
    {
        Data = data;
        CombatRoot = combatRoot;
        MinWalkX = minX;
        MaxWalkX = maxX;
        OnCoinPickedCallback = onCoinPicked;

        int maxHp = Math.Max(1, Mathf.RoundToInt(data.BaseMaxHp * hpMult));
        _scaledDamage = Math.Max(1, Mathf.RoundToInt(data.BaseDamage * dmgMult));

        AddToGroup("enemies");
        CollisionLayer = 4; // EnemyBody
        CollisionMask = 0;

        Health = new HealthComponent();
        AddChild(Health);
        Health.Initialize(maxHp, 0f);
        Health.HealthChanged += OnHealthChanged;
        Health.Died += OnDied;

        BuildVisuals();
        _attackCooldown = (float)GD.RandRange(0.35, 0.85);
        _flankSide = GD.Randf() < 0.5f ? -1f : 1f;
        _flankYOffset = (float)GD.RandRange(-42.0, 42.0);
        _flankPhase = (float)GD.RandRange(0.0, Math.Tau);
        _chargeCooldown = Data.IsBoss ? 2.6f : (float)GD.RandRange(1.2, 2.2);

        // 初始朝向先面向玩家位置，避免刷出来首帧背对玩家
        var player = FindPlayer();
        if (player != null)
            SetFacingImmediate(player.GlobalPosition.X >= GlobalPosition.X ? 1 : -1);
        else
            SetFacingImmediate(-1);

        // 严肃暗黑破土登场：0.20s 贴地微升 + 余烬淡入 + 碎石飞溅（彻底告别果冻压扁！）
        _spawnEmergeTimer = 0.20f;
        ApplyBodyTransform();
        SpawnEmergeDust();
    }

    public override void _Ready()
    {
        var player = FindPlayer();
        if (player != null)
            SetFacingImmediate(player.GlobalPosition.X >= GlobalPosition.X ? 1 : -1);
    }

    private void SetFacingImmediate(int want)
    {
        if (want == 0) return;
        _facing = want > 0 ? 1 : -1;
        if (_bodySprite != null)
            _bodySprite.FlipH = _facing < 0;
    }

    /// <summary>
    /// 按真实移动方向更新朝向：彻底根治“脸朝玩家却倒着滑太空步”问题！
    /// 带速度死区与极短转向滞回，杜绝擦身/挤压时的鬼畜抽搐。
    /// </summary>
    private void UpdateFacingFromVelocity(float vx)
    {
        if (_facingLockTimer > 0f) return;
        if (MathF.Abs(vx) < 10f) return;

        int want = vx > 0f ? 1 : -1;
        if (want != _facing)
        {
            SetFacingImmediate(want);
            _facingLockTimer = 0.14f;
        }
    }

    /// <summary>
    /// 仅在站定待机、攻击起手或蓄力瞄准时朝向目标，并保留水平死区防抖动。
    /// </summary>
    private void UpdateFacingTowardTarget(float dx, bool force = false)
    {
        if (!force && _facingLockTimer > 0f) return;
        if (!force && MathF.Abs(dx) <= 12f) return;

        int want = dx >= 0f ? 1 : -1;
        if (want != _facing)
        {
            SetFacingImmediate(want);
            if (!force)
                _facingLockTimer = 0.14f;
        }
    }

    private void ApplyBodyTransform()
    {
        if (_bodySprite == null) return;

        float emergeLift = 0f;
        float emergeAlpha = 1f;
        if (_spawnEmergeTimer > 0f)
        {
            float t = 1f - (_spawnEmergeTimer / 0.20f);
            float ease = 1f - (1f - t) * (1f - t);
            emergeLift = Mathf.Lerp(7f, 0f, ease);
            emergeAlpha = Mathf.Lerp(0.12f, 1f, ease);
        }

        float floatY = _isFloating ? MathF.Sin(_floatPhase) * 1.8f : 0f;
        float shakeX = _hitShakeTimer > 0f
            ? MathF.Sin(_hitShakeTimer * 95f) * _hitShakeAmp
            : 0f;

        // 零果冻缩放、零像素旋转锯齿：始终维持 100% 锐利的原生像素比例
        _bodySprite.Scale = new Vector2(_baseVisualScale, _baseVisualScale);
        _bodySprite.RotationDegrees = 0f;
        _bodySprite.Position = new Vector2(shakeX, _baseBodyOffsetY + emergeLift + floatY);

        if (_hurtFlashTimer <= 0f && _chargeTelegraphTimer <= 0f && _meleeWindupTimer <= 0f && _rangedWindupTimer <= 0f)
        {
            Color tint = GetIdleTint();
            tint.A = emergeAlpha;
            _bodySprite.Modulate = tint;
        }
    }

    private void SpawnEmergeDust()
    {
        if (CombatRoot == null) return;
        for (int i = 0; i < 4; i++)
        {
            float sx = (i - 1.5f) * 6f;
            var crumb = new ColorRect
            {
                Size = new Vector2(3, 3),
                Position = GlobalPosition + new Vector2(sx, -2f),
                Color = i % 2 == 0 ? new Color("#6e657d", 0.85f) : new Color("#d93848", 0.72f),
                ZIndex = 4
            };
            CombatRoot.AddChild(crumb);
            var tw = crumb.CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(crumb, "position", crumb.Position + new Vector2(sx * 1.35f, -11f - (i % 2) * 4f), 0.22f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(crumb, "modulate:a", 0f, 0.22f);
            tw.Chain().TweenCallback(Callable.From(() => crumb.QueueFree()));
        }
    }

    public override void _ExitTree()
    {
        ReleaseOwnedTokens();
    }

    /// <summary>
    /// 升级为精英房猩红狂化变体：体型微增、猩红气场与丰厚金币回报。
    /// </summary>
    public void PromoteToEliteVariant()
    {
        if (Data == null || Data.IsBoss || IsEliteVariant) return;
        IsEliteVariant = true;
        CoinDropMultiplier = 1.75f;
        _baseVisualScale *= 1.14f;
        _baseBodyOffsetY *= 1.14f;
        _hpBarY *= 1.10f;
        _floatTextY *= 1.10f;
        _baseTint = new Color(1.16f, 0.82f, 0.84f, 1f);
        if (_bodySprite != null)
        {
            _bodySprite.Scale = new Vector2(_baseVisualScale, _baseVisualScale);
            _bodySprite.Modulate = _baseTint;
        }
        if (_hpBg != null)
        {
            _hpBg.Position = new Vector2(_hpBg.Position.X, _hpBarY);
            _hpBg.Visible = true;
            _hpFill.Color = new Color("#ff4d6d");
        }
        if (_telegraphGlint != null)
            _telegraphGlint.Position = new Vector2(-10f, _hpBarY - 17f);
    }

    /// <summary>
    /// 血月潮汐倒计时归零瞬间：强制余烬魂爆化灰清场。
    /// </summary>
    public void ForceVanishInEmbers()
    {
        if (IsDead) return;
        RemoveFromGroup("enemies");
        CollisionLayer = 0;
        ReleaseOwnedTokens();
        SpawnDeathVisual(useCustomDeath: false);
        QueueFree();
    }

    private void ReleaseOwnedTokens()
    {
        TokenPool?.ReleaseAll(GetInstanceId());
        if (_bossPressureClaimed)
        {
            _bossPressureClaimed = false;
            TokenPool?.SetBossPressure(false);
        }
    }

    private void BuildVisuals()
    {
        bool boss = Data.IsBoss;
        Load32BitEnemySheets();

        int shadowW = boss ? 46 : (_isFloating ? 22 : 24);
        int shadowH = boss ? 13 : 7;
        float shadowScale = _use32BitSprites ? (boss ? 0.96f : 0.94f) : 1.35f;

        _shadowSprite = new Sprite2D
        {
            Texture = PixelArtFactory.GetShadowTexture(shadowW, shadowH),
            Position = new Vector2(0, 1),
            Scale = new Vector2(shadowScale, shadowScale),
            Modulate = _isFloating ? new Color(1f, 1f, 1f, 0.68f) : Colors.White
        };
        AddChild(_shadowSprite);

        Texture2D initialTex = _use32BitSprites
            ? (_idleFrames != null && _idleFrames.Length > 0 ? _idleFrames[0] : _walkFrames[0])
            : PixelArtFactory.GetEnemyFrame(Data.Id, 0);

        _bodySprite = new Sprite2D
        {
            Texture = initialTex,
            Position = new Vector2(0, _baseBodyOffsetY),
            Scale = new Vector2(_baseVisualScale, _baseVisualScale),
            TextureFilter = TextureFilterEnum.Nearest
        };
        AddChild(_bodySprite);

        float barW = _use32BitSprites ? (boss ? 46f : 22f) : (boss ? 38f : 22f);
        float barH = boss ? 5f : 4f;

        _hpBg = new ColorRect
        {
            Size = new Vector2(barW, barH),
            Position = new Vector2(-barW * 0.5f, _hpBarY),
            Color = new Color("#120e1a"),
            Visible = boss
        };
        AddChild(_hpBg);

        _hpFill = new ColorRect
        {
            Size = new Vector2(barW - 2f, barH - 2f),
            Position = new Vector2(1f, 1f),
            Color = boss ? new Color("#f77622") : new Color("#e43b44")
        };
        _hpBg.AddChild(_hpFill);

        // 头顶锐利前摇预警提示（仅在前摇蓄力段显示，出招瞬间立刻消失！）
        _telegraphGlint = new Label
        {
            Text = "!",
            Position = new Vector2(-10f, _hpBarY - 17f),
            Size = new Vector2(20f, 16f),
            HorizontalAlignment = HorizontalAlignment.Center,
            Visible = false,
            ZIndex = 95,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        UI.GothicUiTheme.StyleLabel(_telegraphGlint, boss ? 15 : 12, new Color("#ffd447"), 2);
        AddChild(_telegraphGlint);

        _floatPhase = (float)GD.RandRange(0.0, Math.Tau);
    }

    private void Load32BitEnemySheets()
    {
        _use32BitSprites = false;
        _hasFullAttackAnim = false;
        _deathIsExplosive = false;
        _isFloating = false;
        _attackTriggerFrame = -1;
        _baseVisualScale = Data.VisualScale;
        _baseBodyOffsetY = Data.IsBoss ? -20f : -13f;
        _idleFrameInterval = 0.12f;
        _walkFrameInterval = 0.12f;
        _hitCenterY = Data.IsBoss ? -22f : -14f;
        _floatTextY = Data.IsBoss ? -44f : -28f;
        _hpBarY = Data.IsBoss ? -46f : -30f;

        if (Data.Id == "brute_boss")
        {
            if (Data.AiType == EnemyAiType.CoffinKingBoss)
            {
                _p1IdleFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/coffin_king_p1_idle8.png", 8);
                _p1WalkFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/coffin_king_p1_walk8.png", 8);
                _p1CleaveFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/coffin_king_p1_cleave12.png", 12);
                _p1SlamFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/coffin_king_p1_slam12.png", 12);
                _p1ChargeFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/coffin_king_p1_charge4.png", 4);
                _p1BreakFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/coffin_king_p1_break10.png", 10);
                _p2IdleFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/coffin_king_p2_idle8.png", 8);
                _p2MoveFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/coffin_king_p2_move8.png", 8);
                _p2LashFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/coffin_king_p2_lash12.png", 12);
                _p2BeamChargeFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/coffin_king_p2_beam_charge8.png", 8);
                _p2BeamFireFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/coffin_king_p2_beam_fire6.png", 6);
                _p2CollapseFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/coffin_king_p2_collapse6.png", 6);

                if (_p1IdleFrames != null && _p1IdleFrames.Length > 0)
                {
                    _use32BitSprites = true;
                    _hasFullAttackAnim = _p1CleaveFrames != null && _p1CleaveFrames.Length >= 10;
                    _baseVisualScale = 0.84f;  // 224x168 对称宽画布，人物净高约 104px
                    _baseBodyOffsetY = -53.8f; // -(148-84)*0.84 = 53.76，脚底严格踩地
                    _idleFrameInterval = 0.115f;
                    _walkFrameInterval = 0.105f;
                    _attackFrameInterval = 0.062f;
                    _idleFrames = _p1IdleFrames;
                    _walkFrames = _p1WalkFrames ?? _p1IdleFrames;
                    _attackFrames = _p1CleaveFrames ?? _p1IdleFrames;
                    _chargeFrames = _p1ChargeFrames ?? _walkFrames;
                    _hitCenterY = -48f;
                    _floatTextY = -108f;
                    _hpBarY = -114f;
                }
                else
                {
                    LoadLegacyBruteBossFrames();
                }
            }
            else
            {
                LoadLegacyBruteBossFrames();
            }
        }
        else if (Data.Id == "skeleton_ranged")
        {
            // 灰烬死灵法师（CreativeKind 血月精修全套 5 组动画：112x116，脚底 y=108，中心 y=58）
            _idleFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/necro_idle8.png", 8);
            _walkFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/necro_move8.png", 8);
            _attackFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/necro_attack13.png", 13);
            _hurtFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/necro_hurt5.png", 5);
            _deathFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/necro_death9.png", 9);

            if (_walkFrames != null && _walkFrames.Length > 0)
            {
                _use32BitSprites = true;
                _hasFullAttackAnim = _attackFrames != null && _attackFrames.Length >= 10;
                _isFloating = true;
                _baseVisualScale = 0.85f;  // 净高 ~47px，与 Ash 45px 高度协调
                _baseBodyOffsetY = -44.0f; // (108-58)*0.85 = 42.5 + 1.5px 轻悬
                _idleFrameInterval = 0.11f;
                _walkFrameInterval = 0.095f;
                _attackFrameInterval = 0.058f; // 13f 总约 0.75s，F8 猩红十字星芒爆裂发射（0.46s 清晰前摇！）
                _attackTriggerFrame = 8;
                _hurtFrameInterval = 0.052f;
                _deathFrameInterval = 0.075f;
                _hitCenterY = -24f;
                _floatTextY = -54f;
                _hpBarY = -57f;
            }
        }
        else if (Data.Id == "hell_hound")
        {
            // 血月狂战魔（CreativeKind NightBorne 血月猩红/炽金精修全套 5 组动画：84x80，脚底 y=64，中心 y=40）
            _idleFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/nightborne_idle9.png", 9);
            _walkFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/nightborne_run6.png", 6);
            _chargeFrames = _walkFrames;
            _attackFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/nightborne_attack12.png", 12);
            _hurtFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/nightborne_hurt5.png", 5);
            _deathFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/nightborne_death23.png", 23);

            if (_walkFrames != null && _walkFrames.Length > 0)
            {
                _use32BitSprites = true;
                _hasFullAttackAnim = _attackFrames != null && _attackFrames.Length >= 10;
                _deathIsExplosive = _deathFrames != null && _deathFrames.Length >= 20;
                _baseVisualScale = 1.25f;  // 低伏净高 ~38px，举剑挥斩约 48px，完美匹敌 Ash
                _baseBodyOffsetY = -30.0f; // (64-40)*1.25 = 30.0 严丝合缝踩地
                _idleFrameInterval = 0.095f;
                _walkFrameInterval = 0.072f;
                _attackFrameInterval = 0.054f; // 12f 总约 0.65s，F0~F8 高举蓄力(0.48s) -> F9 巨幅 Smear 劈斩！
                _attackTriggerFrame = 9;
                _hurtFrameInterval = 0.050f;
                _deathFrameInterval = 0.048f;  // 23f 黑洞坍缩 + 血焰炽金爆裂
                _hitCenterY = -20f;
                _floatTextY = -44f;
                _hpBarY = -47f;
            }
        }
        else if (Data.Id == "bell_penitent")
        {
            // 吊钟苦刑徒（112x96，脚底 y=82、帧中心 y=48）
            _idleFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/bell_penitent_idle8.png", 8);
            _walkFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/bell_penitent_walk8.png", 8);
            _attackFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/bell_penitent_attack14.png", 14);
            _hurtFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/bell_penitent_hurt5.png", 5);
            _deathFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/bell_penitent_death12.png", 12);

            if (_walkFrames != null && _walkFrames.Length > 0)
            {
                _use32BitSprites = true;
                _hasFullAttackAnim = _attackFrames != null && _attackFrames.Length >= 10;
                _baseVisualScale = 0.86f;  // 净高约 52px
                _baseBodyOffsetY = -29.2f; // (82-48)*0.86 ≈ 29.2，脚底严格踩地
                _idleFrameInterval = 0.115f;
                _walkFrameInterval = 0.105f;
                _attackFrameInterval = 0.058f; // 14f 总约 0.81s，F8 巨钟砸地声波 Smear 爆发
                _attackTriggerFrame = 8;
                _hurtFrameInterval = 0.055f;
                _deathFrameInterval = 0.062f;
                _hitCenterY = -26f;
                _floatTextY = -56f;
                _hpBarY = -59f;
            }
            else
            {
                LoadMeleeFallbackWalkFrames();
            }
        }
        else if (Data.Id == "cinder_cage")
        {
            // 衔火殉道笼（96x88，脚底 y=72、帧中心 y=44）
            _idleFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/cinder_cage_idle8.png", 8);
            _walkFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/cinder_cage_walk8.png", 8);
            _attackFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/cinder_cage_attack12.png", 12);
            _hurtFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/cinder_cage_hurt5.png", 5);
            _deathFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/cinder_cage_death14.png", 14);

            if (_walkFrames != null && _walkFrames.Length > 0)
            {
                _use32BitSprites = true;
                _hasFullAttackAnim = _attackFrames != null && _attackFrames.Length >= 10;
                _baseVisualScale = 0.92f;  // 低矮宽幅约 38px
                _baseBodyOffsetY = -25.8f; // (72-44)*0.92 = 25.76，脚底严格踩地
                _idleFrameInterval = 0.095f;
                _walkFrameInterval = 0.068f;
                _attackFrameInterval = 0.054f; // 12f 总约 0.65s，F8 铁笼腾跃砸地热浪 Smear
                _attackTriggerFrame = 8;
                _hurtFrameInterval = 0.050f;
                _deathFrameInterval = 0.052f; // F5（约 0.26s）撑爆殉爆，由死亡动画监听触发
                _hitCenterY = -20f;
                _floatTextY = -44f;
                _hpBarY = -47f;
            }
            else
            {
                LoadMeleeFallbackWalkFrames();
            }
        }
        else if (Data.Id == "flayer_seraph")
        {
            // 千眼裂骸鞭魔（208x96 对称超宽画布，脚底 y=80、帧中心 y=48）
            _idleFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/flayer_seraph_idle8.png", 8);
            _walkFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/flayer_seraph_walk8.png", 8);
            _attackFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/flayer_seraph_attack14.png", 14);
            _hurtFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/flayer_seraph_hurt5.png", 5);
            _deathFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/flayer_seraph_death12.png", 12);

            if (_walkFrames != null && _walkFrames.Length > 0)
            {
                _use32BitSprites = true;
                _hasFullAttackAnim = _attackFrames != null && _attackFrames.Length >= 10;
                _isFloating = true;
                _baseVisualScale = 0.86f;  // 浮空修长约 50px
                _baseBodyOffsetY = -29.5f; // (80-48)*0.86 = 27.5 + 2px 悬空
                _idleFrameInterval = 0.110f;
                _walkFrameInterval = 0.095f;
                _attackFrameInterval = 0.056f; // 14f 总约 0.78s，F7 跨屏双绞骨鞭 Smear 裂空抽击
                _attackTriggerFrame = 7;
                _hurtFrameInterval = 0.052f;
                _deathFrameInterval = 0.060f;
                _hitCenterY = -28f;
                _floatTextY = -58f;
                _hpBarY = -61f;
            }
            else
            {
                LoadMeleeFallbackWalkFrames();
            }
        }
        else // zombie_melee（血墓剑骸：优先接入新版 5 态，资产未齐时回退旧骸骨）
        {
            _idleFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/reaper_skel_idle8.png", 8);
            _walkFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/reaper_skel_walk8.png", 8);
            _attackFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/reaper_skel_attack12.png", 12);
            _hurtFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/reaper_skel_hurt5.png", 5);
            _deathFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/reaper_skel_death12.png", 12);

            if (_walkFrames != null && _walkFrames.Length > 0)
            {
                _use32BitSprites = true;
                _hasFullAttackAnim = _attackFrames != null && _attackFrames.Length >= 10;
                _baseVisualScale = 0.88f;  // 96x84，净高约 43px，脚底 y=72、帧中心 y=42
                _baseBodyOffsetY = -26.4f; // -(72-42)*0.88，脚底严格对齐 GlobalPosition.Y
                _idleFrameInterval = 0.110f;
                _walkFrameInterval = 0.092f;
                _attackFrameInterval = 0.056f; // 12f 总约 0.67s，F7 巨幅 Smear 重劈触发判定
                _attackTriggerFrame = 7;
                _hurtFrameInterval = 0.052f;
                _deathFrameInterval = 0.062f;
                _hitCenterY = -21f;
                _floatTextY = -46f;
                _hpBarY = -49f;
            }
            else
            {
                // 新版行走表尚未就绪：清掉可能半成品加载的其他新态，整套回退旧骸骨
                _idleFrames = null;
                _attackFrames = null;
                _hurtFrames = null;
                _deathFrames = null;

                _walkFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/zombie_melee_walk8.png", 8);
                if (_walkFrames != null && _walkFrames.Length > 0)
                {
                    _use32BitSprites = true;
                    _baseVisualScale = 0.95f;  // 48x56，身高 ~41px
                    _baseBodyOffsetY = -25.0f; // (54-28)*0.95 ≈ 24.7
                    _walkFrameInterval = 0.105f;
                    _hitCenterY = -20f;
                    _floatTextY = -44f;
                    _hpBarY = -47f;
                }
            }
        }
    }

    private void LoadLegacyBruteBossFrames()
    {
        _walkFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/brute_boss_walk6.png", 6);
        _telegraphFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/brute_boss_telegraph4.png", 4);
        _chargeFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/brute_boss_charge4.png", 4);
        if (_walkFrames != null && _walkFrames.Length > 0)
        {
            _use32BitSprites = true;
            _baseVisualScale = 0.83f;  // 112x96 旧 Boss 兜底比例
            _baseBodyOffsetY = -36.5f;
            _walkFrameInterval = 0.115f;
            _hitCenterY = -35f;
            _floatTextY = -70f;
            _hpBarY = -74f;
        }
    }

    /// <summary>
    /// 新奇异怪精灵表尚未就绪时的安全兜底：清空半成品新态，整套回退血墓剑骸行走表，
    /// 若其仍缺失则退到旧骸骨行走表；不抛异常、不空引用。
    /// </summary>
    private void LoadMeleeFallbackWalkFrames()
    {
        _idleFrames = null;
        _attackFrames = null;
        _hurtFrames = null;
        _deathFrames = null;
        _telegraphFrames = null;
        _chargeFrames = null;
        _hasFullAttackAnim = false;
        _isFloating = false;

        _walkFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/reaper_skel_walk8.png", 8);
        if (_walkFrames != null && _walkFrames.Length > 0)
        {
            _use32BitSprites = true;
            _baseVisualScale = 0.88f;
            _baseBodyOffsetY = -26.4f;
            _idleFrameInterval = 0.110f;
            _walkFrameInterval = 0.092f;
            _attackFrameInterval = 0.056f;
            _hurtFrameInterval = 0.052f;
            _deathFrameInterval = 0.062f;
            _hitCenterY = -21f;
            _floatTextY = -46f;
            _hpBarY = -49f;
            return;
        }

        _walkFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/zombie_melee_walk8.png", 8);
        if (_walkFrames != null && _walkFrames.Length > 0)
        {
            _use32BitSprites = true;
            _baseVisualScale = 0.95f;
            _baseBodyOffsetY = -25.0f;
            _idleFrameInterval = 0.12f;
            _walkFrameInterval = 0.105f;
            _attackFrameInterval = 0.06f;
            _hurtFrameInterval = 0.055f;
            _deathFrameInterval = 0.065f;
            _hitCenterY = -20f;
            _floatTextY = -44f;
            _hpBarY = -47f;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsDead) return;

        float dt = (float)delta;
        if (Data.AiType == EnemyAiType.CoffinKingBoss)
        {
            UpdateCoffinKingBoss(dt);
            return;
        }
        if (_attackCooldown > 0f) _attackCooldown = MathF.Max(0f, _attackCooldown - dt);
        if (_bellBrokenTimer > 0f) _bellBrokenTimer = MathF.Max(0f, _bellBrokenTimer - dt);
        if (_facingLockTimer > 0f) _facingLockTimer = MathF.Max(0f, _facingLockTimer - dt);
        if (_hurtAnimCooldown > 0f) _hurtAnimCooldown = MathF.Max(0f, _hurtAnimCooldown - dt);
        if (_tokenRetryTimer > 0f) _tokenRetryTimer = MathF.Max(0f, _tokenRetryTimer - dt);
        if (_hitShakeTimer > 0f) _hitShakeTimer = MathF.Max(0f, _hitShakeTimer - dt);
        if (_spawnEmergeTimer > 0f) _spawnEmergeTimer = MathF.Max(0f, _spawnEmergeTimer - dt);

        if (_hurtFlashTimer > 0f)
        {
            _hurtFlashTimer -= dt;
            if (_hurtFlashTimer <= 0f) _bodySprite.Modulate = GetIdleTint();
        }

        if (_hurtAnimTimer > 0f)
            _hurtAnimTimer = MathF.Max(0f, _hurtAnimTimer - dt);

        var player = FindPlayer();
        if (player == null || player.IsDead)
        {
            _currentVel = _currentVel.Lerp(Vector2.Zero, MathF.Min(1f, dt * 14f));
            UpdateAnimationStateMachine(dt, Vector2.Zero, player);
            ApplyBodyTransform();
            UpdateTelegraphGlint();
            return;
        }

        Vector2 desiredVel;
        if (_spawnEmergeTimer > 0.06f)
        {
            desiredVel = Vector2.Zero;
            UpdateFacingTowardTarget(player.GlobalPosition.X - GlobalPosition.X);
        }
        else if (_hurtAnimTimer > 0f)
        {
            // 受击硬直期间暂停主动迈步，彻底杜绝边被击退边踩太空步
            desiredVel = Vector2.Zero;
        }
        else if (_inFullAttack)
        {
            // 完整手绘出招动作期间锁死站位与朝向，让动作与 Smear 干净利落
            desiredVel = Vector2.Zero;
        }
        else
        {
            desiredVel = Data.AiType switch
            {
                EnemyAiType.RangedKite => ComputeRangedAi(player, dt),
                EnemyAiType.EliteCharger => ComputeEliteAi(player, dt),
                EnemyAiType.FastPouncer => ComputeFastStrikerAi(player, dt),
                EnemyAiType.BellGuard => ComputeBellGuardAi(player, dt),
                EnemyAiType.VolatileCage => ComputeVolatileCageAi(player, dt),
                EnemyAiType.WhipFlayer => ComputeWhipFlayerAi(player, dt),
                _ => ComputeMeleeAi(player, dt)
            };
        }

        // 平滑速度响应：停步刹车果断、冲锋直连爆发
        float velBlend = _chargeActiveTimer > 0f ? 26f : (desiredVel.LengthSquared() < 1f ? 18f : 12f);
        _currentVel = _currentVel.Lerp(desiredVel, MathF.Min(1f, dt * velBlend));
        if (desiredVel.LengthSquared() < 1f && _currentVel.LengthSquared() < 36f)
            _currentVel = Vector2.Zero;

        // 同类轻度分离（攻击与冲锋期不随意推搡，防止招式飘移）
        Vector2 sep = (_inFullAttack || _chargeActiveTimer > 0f || _chargeTelegraphTimer > 0f)
            ? Vector2.Zero
            : ComputeSeparation();
        _knockbackVel = _knockbackVel.Lerp(Vector2.Zero, MathF.Min(1f, dt * 12f));
        if (_knockbackVel.LengthSquared() < 16f)
            _knockbackVel = Vector2.Zero;

        Vector2 prevPos = GlobalPosition;
        Vector2 totalVel = _currentVel + sep + _knockbackVel;
        GlobalPosition += totalVel * dt;
        GlobalPosition = new Vector2(
            Mathf.Clamp(GlobalPosition.X, MinWalkX - 40f, MaxWalkX + 40f),
            Mathf.Clamp(GlobalPosition.Y, MinWalkY, MaxWalkY)
        );

        // 剥离击退后的真实主动位移速度，供朝向与动画状态机 100% 同步驱动！
        Vector2 actualStepVel = dt > 0.0001f ? ((GlobalPosition - prevPos) / dt) - _knockbackVel : Vector2.Zero;

        // ★ 太空步根治铁律：
        //   1. 正常移动/疾跑/包抄/后撤时，永远朝向【真实前进水平方向】；
        //   2. 只有站稳待机、冲锋前摇或攻击锁定时才面向玩家！
        if (!_inFullAttack && _hurtAnimTimer <= 0f && _chargeTelegraphTimer <= 0f && _meleeWindupTimer <= 0f && _rangedWindupTimer <= 0f)
        {
            if (_chargeActiveTimer > 0f)
            {
                SetFacingImmediate(_chargeDir.X >= 0f ? 1 : -1);
            }
            else if (MathF.Abs(actualStepVel.X) >= 12f && _currentVel.LengthSquared() >= 100f)
            {
                UpdateFacingFromVelocity(actualStepVel.X);
            }
            else if (_currentVel.LengthSquared() < 64f)
            {
                UpdateFacingTowardTarget(player.GlobalPosition.X - GlobalPosition.X);
            }
        }

        UpdateAnimationStateMachine(dt, actualStepVel, player);
        ApplyBodyTransform();
        UpdateTelegraphGlint();
    }

    private void StartFullAttack(float aimDirX, bool isRanged)
    {
        _inFullAttack = true;
        _fullAttackIsRanged = isRanged;
        _fullAttackTriggered = false;
        _attackFacing = aimDirX >= 0f ? 1 : -1;
        SetFacingImmediate(_attackFacing);
        _currentVel = Vector2.Zero;
        SwitchAnimState(EnemyAnimState.Attack, forceReset: true);
    }

    private void CancelFullAttack(bool releaseTokens = true)
    {
        _inFullAttack = false;
        _fullAttackTriggered = false;
        if (releaseTokens)
            TokenPool?.ReleaseAll(GetInstanceId());
    }

    private void TriggerFullAttackImpact(PlayerController player)
    {
        _fullAttackTriggered = true;
        _attackCooldown = Data.AttackCooldown;

        if (_fullAttackIsRanged)
        {
            FireEnemyProjectile(_attackFacing);
            TokenPool?.Release(GetInstanceId(), AttackTokenKind.Ranged);
            return;
        }

        // 千眼裂骸鞭魔：超长窄 Y 轴双骨鞭，释放 Ranged 令牌且不向前踏步
        if (Data.AiType == EnemyAiType.WhipFlayer)
        {
            AudioManager.Instance?.PlaySfx("knife", 0.06f, -4.5f);
            if (player != null && !player.IsDead)
            {
                Vector2 diff = player.GlobalPosition - GlobalPosition;
                float forwardDist = diff.X * _attackFacing;
                if (forwardDist >= 8f && forwardDist <= Data.AttackRange + 14f && MathF.Abs(diff.Y) <= 20f)
                {
                    Vector2 kb = new Vector2(_attackFacing, 0f) * 145f;
                    player.ReceiveHit(_scaledDamage, kb);
                }
            }
            TokenPool?.Release(GetInstanceId(), AttackTokenKind.Ranged);
            return;
        }

        // 吊钟苦刑徒：巨钟砸地重击，宽纵深判定 + 强击退 165f + 地面火星波
        if (Data.AiType == EnemyAiType.BellGuard)
        {
            GlobalPosition = new Vector2(
                Mathf.Clamp(GlobalPosition.X + _attackFacing * 6f, MinWalkX - 40f, MaxWalkX + 40f),
                GlobalPosition.Y
            );
            AudioManager.Instance?.PlaySfx("melee", 0.10f, -4f);
            if (player != null && !player.IsDead)
            {
                Vector2 diff = player.GlobalPosition - GlobalPosition;
                float forwardDist = diff.X * _attackFacing;
                if (forwardDist >= -14f && forwardDist <= Data.AttackRange + 16f && MathF.Abs(diff.Y) <= 30f)
                {
                    Vector2 kb = new Vector2(_attackFacing, 0f) * 165f;
                    player.ReceiveHit(_scaledDamage, kb);
                }
            }
            SpawnBellSlamShockwave();
            TokenPool?.Release(GetInstanceId(), AttackTokenKind.Melee);
            return;
        }

        // 衔火殉道笼：铁笼腾跃砸地热浪，前方扇形判定
        if (Data.AiType == EnemyAiType.VolatileCage)
        {
            GlobalPosition = new Vector2(
                Mathf.Clamp(GlobalPosition.X + _attackFacing * 6f, MinWalkX - 40f, MaxWalkX + 40f),
                GlobalPosition.Y
            );
            AudioManager.Instance?.PlaySfx("melee", 0.14f, -6f);
            if (player != null && !player.IsDead)
            {
                Vector2 diff = player.GlobalPosition - GlobalPosition;
                float forwardDist = diff.X * _attackFacing;
                if (forwardDist >= -16f && forwardDist <= Data.AttackRange + 12f && MathF.Abs(diff.Y) <= 26f)
                {
                    Vector2 kb = new Vector2(_attackFacing, 0f) * 125f;
                    player.ReceiveHit(_scaledDamage, kb);
                }
            }
            TokenPool?.Release(GetInstanceId(), AttackTokenKind.Melee);
            return;
        }

        // 血墓剑骸阔剑重劈轻探 5px；血月狂战魔大剑重斩保持 7px，并执行前方斩击判定
        float stepDist = Data.Id == "zombie_melee" ? 5f : 7f;
        GlobalPosition = new Vector2(
            Mathf.Clamp(GlobalPosition.X + _attackFacing * stepDist, MinWalkX - 40f, MaxWalkX + 40f),
            GlobalPosition.Y
        );
        AudioManager.Instance?.PlaySfx("melee", 0.14f, -7f);

        if (player != null && !player.IsDead)
        {
            Vector2 diff = player.GlobalPosition - GlobalPosition;
            float forwardDist = diff.X * _attackFacing;
            if (forwardDist >= -10f && forwardDist <= Data.AttackRange + 14f && MathF.Abs(diff.Y) <= 24f)
            {
                float knockbackForce = Data.Id == "zombie_melee" ? 115f : 135f;
                Vector2 kb = new Vector2(_attackFacing, 0f) * knockbackForce;
                player.ReceiveHit(_scaledDamage, kb);
            }
        }
        TokenPool?.Release(GetInstanceId(), AttackTokenKind.Melee);
    }

    private void SwitchAnimState(EnemyAnimState next, bool forceReset = false)
    {
        if (!forceReset && _animState == next) return;
        _animState = next;
        _animFrame = 0;
        _animTimer = 0f;
        var frames = GetFramesForState(next);
        if (frames != null && frames.Length > 0 && _bodySprite != null)
            _bodySprite.Texture = frames[0];
    }

    private Texture2D[] GetFramesForState(EnemyAnimState state)
    {
        return state switch
        {
            EnemyAnimState.Hurt when _hurtFrames != null && _hurtFrames.Length > 0 => _hurtFrames,
            EnemyAnimState.Attack when _attackFrames != null && _attackFrames.Length > 0 => _attackFrames,
            EnemyAnimState.Telegraph when _telegraphFrames != null && _telegraphFrames.Length > 0 => _telegraphFrames,
            EnemyAnimState.Charge when _chargeFrames != null && _chargeFrames.Length > 0 => _chargeFrames,
            EnemyAnimState.Idle when _idleFrames != null && _idleFrames.Length > 0 => _idleFrames,
            EnemyAnimState.Move => _walkFrames,
            _ => _idleFrames ?? _walkFrames
        };
    }

    private void UpdateAnimationStateMachine(float dt, Vector2 actualMoveVel, PlayerController player)
    {
        if (!_use32BitSprites)
        {
            if (actualMoveVel.LengthSquared() > 100f)
            {
                _animTimer += dt;
                if (_animTimer >= 0.18f)
                {
                    _animTimer = 0f;
                    _animFrame = 1 - _animFrame;
                    _bodySprite.Texture = PixelArtFactory.GetEnemyFrame(Data.Id, _animFrame);
                }
            }
            return;
        }

        // 飘浮系（死灵法师）柔和阴影微韵
        if (_isFloating)
        {
            _floatPhase += dt * 3.4f;
            float sh = 1.0f - MathF.Sin(_floatPhase) * 0.06f;
            _shadowSprite.Scale = new Vector2(sh * 0.94f, sh * 0.88f);
        }

        // 1. 决定目标动画状态（严格优先级：Hurt > Attack > Telegraph > Charge > Move > Idle）
        float moveSpeed = actualMoveVel.Length();
        bool isMoving = _currentVel.LengthSquared() >= 100f && moveSpeed >= 10f && _knockbackVel.LengthSquared() < 225f;

        EnemyAnimState desiredState;
        if (_hurtAnimTimer > 0f && _hurtFrames != null && _hurtFrames.Length > 0)
            desiredState = EnemyAnimState.Hurt;
        else if (_inFullAttack && _attackFrames != null && _attackFrames.Length > 0)
            desiredState = EnemyAnimState.Attack;
        else if (_chargeTelegraphTimer > 0f && _telegraphFrames != null && _telegraphFrames.Length > 0)
            desiredState = EnemyAnimState.Telegraph;
        else if (_chargeActiveTimer > 0f && _chargeFrames != null && _chargeFrames.Length > 0)
            desiredState = EnemyAnimState.Charge;
        else if (isMoving)
            desiredState = EnemyAnimState.Move;
        else
            desiredState = EnemyAnimState.Idle;

        SwitchAnimState(desiredState);

        var activeFrames = GetFramesForState(_animState);
        if (activeFrames == null || activeFrames.Length == 0) return;

        // 无独立 Idle 帧的怪（如旧骸骨、熔炉屠夫）站定不动时稳停 F0，绝不原地空转踏步！
        if (_animState == EnemyAnimState.Idle && (_idleFrames == null || _idleFrames.Length <= 1))
        {
            if (_animFrame != 0)
            {
                _animFrame = 0;
                _bodySprite.Texture = activeFrames[0];
            }
            return;
        }

        float interval = _animState switch
        {
            EnemyAnimState.Hurt => _hurtFrameInterval,
            EnemyAnimState.Attack => _attackFrameInterval,
            EnemyAnimState.Telegraph => 0.10f,
            EnemyAnimState.Charge => Data.Id == "hell_hound" ? 0.050f : 0.065f,
            EnemyAnimState.Idle => _idleFrameInterval,
            EnemyAnimState.Move => _walkFrameInterval / Mathf.Clamp(moveSpeed / MathF.Max(28f, Data.MoveSpeed), 0.38f, 1.45f),
            _ => 0.10f
        };

        _animTimer += dt;
        while (_animTimer >= interval)
        {
            _animTimer -= interval;

            if (_animState == EnemyAnimState.Attack)
            {
                if (_animFrame + 1 >= activeFrames.Length)
                {
                    if (!_fullAttackTriggered)
                        TriggerFullAttackImpact(player);
                    _inFullAttack = false;
                    _fullAttackTriggered = false;
                    SwitchAnimState(EnemyAnimState.Idle, forceReset: true);
                    break;
                }
                _animFrame++;
                _bodySprite.Texture = activeFrames[_animFrame];

                // 精准卡在爆发关键帧（Necro F8 星芒绽放 / NightBorne F9 巨幅 Smear 斩击）触发判定！
                if (!_fullAttackTriggered && _attackTriggerFrame >= 0 && _animFrame >= _attackTriggerFrame)
                    TriggerFullAttackImpact(player);
            }
            else if (_animState == EnemyAnimState.Hurt)
            {
                if (_animFrame + 1 < activeFrames.Length)
                {
                    _animFrame++;
                    _bodySprite.Texture = activeFrames[_animFrame];
                }
            }
            else
            {
                _animFrame = (_animFrame + 1) % activeFrames.Length;
                _bodySprite.Texture = activeFrames[_animFrame];
            }
        }
    }

    private void UpdateTelegraphGlint()
    {
        if (_telegraphGlint == null) return;

        if (_chargeTelegraphTimer > 0f)
        {
            _telegraphGlint.Visible = true;
            _telegraphGlint.Text = Data.IsBoss ? "!!" : "!";
            _telegraphGlint.AddThemeColorOverride("font_color", Data.IsBoss ? new Color("#ff3855") : new Color("#ff8a3d"));
        }
        else if (_inFullAttack && !_fullAttackTriggered)
        {
            _telegraphGlint.Visible = true;
            _telegraphGlint.Text = "!";
            _telegraphGlint.AddThemeColorOverride("font_color", _fullAttackIsRanged ? new Color("#ff5a6e") : new Color("#ffb833"));
        }
        else if (_rangedWindupTimer > 0f)
        {
            _telegraphGlint.Visible = true;
            _telegraphGlint.Text = "!";
            _telegraphGlint.AddThemeColorOverride("font_color", new Color("#ff5a6e"));
        }
        else if (_meleeWindupTimer > 0f)
        {
            _telegraphGlint.Visible = true;
            _telegraphGlint.Text = "!";
            _telegraphGlint.AddThemeColorOverride("font_color", new Color("#ffd447"));
        }
        else
        {
            _telegraphGlint.Visible = false;
        }
    }

    private Color GetIdleTint()
    {
        if (_bossPhaseTwo)
            return new Color(1.22f, 0.88f, 0.82f, 1f);
        return _baseTint;
    }

    private bool TryAcquireAttackToken(AttackTokenKind kind, float leaseSeconds)
    {
        if (TokenPool == null) return true;
        return TokenPool.TryAcquire(GetInstanceId(), kind, leaseSeconds);
    }

    private Vector2 ComputeFlankOrbitVelocity(PlayerController player, float dt, float desiredDistX, float speedScale)
    {
        _flankPhase += dt * 1.65f;
        float targetX = player.GlobalPosition.X + _flankSide * desiredDistX;
        if (targetX < MinWalkX + 24f || targetX > MaxWalkX - 24f)
            targetX = player.GlobalPosition.X - _flankSide * desiredDistX;

        float bobY = MathF.Sin(_flankPhase) * 24f;
        float targetY = Mathf.Clamp(player.GlobalPosition.Y + _flankYOffset + bobY, MinWalkY + 10f, MaxWalkY - 10f);
        Vector2 toAnchor = new Vector2(targetX - GlobalPosition.X, targetY - GlobalPosition.Y);

        // 到达侧翼埋伏点后允许稳步缓停待机，不再原地小幅来回鬼畜磨步
        if (toAnchor.LengthSquared() < 196f)
            return Vector2.Zero;

        Vector2 dir = toAnchor.Normalized();
        return new Vector2(dir.X * Data.MoveSpeed * speedScale, dir.Y * Data.MoveSpeed * speedScale * 0.80f);
    }

    private Vector2 ComputeMeleeAi(PlayerController player, float dt)
    {
        Vector2 diff = player.GlobalPosition - GlobalPosition;

        // 1. 无完整手绘攻击帧的怪（如旧骸骨、熔炉屠夫平 A）走简洁严肃的前摇 -> 挥砍流程（无果冻变形）
        if (_meleeWindupTimer > 0f)
        {
            _meleeWindupTimer -= dt;
            float strikeDir = diff.X >= 0f ? 1f : -1f;
            UpdateFacingTowardTarget(diff.X, force: true);
            if (_hurtFlashTimer <= 0f)
                _bodySprite.Modulate = new Color(1.40f, 0.96f, 0.88f, 1f);

            if (_meleeWindupTimer <= 0f)
            {
                if (_hurtFlashTimer <= 0f) _bodySprite.Modulate = GetIdleTint();
                _attackCooldown = Data.AttackCooldown;

                // 踏步前探一点点距离，干脆利落
                GlobalPosition = new Vector2(
                    Mathf.Clamp(GlobalPosition.X + strikeDir * (Data.IsBoss ? 9f : 6f), MinWalkX - 40f, MaxWalkX + 40f),
                    GlobalPosition.Y
                );
                SpawnEnemyClawArc(strikeDir);

                if (MathF.Abs(diff.X) <= Data.AttackRange + 14f && MathF.Abs(diff.Y) <= 22f)
                {
                    Vector2 kb = new Vector2(strikeDir, 0f) * 110f;
                    player.ReceiveHit(_scaledDamage, kb);
                }
                TokenPool?.Release(GetInstanceId(), AttackTokenKind.Melee);
            }
            return Vector2.Zero;
        }

        // 2. Boss 豁免普通近战令牌，小怪须抢占 Melee 令牌才贴身进攻
        bool hasSlot = Data.IsBoss || TokenPool == null || TokenPool.HasToken(GetInstanceId(), AttackTokenKind.Melee);
        float absX = MathF.Abs(diff.X);
        float absY = MathF.Abs(diff.Y);

        if (!hasSlot && _attackCooldown <= 0f && _tokenRetryTimer <= 0f && absX <= 160f)
        {
            hasSlot = TryAcquireAttackToken(AttackTokenKind.Melee, 1.35f);
            if (!hasSlot)
                _tokenRetryTimer = 0.22f;
        }

        if (!hasSlot)
            return ComputeFlankOrbitVelocity(player, dt, desiredDistX: 94f, speedScale: 0.78f);

        if (absX <= Data.AttackRange && absY <= 18f)
        {
            UpdateFacingTowardTarget(diff.X, force: true);
            if (_attackCooldown <= 0f)
            {
                if (_hasFullAttackAnim)
                {
                    if (!Data.IsBoss)
                        TryAcquireAttackToken(AttackTokenKind.Melee, 1.0f);
                    StartFullAttack(diff.X, isRanged: false);
                }
                else
                {
                    _meleeWindupTimer = Data.IsBoss ? 0.24f : 0.21f;
                    if (!Data.IsBoss)
                        TryAcquireAttackToken(AttackTokenKind.Melee, 0.85f);
                }
            }
            return Vector2.Zero;
        }

        float moveSpeed = _bossPhaseTwo ? Data.MoveSpeed * 1.16f : Data.MoveSpeed;
        Vector2 dir = new Vector2(diff.X, diff.Y * 1.15f).Normalized();
        return new Vector2(dir.X * moveSpeed, dir.Y * moveSpeed * 0.78f);
    }

    private void SpawnEnemyClawArc(float dirX)
    {
        if (CombatRoot == null) return;
        Vector2 origin = GlobalPosition + new Vector2(dirX * (Data.IsBoss ? 24f : 16f), _hitCenterY);
        float len = Data.IsBoss ? 26f : 17f;
        for (int i = 0; i < 2; i++)
        {
            var slash = new ColorRect
            {
                Size = new Vector2(len - i * 4f, i == 0 ? 4f : 2f),
                PivotOffset = new Vector2((len - i * 4f) * 0.5f, 2f),
                Position = origin + new Vector2(-len * 0.5f, (i - 0.5f) * 6f),
                RotationDegrees = dirX * (-28f + i * 16f),
                Color = i == 0 ? new Color("#ff4d6d", 0.92f) : new Color("#fff0cc", 0.90f),
                ZIndex = 92
            };
            CombatRoot.AddChild(slash);
            var tw = slash.CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(slash, "position:x", slash.Position.X + dirX * 12f, 0.14f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(slash, "scale", new Vector2(1.35f, 0.35f), 0.14f);
            tw.TweenProperty(slash, "modulate:a", 0f, 0.15f);
            tw.Chain().TweenCallback(Callable.From(() => slash.QueueFree()));
        }
    }

    private Vector2 ComputeRangedAi(PlayerController player, float dt)
    {
        Vector2 diff = player.GlobalPosition - GlobalPosition;

        // 兼容回退分支（若无完整施法帧才走旧计时前摇）
        if (_rangedWindupTimer > 0f)
        {
            _rangedWindupTimer -= dt;
            UpdateFacingTowardTarget(diff.X, force: true);
            if (_hurtFlashTimer <= 0f)
            {
                float pulse = 0.5f + 0.5f * MathF.Sin(_rangedWindupTimer * 30f);
                _bodySprite.Modulate = new Color(1.35f + 0.30f * pulse, 0.92f, 0.94f, 1f);
            }
            if (_rangedWindupTimer <= 0f)
            {
                if (_hurtFlashTimer <= 0f) _bodySprite.Modulate = GetIdleTint();
                _attackCooldown = Data.AttackCooldown;
                FireEnemyProjectile(_rangedAimDir);
                TokenPool?.Release(GetInstanceId(), AttackTokenKind.Ranged);
            }
            return Vector2.Zero;
        }

        float absX = MathF.Abs(diff.X);
        float absY = MathF.Abs(diff.Y);

        // 满足射程、纵深与冷却时：停步转身面向玩家，启动 13 帧高举法杖猩红十字星芒施法！
        bool canTryShoot = absX <= Data.AttackRange + 24f && absX >= 58f && absY <= 24f && _attackCooldown <= 0f && _tokenRetryTimer <= 0f;
        if (canTryShoot)
        {
            if (TryAcquireAttackToken(AttackTokenKind.Ranged, 1.15f))
            {
                if (_hasFullAttackAnim)
                {
                    StartFullAttack(diff.X, isRanged: true);
                }
                else
                {
                    _rangedWindupTimer = 0.28f;
                    _rangedAimDir = diff.X >= 0f ? 1f : -1f;
                }
                return Vector2.Zero;
            }
            _tokenRetryTimer = 0.28f;
        }

        // 走位决策：靠近安全输出带（退避时朝向移动方向飘走，绝不倒滑太空步！）
        Vector2 move = Vector2.Zero;
        if (absX < 108f)
            move.X = -MathF.Sign(diff.X == 0f ? 1f : diff.X) * Data.MoveSpeed * 0.96f;
        else if (absX > Data.AttackRange - 12f)
            move.X = MathF.Sign(diff.X) * Data.MoveSpeed;

        if (absY > 16f && _attackCooldown <= 0.55f)
            move.Y = MathF.Sign(diff.Y) * Data.MoveSpeed * 0.74f;
        else if (MathF.Abs(move.X) < 1f && absY > 28f)
            move.Y = MathF.Sign(diff.Y) * Data.MoveSpeed * 0.58f;

        return move;
    }

    private Vector2 ComputeEliteAi(PlayerController player, float dt)
    {
        Vector2 diff = player.GlobalPosition - GlobalPosition;

        if (_chargeTelegraphTimer > 0f)
        {
            _chargeTelegraphTimer -= dt;
            UpdateFacingTowardTarget(diff.X, force: true);
            if (_hurtFlashTimer <= 0f)
            {
                float pulse = 0.5f + 0.5f * MathF.Sin(_chargeTelegraphTimer * 28f);
                _bodySprite.Modulate = new Color(1.26f + 0.34f * pulse, 1.00f + 0.16f * pulse, 0.88f, 1f);
            }
            if (_chargeTelegraphTimer <= 0f)
            {
                if (_hurtFlashTimer <= 0f) _bodySprite.Modulate = GetIdleTint();
                _chargeActiveTimer = _bossPhaseTwo ? 0.72f : 0.65f;
                _chargeDustTimer = 0f;
                _chargeDir = new Vector2(diff.X >= 0f ? 1f : -1f, Mathf.Clamp(diff.Y * 0.008f, -0.32f, 0.32f)).Normalized();
                SetFacingImmediate(_chargeDir.X >= 0f ? 1 : -1);
            }
            return Vector2.Zero;
        }

        if (_chargeActiveTimer > 0f)
        {
            _chargeActiveTimer -= dt;
            SetFacingImmediate(_chargeDir.X >= 0f ? 1 : -1);
            _chargeDustTimer -= dt;
            if (_chargeDustTimer <= 0f)
            {
                _chargeDustTimer = 0.075f;
                SpawnChargeDust(_chargeDir.X);
            }
            if (MathF.Abs(diff.X) <= 34f && MathF.Abs(diff.Y) <= 22f && _attackCooldown <= 0f)
            {
                _attackCooldown = 0.75f;
                int chargeDmg = Math.Max(2, _scaledDamage + 1);
                player.ReceiveHit(chargeDmg, _chargeDir * 170f);
            }
            if (_chargeActiveTimer <= 0f)
            {
                if (_bossPhaseTwo)
                    FireBossOverloadBurst(_chargeDir);
                if (_bossPressureClaimed)
                {
                    _bossPressureClaimed = false;
                    TokenPool?.SetBossPressure(false);
                }
            }
            float speedMult = _bossPhaseTwo ? 2.95f : 2.65f;
            return _chargeDir * (Data.MoveSpeed * speedMult);
        }

        _chargeCooldown -= dt;
        if (_chargeCooldown <= 0f && MathF.Abs(diff.X) > 72f && MathF.Abs(diff.Y) < 48f)
        {
            _chargeCooldown = _bossPhaseTwo ? 2.75f : 4.0f;
            _chargeTelegraphTimer = _bossPhaseTwo ? 0.48f : 0.56f;
            UpdateFacingTowardTarget(diff.X, force: true);
            if (!_bossPressureClaimed)
            {
                _bossPressureClaimed = true;
                TokenPool?.SetBossPressure(true);
            }
            return Vector2.Zero;
        }

        return ComputeMeleeAi(player, dt);
    }

    /// <summary>
    /// 血月狂战魔（NightBorne）专属高速斩击 AI：
    /// 取消旧版冥犬的抛物线跳扑与果冻压扁，改为「贴地疾跑突袭逼近 -> 瞬间刹车切入 12 帧巨幅 Smear 大剑劈斩」！
    /// </summary>
    private Vector2 ComputeFastStrikerAi(PlayerController player, float dt)
    {
        Vector2 diff = player.GlobalPosition - GlobalPosition;

        if (_chargeTelegraphTimer > 0f)
        {
            _chargeTelegraphTimer -= dt;
            UpdateFacingTowardTarget(diff.X, force: true);
            if (_hurtFlashTimer <= 0f)
                _bodySprite.Modulate = new Color(1.38f, 0.90f, 0.84f, 1f);

            if (_chargeTelegraphTimer <= 0f)
            {
                if (_hurtFlashTimer <= 0f) _bodySprite.Modulate = GetIdleTint();
                _chargeActiveTimer = 0.42f;
                _chargeDustTimer = 0f;
                _chargeDir = new Vector2(diff.X >= 0f ? 1f : -1f, Mathf.Clamp(diff.Y * 0.014f, -0.40f, 0.40f)).Normalized();
                SetFacingImmediate(_chargeDir.X >= 0f ? 1 : -1);
                SpawnChargeDust(_chargeDir.X);
            }
            return Vector2.Zero;
        }

        if (_chargeActiveTimer > 0f)
        {
            _chargeActiveTimer -= dt;
            SetFacingImmediate(_chargeDir.X >= 0f ? 1 : -1);
            _chargeDustTimer -= dt;
            if (_chargeDustTimer <= 0f)
            {
                _chargeDustTimer = 0.085f;
                SpawnChargeDust(_chargeDir.X);
            }

            // 疾跑突进一旦切入大剑斩击范围，立刻急停拔剑斩出巨幅 Smear 月牙斩！
            if (MathF.Abs(diff.X) <= Data.AttackRange + 4f && MathF.Abs(diff.Y) <= 22f)
            {
                _chargeActiveTimer = 0f;
                if (_hasFullAttackAnim)
                {
                    StartFullAttack(diff.X, isRanged: false);
                    return Vector2.Zero;
                }
            }

            if (_chargeActiveTimer <= 0f)
                TokenPool?.Release(GetInstanceId(), AttackTokenKind.Melee);

            return _chargeDir * (Data.MoveSpeed * 2.05f);
        }

        _chargeCooldown -= dt;
        float absX = MathF.Abs(diff.X);
        if (_chargeCooldown <= 0f && _tokenRetryTimer <= 0f && absX >= 74f && absX <= 190f && MathF.Abs(diff.Y) < 42f)
        {
            if (TryAcquireAttackToken(AttackTokenKind.Melee, 1.35f))
            {
                _chargeCooldown = 2.60f;
                _chargeTelegraphTimer = 0.22f;
                UpdateFacingTowardTarget(diff.X, force: true);
                return Vector2.Zero;
            }
            _tokenRetryTimer = 0.25f;
            return ComputeFlankOrbitVelocity(player, dt, desiredDistX: 118f, speedScale: 0.90f);
        }

        return ComputeMeleeAi(player, dt);
    }

    /// <summary>
    /// 吊钟苦刑徒专属 AI：稳健近战压迫，持 Melee 令牌进入攻击距离后砸下 14 帧完整巨钟重击。
    /// </summary>
    private Vector2 ComputeBellGuardAi(PlayerController player, float dt)
    {
        if (!_hasFullAttackAnim)
            return ComputeMeleeAi(player, dt);

        Vector2 diff = player.GlobalPosition - GlobalPosition;
        float absX = MathF.Abs(diff.X);
        float absY = MathF.Abs(diff.Y);

        bool hasSlot = Data.IsBoss || TokenPool == null || TokenPool.HasToken(GetInstanceId(), AttackTokenKind.Melee);
        if (!hasSlot && _attackCooldown <= 0f && _tokenRetryTimer <= 0f && absX <= 160f)
        {
            hasSlot = TryAcquireAttackToken(AttackTokenKind.Melee, 1.35f);
            if (!hasSlot)
                _tokenRetryTimer = 0.22f;
        }
        if (!hasSlot)
            return ComputeFlankOrbitVelocity(player, dt, desiredDistX: 98f, speedScale: 0.72f);

        if (absX <= Data.AttackRange && absY <= 22f)
        {
            UpdateFacingTowardTarget(diff.X, force: true);
            if (_attackCooldown <= 0f)
            {
                TryAcquireAttackToken(AttackTokenKind.Melee, 1.05f);
                StartFullAttack(diff.X, isRanged: false);
            }
            return Vector2.Zero;
        }

        Vector2 dir = new Vector2(diff.X, diff.Y * 1.15f).Normalized();
        return new Vector2(dir.X * Data.MoveSpeed, dir.Y * Data.MoveSpeed * 0.74f);
    }

    /// <summary>
    /// 衔火殉道笼专属 AI：四足高速蛛奔压近；无 Melee 令牌时绕翼高速逼近，
    /// 进入攻击距离后切入 12 帧铁笼腾跃砸地。
    /// </summary>
    private Vector2 ComputeVolatileCageAi(PlayerController player, float dt)
    {
        if (!_hasFullAttackAnim)
            return ComputeMeleeAi(player, dt);

        Vector2 diff = player.GlobalPosition - GlobalPosition;
        float absX = MathF.Abs(diff.X);
        float absY = MathF.Abs(diff.Y);

        bool hasSlot = Data.IsBoss || TokenPool == null || TokenPool.HasToken(GetInstanceId(), AttackTokenKind.Melee);
        if (!hasSlot && _attackCooldown <= 0f && _tokenRetryTimer <= 0f && absX <= 180f)
        {
            hasSlot = TryAcquireAttackToken(AttackTokenKind.Melee, 1.35f);
            if (!hasSlot)
                _tokenRetryTimer = 0.18f;
        }
        if (!hasSlot)
            return ComputeFlankOrbitVelocity(player, dt, desiredDistX: 76f, speedScale: 1.05f);

        if (absX <= Data.AttackRange && absY <= 22f)
        {
            UpdateFacingTowardTarget(diff.X, force: true);
            if (_attackCooldown <= 0f)
            {
                TryAcquireAttackToken(AttackTokenKind.Melee, 1.0f);
                StartFullAttack(diff.X, isRanged: false);
            }
            return Vector2.Zero;
        }

        Vector2 dir = new Vector2(diff.X, diff.Y * 1.15f).Normalized();
        return new Vector2(dir.X * Data.MoveSpeed, dir.Y * Data.MoveSpeed * 0.86f);
    }

    /// <summary>
    /// 千眼裂骸鞭魔专属 AI：保持 64..104px 中距游走；过近时转身飘走（绝不倒走太空步），
    /// 过远时向前飘近；在 42..AttackRange+8 射程窗抢到 Ranged 令牌后施放 14 帧跨屏骨鞭。
    /// </summary>
    private Vector2 ComputeWhipFlayerAi(PlayerController player, float dt)
    {
        if (!_hasFullAttackAnim)
            return ComputeMeleeAi(player, dt);

        Vector2 diff = player.GlobalPosition - GlobalPosition;
        float absX = MathF.Abs(diff.X);
        float absY = MathF.Abs(diff.Y);

        if (absX >= 42f && absX <= Data.AttackRange + 8f && absY <= 22f && _attackCooldown <= 0f && _tokenRetryTimer <= 0f)
        {
            if (TryAcquireAttackToken(AttackTokenKind.Ranged, 1.35f))
            {
                UpdateFacingTowardTarget(diff.X, force: true);
                StartFullAttack(diff.X, isRanged: false);
                return Vector2.Zero;
            }
            _tokenRetryTimer = 0.26f;
        }

        // 贴得过近：朝远离玩家的方向移动，朝向由真实移动速度驱动而自然转身
        if (absX < 56f)
        {
            float awayDir = diff.X >= 0f ? -1f : 1f;
            float yDrift = MathF.Abs(diff.Y) > 16f ? MathF.Sign(diff.Y) * Data.MoveSpeed * 0.35f : 0f;
            return new Vector2(awayDir * Data.MoveSpeed, yDrift);
        }

        Vector2 move = Vector2.Zero;
        if (absX > 104f)
            move.X = MathF.Sign(diff.X) * Data.MoveSpeed;
        else if (absX < 64f)
            move.X = (diff.X >= 0f ? -1f : 1f) * Data.MoveSpeed * 0.55f;
        if (absY > 12f)
            move.Y = MathF.Sign(diff.Y) * Data.MoveSpeed * (absX > 104f ? 0.80f : 0.55f);
        return move;
    }

    // ==================== 守棺苦行王（双形态 6 技能） ====================
    private Texture2D[] ResolveBossFrames(Texture2D[] primary, params Texture2D[][] fallbacks)
    {
        if (primary != null && primary.Length > 0) return primary;
        if (fallbacks != null)
        {
            foreach (Texture2D[] f in fallbacks)
            {
                if (f != null && f.Length > 0) return f;
            }
        }
        if (_walkFrames != null && _walkFrames.Length > 0) return _walkFrames;
        return _idleFrames;
    }

    private void SetBossAnimation(string key, Texture2D[] primary, float interval, bool loop, params Texture2D[][] fallbacks)
    {
        if (_bossAnimName == key && _bossActiveFrames != null && _bossActiveFrames.Length > 0)
            return;
        _bossAnimName = key;
        _bossActiveFrames = ResolveBossFrames(primary, fallbacks);
        _bossAnimFrame = 0;
        _bossAnimTimer = 0f;
        _bossFrameInterval = MathF.Max(0.02f, interval);
        _bossAnimLoop = loop;
        if (_bossActiveFrames != null && _bossActiveFrames.Length > 0 && _bodySprite != null)
            _bodySprite.Texture = _bossActiveFrames[0];
    }

    private void PlayBossIdle()
    {
        if (_bossPhaseTwo)
            SetBossAnimation("p2_idle", _p2IdleFrames, 0.105f, true, _p1IdleFrames);
        else
            SetBossAnimation("p1_idle", _p1IdleFrames, 0.115f, true, _walkFrames);
    }

    private void AdvanceBossAnimation(float dt)
    {
        if (_bossActiveFrames == null || _bossActiveFrames.Length == 0 || _bodySprite == null)
            return;
        _bossAnimTimer += dt;
        float interval = MathF.Max(0.02f, _bossFrameInterval);
        while (_bossAnimTimer >= interval)
        {
            _bossAnimTimer -= interval;
            if (_bossAnimFrame + 1 < _bossActiveFrames.Length)
            {
                _bossAnimFrame++;
            }
            else if (_bossAnimLoop)
            {
                _bossAnimFrame = 0;
            }
            else
            {
                _bossAnimTimer = 0f;
                break;
            }
            _bodySprite.Texture = _bossActiveFrames[_bossAnimFrame];
        }
    }

    private void UpdateCoffinKingBoss(float dt)
    {
        if (_spawnEmergeTimer > 0f) _spawnEmergeTimer = MathF.Max(0f, _spawnEmergeTimer - dt);
        if (_hitShakeTimer > 0f) _hitShakeTimer = MathF.Max(0f, _hitShakeTimer - dt);
        if (_hurtFlashTimer > 0f)
        {
            _hurtFlashTimer -= dt;
            if (_hurtFlashTimer <= 0f) _bodySprite.Modulate = GetIdleTint();
        }
        _knockbackVel = Vector2.Zero;

        PlayerController player = FindPlayer();
        Vector2 desiredVel = ComputeBossCoffinKingAi(player, dt);
        float blend = desiredVel.LengthSquared() < 1f ? 15f : 9.5f;
        _currentVel = _currentVel.Lerp(desiredVel, MathF.Min(1f, dt * blend));
        if (desiredVel.LengthSquared() < 1f && _currentVel.LengthSquared() < 36f)
            _currentVel = Vector2.Zero;
        if (_bossAction == CoffinBossAction.P1Break || _bossTransitionTimer > 0f)
            _currentVel = Vector2.Zero;

        GlobalPosition += _currentVel * dt;
        GlobalPosition = new Vector2(
            Mathf.Clamp(GlobalPosition.X, MinWalkX - 40f, MaxWalkX + 40f),
            Mathf.Clamp(GlobalPosition.Y, MinWalkY, MaxWalkY)
        );

        AdvanceBossAnimation(dt);
        ApplyBodyTransform();
        UpdateBossTelegraphGlint();
    }

    private void UpdateBossTelegraphGlint()
    {
        if (_telegraphGlint == null) return;
        bool warn = _bossAction == CoffinBossAction.P1ChargeWarn || _bossAction == CoffinBossAction.P2BeamCharge;
        _telegraphGlint.Visible = warn;
        if (warn)
        {
            _telegraphGlint.Text = _bossAction == CoffinBossAction.P2BeamCharge ? "!!" : "!";
            _telegraphGlint.AddThemeColorOverride("font_color", _bossAction == CoffinBossAction.P2BeamCharge ? new Color("#ff3855") : new Color("#ffd447"));
        }
    }

    private Vector2 ComputeBossCoffinKingAi(PlayerController player, float dt)
    {
        if (Data.AiType != EnemyAiType.CoffinKingBoss)
            return Vector2.Zero;

        // 50% 爆甲锁血演出：锁站位、无敌、1.0s 内于 0.55s 召唤独立浮游炮台
        if (_bossTransitionTimer > 0f)
        {
            _bossAction = CoffinBossAction.P1Break;
            _bossActionTimer += dt;
            _bossTransitionTimer = MathF.Max(0f, _bossTransitionTimer - dt);
            if (!_bossTransitionSummoned && _bossActionTimer >= 0.55f)
            {
                _bossTransitionSummoned = true;
                SummonBossCoffinTurret();
            }
            if (_bossTransitionTimer <= 0f)
                FinishCoffinKingPhaseTwoTransition();
            return Vector2.Zero;
        }

        if (player == null || player.IsDead)
        {
            if (_activeChestBeam != null && IsInstanceValid(_activeChestBeam))
            {
                _activeChestBeam.ForceAbort();
                _activeChestBeam = null;
            }
            if (_bossAction != CoffinBossAction.None)
            {
                _bossAction = CoffinBossAction.None;
                _bossActionTimer = 0f;
                _bossActionHits = 0;
                PlayBossIdle();
            }
            return Vector2.Zero;
        }

        if (!_bossPhaseTwo)
        {
            if (_bossSlamCooldown > 0f) _bossSlamCooldown = MathF.Max(0f, _bossSlamCooldown - dt);
            if (_bossChargeCooldown > 0f) _bossChargeCooldown = MathF.Max(0f, _bossChargeCooldown - dt);
        }
        else
        {
            if (_bossLashCooldown > 0f) _bossLashCooldown = MathF.Max(0f, _bossLashCooldown - dt);
            if (_bossBeamCooldown > 0f) _bossBeamCooldown = MathF.Max(0f, _bossBeamCooldown - dt);
        }

        if (_bossAction != CoffinBossAction.None)
            return ContinueCoffinBossAction(player, dt);

        return _bossPhaseTwo ? ComputeCoffinP2Idle(player, dt) : ComputeCoffinP1Idle(player, dt);
    }

    private Vector2 ComputeCoffinP1Idle(PlayerController player, float dt)
    {
        Vector2 diff = player.GlobalPosition - GlobalPosition;
        float absX = MathF.Abs(diff.X);
        float absY = MathF.Abs(diff.Y);
        bool canCleave = absX <= 86f && absY <= 28f;
        bool canSlam = _bossSlamCooldown <= 0f && absX <= 128f && absY <= 44f;
        bool canCharge = _bossChargeCooldown <= 0f && absX > 112f && absY < 56f;

        if (canSlam && _bossLastSkill != 1) { StartBossP1Slam(diff.X); return Vector2.Zero; }
        if (canCleave && _bossLastSkill != 0) { StartBossP1Cleave(diff.X); return Vector2.Zero; }
        if (canCharge && _bossLastSkill != 2) { StartBossP1ChargeWarn(diff.X); return Vector2.Zero; }
        if (canSlam) { StartBossP1Slam(diff.X); return Vector2.Zero; }
        if (canCleave) { StartBossP1Cleave(diff.X); return Vector2.Zero; }
        if (canCharge) { StartBossP1ChargeWarn(diff.X); return Vector2.Zero; }

        if (absX <= 86f && absY <= 28f)
        {
            SetFacingImmediate(diff.X >= 0f ? 1 : -1);
            PlayBossIdle();
            return Vector2.Zero;
        }

        if (MathF.Abs(diff.X) > 4f) SetFacingImmediate(diff.X >= 0f ? 1 : -1);
        Vector2 dir = new Vector2(diff.X, diff.Y * 1.15f).Normalized();
        SetBossAnimation("p1_walk", _p1WalkFrames, 0.105f, true, _p1IdleFrames);
        return new Vector2(dir.X * Data.MoveSpeed, dir.Y * Data.MoveSpeed * 0.78f);
    }

    private Vector2 ComputeCoffinP2Idle(PlayerController player, float dt)
    {
        Vector2 diff = player.GlobalPosition - GlobalPosition;
        float absX = MathF.Abs(diff.X);
        float absY = MathF.Abs(diff.Y);

        // 胸炮冷却归零：先微调 Y 对准 X 轴，absY<=58 后锁向开炮
        if (_bossBeamCooldown <= 0f)
        {
            if (absY > 58f)
            {
                if (MathF.Abs(diff.X) > 4f) SetFacingImmediate(diff.X >= 0f ? 1 : -1);
                SetBossAnimation("p2_move", _p2MoveFrames, 0.092f, true, _p2IdleFrames);
                float dxMove = Mathf.Clamp(diff.X / 140f, -1f, 1f) * Data.MoveSpeed * 0.65f;
                return new Vector2(dxMove, MathF.Sign(diff.Y) * Data.MoveSpeed * 1.15f);
            }
            StartBossP2Beam(diff.X);
            return Vector2.Zero;
        }

        if (absX <= 98f && absY <= 32f && _bossLashCooldown <= 0f)
        {
            StartBossP2Lash(diff.X);
            return Vector2.Zero;
        }

        if (MathF.Abs(diff.X) > 4f) SetFacingImmediate(diff.X >= 0f ? 1 : -1);
        if (diff.LengthSquared() <= 3600f)
        {
            PlayBossIdle();
            return Vector2.Zero;
        }
        Vector2 dir = new Vector2(diff.X, diff.Y * 1.15f).Normalized();
        SetBossAnimation("p2_move", _p2MoveFrames, 0.092f, true, _p2IdleFrames);
        return new Vector2(dir.X * Data.MoveSpeed * 1.18f, dir.Y * Data.MoveSpeed * 0.86f);
    }

    private Vector2 ContinueCoffinBossAction(PlayerController player, float dt)
    {
        _bossActionTimer += dt;
        switch (_bossAction)
        {
            case CoffinBossAction.P1Cleave:
            {
                if (_bossActionHits == 0 && _bossActionTimer >= 7f * 0.062f)
                {
                    _bossActionHits = 1;
                    Vector2 diff = player.GlobalPosition - GlobalPosition;
                    float forward = diff.X * _attackFacing;
                    if (forward >= -12f && forward <= 102f && MathF.Abs(diff.Y) <= 34f)
                        player.ReceiveHit(_scaledDamage, new Vector2(_attackFacing, 0f) * 175f);
                    Camera?.AddShake(3.8f);
                    AudioManager.Instance?.PlaySfx("melee", 0.08f, -2f);
                    SpawnBossArcSparks(new Color("#ff3b5c"), new Color("#ffd447"), 24f, 108f, 16);
                }
                if (_bossActionTimer >= 12f * 0.062f) FinishBossAction();
                return Vector2.Zero;
            }
            case CoffinBossAction.P1Slam:
            {
                if (_bossActionHits == 0 && _bossActionTimer >= 7f * 0.066f)
                {
                    _bossActionHits = 1;
                    Vector2 diff = player.GlobalPosition - GlobalPosition;
                    float forward = diff.X * _attackFacing;
                    if (forward >= 0f && forward <= 92f && MathF.Abs(diff.Y) <= 36f)
                        player.ReceiveHit(Math.Max(2, _scaledDamage + 1), new Vector2(_attackFacing, 0f) * 145f);
                    Camera?.AddShake(6.2f);
                    AudioManager.Instance?.PlaySfx("crit_melee", 0.05f, -3f);
                    SpawnBossGroundSlamRift();
                    SpawnBossEmberWaves();
                }
                if (_bossActionTimer >= 12f * 0.066f) FinishBossAction();
                return Vector2.Zero;
            }
            case CoffinBossAction.P1ChargeWarn:
            {
                if (_bossActionTimer >= 0.52f)
                {
                    _bossAction = CoffinBossAction.P1ChargeDash;
                    _bossActionTimer = 0f;
                    _bossActionHits = 0;
                    _chargeDustTimer = 0f;
                    SetBossAnimation("p1_charge", _p1ChargeFrames, 0.075f, true, _p1WalkFrames, _p1IdleFrames);
                }
                return Vector2.Zero;
            }
            case CoffinBossAction.P1ChargeDash:
            {
                _chargeDustTimer -= dt;
                if (_chargeDustTimer <= 0f)
                {
                    _chargeDustTimer = 0.055f;
                    SpawnBossChargeTrail();
                }
                if (_bossActionHits == 0)
                {
                    Vector2 diff = player.GlobalPosition - GlobalPosition;
                    float forward = diff.X * _attackFacing;
                    if (forward >= -10f && forward <= 32f && MathF.Abs(diff.Y) <= 28f)
                    {
                        _bossActionHits = 1;
                        player.ReceiveHit(Math.Max(2, _scaledDamage + 1), new Vector2(_attackFacing, 0f) * 180f);
                        Camera?.AddShake(4.8f);
                        AudioManager.Instance?.PlaySfx("crit_melee", 0.06f, -3f);
                        SpawnBossArcSparks(new Color("#ff7a24"), new Color("#ffd447"), 8f, 54f, 10);
                    }
                }
                if (_bossActionTimer >= 0.68f)
                {
                    FinishBossAction();
                    return Vector2.Zero;
                }
                return new Vector2(_attackFacing * Data.MoveSpeed * 4.3f, 0f);
            }
            case CoffinBossAction.P2Lash:
            {
                if (_bossActionHits == 0 && _bossActionTimer >= 6f * 0.056f)
                {
                    _bossActionHits = 1;
                    DoBossP2LashHit(player, finisher: false);
                }
                if (_bossActionHits == 1 && _bossActionTimer >= 9f * 0.056f)
                {
                    _bossActionHits = 2;
                    DoBossP2LashHit(player, finisher: true);
                }
                if (_bossActionTimer >= 12f * 0.056f) FinishBossAction();
                return Vector2.Zero;
            }
            case CoffinBossAction.P2BeamCharge:
            {
                if (_bossActionTimer >= 1.15f)
                {
                    _bossAction = CoffinBossAction.P2BeamFire;
                    _bossActionTimer = 0f;
                    SetBossAnimation("p2_beam_fire", _p2BeamFireFrames, 0.065f, true, _p2IdleFrames);
                }
                return Vector2.Zero;
            }
            case CoffinBossAction.P2BeamFire:
            {
                if (_bossActionTimer >= 1.15f)
                {
                    _bossAction = CoffinBossAction.P2Recover;
                    _bossActionTimer = 0f;
                    SetBossAnimation("p2_recover", _p2IdleFrames, 0.105f, true, _p1IdleFrames);
                }
                return Vector2.Zero;
            }
            case CoffinBossAction.P2Recover:
            {
                if (_bossActionTimer >= 0.55f) FinishBossAction();
                return Vector2.Zero;
            }
            case CoffinBossAction.P1Break:
            default:
                return Vector2.Zero;
        }
    }

    private void DoBossP2LashHit(PlayerController player, bool finisher)
    {
        Vector2 diff = player.GlobalPosition - GlobalPosition;
        float forward = diff.X * _attackFacing;
        if (forward >= -14f && forward <= 112f && MathF.Abs(diff.Y) <= 36f)
        {
            float force = finisher ? 165f : 82f;
            player.ReceiveHit(_scaledDamage, new Vector2(_attackFacing, 0f) * force);
        }
        Camera?.AddShake(finisher ? 4.6f : 2.2f);
        AudioManager.Instance?.PlaySfx(finisher ? "crit_melee" : "knife", 0.06f, finisher ? -3f : -4f);
        SpawnBossArcSparks(new Color("#9c1428"), new Color("#ff3b5c"), 22f, 112f, finisher ? 18 : 11);
    }

    private void StartBossP1Cleave(float diffX)
    {
        _bossAction = CoffinBossAction.P1Cleave;
        _bossActionTimer = 0f;
        _bossActionHits = 0;
        _bossLastSkill = 0;
        _attackFacing = diffX >= 0f ? 1 : -1;
        SetFacingImmediate(_attackFacing);
        _currentVel = Vector2.Zero;
        SetBossAnimation("p1_cleave", _p1CleaveFrames, 0.062f, false, _p1IdleFrames);
    }

    private void StartBossP1Slam(float diffX)
    {
        _bossAction = CoffinBossAction.P1Slam;
        _bossActionTimer = 0f;
        _bossActionHits = 0;
        _bossLastSkill = 1;
        _bossSlamCooldown = 4.6f;
        _attackFacing = diffX >= 0f ? 1 : -1;
        SetFacingImmediate(_attackFacing);
        _currentVel = Vector2.Zero;
        SetBossAnimation("p1_slam", _p1SlamFrames, 0.066f, false, _p1IdleFrames);
    }

    private void StartBossP1ChargeWarn(float diffX)
    {
        _bossAction = CoffinBossAction.P1ChargeWarn;
        _bossActionTimer = 0f;
        _bossActionHits = 0;
        _bossLastSkill = 2;
        _bossChargeCooldown = 5.0f;
        _attackFacing = diffX >= 0f ? 1 : -1;
        SetFacingImmediate(_attackFacing);
        _currentVel = Vector2.Zero;
        SetBossAnimation("p1_walk", _p1WalkFrames, 0.105f, true, _p1IdleFrames);
    }

    private void StartBossP2Lash(float diffX)
    {
        _bossAction = CoffinBossAction.P2Lash;
        _bossActionTimer = 0f;
        _bossActionHits = 0;
        _bossLastSkill = 3;
        _bossLashCooldown = 2.5f;
        _attackFacing = diffX >= 0f ? 1 : -1;
        SetFacingImmediate(_attackFacing);
        _currentVel = Vector2.Zero;
        SetBossAnimation("p2_lash", _p2LashFrames, 0.056f, false, _p2IdleFrames);
    }

    private void StartBossP2Beam(float diffX)
    {
        _bossAction = CoffinBossAction.P2BeamCharge;
        _bossActionTimer = 0f;
        _bossActionHits = 0;
        _bossLastSkill = 4;
        _bossBeamCooldown = 6.8f;
        _attackFacing = diffX >= 0f ? 1 : -1;
        SetFacingImmediate(_attackFacing);
        _currentVel = Vector2.Zero;
        SetBossAnimation("p2_beam_charge", _p2BeamChargeFrames, 0.090f, true, _p2IdleFrames);

        if (CombatRoot != null && (_activeChestBeam == null || !IsInstanceValid(_activeChestBeam)))
        {
            var beam = new BossChestBeam();
            beam.Initialize(
                CombatRoot,
                Camera,
                GlobalPosition + new Vector2(_attackFacing * 10f, 0f),
                44.5f,
                _attackFacing
            );
            CombatRoot.AddChild(beam);
            _activeChestBeam = beam;
        }
    }

    private void FinishBossAction()
    {
        _bossAction = CoffinBossAction.None;
        _bossActionTimer = 0f;
        _bossActionHits = 0;
        _currentVel = Vector2.Zero;
        PlayBossIdle();
    }

    private void StartCoffinKingPhaseTwoTransition()
    {
        if (_bossPhaseTwo) return;
        _bossPhaseTwo = true;
        _bossTransitionTimer = 1.0f;
        _bossTransitionSummoned = false;
        _bossAction = CoffinBossAction.P1Break;
        _bossActionTimer = 0f;
        _bossActionHits = 0;
        _currentVel = Vector2.Zero;
        _knockbackVel = Vector2.Zero;
        _hpFill.Color = new Color("#ff2244");
        SetBossAnimation("p1_break", _p1BreakFrames, 0.10f, false, _p1IdleFrames);
        Camera?.AddShake(6.4f);
        AudioManager.Instance?.PlaySfx("crit_melee", 0.03f, -2f);
        SpawnHitParticles(-1f, count: 8, heavyCrit: true);
        SpawnHitParticles(1f, count: 8, heavyCrit: true);
        if (CombatRoot != null)
            FloatingText.Spawn(CombatRoot, GlobalPosition + new Vector2(0f, _floatTextY - 10f), "铁棺崩裂!!", new Color("#ffd447"), 15, burstPop: true);
    }

    private void FinishCoffinKingPhaseTwoTransition()
    {
        _bossTransitionTimer = 0f;
        _bossTransitionSummoned = false;
        _bossAction = CoffinBossAction.None;
        _bossActionTimer = 0f;
        _bossActionHits = 0;
        _bossSlamCooldown = 0f;
        _bossChargeCooldown = 0f;
        _bossLashCooldown = 0.45f;
        _bossBeamCooldown = 2.2f;
        _bossLastSkill = -1;
        _baseTint = Colors.White;
        Camera?.AddShake(4.2f);
        AudioManager.Instance?.PlaySfx("stage_clear", 0.03f, -7f);
        PlayBossIdle();
    }

    private void SummonBossCoffinTurret()
    {
        if (_bossTurret != null && IsInstanceValid(_bossTurret)) return;
        if (CombatRoot == null) return;
        var turret = new BossCoffinTurret();
        Vector2 turretGround = new(GlobalPosition.X, Mathf.Clamp(GlobalPosition.Y - 12f, MinWalkY + 12f, MaxWalkY - 12f));
        turret.Initialize(
            CombatRoot,
            Camera,
            turretGround,
            MinWalkX,
            MaxWalkX,
            MinWalkY,
            MaxWalkY,
            _facing >= 0 ? -1f : 1f
        );
        CombatRoot.AddChild(turret);
        _bossTurret = turret;
    }

    private void SpawnBossEmberWaves()
    {
        if (CombatRoot == null) return;
        float[] angles = { -18f, 0f, 18f };
        foreach (float deg in angles)
        {
            var proj = new Projectile();
            proj.Initialize(
                new Vector2(GlobalPosition.X + _attackFacing * 30f, GlobalPosition.Y),
                20f,
                new Vector2(_attackFacing, 0f).Rotated(Mathf.DegToRad(deg)),
                195f,
                Math.Max(1, _scaledDamage),
                130f,
                fromPlayer: false,
                isM4: false,
                minX: MinWalkX - 180f,
                maxX: MaxWalkX + 180f
            );
            proj.ConfigureSpecial(
                relics: null,
                sourceWeaponId: "boss_ember_wave",
                customTint: new Color("#ff7a24"),
                customScale: 1.5f,
                customLife: 2.8f,
                depthToleranceOverride: 24f
            );
            CombatRoot.AddChild(proj);
        }
    }

    private void SpawnBossArcSparks(Color primary, Color secondary, float minDist, float maxDist, int count)
    {
        if (CombatRoot == null) return;
        Vector2 origin = GlobalPosition + new Vector2(0f, _hitCenterY);
        for (int i = 0; i < count; i++)
        {
            float dist = (float)GD.RandRange(minDist, maxDist);
            float spreadY = (float)GD.RandRange(-24.0, 24.0);
            var spark = new ColorRect
            {
                Size = i % 3 == 0 ? new Vector2(3f, 3f) : new Vector2(2f, 2f),
                Position = origin + new Vector2(_attackFacing * dist, spreadY),
                Color = i % 2 == 0 ? primary : secondary,
                ZIndex = 93
            };
            CombatRoot.AddChild(spark);
            var tw = spark.CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(spark, "position", spark.Position + new Vector2(_attackFacing * (float)GD.RandRange(18.0, 44.0), (float)GD.RandRange(-18.0, 12.0)), 0.26f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(spark, "modulate:a", 0f, 0.28f);
            tw.Chain().TweenCallback(Callable.From(() => spark.QueueFree()));
        }
    }

    private void SpawnBossGroundSlamRift()
    {
        if (CombatRoot == null) return;
        Vector2 origin = GlobalPosition + new Vector2(_attackFacing * 24f, -2f);
        var wave = new ColorRect
        {
            Size = new Vector2(30f, 4f),
            PivotOffset = new Vector2(_attackFacing > 0 ? 0f : 30f, 2f),
            Position = origin - new Vector2(0f, 2f),
            Color = new Color("#ff551f", 0.95f),
            ZIndex = 92
        };
        if (_attackFacing < 0) wave.Position = origin - new Vector2(30f, 2f);
        CombatRoot.AddChild(wave);
        var wtw = wave.CreateTween();
        wtw.SetParallel(true);
        wtw.TweenProperty(wave, "scale:x", 3.4f, 0.24f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        wtw.TweenProperty(wave, "modulate:a", 0f, 0.26f);
        wtw.Chain().TweenCallback(Callable.From(() => wave.QueueFree()));

        for (int i = 0; i < 14; i++)
        {
            float dist = (float)GD.RandRange(14.0, 104.0);
            float rise = (float)GD.RandRange(8.0, 34.0);
            var ember = new ColorRect
            {
                Size = i % 3 == 0 ? new Vector2(3f, 3f) : new Vector2(2f, 2f),
                Position = origin + new Vector2(_attackFacing * dist, 0f),
                Color = i % 3 == 0 ? new Color("#ffd447") : (i % 3 == 1 ? new Color("#ff7a24") : new Color("#9c1428")),
                ZIndex = 93
            };
            CombatRoot.AddChild(ember);
            var tw = ember.CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(ember, "position", ember.Position + new Vector2(_attackFacing * (float)GD.RandRange(12.0, 34.0), -rise), 0.28f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(ember, "modulate:a", 0f, 0.30f);
            tw.Chain().TweenCallback(Callable.From(() => ember.QueueFree()));
        }
    }

    private void SpawnBossChargeTrail()
    {
        if (CombatRoot == null) return;
        float back = -_attackFacing;
        for (int i = 0; i < 3; i++)
        {
            var spark = new ColorRect
            {
                Size = i == 0 ? new Vector2(3f, 3f) : new Vector2(2f, 2f),
                Position = GlobalPosition + new Vector2(back * (14f + i * 4f), -3f - (i % 2) * 4f),
                Color = i == 0 ? new Color("#ffd447") : (i == 1 ? new Color("#ff7a24") : new Color("#9c1428")),
                ZIndex = 93
            };
            CombatRoot.AddChild(spark);
            var tw = spark.CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(spark, "position", spark.Position + new Vector2(back * (18f + i * 8f), -(float)GD.RandRange(8.0, 22.0)), 0.24f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(spark, "modulate:a", 0f, 0.26f);
            tw.Chain().TweenCallback(Callable.From(() => spark.QueueFree()));
        }
    }

    private void FireBossOverloadBurst(Vector2 dir)
    {
        if (CombatRoot == null) return;
        Vector2 baseDir = dir.LengthSquared() > 0.01f ? dir.Normalized() : Vector2.Left;
        float[] spreadDeg = { -16f, 16f };
        foreach (float deg in spreadDeg)
        {
            var proj = new Projectile();
            proj.Initialize(
                new Vector2(GlobalPosition.X + baseDir.X * 18f, GlobalPosition.Y),
                muzzleHeight: 23f,
                direction: baseDir.Rotated(Mathf.DegToRad(deg)),
                speed: 215f,
                damage: 1,
                knockback: 95f,
                fromPlayer: false,
                isM4: false,
                minX: MinWalkX - 180f,
                maxX: MaxWalkX + 180f
            );
            CombatRoot.AddChild(proj);
        }
        AudioManager.Instance?.PlaySfx("enemy_shoot", 0.08f, -6f);
    }

    private void FireEnemyProjectile(float dirX)
    {
        if (CombatRoot == null) return;
        float facing = dirX == 0f ? -1f : dirX;
        float fireHeight = _use32BitSprites ? 27f : 15f;
        var proj = new Projectile();
        proj.Initialize(
            new Vector2(GlobalPosition.X + facing * 18f, GlobalPosition.Y),
            fireHeight,
            new Vector2(facing, 0f),
            Data.ProjectileSpeed,
            _scaledDamage,
            85f,
            fromPlayer: false,
            isM4: false,
            minX: MinWalkX - 180f,
            maxX: MaxWalkX + 180f
        );
        CombatRoot.AddChild(proj);
        AudioManager.Instance?.PlaySfx("enemy_shoot", 0.10f, -7f);
    }

    private Vector2 ComputeSeparation()
    {
        Vector2 push = Vector2.Zero;
        var peers = GetTree().GetNodesInGroup("enemies");
        foreach (Node node in peers)
        {
            if (node == this || node is not EnemyController other || other.IsDead) continue;
            Vector2 delta = GlobalPosition - other.GlobalPosition;
            float distSq = delta.LengthSquared();
            if (distSq > 0.1f && distSq < 440f)
                push += delta.Normalized() * 24f;
        }
        return push;
    }

    public void ReceiveHit(int damage, Vector2 knockback, bool isMelee, bool isCrit = false)
    {
        if (IsDead) return;
        // 守棺苦行王爆甲演出全程无敌锁血
        if (Data.AiType == EnemyAiType.CoffinKingBoss && _bossTransitionTimer > 0f) return;

        // 吊钟苦刑徒：未破防时，来自正前方的非近战/非暴击攻击被铁钟正面格挡（免伤，仅极轻击退）
        if (Data.AiType == EnemyAiType.BellGuard && _bellBrokenTimer <= 0f && !isMelee && !isCrit
            && knockback.X * _facing < 0f)
        {
            _knockbackVel = knockback * 0.18f;
            _hurtFlashTimer = 0.11f;
            _hitShakeTimer = 0.04f;
            _hitShakeAmp = 0.9f;
            _bodySprite.Modulate = new Color(1.75f, 1.45f, 0.72f, 1f);
            float blockDir = knockback.X >= 0f ? 1f : -1f;
            SpawnBellBlockSparks(blockDir);
            AudioManager.Instance?.PlaySfxPitched("crit_headshot", 0.62f, -10f);
            if (CombatRoot != null)
                FloatingText.Spawn(CombatRoot, GlobalPosition + new Vector2(0, _floatTextY), "铛!", new Color("#d8d4e8"), 13);
            return;
        }

        int finalDamage = damage;
        bool breakingBell = false;
        if (Data.AiType == EnemyAiType.BellGuard)
        {
            // 快刀或任意暴击打破铁钟：2.4s 破防窗口，期间所有来源伤害 +1
            if ((isMelee || isCrit) && _bellBrokenTimer <= 0f)
            {
                _bellBrokenTimer = 2.4f;
                breakingBell = true;
            }
            if (_bellBrokenTimer > 0f)
                finalDamage += 1;
        }

        // 守棺苦行王 P1 强锁 50%：致命伤害先把血量截停在半血，避免同步 Died 抢跑跳过爆甲演出
        bool triggerCoffinBreak = false;
        int damageToApply = finalDamage;
        if (Data.AiType == EnemyAiType.CoffinKingBoss && !_bossPhaseTwo)
        {
            int halfHp = Math.Max(1, Health.MaxHp / 2);
            if (Health.CurrentHp - finalDamage <= halfHp)
            {
                triggerCoffinBreak = true;
                damageToApply = Math.Max(1, Health.CurrentHp - halfHp);
            }
        }

        float kbMult = Data.IsBoss ? 0.35f : 1.0f;
        if (isMelee && isCrit)
            kbMult *= 1.55f;
        if (!Health.TakeDamage(damageToApply, knockback * kbMult)) return;
        if (triggerCoffinBreak)
        {
            Health.ClampCurrentHpToAtLeast(Math.Max(1, Health.MaxHp / 2));
            StartCoffinKingPhaseTwoTransition();
        }

        float hitDir = knockback.X >= 0f ? 1f : -1f;
        _knockbackVel = knockback * kbMult;
        _hurtFlashTimer = (isMelee && isCrit) ? 0.15f : (isCrit ? 0.12f : 0.09f);

        // 非 Boss 被重刀/暴击命中时直接打断攻击前摇并释放攻击令牌！
        bool interrupted = false;
        if (!Data.IsBoss && (isMelee || isCrit))
        {
            if (_meleeWindupTimer > 0f) { _meleeWindupTimer = 0f; interrupted = true; }
            if (_rangedWindupTimer > 0f) { _rangedWindupTimer = 0f; interrupted = true; }
            if (_inFullAttack && !_fullAttackTriggered)
            {
                CancelFullAttack(releaseTokens: true);
                interrupted = true;
            }
            if (Data.AiType == EnemyAiType.FastPouncer && _chargeTelegraphTimer > 0f && isMelee)
            {
                _chargeTelegraphTimer = 0f;
                interrupted = true;
            }
            if (interrupted)
            {
                _attackCooldown = MathF.Max(_attackCooldown, 0.45f);
                TokenPool?.ReleaseAll(GetInstanceId());
            }
        }

        // 触发独立受击硬直帧（带韧性冷却，避免全自动步枪把小怪永远定格在受击 F0）
        if (!Data.IsBoss && _hurtFrames != null && _hurtFrames.Length > 0 && (interrupted || isMelee || isCrit || _hurtAnimCooldown <= 0f))
        {
            if (!_inFullAttack)
            {
                _hurtAnimTimer = _hurtFrames.Length * _hurtFrameInterval;
                _hurtAnimCooldown = 0.42f;
                SwitchAnimState(EnemyAnimState.Hurt, forceReset: true);
            }
        }

        if (isMelee && isCrit)
        {
            _bodySprite.Modulate = new Color(3.2f, 2.9f, 2.5f, 1f);
            _hitShakeTimer = 0.12f;
            _hitShakeAmp = 2.4f;
            AudioManager.Instance?.PlaySfx("crit_melee", 0.04f, -2.0f);
            SpawnMeleeCritBurst(hitDir);
            SpawnHitParticles(hitDir, count: 11, heavyCrit: true);
            SpawnSkidDust(hitDir);
        }
        else if (isCrit)
        {
            _bodySprite.Modulate = new Color(2.5f, 2.1f, 1.0f, 1f);
            _hitShakeTimer = 0.08f;
            _hitShakeAmp = 1.6f;
            AudioManager.Instance?.PlaySfx("crit_headshot", 0.03f, -7.0f);
            SpawnHeadshotSparkRing(hitDir);
            SpawnHitParticles(hitDir, count: 6, heavyCrit: false);
        }
        else
        {
            _bodySprite.Modulate = new Color(2.1f, 2.1f, 2.1f, 1f);
            _hitShakeTimer = 0.055f;
            _hitShakeAmp = 1.0f;
            SpawnHitParticles(hitDir, count: isMelee ? 4 : 2, heavyCrit: false);
        }

        if (CombatRoot != null)
        {
            bool isMeleeCrit = isMelee && isCrit;
            Color col = isMeleeCrit
                ? new Color("#ff5e3a")
                : (isCrit ? new Color("#ffd447") : (isMelee ? new Color("#feae34") : Colors.White));
            string txt = isMeleeCrit
                ? $"斩 {damageToApply}!"
                : (isCrit ? $"★{damageToApply}!" : (isMelee ? $"{damageToApply}!" : $"{damageToApply}"));
            int size = isCrit ? 18 : (isMelee ? 12 : 10);
            float yOff = _floatTextY - (isCrit ? 7f : 0f);
            FloatingText.Spawn(CombatRoot, GlobalPosition + new Vector2(0, yOff), txt, col, size, burstPop: isCrit);
            if (breakingBell)
                FloatingText.Spawn(CombatRoot, GlobalPosition + new Vector2(0, _floatTextY - (isCrit ? 15f : 10f)), "破钟!", new Color("#ffd447"), 15, burstPop: true);
        }
    }

    private void SpawnHeadshotSparkRing(float dirX)
    {
        if (CombatRoot == null) return;
        Vector2 headOrigin = GlobalPosition + new Vector2(dirX * 2f, _hitCenterY - (Data.IsBoss ? 18f : 11f));

        for (int axis = 0; axis < 2; axis++)
        {
            bool horiz = axis == 0;
            var beam = new ColorRect
            {
                Size = horiz ? new Vector2(18f, 2f) : new Vector2(2f, 18f),
                Position = headOrigin - (horiz ? new Vector2(9f, 1f) : new Vector2(1f, 9f)),
                Color = new Color("#fff5b8"),
                ZIndex = 96
            };
            CombatRoot.AddChild(beam);
            var btw = beam.CreateTween();
            btw.SetParallel(true);
            btw.TweenProperty(beam, "scale", horiz ? new Vector2(1.45f, 0.3f) : new Vector2(0.3f, 1.45f), 0.14f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            btw.TweenProperty(beam, "modulate:a", 0f, 0.14f);
            btw.Chain().TweenCallback(Callable.From(() => beam.QueueFree()));
        }

        for (int i = 0; i < 6; i++)
        {
            float ang = (i / 6f) * MathF.Tau + (float)GD.RandRange(-0.2, 0.2);
            float dist = (float)GD.RandRange(14.0, 24.0);
            var sp = new ColorRect
            {
                Size = new Vector2(2f, 2f),
                Position = headOrigin - new Vector2(1f, 1f),
                Color = i % 2 == 0 ? new Color("#ffe066") : new Color("#ff922b"),
                ZIndex = 95
            };
            CombatRoot.AddChild(sp);
            var stw = sp.CreateTween();
            stw.SetParallel(true);
            stw.TweenProperty(sp, "position", headOrigin + new Vector2(MathF.Cos(ang) * dist, MathF.Sin(ang) * dist), 0.18f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            stw.TweenProperty(sp, "modulate:a", 0f, 0.18f);
            stw.Chain().TweenCallback(Callable.From(() => sp.QueueFree()));
        }
    }

    private void SpawnMeleeCritBurst(float dirX)
    {
        if (CombatRoot == null) return;
        if (!_meleeCritFramesLoaded)
        {
            _meleeCritFramesLoaded = true;
            if (ResourceLoader.Exists("res://Assets/Sprites/VFX/melee_crit_fx.res"))
                _meleeCritFrames = ResourceLoader.Load<SpriteFrames>("res://Assets/Sprites/VFX/melee_crit_fx.res");
        }
        if (_meleeCritFrames == null) return;

        var fx = new AnimatedSprite2D
        {
            SpriteFrames = _meleeCritFrames,
            GlobalPosition = GlobalPosition + new Vector2(0f, 2f),
            Offset = new Vector2(24f, -38f),
            Scale = new Vector2(dirX * 0.62f, 0.62f),
            SpeedScale = 1.65f,
            TextureFilter = TextureFilterEnum.Nearest,
            ZIndex = 95
        };
        fx.AnimationFinished += () => fx.QueueFree();
        CombatRoot.AddChild(fx);
        fx.Play("default");
    }

    private void SpawnHitParticles(float dirX, int count, bool heavyCrit)
    {
        if (CombatRoot == null) return;
        Vector2 origin = GlobalPosition + new Vector2(0f, _hitCenterY);
        for (int i = 0; i < count; i++)
        {
            bool isEmber = heavyCrit && i % 3 == 0;
            int sz = heavyCrit ? (isEmber ? 3 : 2) : 2;
            Color col = isEmber
                ? (i % 2 == 0 ? new Color("#fcce4e") : new Color("#ff7e29"))
                : (i % 2 == 0 ? new Color("#d92b44") : new Color("#8a1428"));

            var p = new ColorRect
            {
                Size = new Vector2(sz, sz),
                Position = origin + new Vector2((float)GD.RandRange(-4.0, 4.0), (float)GD.RandRange(-5.0, 5.0)),
                Color = col,
                ZIndex = 92
            };
            CombatRoot.AddChild(p);

            float speedX = dirX * (float)GD.RandRange(heavyCrit ? 34.0 : 18.0, heavyCrit ? 86.0 : 44.0);
            float peakY = -(float)GD.RandRange(heavyCrit ? 12.0 : 6.0, heavyCrit ? 30.0 : 16.0);
            float dur = (float)GD.RandRange(heavyCrit ? 0.24 : 0.16, heavyCrit ? 0.42 : 0.26);

            var tw = p.CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(p, "position:x", p.Position.X + speedX, dur).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(p, "position:y", p.Position.Y + peakY, dur * 0.42f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(p, "position:y", GlobalPosition.Y + (float)GD.RandRange(-2.0, 2.0), dur * 0.58f)
                .SetDelay(dur * 0.42f).SetTrans(Tween.TransitionType.Bounce).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(p, "modulate:a", 0f, dur * 0.45f).SetDelay(dur * 0.55f);
            tw.Chain().TweenCallback(Callable.From(() => p.QueueFree()));
        }
    }

    private void SpawnSkidDust(float dirX)
    {
        if (CombatRoot == null) return;
        for (int i = 0; i < 3; i++)
        {
            var puff = new ColorRect
            {
                Size = new Vector2(5 - i, 4 - i / 2),
                Position = GlobalPosition + new Vector2(-dirX * (i * 5f), -3f),
                Color = new Color("#c8c2d6", 0.72f),
                ZIndex = 2
            };
            CombatRoot.AddChild(puff);
            var tw = puff.CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(puff, "position", puff.Position + new Vector2(-dirX * 14f, -8f - i * 2f), 0.28f);
            tw.TweenProperty(puff, "modulate:a", 0f, 0.28f);
            tw.Chain().TweenCallback(Callable.From(() => puff.QueueFree()));
        }
    }

    private void SpawnChargeDust(float dirX)
    {
        if (CombatRoot == null) return;
        float backX = dirX >= 0f ? -1f : 1f;
        for (int i = 0; i < 2; i++)
        {
            bool isSpark = i == 0;
            var p = new ColorRect
            {
                Size = isSpark ? new Vector2(3, 3) : new Vector2(5, 3),
                Position = GlobalPosition + new Vector2(backX * (10f + i * 5f), -2f - i * 2f),
                Color = isSpark ? new Color("#ff7e29", 0.88f) : new Color("#8d8099", 0.55f),
                ZIndex = 3
            };
            CombatRoot.AddChild(p);
            var tw = p.CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(p, "position", p.Position + new Vector2(backX * (12f + i * 7f), isSpark ? -12f : -6f), 0.22f);
            tw.TweenProperty(p, "modulate:a", 0f, 0.22f);
            tw.Chain().TweenCallback(Callable.From(() => p.QueueFree()));
        }
    }

    /// <summary>
    /// 铁钟格挡反馈：4 颗金铁火花自受击面迸溅，与普通血肉受击的暗红血珠明确区分。
    /// </summary>
    private void SpawnBellBlockSparks(float dirX)
    {
        if (CombatRoot == null) return;
        Vector2 origin = GlobalPosition + new Vector2(dirX * 5f, _hitCenterY);
        for (int i = 0; i < 4; i++)
        {
            var spark = new ColorRect
            {
                Size = i % 2 == 0 ? new Vector2(3f, 3f) : new Vector2(2f, 2f),
                Position = origin - new Vector2(1f, 1f),
                Color = i % 2 == 0 ? new Color("#ffe6a3") : new Color("#d8d4e8"),
                ZIndex = 94
            };
            CombatRoot.AddChild(spark);
            float vx = dirX * (float)GD.RandRange(22.0, 52.0);
            float vy = (float)GD.RandRange(-30.0, 16.0);
            var tw = spark.CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(spark, "position", origin + new Vector2(vx, vy), 0.18f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(spark, "modulate:a", 0f, 0.18f);
            tw.Chain().TweenCallback(Callable.From(() => spark.QueueFree()));
        }
    }

    /// <summary>
    /// 巨钟砸地火星波：贴地横扫的炽金声波亮线 + 沿地面向两侧迸射的古铜/金铁余烬。
    /// </summary>
    private void SpawnBellSlamShockwave()
    {
        if (CombatRoot == null) return;
        Vector2 origin = GlobalPosition + new Vector2(_attackFacing * 22f, -2f);
        var wave = new ColorRect
        {
            Size = new Vector2(26f, 3f),
            PivotOffset = new Vector2(13f, 1.5f),
            Position = origin - new Vector2(13f, 1.5f),
            Color = new Color("#ffe6a3", 0.95f),
            ZIndex = 92
        };
        CombatRoot.AddChild(wave);
        var wtw = wave.CreateTween();
        wtw.SetParallel(true);
        wtw.TweenProperty(wave, "scale:x", 3.6f, 0.22f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        wtw.TweenProperty(wave, "modulate:a", 0f, 0.24f);
        wtw.Chain().TweenCallback(Callable.From(() => wave.QueueFree()));

        for (int i = 0; i < 10; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f;
            float dist = (float)GD.RandRange(26.0, 68.0);
            float rise = (float)GD.RandRange(6.0, 22.0);
            var spark = new ColorRect
            {
                Size = i % 3 == 0 ? new Vector2(3f, 3f) : new Vector2(2f, 2f),
                Position = origin,
                Color = i % 2 == 0 ? new Color("#ffd447") : new Color("#d49a45"),
                ZIndex = 93
            };
            CombatRoot.AddChild(spark);
            var tw = spark.CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(spark, "position", origin + new Vector2(side * dist, -rise), 0.24f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(spark, "modulate:a", 0f, 0.26f);
            tw.Chain().TweenCallback(Callable.From(() => spark.QueueFree()));
        }
    }

    /// <summary>
    /// 在世界节点上播放独立死亡动画（优先使用角色专属手绘死亡精灵表，不阻塞房间结算与索敌！）。
    /// </summary>
    private void SpawnDeathVisual(bool useCustomDeath)
    {
        if (CombatRoot == null) return;

        if (useCustomDeath && _deathFrames != null && _deathFrames.Length > 0)
        {
            var sf = new SpriteFrames();
            sf.SetAnimationSpeed("default", 1.0 / Math.Max(0.02, _deathFrameInterval));
            sf.SetAnimationLoop("default", false);
            foreach (var tex in _deathFrames)
                sf.AddFrame("default", tex);

            var fx = new AnimatedSprite2D
            {
                SpriteFrames = sf,
                GlobalPosition = GlobalPosition + new Vector2(0f, _baseBodyOffsetY),
                Scale = new Vector2(_baseVisualScale, _baseVisualScale),
                FlipH = _facing < 0,
                Modulate = _baseTint,
                TextureFilter = TextureFilterEnum.Nearest,
                ZIndex = 20
            };

            // 血月狂战魔 23 帧黑洞坍缩 -> 第 12 帧爆裂时同步炸出星火与震动反馈
            if (_deathIsExplosive)
            {
                Vector2 burstPos = GlobalPosition + new Vector2(0f, _hitCenterY);
                Node2D rootRef = CombatRoot;
                bool exploded = false;
                fx.FrameChanged += () =>
                {
                    if (!exploded && fx.Frame >= 12)
                    {
                        exploded = true;
                        SpawnExplosiveEmberRing(rootRef, burstPos);
                    }
                };
            }

            // 衔火殉道笼 14 帧死亡动画：F5（约 0.26s）铁笼撑爆瞬间触发大范围连锁殉爆（使用脚底坐标保证上下对称）
            if (Data.AiType == EnemyAiType.VolatileCage)
            {
                Vector2 groundPos = GlobalPosition;
                Node2D rootRef = CombatRoot;
                bool exploded = false;
                fx.FrameChanged += () =>
                {
                    if (!exploded && fx.Frame >= 5)
                    {
                        exploded = true;
                        TriggerVolatileCageExplosion(rootRef, groundPos);
                    }
                };
            }

            fx.AnimationFinished += () => fx.QueueFree();
            CombatRoot.AddChild(fx);
            fx.Play("default");

            float randDir = GD.Randf() < 0.5f ? -1f : 1f;
            SpawnHitParticles(randDir, count: 5, heavyCrit: false);
            return;
        }

        // 通用余烬魂爆死亡兜底（用于旧骸骨、熔炉屠夫及血月潮汐清屏）
        if (!_deathBurstFramesLoaded)
        {
            _deathBurstFramesLoaded = true;
            var frames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/enemy_death_5f.png", 5);
            if (frames != null && frames.Length > 0)
            {
                var sf = new SpriteFrames();
                sf.SetAnimationSpeed("default", 14.0);
                sf.SetAnimationLoop("default", false);
                foreach (var tex in frames)
                    sf.AddFrame("default", tex);
                _deathBurstFrames = sf;
            }
        }

        if (_deathBurstFrames != null)
        {
            int burstCount = Data.IsBoss ? 3 : 1;
            for (int b = 0; b < burstCount; b++)
            {
                float scale = Data.IsBoss ? (b == 0 ? 1.65f : 1.20f) : 1.05f;
                Vector2 jitter = b == 0
                    ? Vector2.Zero
                    : new Vector2((b == 1 ? -18f : 18f), -12f - b * 8f);

                var fx = new AnimatedSprite2D
                {
                    SpriteFrames = _deathBurstFrames,
                    GlobalPosition = GlobalPosition + jitter,
                    Offset = new Vector2(0f, -24f),
                    Scale = new Vector2(scale, scale),
                    TextureFilter = TextureFilterEnum.Nearest,
                    ZIndex = 88 + b
                };
                fx.AnimationFinished += () => fx.QueueFree();
                CombatRoot.AddChild(fx);
                fx.Play("default");
            }
        }

        float fallbackDir = GD.Randf() < 0.5f ? -1f : 1f;
        SpawnHitParticles(fallbackDir, count: Data.IsBoss ? 14 : 6, heavyCrit: Data.IsBoss);
    }

    /// <summary>
    /// 衔火殉道笼殉爆：大范围伤害并炸飞周围所有存活敌人（可引爆其他火笼形成连锁核爆），
    /// 对玩家造成 1 点伤害；仅在自定义死亡动画 F5 触发，血月潮汐清屏不进入此路径。
    /// </summary>
    private static void TriggerVolatileCageExplosion(Node2D rootRef, Vector2 origin)
    {
        if (rootRef == null || !GodotObject.IsInstanceValid(rootRef) || !rootRef.IsInsideTree()) return;
        SceneTree tree = rootRef.GetTree();
        if (tree != null)
        {
            var enemies = tree.GetNodesInGroup("enemies");
            foreach (Node node in enemies)
            {
                if (node is not EnemyController other || other.IsDead) continue;
                float dx = other.GlobalPosition.X - origin.X;
                float dy = other.GlobalPosition.Y - origin.Y;
                if (MathF.Abs(dx) <= 78f && MathF.Abs(dy) <= 48f)
                {
                    Vector2 pushDir = new Vector2(dx >= 0f ? 1f : -1f, 0f);
                    other.ReceiveHit(6, pushDir * 195f, isMelee: false, isCrit: true);
                }
            }

            var players = tree.GetNodesInGroup("player");
            foreach (Node node in players)
            {
                if (node is not PlayerController player || player.IsDead) continue;
                float dx = player.GlobalPosition.X - origin.X;
                float dy = player.GlobalPosition.Y - origin.Y;
                if (MathF.Abs(dx) <= 58f && MathF.Abs(dy) <= 36f)
                {
                    Vector2 pushDir = new Vector2(dx >= 0f ? 1f : -1f, 0f);
                    player.ReceiveHit(1, pushDir * 140f);
                }
            }
        }

        SpawnCinderExplosionRing(rootRef, origin + new Vector2(0f, -20f));
        AudioManager.Instance?.PlaySfx("crit_melee", 0.08f, -3f);
    }

    /// <summary>
    /// 火笼殉爆视觉：炽金中心闪光 + 18 颗呈环状向外炸开的血焰/炽橙火星，覆盖 78x48 伤害区。
    /// </summary>
    private static void SpawnCinderExplosionRing(Node2D root, Vector2 origin)
    {
        if (root == null || !GodotObject.IsInstanceValid(root)) return;

        var flash = new ColorRect
        {
            Size = new Vector2(34f, 22f),
            PivotOffset = new Vector2(17f, 11f),
            Position = origin - new Vector2(17f, 11f),
            Color = new Color("#ffd166", 0.95f),
            ZIndex = 94
        };
        root.AddChild(flash);
        var ftw = flash.CreateTween();
        ftw.SetParallel(true);
        ftw.TweenProperty(flash, "scale", new Vector2(4.8f, 3.0f), 0.24f)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        ftw.TweenProperty(flash, "modulate:a", 0f, 0.24f);
        ftw.Chain().TweenCallback(Callable.From(() => flash.QueueFree()));

        const int sparkCount = 18;
        for (int i = 0; i < sparkCount; i++)
        {
            float ang = (i / (float)sparkCount) * MathF.Tau;
            float dist = (float)GD.RandRange(58.0, 88.0);
            var spark = new ColorRect
            {
                Size = i % 3 == 0 ? new Vector2(3f, 3f) : new Vector2(2f, 2f),
                Position = origin + new Vector2(MathF.Cos(ang) * 8f, MathF.Sin(ang) * 6f),
                Color = i % 3 == 0 ? new Color("#fff1b8") : (i % 3 == 1 ? new Color("#ffb347") : new Color("#ff4d2e")),
                ZIndex = 93
            };
            root.AddChild(spark);
            Vector2 dest = origin + new Vector2(MathF.Cos(ang) * dist, MathF.Sin(ang) * dist * 0.52f);
            var tw = spark.CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(spark, "position", dest, 0.28f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(spark, "modulate:a", 0f, 0.30f);
            tw.Chain().TweenCallback(Callable.From(() => spark.QueueFree()));
        }
    }

    private static void SpawnExplosiveEmberRing(Node2D root, Vector2 origin)
    {
        if (root == null || !GodotObject.IsInstanceValid(root)) return;
        for (int i = 0; i < 10; i++)
        {
            float ang = (i / 10f) * MathF.Tau + (float)GD.RandRange(-0.18, 0.18);
            float dist = (float)GD.RandRange(22.0, 42.0);
            var sp = new ColorRect
            {
                Size = i % 3 == 0 ? new Vector2(3f, 3f) : new Vector2(2f, 2f),
                Position = origin,
                Color = i % 2 == 0 ? new Color("#ff5238") : new Color("#ffd466"),
                ZIndex = 90
            };
            root.AddChild(sp);
            var tw = sp.CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(sp, "position", origin + new Vector2(MathF.Cos(ang) * dist, MathF.Sin(ang) * dist * 0.72f), 0.28f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(sp, "modulate:a", 0f, 0.28f);
            tw.Chain().TweenCallback(Callable.From(() => sp.QueueFree()));
        }
    }

    private void OnHealthChanged(int current, int max)
    {
        _hpBg.Visible = true;
        float ratio = max > 0 ? Mathf.Clamp((float)current / max, 0f, 1f) : 0f;
        _hpFill.Size = new Vector2((_hpBg.Size.X - 2f) * ratio, _hpBg.Size.Y - 2f);

        // 旧熔炉屠夫半血过载；守棺苦行王改由 ReceiveHit 的 50% 锁血与爆甲演出控制阶段
        if (Data.IsBoss && Data.AiType != EnemyAiType.CoffinKingBoss && !_bossPhaseTwo && !IsDead && max > 0 && ratio <= 0.50f)
        {
            _bossPhaseTwo = true;
            _hpFill.Color = new Color("#ff2244");
            _chargeCooldown = MathF.Min(_chargeCooldown, 0.8f);
            SpawnHitParticles(-1f, count: 8, heavyCrit: true);
            SpawnHitParticles(1f, count: 8, heavyCrit: true);
            AudioManager.Instance?.PlaySfx("crit_melee", 0.05f, -4f);
            if (CombatRoot != null)
                FloatingText.Spawn(CombatRoot, GlobalPosition + new Vector2(0, _floatTextY - 12f), "熔炉过载!!", new Color("#ff5c38"), 15, burstPop: true);
        }
    }

    private void OnDied()
    {
        RemoveFromGroup("enemies");
        CollisionLayer = 0;
        ReleaseOwnedTokens();
        if (Data.AiType == EnemyAiType.CoffinKingBoss)
        {
            if (_activeChestBeam != null && IsInstanceValid(_activeChestBeam))
            {
                _activeChestBeam.ForceAbort();
                _activeChestBeam = null;
            }
            if (_bossTurret == null || !IsInstanceValid(_bossTurret))
                SummonBossCoffinTurret();
            if (_bossTurret != null && IsInstanceValid(_bossTurret))
            {
                Texture2D[] collapse = ResolveBossFrames(_p2CollapseFrames, _p2IdleFrames, _p1IdleFrames);
                _bossTurret.BeginCaesarTombFinale(
                    GlobalPosition,
                    _facing < 0,
                    collapse,
                    _baseVisualScale,
                    _baseBodyOffsetY,
                    Camera
                );
            }
            SpawnDrops();
            EmitSignal(SignalName.EnemyDied, this);
            QueueFree();
            return;
        }
        AudioManager.Instance?.PlaySfx("enemy_die", 0.10f, Data.IsBoss ? -3f : -6f);
        SpawnDeathVisual(useCustomDeath: true);
        SpawnDrops();
        EmitSignal(SignalName.EnemyDied, this);
        QueueFree();
    }

    private void SpawnDrops()
    {
        if (CombatRoot == null) return;

        if (Data.IsBoss || IsEliteVariant)
        {
            int coins = Mathf.RoundToInt(GD.RandRange(Data.CoinDropMin, Data.CoinDropMax) * CoinDropMultiplier);
            SpawnPickup(PickupType.Coin, Math.Max(2, coins));
        }
        else if (GD.Randf() < 0.62f)
        {
            int coins = GD.Randf() < 0.22f ? Math.Max(2, Data.CoinDropMax) : Math.Max(1, Data.CoinDropMin);
            SpawnPickup(PickupType.Coin, coins);
        }

        if (GD.Randf() < Data.HealthDropChance)
            SpawnPickup(PickupType.Health, 1);

        if (GameManager.Instance.IsGunUnlocked("m4a1") && GD.Randf() < Data.AmmoDropChance)
            SpawnPickup(PickupType.Ammo, 35);
    }

    private void SpawnPickup(PickupType type, int value)
    {
        var item = new PickupItem();
        item.Initialize(type, value, GlobalPosition, OnCoinPickedCallback);
        CombatRoot.AddChild(item);
    }

    private PlayerController FindPlayer()
    {
        SceneTree tree = IsInsideTree() ? GetTree() : (CombatRoot != null && CombatRoot.IsInsideTree() ? CombatRoot.GetTree() : null);
        if (tree == null) return null;
        var players = tree.GetNodesInGroup("player");
        return players.Count > 0 ? players[0] as PlayerController : null;
    }
}
