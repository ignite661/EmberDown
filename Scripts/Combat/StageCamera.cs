using System;
using Godot;

namespace EmberDown.Combat;

public partial class StageCamera : Camera2D
{
    public Node2D Target { get; set; }
    public float MinX { get; set; } = 320f;
    public float MaxX { get; set; } = 1600f;
    public float FixedY { get; set; } = 180f;
    public float LookAheadDir { get; set; } = 1f;

    private bool _locked;
    private float _lockX;
    private float _smoothedLookAhead = 34f;
    private float _shakeStrength;
    private Vector2 _directionalKick;
    private ulong _hitstopEndUsec;
    private bool _inHitstop;

    public StageCamera()
    {
        ProcessCallback = Camera2DProcessCallback.Physics;
    }

    public override void _Ready()
    {
        Enabled = true;
        GlobalPosition = new Vector2(MinX, FixedY);
    }

    public override void _ExitTree()
    {
        if (_inHitstop)
        {
            Engine.TimeScale = 1.0;
            _inHitstop = false;
        }
    }

    public void LockAt(float centerX)
    {
        _locked = true;
        _lockX = Mathf.Clamp(centerX, MinX, MaxX);
    }

    public void Unlock()
    {
        _locked = false;
    }

    public void SnapTo(Vector2 position)
    {
        GlobalPosition = position;
        ResetPhysicsInterpolation();
    }

    public void AddShake(float amount)
    {
        _shakeStrength = MathF.Min(11f, _shakeStrength + amount);
    }

    public void AddDirectionalKick(Vector2 direction, float strength)
    {
        _directionalKick += direction.Normalized() * strength;
        AddShake(strength * 0.65f);
    }

    /// <summary>
    /// 近战/高能暴击极短卡肉微顿帧（真实墙钟计时，绝不卡死引擎时间缩放）。
    /// </summary>
    public void TriggerHitstop(float durationSec = 0.048f)
    {
        ulong now = Time.GetTicksUsec();
        ulong target = now + (ulong)(durationSec * 1_000_000.0);
        if (target > _hitstopEndUsec)
            _hitstopEndUsec = target;
        _inHitstop = true;
        Engine.TimeScale = 0.04;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        float targetLead = (LookAheadDir >= 0f ? 1f : -1f) * 34f;
        _smoothedLookAhead = Mathf.Lerp(_smoothedLookAhead, targetLead, MathF.Min(1f, dt * 4.8f));

        float desiredX = _locked
            ? _lockX
            : (Target != null ? Mathf.Clamp(Target.GlobalPosition.X + _smoothedLookAhead, MinX, MaxX) : MinX);

        float nextX = Mathf.Lerp(GlobalPosition.X, desiredX, MathF.Min(1f, dt * 8.5f));
        GlobalPosition = new Vector2(nextX, FixedY);
    }

    public override void _Process(double delta)
    {
        if (_inHitstop && Time.GetTicksUsec() >= _hitstopEndUsec)
        {
            Engine.TimeScale = 1.0;
            _inHitstop = false;
        }

        // 用真实未缩放增量平滑恢复震屏与定向冲量（原生高刷丝滑反馈）
        float realDt = (float)(Engine.TimeScale > 0.01 ? delta / Engine.TimeScale : 0.016);
        realDt = MathF.Min(realDt, 0.05f);

        Vector2 shakeOffset = Vector2.Zero;
        if (_shakeStrength > 0.05f)
        {
            shakeOffset = new Vector2(
                (float)GD.RandRange(-_shakeStrength, _shakeStrength),
                (float)GD.RandRange(-_shakeStrength, _shakeStrength));
            _shakeStrength = Mathf.Lerp(_shakeStrength, 0f, MathF.Min(1f, realDt * 18f));
        }
        else
        {
            _shakeStrength = 0f;
        }

        _directionalKick = _directionalKick.Lerp(Vector2.Zero, MathF.Min(1f, realDt * 22f));
        Offset = shakeOffset + _directionalKick;
    }
}
