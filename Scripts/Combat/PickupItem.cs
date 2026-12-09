using System;
using EmberDown.Autoloads;
using EmberDown.Player;
using EmberDown.Utils;
using Godot;

namespace EmberDown.Combat;

public enum PickupType
{
    Coin,
    Health,
    Ammo
}

public partial class PickupItem : Node2D
{
    public PickupType Type { get; private set; }
    public int Value { get; private set; }
    public Action<int> OnCoinPicked { get; set; }

    private Sprite2D _shadow;
    private Sprite2D _sprite;
    private float _bobTime;
    private float _hopHeight;
    private float _hopVelY;
    private Vector2 _scatterVel;
    private float _lifeTimer = 25f;
    private bool _globalMagnet;

    public void ActivateGlobalMagnet()
    {
        _globalMagnet = true;
        _lifeTimer = MathF.Max(_lifeTimer, 8f);
    }

    public void Initialize(PickupType type, int value, Vector2 spawnPos, Action<int> onCoinPicked = null)
    {
        Type = type;
        Value = value;
        OnCoinPicked = onCoinPicked;
        GlobalPosition = spawnPos;

        _hopVelY = (float)GD.RandRange(90.0, 140.0);
        _scatterVel = new Vector2((float)GD.RandRange(-45.0, 45.0), (float)GD.RandRange(-24.0, 24.0));

        _shadow = new Sprite2D
        {
            Texture = PixelArtFactory.GetShadowTexture(10, 4),
            Position = new Vector2(0, 1)
        };
        AddChild(_shadow);

        string key = type switch
        {
            PickupType.Health => "health",
            PickupType.Ammo => "ammo",
            _ => "coin"
        };
        _sprite = new Sprite2D
        {
            Texture = PixelArtFactory.GetPickupTexture(key),
            Position = new Vector2(0, -6),
            Scale = new Vector2(1.45f, 1.45f)
        };
        AddChild(_sprite);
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

        // 落地弹跳动画
        if (_hopHeight > 0f || _hopVelY > 0f)
        {
            _hopHeight += _hopVelY * dt;
            _hopVelY -= 380f * dt;
            GlobalPosition += _scatterVel * dt;
            _scatterVel = _scatterVel.Lerp(Vector2.Zero, MathF.Min(1f, dt * 6f));
            if (_hopHeight <= 0f)
            {
                _hopHeight = 0f;
                _hopVelY = 0f;
            }
        }
        else
        {
            _bobTime += dt * 4.5f;
        }

        GlobalPosition = new Vector2(GlobalPosition.X, Mathf.Clamp(GlobalPosition.Y, 126f, 338f));
        _sprite.Position = new Vector2(0, -6f - _hopHeight - MathF.Sin(_bobTime) * 2f);

        // 自动磁吸拾取（清房全图磁吸时直接高速飞入玩家囊中！）
        var players = GetTree().GetNodesInGroup("player");
        if (players.Count == 0 || players[0] is not PlayerController player || player.IsDead)
            return;

        Vector2 toPlayer = player.GlobalPosition - GlobalPosition;
        float dist = toPlayer.Length();
        if (_globalMagnet && dist > 1f)
            GlobalPosition += toPlayer.Normalized() * (340f * dt);
        else if (dist < 62f && _hopHeight < 4f)
            GlobalPosition += toPlayer.Normalized() * (175f * dt);

        if (dist <= 18f)
            Collect(player);
    }

    private void Collect(PlayerController player)
    {
        var parent = GetParent();
        switch (Type)
        {
            case PickupType.Coin:
                OnCoinPicked?.Invoke(Value);
                AudioManager.Instance?.PlaySfx("coin", 0.08f, -7f);
                if (parent != null)
                    FloatingText.Spawn(parent, GlobalPosition + new Vector2(0, -18), $"+{Value}G", new Color("#fee761"), 11);
                break;

            case PickupType.Health:
                int healed = player.Health.Heal(Value);
                AudioManager.Instance?.PlaySfx("pickup", 0.05f, -6f);
                if (parent != null)
                    FloatingText.Spawn(parent, GlobalPosition + new Vector2(0, -18), healed > 0 ? $"+{healed} HP" : "HP FULL", new Color("#63c74d"), 11);
                break;

            case PickupType.Ammo:
                int gained = player.RefillAmmo(Value);
                AudioManager.Instance?.PlaySfx("pickup", 0.06f, -6f);
                if (parent != null)
                    FloatingText.Spawn(parent, GlobalPosition + new Vector2(0, -18), gained > 0 ? $"+{gained} AMMO" : "AMMO FULL", new Color("#5fcde4"), 11);
                break;
        }

        QueueFree();
    }
}
