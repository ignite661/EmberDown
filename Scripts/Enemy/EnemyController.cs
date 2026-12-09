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
    [Signal] public delegate void EnemyDiedEventHandler(EnemyController enemy);

    public EnemyData Data { get; private set; }
    public HealthComponent Health { get; private set; }
    public bool IsDead => Health.IsDead;
    public float HitRadiusX => Data != null && Data.IsBoss ? 28f : 16f;

    public Node2D CombatRoot { get; set; }
    public Action<int> OnCoinPickedCallback { get; set; }
    public float MinWalkX { get; set; } = 24f;
    public float MaxWalkX { get; set; } = 1600f;
    public float MinWalkY { get; set; } = 156f;
    public float MaxWalkY { get; set; } = 328f;

    private static SpriteFrames _meleeCritFrames;
    private static bool _meleeCritFramesLoaded;
    private static SpriteFrames _deathBurstFrames;
    private static bool _deathBurstFramesLoaded;

    private Sprite2D _shadowSprite;
    private Sprite2D _bodySprite;
    private ColorRect _hpBg;
    private ColorRect _hpFill;

    private Texture2D[] _walkFrames;
    private Texture2D[] _telegraphFrames;
    private Texture2D[] _chargeFrames;
    private bool _use32BitSprites;
    private float _baseVisualScale = 1f;
    private float _baseBodyOffsetY = -28f;
    private float _walkFrameInterval = 0.11f;
    private float _hitCenterY = -24f;
    private float _floatTextY = -52f;
    private bool _isFloating;
    private float _floatPhase;
    private int _animState; // 0 = walk, 1 = telegraph, 2 = charge
    private float _chargeDustTimer;

    private int _scaledDamage;
    private float _attackCooldown;
    private float _hurtFlashTimer;
    private float _animTimer;
    private int _animFrame;
    private Vector2 _knockbackVel;
    private Vector2 _squashScale = Vector2.One;

    // 精英冲锋 / 冥犬扑击状态
    private float _chargeCooldown = 3.2f;
    private float _chargeTelegraphTimer;
    private float _chargeActiveTimer;
    private Vector2 _chargeDir;
    private float _pounceArcProgress;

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

        int maxHp = Math.Max(10, Mathf.RoundToInt(data.BaseMaxHp * hpMult));
        _scaledDamage = Math.Max(4, Mathf.RoundToInt(data.BaseDamage * dmgMult));

        AddToGroup("enemies");
        CollisionLayer = 4; // EnemyBody
        CollisionMask = 0;

        Health = new HealthComponent();
        AddChild(Health);
        Health.Initialize(maxHp, 0f);
        Health.HealthChanged += OnHealthChanged;
        Health.Died += OnDied;

        BuildVisuals();
        _attackCooldown = (float)GD.RandRange(0.4, 0.9);
    }

    private void BuildVisuals()
    {
        bool boss = Data.IsBoss;
        Load32BitEnemySheets();

        int shadowW = boss ? 46 : (_isFloating ? 20 : 22);
        int shadowH = boss ? 13 : 7;
        float shadowScale = _use32BitSprites ? (boss ? 1.15f : 1.12f) : 1.35f;

        _shadowSprite = new Sprite2D
        {
            Texture = PixelArtFactory.GetShadowTexture(shadowW, shadowH),
            Position = new Vector2(0, 1),
            Scale = new Vector2(shadowScale, shadowScale),
            Modulate = _isFloating ? new Color(1f, 1f, 1f, 0.72f) : Colors.White
        };
        AddChild(_shadowSprite);

        _bodySprite = new Sprite2D
        {
            Texture = _use32BitSprites ? _walkFrames[0] : PixelArtFactory.GetEnemyFrame(Data.Id, 0),
            Position = new Vector2(0, _baseBodyOffsetY),
            Scale = new Vector2(_baseVisualScale, _baseVisualScale),
            TextureFilter = TextureFilterEnum.Nearest
        };
        AddChild(_bodySprite);

        float barW = _use32BitSprites ? (boss ? 54f : 26f) : (boss ? 38f : 22f);
        float barH = boss ? 5f : 4f;
        float barY = _use32BitSprites
            ? (boss ? -88f : (_isFloating ? -66f : -56f))
            : (boss ? -46f : -30f);

        _hpBg = new ColorRect
        {
            Size = new Vector2(barW, barH),
            Position = new Vector2(-barW * 0.5f, barY),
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

        _floatPhase = (float)GD.RandRange(0.0, Math.Tau);
    }

    private void Load32BitEnemySheets()
    {
        _use32BitSprites = false;
        _isFloating = false;
        _baseVisualScale = Data.VisualScale;
        _baseBodyOffsetY = Data.IsBoss ? -20f : -13f;
        _walkFrameInterval = 0.18f;
        _hitCenterY = Data.IsBoss ? -22f : -14f;
        _floatTextY = Data.IsBoss ? -44f : -28f;

        if (Data.Id == "brute_boss")
        {
            _walkFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/brute_boss_walk6.png", 6);
            _telegraphFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/brute_boss_telegraph4.png", 4);
            _chargeFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/brute_boss_charge4.png", 4);
            if (_walkFrames != null && _walkFrames.Length > 0)
            {
                _use32BitSprites = true;
                _baseVisualScale = 1.0f;   // 112x96 原生 1:1 硬像素，身高 82px（主角 54px 的 ~1.52 倍）
                _baseBodyOffsetY = -44f;   // 脚底在帧内 y=92（中心 y=48，偏移 -44 严格踩地 y=0）
                _walkFrameInterval = 0.115f;
                _hitCenterY = -42f;
                _floatTextY = -84f;
            }
        }
        else if (Data.Id == "skeleton_ranged")
        {
            _walkFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/skeleton_ranged_fly4.png", 4);
            if (_walkFrames != null && _walkFrames.Length > 0)
            {
                _use32BitSprites = true;
                _isFloating = true;
                _baseVisualScale = 0.96f;  // 48x68 提灯幽灵，飘浮身高 ~53px
                _baseBodyOffsetY = -33f;
                _walkFrameInterval = 0.13f;
                _hitCenterY = -30f;
                _floatTextY = -62f;
            }
        }
        else if (Data.Id == "hell_hound")
        {
            _walkFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/hell_hound_run4.png", 4);
            if (_walkFrames != null && _walkFrames.Length > 0)
            {
                _use32BitSprites = true;
                _baseVisualScale = 0.92f;
                _baseBodyOffsetY = -24f;
                _walkFrameInterval = 0.085f;
                _hitCenterY = -18f;
                _floatTextY = -40f;
            }
        }
        else // zombie_melee 及默认近战骸骨
        {
            _walkFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/zombie_melee_walk8.png", 8);
            if (_walkFrames != null && _walkFrames.Length > 0)
            {
                _use32BitSprites = true;
                _baseVisualScale = 1.15f;  // 48x56 苍骨血披风骸骨，身高 ~50px
                _baseBodyOffsetY = -30f;   // 脚底在帧内 y=54 -> (54-28)*1.15 ≈ 30
                _walkFrameInterval = 0.105f;
                _hitCenterY = -24f;
                _floatTextY = -52f;
            }
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsDead) return;

        float dt = (float)delta;
        if (_attackCooldown > 0f) _attackCooldown = MathF.Max(0f, _attackCooldown - dt);

        if (_hurtFlashTimer > 0f)
        {
            _hurtFlashTimer -= dt;
            if (_hurtFlashTimer <= 0f) _bodySprite.Modulate = Colors.White;
        }

        if (_squashScale.DistanceSquaredTo(Vector2.One) > 0.0005f)
        {
            _squashScale = _squashScale.Lerp(Vector2.One, MathF.Min(1f, dt * 16f));
            _bodySprite.Scale = new Vector2(_baseVisualScale * _squashScale.X, _baseVisualScale * _squashScale.Y);
        }

        var player = FindPlayer();
        if (player == null || player.IsDead) return;

        Vector2 desiredVel = Data.AiType switch
        {
            EnemyAiType.RangedKite => ComputeRangedAi(player, dt),
            EnemyAiType.EliteCharger => ComputeEliteAi(player, dt),
            EnemyAiType.FastPouncer => ComputePouncerAi(player, dt),
            _ => ComputeMeleeAi(player, dt)
        };

        // 同类轻度分离，避免小怪完全叠成一坨
        Vector2 sep = ComputeSeparation();
        _knockbackVel = _knockbackVel.Lerp(Vector2.Zero, MathF.Min(1f, dt * 11f));

        Vector2 totalVel = desiredVel + sep + _knockbackVel;
        GlobalPosition += totalVel * dt;
        GlobalPosition = new Vector2(
            Mathf.Clamp(GlobalPosition.X, MinWalkX - 40f, MaxWalkX + 40f),
            Mathf.Clamp(GlobalPosition.Y, MinWalkY, MaxWalkY)
        );

        UpdateAnimation(dt, desiredVel);
    }

    private void UpdateAnimation(float dt, Vector2 desiredVel)
    {
        if (!_use32BitSprites)
        {
            if (desiredVel.LengthSquared() > 25f)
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

        // 飘浮幽灵上下起伏 + 阴影呼吸缩放
        if (_isFloating)
        {
            _floatPhase += dt * 3.8f;
            float bobY = MathF.Sin(_floatPhase) * 3.5f;
            _bodySprite.Position = new Vector2(0f, _baseBodyOffsetY + bobY);
            float sh = 1.05f - MathF.Sin(_floatPhase) * 0.10f;
            _shadowSprite.Scale = new Vector2(sh, sh * 0.92f);
        }

        int targetState = _chargeTelegraphTimer > 0f ? 1 : (_chargeActiveTimer > 0f ? 2 : 0);
        Texture2D[] activeFrames = targetState switch
        {
            1 when _telegraphFrames != null && _telegraphFrames.Length > 0 => _telegraphFrames,
            2 when _chargeFrames != null && _chargeFrames.Length > 0 => _chargeFrames,
            _ => _walkFrames
        };

        if (targetState != _animState)
        {
            _animState = targetState;
            _animFrame = 0;
            _animTimer = 0f;
            _bodySprite.Texture = activeFrames[0];
        }

        bool shouldAnimate = _isFloating || targetState != 0 || desiredVel.LengthSquared() > 16f;
        if (!shouldAnimate) return;

        float interval = targetState switch
        {
            1 => 0.10f,
            2 => 0.065f,
            _ => _walkFrameInterval
        };

        _animTimer += dt;
        if (_animTimer >= interval)
        {
            _animTimer = 0f;
            _animFrame = (_animFrame + 1) % activeFrames.Length;
            _bodySprite.Texture = activeFrames[_animFrame];
        }
    }

    private Vector2 ComputeMeleeAi(PlayerController player, float dt)
    {
        Vector2 diff = player.GlobalPosition - GlobalPosition;
        _bodySprite.FlipH = diff.X < 0f;

        if (MathF.Abs(diff.X) <= Data.AttackRange && MathF.Abs(diff.Y) <= 16f)
        {
            if (_attackCooldown <= 0f)
            {
                _attackCooldown = Data.AttackCooldown;
                Vector2 kb = new Vector2(MathF.Sign(diff.X), 0f) * 110f;
                player.ReceiveHit(_scaledDamage, kb);
            }
            return Vector2.Zero;
        }

        Vector2 dir = new Vector2(diff.X, diff.Y * 1.15f).Normalized();
        return new Vector2(dir.X * Data.MoveSpeed, dir.Y * Data.MoveSpeed * 0.78f);
    }

    private Vector2 ComputeRangedAi(PlayerController player, float dt)
    {
        Vector2 diff = player.GlobalPosition - GlobalPosition;
        _bodySprite.FlipH = diff.X < 0f;
        float absX = MathF.Abs(diff.X);
        float absY = MathF.Abs(diff.Y);

        Vector2 move = Vector2.Zero;
        if (absX < 105f)
            move.X = -MathF.Sign(diff.X) * Data.MoveSpeed * 0.85f;
        else if (absX > Data.AttackRange)
            move.X = MathF.Sign(diff.X) * Data.MoveSpeed;

        if (absY > 12f)
            move.Y = MathF.Sign(diff.Y) * Data.MoveSpeed * 0.72f;

        if (absX <= Data.AttackRange + 20f && absY <= 18f && _attackCooldown <= 0f)
        {
            _attackCooldown = Data.AttackCooldown;
            FireEnemyProjectile(MathF.Sign(diff.X));
        }

        return move;
    }

    private Vector2 ComputeEliteAi(PlayerController player, float dt)
    {
        Vector2 diff = player.GlobalPosition - GlobalPosition;

        if (_chargeTelegraphTimer > 0f)
        {
            _chargeTelegraphTimer -= dt;
            if (_hurtFlashTimer <= 0f)
            {
                if (_use32BitSprites)
                {
                    // 高级暖金炽红脉动过载辉光（保留 32-bit 锻铁细节！）
                    float pulse = 0.5f + 0.5f * MathF.Sin(_chargeTelegraphTimer * 28f);
                    _bodySprite.Modulate = new Color(1.28f + 0.35f * pulse, 1.02f + 0.18f * pulse, 0.90f, 1f);
                }
                else
                {
                    _bodySprite.Modulate = ((int)(_chargeTelegraphTimer * 18f) % 2 == 0)
                        ? new Color("#ff4d6d")
                        : new Color("#fee761");
                }
            }
            if (_chargeTelegraphTimer <= 0f)
            {
                if (_hurtFlashTimer <= 0f) _bodySprite.Modulate = Colors.White;
                _chargeActiveTimer = 0.65f;
                _chargeDustTimer = 0f;
                _chargeDir = new Vector2(diff.X >= 0f ? 1f : -1f, Mathf.Clamp(diff.Y * 0.008f, -0.3f, 0.3f)).Normalized();
            }
            return Vector2.Zero;
        }

        if (_chargeActiveTimer > 0f)
        {
            _chargeActiveTimer -= dt;
            _bodySprite.FlipH = _chargeDir.X < 0f;
            _chargeDustTimer -= dt;
            if (_chargeDustTimer <= 0f)
            {
                _chargeDustTimer = 0.075f;
                SpawnChargeDust(_chargeDir.X);
            }
            if (MathF.Abs(diff.X) <= 34f && MathF.Abs(diff.Y) <= 22f && _attackCooldown <= 0f)
            {
                _attackCooldown = 0.75f;
                player.ReceiveHit(Mathf.RoundToInt(_scaledDamage * 1.25f), _chargeDir * 170f);
            }
            return _chargeDir * (Data.MoveSpeed * 2.65f);
        }

        _chargeCooldown -= dt;
        if (_chargeCooldown <= 0f && MathF.Abs(diff.X) > 75f && MathF.Abs(diff.Y) < 42f)
        {
            _chargeCooldown = 4.2f;
            _chargeTelegraphTimer = 0.55f;
            _bodySprite.FlipH = diff.X < 0f;
            return Vector2.Zero;
        }

        return ComputeMeleeAi(player, dt);
    }

    private Vector2 ComputePouncerAi(PlayerController player, float dt)
    {
        Vector2 diff = player.GlobalPosition - GlobalPosition;

        if (_chargeTelegraphTimer > 0f)
        {
            _chargeTelegraphTimer -= dt;
            // 低伏蓄力微闪，给玩家刚好够按 Shift 翻滚躲避的清晰信号！
            if (_hurtFlashTimer <= 0f)
                _bodySprite.Modulate = new Color(1.45f, 0.92f, 0.88f, 1f);
            _squashScale = new Vector2(1.18f, 0.80f);
            _bodySprite.Scale = new Vector2(_baseVisualScale * _squashScale.X, _baseVisualScale * _squashScale.Y);

            if (_chargeTelegraphTimer <= 0f)
            {
                if (_hurtFlashTimer <= 0f) _bodySprite.Modulate = Colors.White;
                _chargeActiveTimer = 0.36f;
                _pounceArcProgress = 0f;
                _chargeDustTimer = 0f;
                _chargeDir = new Vector2(diff.X >= 0f ? 1f : -1f, Mathf.Clamp(diff.Y * 0.012f, -0.35f, 0.35f)).Normalized();
                SpawnChargeDust(_chargeDir.X);
            }
            return Vector2.Zero;
        }

        if (_chargeActiveTimer > 0f)
        {
            _chargeActiveTimer -= dt;
            _pounceArcProgress = Mathf.Clamp(1f - _chargeActiveTimer / 0.36f, 0f, 1f);
            _bodySprite.FlipH = _chargeDir.X < 0f;
            // 低空扑跃弧线高度
            float arcLift = MathF.Sin(_pounceArcProgress * MathF.PI) * 11f;
            _bodySprite.Position = new Vector2(0f, _baseBodyOffsetY - arcLift);

            if (MathF.Abs(diff.X) <= 26f && MathF.Abs(diff.Y) <= 18f && _attackCooldown <= 0f)
            {
                _attackCooldown = 0.75f;
                player.ReceiveHit(Mathf.RoundToInt(_scaledDamage * 1.15f), _chargeDir * 135f);
            }

            if (_chargeActiveTimer <= 0f)
                _bodySprite.Position = new Vector2(0f, _baseBodyOffsetY);

            return _chargeDir * (Data.MoveSpeed * 2.45f);
        }

        _chargeCooldown -= dt;
        float absX = MathF.Abs(diff.X);
        if (_chargeCooldown <= 0f && absX >= 64f && absX <= 168f && MathF.Abs(diff.Y) < 34f)
        {
            _chargeCooldown = 2.6f;
            _chargeTelegraphTimer = 0.28f;
            _bodySprite.FlipH = diff.X < 0f;
            return Vector2.Zero;
        }

        return ComputeMeleeAi(player, dt);
    }

    private void FireEnemyProjectile(float dirX)
    {
        if (CombatRoot == null) return;
        float facing = dirX == 0f ? -1f : dirX;
        float fireHeight = _use32BitSprites ? 28f : 15f;
        var proj = new Projectile();
        proj.Initialize(
            new Vector2(GlobalPosition.X + facing * 16f, GlobalPosition.Y),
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
        _squashScale = new Vector2(1.16f, 0.90f);
        _bodySprite.Scale = new Vector2(_baseVisualScale * _squashScale.X, _baseVisualScale * _squashScale.Y);
        AudioManager.Instance?.PlaySfx("enemy_shoot", 0.12f, -8f);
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
                push += delta.Normalized() * 26f;
        }
        return push;
    }

    public void ReceiveHit(int damage, Vector2 knockback, bool isMelee, bool isCrit = false)
    {
        float kbMult = Data.IsBoss ? 0.35f : 1.0f;
        if (isMelee && isCrit)
            kbMult *= 1.55f; // 刀暴击 1.55x 超级击飞！
        if (!Health.TakeDamage(damage, knockback * kbMult)) return;

        float hitDir = knockback.X >= 0f ? 1f : -1f;
        _knockbackVel = knockback * kbMult;
        _hurtFlashTimer = (isMelee && isCrit) ? 0.16f : (isCrit ? 0.14f : 0.10f);

        if (isMelee && isCrit)
        {
            // 1. 怪物瞬间高能纯白剪影 + 剧烈横向压扁弹性变形！
            _bodySprite.Modulate = new Color(3.4f, 3.1f, 2.7f, 1f);
            _squashScale = new Vector2(0.66f, 1.38f);
            _bodySprite.Scale = new Vector2(_baseVisualScale * _squashScale.X, _baseVisualScale * _squashScale.Y);

            // 2. 王桑拍板的专属 M9 匕首暴击音效！
            AudioManager.Instance?.PlaySfx("crit_melee", 0.04f, -2.0f);

            // 3. 炸开离线烘焙的 pixelfx 白金锯齿星芒 + 破碎冲击环 + 定向血珠火星 + 擦地尘烟！
            SpawnMeleeCritBurst(hitDir);
            SpawnHitParticles(hitDir, count: 11, heavyCrit: true);
            SpawnSkidDust(hitDir);
        }
        else if (isCrit)
        {
            _bodySprite.Modulate = new Color(2.6f, 2.2f, 1.0f, 1f);
            _squashScale = new Vector2(0.80f, 1.22f);
            _bodySprite.Scale = new Vector2(_baseVisualScale * _squashScale.X, _baseVisualScale * _squashScale.Y);
            AudioManager.Instance?.PlaySfx("crit_headshot", 0.03f, -7.0f);
            SpawnHeadshotSparkRing(hitDir);
            SpawnHitParticles(hitDir, count: 6, heavyCrit: false);
        }
        else
        {
            _bodySprite.Modulate = new Color(2.2f, 2.2f, 2.2f, 1f);
            _squashScale = new Vector2(0.88f, 1.12f);
            _bodySprite.Scale = new Vector2(_baseVisualScale * _squashScale.X, _baseVisualScale * _squashScale.Y);
            SpawnHitParticles(hitDir, count: isMelee ? 4 : 2, heavyCrit: false);
        }

        if (CombatRoot != null)
        {
            bool isMeleeCrit = isMelee && isCrit;
            Color col = isMeleeCrit
                ? new Color("#ff5e3a")
                : (isCrit ? new Color("#ffd447") : (isMelee ? new Color("#feae34") : Colors.White));
            string txt = isMeleeCrit
                ? $"斩 {damage}!"
                : (isCrit ? $"★{damage}!" : (isMelee ? $"{damage}!" : $"{damage}"));
            int size = isCrit ? 18 : (isMelee ? 12 : 10);
            float yOff = _floatTextY - (isCrit ? 7f : 0f);
            FloatingText.Spawn(CombatRoot, GlobalPosition + new Vector2(0, yOff), txt, col, size, burstPop: isCrit);
        }
    }

    private void SpawnHeadshotSparkRing(float dirX)
    {
        if (CombatRoot == null) return;
        // 枪械爆头专属轻量级鎏金十字星芒 + 6 颗高速放射火星（清脆高亮，与近战重型星芒拉开层次！）
        Vector2 headOrigin = GlobalPosition + new Vector2(dirX * 2f, _hitCenterY - (Data.IsBoss ? 18f : 11f));

        // 瞬闪白金十字星芒（横 + 竖两道锐利像素光刃）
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

        // 6 颗环形放射鎏金火星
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
            Offset = new Vector2(24f, -38f), // 对齐 origin=(84,106) 至脚底参考点
            Scale = new Vector2(dirX * 0.72f, 0.72f),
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
                Size = isSpark ? new Vector2(3, 3) : new Vector2(6, 4),
                Position = GlobalPosition + new Vector2(backX * (12f + i * 6f), -3f - i * 2f),
                Color = isSpark ? new Color("#ff9a2e", 0.92f) : new Color("#8d8099", 0.65f),
                ZIndex = 3
            };
            CombatRoot.AddChild(p);
            var tw = p.CreateTween();
            tw.SetParallel(true);
            tw.TweenProperty(p, "position", p.Position + new Vector2(backX * (14f + i * 8f), isSpark ? -14f : -7f), 0.24f);
            tw.TweenProperty(p, "modulate:a", 0f, 0.24f);
            tw.Chain().TweenCallback(Callable.From(() => p.QueueFree()));
        }
    }

    private void SpawnDeathBurst()
    {
        if (CombatRoot == null) return;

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
                float scale = Data.IsBoss ? (b == 0 ? 2.0f : 1.45f) : 1.25f;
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

        // 伴随余烬血珠飞溅，让击杀收尾超解气！
        float randDir = GD.Randf() < 0.5f ? -1f : 1f;
        SpawnHitParticles(randDir, count: Data.IsBoss ? 14 : 6, heavyCrit: Data.IsBoss);
    }

    private void OnHealthChanged(int current, int max)
    {
        _hpBg.Visible = true;
        float ratio = max > 0 ? Mathf.Clamp((float)current / max, 0f, 1f) : 0f;
        _hpFill.Size = new Vector2((_hpBg.Size.X - 2f) * ratio, _hpBg.Size.Y - 2f);
    }

    private void OnDied()
    {
        AudioManager.Instance?.PlaySfx("enemy_die", 0.10f, Data.IsBoss ? -3f : -6f);
        SpawnDeathBurst();
        SpawnDrops();
        EmitSignal(SignalName.EnemyDied, this);
        QueueFree();
    }

    private void SpawnDrops()
    {
        if (CombatRoot == null) return;

        int coins = GD.RandRange(Data.CoinDropMin, Data.CoinDropMax);
        SpawnPickup(PickupType.Coin, coins);

        if (GD.Randf() < Data.HealthDropChance)
            SpawnPickup(PickupType.Health, 25);

        // 只要玩家解锁了 M4A1（有限备弹枪），怪就按概率掉弹药箱
        if (GameManager.Instance.IsGunUnlocked("m4a1") && GD.Randf() < Data.AmmoDropChance)
            SpawnPickup(PickupType.Ammo, 45);
    }

    private void SpawnPickup(PickupType type, int value)
    {
        var item = new PickupItem();
        item.Initialize(type, value, GlobalPosition, OnCoinPickedCallback);
        CombatRoot.AddChild(item);
    }

    private PlayerController FindPlayer()
    {
        var players = GetTree().GetNodesInGroup("player");
        return players.Count > 0 ? players[0] as PlayerController : null;
    }
}
