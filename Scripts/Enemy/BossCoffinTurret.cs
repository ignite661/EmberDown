using System;
using System.Collections.Generic;
using EmberDown.Autoloads;
using EmberDown.Combat;
using EmberDown.Player;
using EmberDown.Utils;
using Godot;

namespace EmberDown.Enemy;

/// <summary>
/// 守棺苦行王 P2 独立悬浮十字青铜棺炮台：
/// 正常模式每 3.5s 在玩家脚底生成十字天罚预警并在 0.85s 后降下审判光柱；
/// 终结模式接管西撒式天降永眠墓碑导演，Boss 释放后仍独立完成砸棺立碑并永久矗立战场。
/// </summary>
public partial class BossCoffinTurret : Node2D
{
    private enum TurretMode
    {
        Hover,
        Charge,
        Fire,
        Finale
    }

    private sealed class TurretParticle
    {
        public Vector2 Pos;
        public Vector2 Vel;
        public float Gravity;
        public float Life;
        public float MaxLife;
        public float Size;
        public Color Color;
    }

    private const float VisualScale = 0.86f;
    private const float GroundCenterOffsetY = -48.2f;
    private const float HoverCenterOffsetY = -66f;
    private const float FinaleHighOffsetY = -148f;
    private const float ChargeDuration = 0.85f;
    private const float FireDuration = 0.40f;
    private const float StrikeInterval = 3.5f;

    private Node2D _combatRoot;
    private StageCamera _camera;
    private float _minX;
    private float _maxX;
    private float _minY;
    private float _maxY;
    private float _orbitSide = 1f;

    private Texture2D[] _idleFrames;
    private SpriteFrames _spriteFrames;
    private AnimatedSprite2D _sprite;
    private readonly List<string> _availableAnimations = new();
    private bool _placeholder;

    private TurretMode _mode = TurretMode.Hover;
    private float _modeTimer;
    private float _time;
    private float _attackCooldown = StrikeInterval;
    private Vector2 _strikePos;
    private float _centerOffsetY = HoverCenterOffsetY;
    private float _jitterX;

    private int _finalePhase;
    private float _finaleTimer;
    private Vector2 _finaleStartPos;
    private float _finaleStartCenter;
    private Vector2 _finaleGroundPos;
    private AnimatedSprite2D _collapseSprite;
    private float _impactRingTimer;
    private readonly List<TurretParticle> _particles = new();

    public void Initialize(
        Node2D combatRoot,
        StageCamera camera,
        Vector2 startGroundPos,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float orbitSide = 1f)
    {
        _combatRoot = combatRoot;
        _camera = camera;
        _minX = minX;
        _maxX = maxX;
        _minY = minY;
        _maxY = maxY;
        _orbitSide = orbitSide >= 0f ? 1f : -1f;
        GlobalPosition = startGroundPos;
        TextureFilter = TextureFilterEnum.Nearest;
        ZIndex = 32;

        _idleFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/coffin_turret_idle6.png", 6);
        Texture2D[] chargeFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/coffin_turret_charge6.png", 6);
        Texture2D[] fireFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/coffin_turret_fire6.png", 6);
        Texture2D[] tombFrames = PixelArtFactory.LoadExternalSpriteSheet("res://Assets/Sprites/Enemies/coffin_turret_tomb_slam8.png", 8);

        _spriteFrames = new SpriteFrames();
        TryBuildAnimation("idle", _idleFrames, 0.110f, true);
        TryBuildAnimation("charge", chargeFrames, 0.085f, true);
        TryBuildAnimation("fire", fireFrames, 0.065f, true);
        TryBuildAnimation("tomb_slam", tombFrames, 0.075f, false);

        _placeholder = _availableAnimations.Count == 0;
        if (!_placeholder)
        {
            _sprite = new AnimatedSprite2D
            {
                SpriteFrames = _spriteFrames,
                Centered = true,
                Scale = new Vector2(VisualScale, VisualScale),
                TextureFilter = TextureFilterEnum.Nearest,
                ZIndex = 1
            };
            AddChild(_sprite);
            PlayAnim("idle");
        }
        ApplySpriteOffset();
    }

    private void TryBuildAnimation(string name, Texture2D[] frames, float interval, bool loop)
    {
        if (frames == null || frames.Length == 0) return;
        _spriteFrames.AddAnimation(name);
        _spriteFrames.SetAnimationSpeed(name, 1f / MathF.Max(0.02f, interval));
        _spriteFrames.SetAnimationLoop(name, loop);
        foreach (Texture2D tex in frames)
            _spriteFrames.AddFrame(name, tex);
        _availableAnimations.Add(name);
    }

    private void PlayAnim(string requested)
    {
        if (_placeholder || _sprite == null || _spriteFrames == null) return;
        string target = requested;
        if (!_spriteFrames.HasAnimation(target))
        {
            if (_spriteFrames.HasAnimation("idle"))
                target = "idle";
            else if (_availableAnimations.Count > 0)
                target = _availableAnimations[0];
            else
                return;
        }
        _sprite.Play(target);
    }

    private void ApplySpriteOffset()
    {
        if (_sprite != null)
            _sprite.Position = new Vector2(_jitterX, _centerOffsetY);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _time += dt;

        if (_mode == TurretMode.Finale)
        {
            UpdateFinale(dt);
            UpdateParticles(dt);
            QueueRedraw();
            return;
        }

        _attackCooldown -= dt;
        switch (_mode)
        {
            case TurretMode.Hover:
                UpdateHover(dt);
                break;
            case TurretMode.Charge:
                UpdateCharge(dt);
                break;
            case TurretMode.Fire:
                UpdateFire(dt);
                break;
        }

        UpdateParticles(dt);
        QueueRedraw();
    }

    private PlayerController FindPlayer()
    {
        if (!IsInsideTree()) return null;
        var players = GetTree().GetNodesInGroup("player");
        return players.Count > 0 ? players[0] as PlayerController : null;
    }

    private void UpdateHover(float dt)
    {
        _centerOffsetY = HoverCenterOffsetY + MathF.Sin(_time * 3.2f) * 6f;
        _jitterX = 0f;
        ApplySpriteOffset();

        PlayerController player = FindPlayer();
        Vector2 desired = GlobalPosition;
        if (player != null && !player.IsDead)
        {
            float lowX = _minX + 60f;
            float highX = _maxX - 60f;
            float desiredX = Mathf.Clamp(player.GlobalPosition.X + _orbitSide * 140f, lowX, highX);
            if (MathF.Abs(desiredX - player.GlobalPosition.X) < 90f)
            {
                float opposite = Mathf.Clamp(player.GlobalPosition.X - _orbitSide * 140f, lowX, highX);
                if (MathF.Abs(opposite - player.GlobalPosition.X) > MathF.Abs(desiredX - player.GlobalPosition.X))
                {
                    _orbitSide *= -1f;
                    desiredX = opposite;
                }
            }
            float desiredY = Mathf.Clamp(player.GlobalPosition.Y - 46f, _minY + 20f, _maxY - 40f);
            desired = new Vector2(desiredX, desiredY);
            GlobalPosition = GlobalPosition.MoveToward(desired, 46f * dt);

            if (_attackCooldown <= 0f)
                BeginStrikeCharge(player);
        }
    }

    private void BeginStrikeCharge(PlayerController player)
    {
        _mode = TurretMode.Charge;
        _modeTimer = 0f;
        _attackCooldown = StrikeInterval;
        _strikePos = player.GlobalPosition;
        PlayAnim("charge");
    }

    private void UpdateCharge(float dt)
    {
        _modeTimer += dt;
        _centerOffsetY = HoverCenterOffsetY + MathF.Sin(_time * 3.2f) * 6f;
        _jitterX = MathF.Sin(_modeTimer * 52f) * 1.4f;
        ApplySpriteOffset();

        if (_modeTimer >= ChargeDuration)
        {
            _mode = TurretMode.Fire;
            _modeTimer = 0f;
            ResolveStrike();
            PlayAnim("fire");
        }
    }

    private void ResolveStrike()
    {
        PlayerController player = FindPlayer();
        if (player != null && !player.IsDead)
        {
            float dx = player.GlobalPosition.X - _strikePos.X;
            float dy = player.GlobalPosition.Y - _strikePos.Y;
            if (MathF.Abs(dx) <= 34f && MathF.Abs(dy) <= 22f)
            {
                Vector2 pushDir = new(dx >= 0f ? 1f : -1f, 0f);
                player.ReceiveHit(1, pushDir * 135f);
            }
        }

        SpawnStrikeBurst(_strikePos, 18, false);
        _camera?.AddShake(3.6f);
        AudioManager.Instance?.PlaySfx("crit_headshot", 0.06f, -5f);
    }

    private void UpdateFire(float dt)
    {
        _modeTimer += dt;
        _centerOffsetY = HoverCenterOffsetY + MathF.Sin(_time * 3.2f) * 6f;
        _jitterX = 0f;
        ApplySpriteOffset();

        if (_modeTimer >= FireDuration)
        {
            _mode = TurretMode.Hover;
            _modeTimer = 0f;
            PlayAnim("idle");
        }
    }

    /// <summary>
    /// 西撒同款终结导演：0.55s 飞抵高空 → 0.45s 悲壮悬停蓄势 → 0.14s 天降重砸 → 永久立碑。
    /// </summary>
    public void BeginCaesarTombFinale(
        Vector2 bossGroundPos,
        bool bossFacingLeft,
        Texture2D[] collapseFrames,
        float bossScale,
        float bossOffsetY,
        StageCamera camera)
    {
        _camera = camera ?? _camera;
        _mode = TurretMode.Finale;
        _finalePhase = 1;
        _finaleTimer = 0f;
        _finaleStartPos = GlobalPosition;
        _finaleStartCenter = _centerOffsetY;
        _finaleGroundPos = bossGroundPos;
        _jitterX = 0f;
        _impactRingTimer = 0f;
        _strikePos = Vector2.Zero;
        PlayAnim("idle");

        Texture2D[] collapseToUse = collapseFrames != null && collapseFrames.Length > 0 ? collapseFrames : _idleFrames;
        if (collapseToUse != null && collapseToUse.Length > 0)
        {
            var sf = new SpriteFrames();
            sf.AddAnimation("collapse");
            sf.SetAnimationSpeed("collapse", 1f / 0.095f);
            sf.SetAnimationLoop("collapse", false);
            foreach (Texture2D tex in collapseToUse)
                sf.AddFrame("collapse", tex);

            _collapseSprite = new AnimatedSprite2D
            {
                SpriteFrames = sf,
                GlobalPosition = bossGroundPos + new Vector2(0f, bossOffsetY),
                Scale = new Vector2(bossScale, bossScale),
                FlipH = bossFacingLeft,
                TextureFilter = TextureFilterEnum.Nearest,
                ZIndex = 19
            };
            Node2D root = _combatRoot != null && IsInstanceValid(_combatRoot) ? _combatRoot : GetParent() as Node2D;
            root?.AddChild(_collapseSprite);
            _collapseSprite.Play("collapse");
        }
    }

    private void UpdateFinale(float dt)
    {
        _finaleTimer += dt;
        if (_impactRingTimer > 0f)
            _impactRingTimer = MathF.Max(0f, _impactRingTimer - dt);

        switch (_finalePhase)
        {
            case 1:
            {
                float p = Mathf.Clamp(_finaleTimer / 0.55f, 0f, 1f);
                float ease = 1f - (1f - p) * (1f - p);
                GlobalPosition = _finaleStartPos.Lerp(_finaleGroundPos, ease);
                _centerOffsetY = Mathf.Lerp(_finaleStartCenter, FinaleHighOffsetY, ease);
                _jitterX = 0f;
                ApplySpriteOffset();
                if (_finaleTimer >= 0.55f)
                {
                    GlobalPosition = _finaleGroundPos;
                    _centerOffsetY = FinaleHighOffsetY;
                    _finalePhase = 2;
                    _finaleTimer = 0f;
                }
                break;
            }
            case 2:
            {
                float p = Mathf.Clamp(_finaleTimer / 0.45f, 0f, 1f);
                float amp = 1.4f + 3.8f * p;
                _jitterX = MathF.Sin(_finaleTimer * 105f) * amp;
                _centerOffsetY = FinaleHighOffsetY + MathF.Cos(_finaleTimer * 128f) * (1.1f + 2.4f * p);
                ApplySpriteOffset();
                if (_finaleTimer >= 0.45f)
                {
                    _finalePhase = 3;
                    _finaleTimer = 0f;
                    _jitterX = 0f;
                }
                break;
            }
            case 3:
            {
                float p = Mathf.Clamp(_finaleTimer / 0.14f, 0f, 1f);
                float ease = p * p;
                GlobalPosition = _finaleGroundPos;
                _centerOffsetY = Mathf.Lerp(FinaleHighOffsetY, GroundCenterOffsetY, ease);
                _jitterX = 0f;
                ApplySpriteOffset();
                if (_finaleTimer >= 0.14f)
                {
                    _finalePhase = 4;
                    _finaleTimer = 0f;
                    _centerOffsetY = GroundCenterOffsetY;
                    ApplySpriteOffset();
                    TriggerTombImpact();
                }
                break;
            }
            case 4:
            default:
                _centerOffsetY = GroundCenterOffsetY;
                _jitterX = 0f;
                break;
        }
    }

    private void TriggerTombImpact()
    {
        if (_collapseSprite != null && IsInstanceValid(_collapseSprite))
        {
            _collapseSprite.QueueFree();
            _collapseSprite = null;
        }

        _camera?.TriggerHitstop(0.085f);
        _camera?.AddShake(10.5f);
        AudioManager.Instance?.PlaySfx("crit_melee", 0f, 0f);
        AudioManager.Instance?.PlaySfx("enemy_die", 0.02f, -1f);
        PlayAnim("tomb_slam");
        ZIndex = 0; // 落地化为永久墓碑后回归正常 YSort 纵深层次
        _finalePhase = 4;
        _finaleTimer = 0f;
        _impactRingTimer = 0.55f;
        SpawnStrikeBurst(GlobalPosition + new Vector2(0f, -6f), 24, true);

        Node root = _combatRoot != null && IsInstanceValid(_combatRoot) ? _combatRoot : GetParent();
        if (root != null)
            FloatingText.Spawn(root, GlobalPosition + new Vector2(0f, -132f), "安息于圣棺之下...", new Color("#f2c97d"), 14, burstPop: true);
    }

    private void SpawnStrikeBurst(Vector2 worldPos, int count, bool finale)
    {
        for (int i = 0; i < count; i++)
        {
            float ang = count == 24
                ? i * MathF.Tau / count + (float)GD.RandRange(-0.10, 0.10)
                : (float)GD.RandRange(0.0, Math.Tau);
            float speed = finale ? (float)GD.RandRange(75.0, 290.0) : (float)GD.RandRange(55.0, 185.0);
            float life = finale ? (float)GD.RandRange(0.45, 0.85) : (float)GD.RandRange(0.28, 0.52);
            Color col;
            if (finale)
            {
                col = i % 3 == 0
                    ? new Color("#e8dcc0")
                    : (i % 3 == 1 ? new Color("#9c1428") : new Color("#ff8a3d"));
            }
            else
            {
                col = i % 3 == 0 ? new Color("#fff1b8") : (i % 3 == 1 ? new Color("#ffd447") : new Color("#ff3b5c"));
            }
            float upBias = finale ? -90f : -25f;
            _particles.Add(new TurretParticle
            {
                Pos = worldPos + new Vector2((float)GD.RandRange(-6.0, 6.0), (float)GD.RandRange(-4.0, 4.0)),
                Vel = new Vector2(MathF.Cos(ang) * speed, MathF.Sin(ang) * speed * 0.62f + upBias),
                Gravity = finale ? 190f : 110f,
                Life = life,
                MaxLife = life,
                Size = i % 4 == 0 ? 3f : 2f,
                Color = col
            });
        }
    }

    private void UpdateParticles(float dt)
    {
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            TurretParticle p = _particles[i];
            p.Life -= dt;
            if (p.Life <= 0f)
            {
                _particles.RemoveAt(i);
                continue;
            }
            p.Vel = new Vector2(p.Vel.X, p.Vel.Y + p.Gravity * dt);
            p.Pos += p.Vel * dt;
        }
    }

    public override void _Draw()
    {
        DrawGroundShadow();

        if (_placeholder)
            DrawPlaceholderCross();

        if (_mode == TurretMode.Charge)
            DrawStrikeWarning();
        else if (_mode == TurretMode.Fire)
            DrawStrikeBeam();

        if (_mode == TurretMode.Finale)
        {
            if (_finalePhase == 2 || _finalePhase == 3)
                DrawFinaleCrossFlash();
            if (_impactRingTimer > 0f)
                DrawImpactRing();
        }

        foreach (TurretParticle p in _particles)
        {
            float fade = MathF.Max(0f, p.Life / p.MaxLife);
            Vector2 local = p.Pos - GlobalPosition;
            Color c = new(p.Color.R, p.Color.G, p.Color.B, p.Color.A * fade);
            DrawRect(new Rect2(local.X - p.Size * 0.5f, local.Y - p.Size * 0.5f, p.Size, p.Size), c);
        }
    }

    private void DrawGroundShadow()
    {
        if (_mode == TurretMode.Finale && _finalePhase >= 2)
        {
            float lockProgress = _finalePhase == 2 ? Mathf.Clamp(_finaleTimer / 0.45f, 0f, 1f) : 1f;
            float rx = Mathf.Lerp(66f, 26f, lockProgress);
            float ry = Mathf.Lerp(19f, 7f, lockProgress);
            Color redShadow = new(0.62f, 0.055f, 0.12f, 0.50f + 0.32f * lockProgress);
            DrawPixelEllipse(Vector2.Zero, rx, ry, redShadow);
            DrawPixelEllipse(Vector2.Zero, rx * 0.62f, ry * 0.62f, new Color(0.85f, 0.08f, 0.14f, 0.22f + 0.25f * lockProgress));
            return;
        }

        DrawPixelEllipse(Vector2.Zero, 36f, 10f, new Color(0f, 0f, 0f, 0.42f));
        DrawPixelEllipse(Vector2.Zero, 24f, 6.5f, new Color(0f, 0f, 0f, 0.26f));
    }

    private void DrawPixelEllipse(Vector2 center, float rx, float ry, Color color)
    {
        int rows = Math.Max(2, (int)(ry * 2f));
        float rowH = ry * 2f / rows;
        for (int i = 0; i < rows; i++)
        {
            float ny = ((i + 0.5f) / rows) * 2f - 1f;
            float halfW = rx * MathF.Sqrt(MathF.Max(0f, 1f - ny * ny));
            float y = center.Y - ry + i * rowH;
            DrawRect(new Rect2(center.X - halfW, y, halfW * 2f, MathF.Max(1f, rowH + 0.4f)), color);
        }
    }

    private void DrawPlaceholderCross()
    {
        Vector2 c = new(_jitterX, _centerOffsetY);
        float s = VisualScale;
        Color dark = new("#5e4229");
        Color bronze = new("#b07b42");
        Color gold = new("#e8c478");
        DrawRect(new Rect2(c.X - 8f * s, c.Y - 46f * s, 16f * s, 92f * s), dark);
        DrawRect(new Rect2(c.X - 30f * s, c.Y - 20f * s, 60f * s, 15f * s), dark);
        DrawRect(new Rect2(c.X - 5f * s, c.Y - 43f * s, 10f * s, 86f * s), bronze);
        DrawRect(new Rect2(c.X - 27f * s, c.Y - 17f * s, 54f * s, 9f * s), bronze);
        DrawRect(new Rect2(c.X - 2f * s, c.Y - 40f * s, 4f * s, 36f * s), gold);
        DrawRect(new Rect2(c.X - 22f * s, c.Y - 15f * s, 26f * s, 3f * s), gold);
    }

    private void DrawStrikeWarning()
    {
        Vector2 s = _strikePos - GlobalPosition;
        float p = Mathf.Clamp(_modeTimer / ChargeDuration, 0f, 1f);
        float pulse = 0.58f + 0.42f * MathF.Sin(_modeTimer * 27f);
        Color red = new("#e83868", 0.42f + 0.38f * pulse);
        Color gold = new("#ffd447", 0.58f + 0.40f * pulse);
        Color whiteGold = new("#fff1b8", 0.62f + 0.36f * pulse);

        // 血月炽金十字地面法阵
        DrawLine(s + new Vector2(-86f, 0f), s + new Vector2(86f, 0f), new Color("#9c1428", 0.42f + 0.32f * p), 6f);
        DrawLine(s + new Vector2(0f, -48f), s + new Vector2(0f, 48f), new Color("#9c1428", 0.42f + 0.32f * p), 6f);
        DrawLine(s + new Vector2(-78f, 0f), s + new Vector2(78f, 0f), gold, 2.4f + 1.2f * p);
        DrawLine(s + new Vector2(0f, -40f), s + new Vector2(0f, 40f), red, 2.4f + 1.2f * p);

        // 椭圆外环
        const int segs = 20;
        float rx = 42f - 8f * p;
        float ry = rx * 0.46f;
        Vector2 prev = s + new Vector2(rx, 0f);
        for (int i = 1; i <= segs; i++)
        {
            float ang = i * MathF.Tau / segs;
            Vector2 next = s + new Vector2(MathF.Cos(ang) * rx, MathF.Sin(ang) * ry);
            DrawLine(prev, next, new Color("#ff3b5c", 0.42f + 0.38f * p), 1.8f);
            prev = next;
        }

        // 收缩准星四角框
        float halfW = Mathf.Lerp(50f, 34f, p);
        float halfH = Mathf.Lerp(35f, 22f, p);
        float bracket = 12f;
        Vector2 tl = s + new Vector2(-halfW, -halfH);
        Vector2 tr = s + new Vector2(halfW, -halfH);
        Vector2 bl = s + new Vector2(-halfW, halfH);
        Vector2 br = s + new Vector2(halfW, halfH);
        DrawLine(tl, tl + new Vector2(bracket, 0f), whiteGold, 2.6f);
        DrawLine(tl, tl + new Vector2(0f, bracket * 0.72f), whiteGold, 2.6f);
        DrawLine(tr, tr + new Vector2(-bracket, 0f), whiteGold, 2.6f);
        DrawLine(tr, tr + new Vector2(0f, bracket * 0.72f), whiteGold, 2.6f);
        DrawLine(bl, bl + new Vector2(bracket, 0f), whiteGold, 2.6f);
        DrawLine(bl, bl + new Vector2(0f, -bracket * 0.72f), whiteGold, 2.6f);
        DrawLine(br, br + new Vector2(-bracket, 0f), whiteGold, 2.6f);
        DrawLine(br, br + new Vector2(0f, -bracket * 0.72f), whiteGold, 2.6f);

        DrawRect(new Rect2(s.X - 3f, s.Y - 3f, 6f, 6f), new Color("#fff1b8", 0.92f));
    }

    private void DrawStrikeBeam()
    {
        Vector2 s = _strikePos - GlobalPosition;
        float p = Mathf.Clamp(_modeTimer / FireDuration, 0f, 1f);
        float alpha = 1f - p * 0.26f;
        float width = 26f + 4f * MathF.Sin(_modeTimer * 68f) - 7f * p;
        float topY = -380f;
        float height = s.Y - topY;
        if (height < 1f) height = 1f;

        DrawRect(new Rect2(s.X - width * 1.65f, topY, width * 3.3f, height), new Color("#9c1428", 0.40f * alpha));
        DrawRect(new Rect2(s.X - width * 0.85f, topY, width * 1.7f, height), new Color("#ff551f", 0.88f * alpha));
        DrawRect(new Rect2(s.X - width * 0.42f, topY, width * 0.84f, height), new Color("#ffd447", 0.96f * alpha));
        DrawRect(new Rect2(s.X - width * 0.14f, topY, width * 0.28f, height), new Color("#fff7db", alpha));

        float halfBar = 74f - 22f * p;
        DrawRect(new Rect2(s.X - halfBar, s.Y - 16f, halfBar * 2f, 12f), new Color("#9c1428", 0.72f * alpha));
        DrawRect(new Rect2(s.X - halfBar * 0.86f, s.Y - 12f, halfBar * 1.72f, 7f), new Color("#ffd447", 0.95f * alpha));
        DrawRect(new Rect2(s.X - halfBar * 0.60f, s.Y - 10f, halfBar * 1.20f, 3f), new Color("#fff7db", alpha));
        DrawPixelEllipse(s, 46f * (1f - 0.18f * p), 14f, new Color("#ff551f", 0.34f * alpha));

        // 垂直光柱两侧像素火星
        for (int i = 0; i < 18; i++)
        {
            float fy = (i * 0.113f + _modeTimer * 2.7f) % 1f;
            float side = i % 2 == 0 ? 1f : -1f;
            float px = s.X + side * (width * 0.9f + 3f + (i % 3) * 4f);
            float py = topY + fy * height;
            DrawRect(new Rect2(px - 1.5f, py - 1.5f, 3f, 3f), i % 3 == 0 ? new Color("#fff1b8", 0.9f * alpha) : new Color("#ffd447", 0.72f * alpha));
        }
    }

    private void DrawFinaleCrossFlash()
    {
        Vector2 c = new(_jitterX, _centerOffsetY);
        float p = _finalePhase == 2 ? Mathf.Clamp(_finaleTimer / 0.45f, 0f, 1f) : 1f;
        float pulse = 0.76f + 0.24f * MathF.Sin(_time * 52f);
        float horizontal = 70f + 36f * p;
        float vertical = 84f + 42f * p;
        DrawRect(new Rect2(c.X - horizontal, c.Y - 5f, horizontal * 2f, 10f), new Color("#9c1428", 0.58f));
        DrawRect(new Rect2(c.X - 5f, c.Y - vertical, 10f, vertical * 2f), new Color("#9c1428", 0.58f));
        DrawRect(new Rect2(c.X - horizontal * 0.82f, c.Y - 2.5f, horizontal * 1.64f, 5f), new Color("#ffd447", 0.94f * pulse));
        DrawRect(new Rect2(c.X - 2.5f, c.Y - vertical * 0.82f, 5f, vertical * 1.64f), new Color("#ffd447", 0.94f * pulse));
        DrawRect(new Rect2(c.X - horizontal * 0.48f, c.Y - 1.5f, horizontal * 0.96f, 3f), new Color("#fff7db", pulse));
        DrawRect(new Rect2(c.X - 1.5f, c.Y - vertical * 0.48f, 3f, vertical * 0.96f), new Color("#fff7db", pulse));
        DrawArc(c, 25f + 8f * p, 0f, MathF.Tau, 24, new Color("#ff3b5c", 0.75f), 2.4f);
        DrawArc(c, 15f + 4f * p, 0f, MathF.Tau, 20, new Color("#fff1b8", 0.88f), 2f);
    }

    private void DrawImpactRing()
    {
        float life = _impactRingTimer / 0.55f;
        float progress = 1f - life;
        float rx = Mathf.Lerp(18f, 104f, progress);
        float ry = rx * 0.32f;
        const int dots = 26;
        for (int i = 0; i < dots; i++)
        {
            float ang = i * MathF.Tau / dots;
            Vector2 pos = new(MathF.Cos(ang) * rx, MathF.Sin(ang) * ry);
            float size = i % 3 == 0 ? 4f : 3f;
            Color col = i % 3 == 0
                ? new Color("#ff8a3d", life * 0.80f)
                : new Color("#8d8099", life * 0.66f);
            DrawRect(new Rect2(pos.X - size * 0.5f, pos.Y - size * 0.5f, size, size), col);
        }
    }
}
