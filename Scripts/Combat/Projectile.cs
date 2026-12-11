using System;
using System.Collections.Generic;
using EmberDown.Enemy;
using EmberDown.Player;
using EmberDown.Utils;
using Godot;

namespace EmberDown.Combat;

/// <summary>
/// 2.5D 伪横版通用弹道（Milestone 3 扩展版）：
/// - 支持穿透（Piercing）、跳弹圣钉（Ricochet）、爆裂榴弹（Explosive）、碎颅追魂追踪（Homing）、烈焰剑气波；
/// - 命中敌人后通过 RelicRuntime 战斗事件钩子总线抛出 OnBulletHit。
/// </summary>
public partial class Projectile : Node2D
{
    public bool FromPlayer { get; private set; }
    public bool IsCrit { get; private set; }
    public int Damage { get; private set; }
    public float KnockbackForce { get; private set; }
    public float GroundY { get; private set; }
    public float DepthTolerance { get; private set; } = 18f;

    private StageCamera _camera;
    private RelicRuntime _relics;
    private string _sourceWeaponId = "pistol";
    private int _remainingPierces;
    private bool _canRicochet = true;
    private bool _isExplosive;
    private bool _isHoming;
    private readonly HashSet<ulong> _hitEnemyIds = new();

    private Vector2 _velocity;
    private float _speed;
    private float _lifeTimer = 1.4f;
    private float _muzzleHeight;
    private Sprite2D _bulletSprite;
    private Sprite2D _shadowSprite;
    private float _minX;
    private float _maxX;

    public void Initialize(
        Vector2 groundOrigin,
        float muzzleHeight,
        Vector2 direction,
        float speed,
        int damage,
        float knockback,
        bool fromPlayer,
        bool isM4,
        float minX,
        float maxX,
        bool isCrit = false,
        StageCamera camera = null)
    {
        FromPlayer = fromPlayer;
        IsCrit = isCrit;
        _camera = camera;
        Damage = damage;
        KnockbackForce = knockback;
        GroundY = groundOrigin.Y;
        _muzzleHeight = muzzleHeight;
        _speed = speed;
        _velocity = direction.Normalized() * speed;
        _minX = minX;
        _maxX = maxX;
        GlobalPosition = new Vector2(groundOrigin.X, GroundY);

        _shadowSprite = new Sprite2D
        {
            Texture = PixelArtFactory.GetShadowTexture(8, 3),
            Position = Vector2.Zero,
            Modulate = new Color(1f, 1f, 1f, 0.55f)
        };
        AddChild(_shadowSprite);

        _bulletSprite = new Sprite2D
        {
            Texture = PixelArtFactory.GetBulletTexture(fromPlayer, isM4),
            Position = new Vector2(0, -_muzzleHeight),
            Rotation = _velocity.Angle(),
            Scale = fromPlayer ? new Vector2(1.4f, 1.4f) : new Vector2(1.5f, 1.5f)
        };
        AddChild(_bulletSprite);
    }

    public void ConfigureSpecial(
        RelicRuntime relics,
        string sourceWeaponId,
        int pierces = 0,
        bool canRicochet = true,
        bool isExplosive = false,
        bool isHoming = false,
        Color? customTint = null,
        float? customScale = null,
        float? customLife = null,
        ulong? excludeEnemyId = null,
        float? depthToleranceOverride = null)
    {
        _relics = relics;
        _sourceWeaponId = sourceWeaponId ?? "pistol";
        _remainingPierces = Math.Max(0, pierces);
        _canRicochet = canRicochet;
        _isExplosive = isExplosive;
        _isHoming = isHoming;

        if (excludeEnemyId.HasValue)
            _hitEnemyIds.Add(excludeEnemyId.Value);
        if (customLife.HasValue)
            _lifeTimer = customLife.Value;
        if (depthToleranceOverride.HasValue)
            DepthTolerance = depthToleranceOverride.Value;
        if (_bulletSprite != null)
        {
            if (customTint.HasValue)
                _bulletSprite.Modulate = customTint.Value;
            if (customScale.HasValue)
                _bulletSprite.Scale = new Vector2(customScale.Value, customScale.Value);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _lifeTimer -= dt;
        if (_lifeTimer <= 0f)
        {
            QueueFree();
            return;
        }

        if (_isHoming && FromPlayer)
            UpdateHoming(dt);

        Vector2 step = _velocity * dt;
        GlobalPosition += step;
        GroundY = GlobalPosition.Y;

        if (GlobalPosition.X < _minX - 60f || GlobalPosition.X > _maxX + 60f)
        {
            QueueFree();
            return;
        }

        if (FromPlayer)
            CheckHitEnemies();
        else
            CheckHitPlayer();
    }

    private void UpdateHoming(float dt)
    {
        EnemyController nearest = null;
        float bestSq = 280f * 280f;
        foreach (Node node in GetTree().GetNodesInGroup("enemies"))
        {
            if (node is not EnemyController e || e.IsDead) continue;
            if (_hitEnemyIds.Contains(e.GetInstanceId())) continue;
            float dSq = GlobalPosition.DistanceSquaredTo(e.GlobalPosition);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                nearest = e;
            }
        }
        if (nearest == null) return;

        Vector2 desired = (nearest.GlobalPosition - GlobalPosition).Normalized();
        Vector2 curDir = _velocity.LengthSquared() > 1f ? _velocity.Normalized() : Vector2.Right;
        Vector2 steered = curDir.Lerp(desired, MathF.Min(1f, dt * 11f)).Normalized();
        _velocity = steered * _speed;
        if (_bulletSprite != null)
            _bulletSprite.Rotation = _velocity.Angle();
    }

    private void CheckHitEnemies()
    {
        var enemies = GetTree().GetNodesInGroup("enemies");
        foreach (Node node in enemies)
        {
            if (node is not EnemyController enemy || enemy.IsDead) continue;
            ulong eid = enemy.GetInstanceId();
            if (_hitEnemyIds.Contains(eid)) continue;

            float dx = MathF.Abs(GlobalPosition.X - enemy.GlobalPosition.X);
            float dy = MathF.Abs(GroundY - enemy.GlobalPosition.Y);
            if (dx <= enemy.HitRadiusX && dy <= DepthTolerance)
            {
                _hitEnemyIds.Add(eid);
                Vector2 dir = _velocity.LengthSquared() > 1f ? _velocity.Normalized() : Vector2.Right;
                Vector2 kb = new Vector2(dir.X >= 0f ? 1f : -1f, 0f) * KnockbackForce;

                enemy.ReceiveHit(Damage, kb, _sourceWeaponId == "flame_wave", IsCrit);
                if (IsCrit)
                {
                    _camera?.TriggerHitstop(0.018f);
                    _camera?.AddDirectionalKick(dir, 2.4f);
                }
                SpawnImpactSpark(new Vector2(GlobalPosition.X, GroundY - _muzzleHeight));

                _relics?.OnBulletHit(new BulletHitContext
                {
                    Projectile = this,
                    Target = enemy,
                    HitGroundPos = enemy.GlobalPosition,
                    MuzzleHeight = _muzzleHeight,
                    VelocityDir = dir,
                    SourceWeaponId = _sourceWeaponId,
                    Damage = Damage,
                    IsCrit = IsCrit,
                    CanRicochet = _canRicochet,
                    IsExplosive = _isExplosive,
                    MinX = _minX,
                    MaxX = _maxX
                });

                if (_remainingPierces > 0)
                {
                    _remainingPierces--;
                    continue;
                }

                QueueFree();
                return;
            }
        }
    }

    private void CheckHitPlayer()
    {
        var players = GetTree().GetNodesInGroup("player");
        foreach (Node node in players)
        {
            if (node is not PlayerController player || player.IsDead || player.IsDodgeInvincible) continue;

            float dx = MathF.Abs(GlobalPosition.X - player.GlobalPosition.X);
            float dy = MathF.Abs(GroundY - player.GlobalPosition.Y);
            if (dx <= 14f && dy <= 15f)
            {
                Vector2 kb = new Vector2(MathF.Sign(_velocity.X), 0f) * KnockbackForce;
                player.ReceiveHit(Damage, kb);
                SpawnImpactSpark(new Vector2(GlobalPosition.X, GroundY - _muzzleHeight));
                QueueFree();
                return;
            }
        }
    }

    private void SpawnImpactSpark(Vector2 pos)
    {
        var parent = GetParent();
        if (parent == null) return;

        float sz = (FromPlayer && IsCrit) ? 11f : 6f;
        var spark = new ColorRect
        {
            Size = new Vector2(sz, sz),
            Position = pos - new Vector2(sz * 0.5f, sz * 0.5f),
            Color = FromPlayer
                ? (IsCrit ? new Color("#ffcf40") : new Color("#fee761"))
                : new Color("#ff4d6d"),
            ZIndex = 90
        };
        parent.AddChild(spark);
        var tween = spark.CreateTween();
        tween.TweenProperty(spark, "modulate:a", 0f, IsCrit ? 0.14f : 0.09f);
        tween.TweenCallback(Callable.From(() => spark.QueueFree()));
    }
}
