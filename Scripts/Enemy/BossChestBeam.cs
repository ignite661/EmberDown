using System;
using System.Collections.Generic;
using EmberDown.Autoloads;
using EmberDown.Combat;
using EmberDown.Player;
using Godot;

namespace EmberDown.Enemy;

/// <summary>
/// 破棺秽渊招牌胸炮：1.15s 吸能预警 → 1.15s 四层厚重像素激光（0.22s 灼烧帧伤）→ 0.28s 收束余烬。
/// 全程 _Draw 硬像素绘制与局部粒子，无外部资源依赖。
/// </summary>
public partial class BossChestBeam : Node2D
{
    private sealed class BeamParticle
    {
        public Vector2 Pos;
        public Vector2 Vel;
        public float Life;
        public float MaxLife;
        public float Size;
        public Color Color;
    }

    private StageCamera _camera;
    private float _muzzleHeight = 48f;
    private int _facing = 1;
    private float _chargeSec = 1.15f;
    private float _fireSec = 1.15f;
    private float _beamLength = 680f;
    private float _elapsed;
    private bool _ignited;
    private bool _aborted;
    private bool _chargeShakeApplied;
    private float _chargeEmitTimer;
    private float _rumbleTimer;
    private float _fireEmitAccumulator;
    private float _recoveryEmitTimer;
    private float _flashRingTimer;
    private readonly List<BeamParticle> _particles = new();

    public void Initialize(
        Node2D combatRoot,
        StageCamera camera,
        Vector2 groundAnchor,
        float muzzleHeight,
        int facing,
        float chargeSec = 1.15f,
        float fireSec = 1.15f,
        float beamLength = 680f)
    {
        _camera = camera;
        _muzzleHeight = muzzleHeight;
        _facing = facing >= 0 ? 1 : -1;
        _chargeSec = MathF.Max(0.01f, chargeSec);
        _fireSec = MathF.Max(0.05f, fireSec);
        _beamLength = MathF.Max(120f, beamLength);
        GlobalPosition = groundAnchor;
        TextureFilter = TextureFilterEnum.Nearest;
        ZIndex = 94;
    }

    public void ForceAbort()
    {
        if (_aborted) return;
        _aborted = true;
        _particles.Clear();
        Visible = false;
        SetPhysicsProcess(false);
        if (IsInsideTree()) QueueFree();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_aborted) return;
        float dt = (float)delta;
        _elapsed += dt;
        float muzzleY = -_muzzleHeight;
        float fireEnd = _chargeSec + _fireSec;

        if (_elapsed < _chargeSec)
        {
            UpdateCharge(dt, muzzleY);
        }
        else if (_elapsed < fireEnd)
        {
            if (!_ignited)
                Ignite();
            UpdateFire(dt, muzzleY);
        }
        else
        {
            UpdateRecovery(dt, fireEnd);
        }

        UpdateParticles(dt);
        QueueRedraw();

        if (_elapsed >= fireEnd + 0.28f)
            QueueFree();
    }

    private void UpdateCharge(float dt, float muzzleY)
    {
        float chargeEnd = _chargeSec;
        if (!_chargeShakeApplied && _elapsed >= chargeEnd - 0.25f)
        {
            _chargeShakeApplied = true;
            _camera?.AddShake(1.2f);
        }

        _chargeEmitTimer -= dt;
        while (_chargeEmitTimer <= 0f)
        {
            _chargeEmitTimer += 0.055f;
            for (int i = 0; i < 2; i++)
            {
                float ang = (float)GD.RandRange(0.0, Math.Tau);
                float radius = (float)GD.RandRange(34.0, 62.0);
                Vector2 muzzle = new(0f, muzzleY);
                Vector2 pos = muzzle + new Vector2(MathF.Cos(ang) * radius, MathF.Sin(ang) * radius * 0.82f);
                float life = (float)GD.RandRange(0.24, 0.34);
                Vector2 vel = (muzzle - pos).Normalized() * (radius / life);
                _particles.Add(new BeamParticle
                {
                    Pos = pos,
                    Vel = vel,
                    Life = life,
                    MaxLife = life,
                    Size = i == 0 ? 3f : 2f,
                    Color = i == 0 ? new Color("#ff7a24") : new Color("#ffd447")
                });
            }
        }
    }

    private void Ignite()
    {
        _ignited = true;
        _rumbleTimer = 0f;
        _fireEmitAccumulator = 0f;
        _flashRingTimer = 0.18f;
        _camera?.AddShake(7.8f);
        _camera?.TriggerHitstop(0.036f);
        AudioManager.Instance?.PlaySfx("crit_melee", 0.02f, -1f);
    }

    private void UpdateFire(float dt, float muzzleY)
    {
        if (_flashRingTimer > 0f)
            _flashRingTimer = MathF.Max(0f, _flashRingTimer - dt);

        _rumbleTimer -= dt;
        if (_rumbleTimer <= 0f)
        {
            _rumbleTimer += 0.20f;
            _camera?.AddShake(2.4f);
            AudioManager.Instance?.PlaySfx("m4a1", 0.12f, -7f);
        }

        _fireEmitAccumulator += dt * 150f;
        while (_fireEmitAccumulator >= 1f)
        {
            _fireEmitAccumulator -= 1f;
            float sx = (float)GD.RandRange(8.0, _beamLength * 0.92f);
            float sy = muzzleY + (float)GD.RandRange(-14.0, 14.0);
            float life = (float)GD.RandRange(0.18, 0.34);
            _particles.Add(new BeamParticle
            {
                Pos = new Vector2(_facing * sx, sy),
                Vel = new Vector2(_facing * (float)GD.RandRange(260.0, 520.0), (float)GD.RandRange(-32.0, 32.0)),
                Life = life,
                MaxLife = life,
                Size = GD.Randf() < 0.35f ? 3f : 2f,
                Color = GD.Randf() < 0.34f ? new Color("#fff7db") : (GD.Randf() < 0.5f ? new Color("#ffd447") : new Color("#ff551f"))
            });
        }

        var players = GetTree().GetNodesInGroup("player");
        foreach (Node node in players)
        {
            if (node is not PlayerController player || player.IsDead) continue;
            float forward = (player.GlobalPosition.X - GlobalPosition.X) * _facing;
            if (forward >= -14f && MathF.Abs(player.GlobalPosition.Y - GlobalPosition.Y) <= 23f)
                player.ReceiveBeamTick(1, new Vector2(_facing * 150f, 0f));
        }
    }

    private void UpdateRecovery(float dt, float fireEnd)
    {
        _recoveryEmitTimer -= dt;
        if (_recoveryEmitTimer <= 0f && _elapsed - fireEnd < 0.22f)
        {
            _recoveryEmitTimer += 0.035f;
            float sx = _facing * (float)GD.RandRange(0.0, _beamLength * 0.75f);
            float life = (float)GD.RandRange(0.22, 0.36);
            _particles.Add(new BeamParticle
            {
                Pos = new Vector2(sx, -_muzzleHeight + (float)GD.RandRange(-10.0, 10.0)),
                Vel = new Vector2((float)GD.RandRange(-28.0, 28.0), (float)GD.RandRange(-38.0, -12.0)),
                Life = life,
                MaxLife = life,
                Size = GD.Randf() < 0.4f ? 3f : 2f,
                Color = GD.Randf() < 0.5f ? new Color("#9c1428") : new Color("#ff551f")
            });
        }
    }

    private void UpdateParticles(float dt)
    {
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            BeamParticle p = _particles[i];
            p.Life -= dt;
            if (p.Life <= 0f)
            {
                _particles.RemoveAt(i);
                continue;
            }
            p.Pos += p.Vel * dt;
        }
    }

    public override void _Draw()
    {
        float muzzleY = -_muzzleHeight;
        float fireEnd = _chargeSec + _fireSec;
        if (_elapsed < _chargeSec)
            DrawCharge(muzzleY);
        else if (_elapsed < fireEnd)
            DrawFire(muzzleY);
        else
            DrawRecovery(muzzleY, fireEnd);

        foreach (BeamParticle p in _particles)
        {
            float fade = MathF.Max(0f, p.Life / p.MaxLife);
            Color c = new(p.Color.R, p.Color.G, p.Color.B, p.Color.A * fade);
            DrawRect(new Rect2(p.Pos.X - p.Size * 0.5f, p.Pos.Y - p.Size * 0.5f, p.Size, p.Size), c);
        }
    }

    private void DrawCharge(float muzzleY)
    {
        float p = Mathf.Clamp(_elapsed / _chargeSec, 0f, 1f);
        float pulse = 0.55f + 0.45f * MathF.Sin(_elapsed * 36f);
        Vector2 muzzle = new(0f, muzzleY);
        float xStart = _facing > 0 ? 0f : -_beamLength;

        // 淡血红地面危险走廊：覆盖胸口高度上下各 21px 的 X 轴深度带
        float corridorAlpha = 0.065f + 0.095f * p + 0.025f * MathF.Sin(_elapsed * 22f);
        DrawRect(new Rect2(xStart, -21f, _beamLength, 42f), new Color(0.76f, 0.08f, 0.13f, MathF.Max(0f, corridorAlpha)));
        DrawLine(new Vector2(0f, -21f), new Vector2(_facing * _beamLength, -21f), new Color("#ff3b5c", 0.16f + 0.24f * p), 1.2f);
        DrawLine(new Vector2(0f, 21f), new Vector2(_facing * _beamLength, 21f), new Color("#ff3b5c", 0.16f + 0.24f * p), 1.2f);

        // X 轴全长震颤预警线：由细变粗、由暗红转为橙金高频闪烁
        float flick = 0.58f + 0.42f * MathF.Sin(_elapsed * 49f);
        float warnWidth = 1.2f + 3.4f * p;
        DrawLine(muzzle, new Vector2(_facing * _beamLength, muzzleY), new Color("#9c1428", 0.22f + 0.50f * p), warnWidth + 4f);
        DrawLine(muzzle, new Vector2(_facing * _beamLength, muzzleY), new Color(1f, 0.28f + 0.48f * p, 0.20f + 0.18f * p, 0.55f + 0.45f * flick), warnWidth);
        if (p > 0.55f)
        {
            DrawLine(muzzle, new Vector2(_facing * _beamLength, muzzleY), new Color("#fff0b8", 0.35f + 0.5f * flick), 1.2f);
        }

        // 高速脉动收缩能量核 + 8 条旋转吸聚弧线
        float coreRadius = Mathf.Lerp(19f, 10f, p) + 2.4f * MathF.Sin(_elapsed * 31f);
        DrawCircle(muzzle, MathF.Max(3f, coreRadius + 5f), new Color("#9c1428", 0.34f + 0.26f * pulse));
        DrawCircle(muzzle, MathF.Max(2f, coreRadius), new Color("#ff551f", 0.86f));
        DrawCircle(muzzle, MathF.Max(1f, coreRadius * 0.48f), new Color("#fff1b8", 0.96f));
        for (int i = 0; i < 8; i++)
        {
            float ang = _elapsed * 4.9f + i * MathF.Tau / 8f;
            float radius = Mathf.Lerp(38f, 19f, p) + MathF.Sin(_elapsed * 13f + i * 1.7f) * 3f;
            Color arcCol = i % 2 == 0 ? new Color("#ffd447", 0.68f + 0.28f * pulse) : new Color("#ff4d2e", 0.62f + 0.30f * pulse);
            DrawArc(muzzle, MathF.Max(4f, radius), ang, ang + 0.72f, 7, arcCol, 2.2f);
            Vector2 inner = muzzle + new Vector2(MathF.Cos(ang) * 11f, MathF.Sin(ang) * 11f);
            Vector2 outer = muzzle + new Vector2(MathF.Cos(ang) * MathF.Max(14f, radius - 3f), MathF.Sin(ang) * MathF.Max(14f, radius - 3f));
            DrawLine(outer, inner, new Color("#ff7a24", 0.20f + 0.30f * p), 1.2f);
        }

        if (p > 0.74f)
        {
            float chargeRing = 20f + (p - 0.74f) / 0.26f * 22f;
            DrawArc(muzzle, chargeRing, 0f, MathF.Tau, 28, new Color(1f, 0.97f, 0.84f, 0.35f + 0.45f * pulse), 2.2f);
        }
    }

    private void DrawFire(float muzzleY)
    {
        float t = _elapsed;
        Vector2 muzzle = new(0f, muzzleY);
        float xStart = _facing > 0 ? 0f : -_beamLength;
        float h1 = 34f + 4f * MathF.Sin(t * 42f);
        float h2 = 22f + 3f * MathF.Sin(t * 55f + 1f);
        float h3 = 12f + 2f * MathF.Sin(t * 71f + 2f);
        float h4 = 5f + 1f * MathF.Sin(t * 93f + 3f);

        // 地面灼热地裂余烬投影
        DrawRect(new Rect2(xStart, -2f, _beamLength, 4f), new Color("#9c1428", 0.42f + 0.16f * MathF.Sin(t * 32f)));
        DrawRect(new Rect2(xStart, 1f, _beamLength, 2f), new Color("#ff551f", 0.36f + 0.14f * MathF.Sin(t * 45f + 1f)));

        // 四层厚重像素光束：血月外晕 → 焦橙主束 → 炽金内流 → 灼白核心
        DrawRect(new Rect2(xStart, muzzleY - h1 * 0.5f, _beamLength, h1), new Color("#9c1428", 0.62f));
        DrawRect(new Rect2(xStart, muzzleY - h2 * 0.5f, _beamLength, h2), new Color("#ff551f", 0.90f));
        DrawRect(new Rect2(xStart, muzzleY - h3 * 0.5f, _beamLength, h3), new Color("#ffd447", 0.98f));
        DrawRect(new Rect2(xStart, muzzleY - h4 * 0.5f, _beamLength, h4), new Color("#fff7db", 1.0f));

        // 锯齿火星边缘：沿光束上下沿高频跳动的像素缺口与溅射火星
        float frameSeed = MathF.Floor(t * 32f) * 4.1414f;
        const int teeth = 34;
        for (int i = 0; i < teeth; i++)
        {
            float px = ((i + 0.5f) / teeth) * _beamLength * _facing;
            float jitter = MathF.Sin(i * 12.9898f + frameSeed);
            float tooth = 2f + MathF.Abs(jitter) * 5f;
            float side = i % 2 == 0 ? 1f : -1f;
            float edgeY = muzzleY + side * (h2 * 0.5f - 1f);
            DrawRect(new Rect2(px - 2f, side > 0 ? edgeY : edgeY - tooth, 4f, tooth), new Color("#ff7e29", 0.52f + 0.34f * MathF.Abs(jitter)));
            if (i % 4 == 0)
                DrawRect(new Rect2(px - 1f, side > 0 ? edgeY + tooth : edgeY - tooth - 2f, 2f, 2f), new Color("#fff1b8", 0.72f));
        }

        // 沿光束高速飞射的像素火星条纹
        for (int i = 0; i < 16; i++)
        {
            float phase = (i * 0.173f + t * (1.55f + i * 0.075f)) % 1f;
            float sx = _facing * phase * _beamLength;
            float sy = muzzleY + MathF.Sin(i * 2.31f + t * 18f) * (5f + (i % 3) * 5f);
            Color streak = i % 3 == 0 ? new Color("#fff7db", 0.86f) : (i % 3 == 1 ? new Color("#ffd447", 0.78f) : new Color("#ff7a24", 0.72f));
            DrawRect(new Rect2(sx - (_facing < 0 ? 8f : 0f), sy - 1f, 8f, 2f), streak);
        }

        // 胸口巨大闪烁十字星芒
        float star = 26f + 6f * MathF.Sin(t * 58f);
        DrawRect(new Rect2(muzzle.X - star, muzzle.Y - 3f, star * 2f, 6f), new Color("#ffd447", 0.94f));
        DrawRect(new Rect2(muzzle.X - 3f, muzzle.Y - star, 6f, star * 2f), new Color("#ffd447", 0.94f));
        DrawRect(new Rect2(muzzle.X - star * 0.55f, muzzle.Y - 1.5f, star * 1.1f, 3f), new Color("#fff7db", 1f));
        DrawRect(new Rect2(muzzle.X - 1.5f, muzzle.Y - star * 0.55f, 3f, star * 1.1f), new Color("#fff7db", 1f));
        DrawLine(muzzle + new Vector2(-star * 0.58f, -star * 0.58f), muzzle + new Vector2(star * 0.58f, star * 0.58f), new Color("#ff551f", 0.80f), 2.4f);
        DrawLine(muzzle + new Vector2(-star * 0.58f, star * 0.58f), muzzle + new Vector2(star * 0.58f, -star * 0.58f), new Color("#ff551f", 0.80f), 2.4f);
        DrawCircle(muzzle, 15f + 3f * MathF.Sin(t * 44f), new Color("#fff7db", 0.88f));

        if (_flashRingTimer > 0f)
        {
            float progress = 1f - _flashRingTimer / 0.18f;
            float ringRadius = 12f + progress * 72f;
            float ringAlpha = 1f - progress;
            DrawArc(muzzle, ringRadius, 0f, MathF.Tau, 32, new Color(1f, 0.97f, 0.85f, ringAlpha), 3.2f);
            DrawArc(muzzle, ringRadius * 0.72f, 0f, MathF.Tau, 28, new Color("#ffd447", ringAlpha * 0.85f), 2f);
        }
    }

    private void DrawRecovery(float muzzleY, float fireEnd)
    {
        float age = Mathf.Clamp((_elapsed - fireEnd) / 0.28f, 0f, 1f);
        float alpha = 1f - age;
        float h = MathF.Max(1f, 5f * (1f - age));
        Vector2 from = new(0f, muzzleY);
        Vector2 to = new(_facing * _beamLength, muzzleY);
        DrawLine(from, to, new Color("#9c1428", alpha * 0.42f), h + 4f);
        DrawLine(from, to, new Color("#ffd447", alpha * 0.55f), h + 1.5f);
        DrawLine(from, to, new Color("#fff7db", alpha), h);
    }
}
