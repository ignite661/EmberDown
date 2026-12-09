using System;
using EmberDown.Enemy;
using EmberDown.Player;
using EmberDown.Utils;
using Godot;

namespace EmberDown.Combat;

/// <summary>
/// 2.5D 伪横版通用弹道：
/// 视觉子弹位于枪口高度，同时记录并同步逻辑地面深度 GroundY 与地面阴影，
/// 命中检测同时校验水平位置与 Y 轴深度容差，杜绝 2.5D 错位穿帮。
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

    private Vector2 _velocity;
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

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _lifeTimer -= dt;
        if (_lifeTimer <= 0f)
        {
            QueueFree();
            return;
        }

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

    private void CheckHitEnemies()
    {
        var enemies = GetTree().GetNodesInGroup("enemies");
        foreach (Node node in enemies)
        {
            if (node is not EnemyController enemy || enemy.IsDead) continue;

            float dx = MathF.Abs(GlobalPosition.X - enemy.GlobalPosition.X);
            float dy = MathF.Abs(GroundY - enemy.GlobalPosition.Y);
            if (dx <= enemy.HitRadiusX && dy <= DepthTolerance)
            {
                Vector2 kb = new Vector2(MathF.Sign(_velocity.X), 0f) * KnockbackForce;
                enemy.ReceiveHit(Damage, kb, false, IsCrit);
                if (IsCrit)
                    _camera?.AddShake(2.8f);
                SpawnImpactSpark(new Vector2(GlobalPosition.X, GroundY - _muzzleHeight));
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
