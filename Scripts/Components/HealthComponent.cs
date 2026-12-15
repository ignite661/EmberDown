using System;
using Godot;

namespace EmberDown.Components;

public partial class HealthComponent : Node
{
    [Signal] public delegate void HealthChangedEventHandler(int current, int max);
    [Signal] public delegate void DamagedEventHandler(int amount, Vector2 knockback);
    [Signal] public delegate void DiedEventHandler();

    public int MaxHp { get; private set; } = 100;
    public int CurrentHp { get; private set; } = 100;
    public float InvincibleDuration { get; set; } = 0f;
    public bool IsDead => CurrentHp <= 0;
    public bool IsInvincible => _invincibleTimer > 0f;

    private float _invincibleTimer;

    public void Initialize(int maxHp, float invincibleDuration = 0f)
    {
        MaxHp = Math.Max(1, maxHp);
        CurrentHp = MaxHp;
        InvincibleDuration = invincibleDuration;
        _invincibleTimer = 0f;
        EmitSignal(SignalName.HealthChanged, CurrentHp, MaxHp);
    }

    public override void _Process(double delta)
    {
        if (_invincibleTimer > 0f)
            _invincibleTimer = MathF.Max(0f, _invincibleTimer - (float)delta);
    }

    public bool TakeDamage(int amount, Vector2 knockback, float? invulnOverride = null)
    {
        if (IsDead || IsInvincible || amount <= 0)
            return false;

        CurrentHp = Math.Max(0, CurrentHp - amount);
        if (invulnOverride.HasValue)
            _invincibleTimer = MathF.Max(0f, invulnOverride.Value);
        else if (InvincibleDuration > 0f)
            _invincibleTimer = InvincibleDuration;

        EmitSignal(SignalName.HealthChanged, CurrentHp, MaxHp);
        EmitSignal(SignalName.Damaged, amount, knockback);

        if (CurrentHp <= 0)
            EmitSignal(SignalName.Died);

        return true;
    }

    /// <summary>
    /// 将当前生命抬升到至少 minHp（仅用于 Boss 阶段锁血保护，不改变最大生命）。
    /// </summary>
    public void ClampCurrentHpToAtLeast(int minHp)
    {
        if (IsDead) return;
        int clamped = Math.Clamp(minHp, 1, MaxHp);
        if (CurrentHp >= clamped) return;
        CurrentHp = clamped;
        EmitSignal(SignalName.HealthChanged, CurrentHp, MaxHp);
    }

    public int Heal(int amount)
    {
        if (IsDead || amount <= 0) return 0;
        int prev = CurrentHp;
        CurrentHp = Math.Min(MaxHp, CurrentHp + amount);
        int gained = CurrentHp - prev;
        if (gained > 0)
            EmitSignal(SignalName.HealthChanged, CurrentHp, MaxHp);
        return gained;
    }

    public void IncreaseMaxHp(int delta, bool healGained = true)
    {
        if (delta <= 0) return;
        MaxHp += delta;
        if (healGained && !IsDead)
            CurrentHp = Math.Min(MaxHp, CurrentHp + delta);
        EmitSignal(SignalName.HealthChanged, CurrentHp, MaxHp);
    }

    /// <summary>
    /// 降低生命上限（用于诅咒遗物与血祭奇遇，始终保留至少 minCap 点上限）。
    /// </summary>
    public void ReduceMaxHp(int delta, int minCap = 1)
    {
        if (delta <= 0) return;
        MaxHp = Math.Max(minCap, MaxHp - delta);
        if (CurrentHp > MaxHp)
            CurrentHp = MaxHp;
        EmitSignal(SignalName.HealthChanged, CurrentHp, MaxHp);
    }

    /// <summary>
    /// 仪式/献祭扣血（无视受击无敌帧与防反护符，默认至少保留 minRemain 点血防误杀）。
    /// </summary>
    public bool LoseHpDirect(int amount, int minRemain = 1)
    {
        if (IsDead || amount <= 0) return false;
        if (CurrentHp - amount < minRemain) return false;
        CurrentHp -= amount;
        EmitSignal(SignalName.HealthChanged, CurrentHp, MaxHp);
        return true;
    }
}
