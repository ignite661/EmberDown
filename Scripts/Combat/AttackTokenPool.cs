using System;
using System.Collections.Generic;

namespace EmberDown.Combat;

public enum AttackTokenKind
{
    Melee,
    Ranged
}

/// <summary>
/// 全局攻击令牌池（对标《鬼泣》《黑帝斯》《怒之铁拳 4》）：
/// - 严格限制同屏同时发起主动进攻的敌人数量（默认最多 2 近战/扑击 + 2 远程开火），
///   配合最小错峰间隔（Stagger）与 Boss 冲锋压制机制，绝对保护 1.15s 严格翻滚冷却的公平动作手感；
/// - 内置租约自动过期（TTL）与死亡/打断即时归还，杜绝任何情况下令牌泄漏死锁。
/// </summary>
public sealed class AttackTokenPool
{
    private readonly Dictionary<ulong, float> _meleeHolders = new();
    private readonly Dictionary<ulong, float> _rangedHolders = new();

    public int MaxMeleeTokens { get; private set; } = 2;
    public int MaxRangedTokens { get; private set; } = 2;
    public float MeleeStaggerSeconds { get; private set; } = 0.28f;
    public float RangedStaggerSeconds { get; private set; } = 0.42f;

    private float _elapsed;
    private float _lastMeleeGrantTime = -10f;
    private float _lastRangedGrantTime = -10f;
    private bool _bossPressureActive;

    public int EffectiveMaxMelee => _bossPressureActive
        ? Math.Max(1, MaxMeleeTokens - 1)
        : MaxMeleeTokens;

    public int ActiveMeleeCount => _meleeHolders.Count;
    public int ActiveRangedCount => _rangedHolders.Count;

    public void Configure(
        int maxMelee = 2,
        int maxRanged = 2,
        float meleeStagger = 0.28f,
        float rangedStagger = 0.42f)
    {
        MaxMeleeTokens = Math.Max(1, maxMelee);
        MaxRangedTokens = Math.Max(1, maxRanged);
        MeleeStaggerSeconds = MathF.Max(0f, meleeStagger);
        RangedStaggerSeconds = MathF.Max(0f, rangedStagger);
    }

    public void Reset()
    {
        _meleeHolders.Clear();
        _rangedHolders.Clear();
        _elapsed = 0f;
        _lastMeleeGrantTime = -10f;
        _lastRangedGrantTime = -10f;
        _bossPressureActive = false;
    }

    public void Update(float dt)
    {
        _elapsed += dt;
        PruneExpired(_meleeHolders);
        PruneExpired(_rangedHolders);
    }

    /// <summary>
    /// 当关底 Boss 正在蓄力或重装冲锋时压低普通近战并发上限，防止无解双杀夹击。
    /// </summary>
    public void SetBossPressure(bool active)
    {
        _bossPressureActive = active;
    }

    public bool HasToken(ulong ownerId, AttackTokenKind kind)
    {
        var map = kind == AttackTokenKind.Melee ? _meleeHolders : _rangedHolders;
        if (!map.TryGetValue(ownerId, out float expireAt))
            return false;
        if (_elapsed >= expireAt)
        {
            map.Remove(ownerId);
            return false;
        }
        return true;
    }

    public bool TryAcquire(ulong ownerId, AttackTokenKind kind, float leaseSeconds)
    {
        if (kind == AttackTokenKind.Melee)
        {
            PruneExpired(_meleeHolders);
            if (_meleeHolders.ContainsKey(ownerId))
            {
                _meleeHolders[ownerId] = MathF.Max(_meleeHolders[ownerId], _elapsed + leaseSeconds);
                return true;
            }
            if (_meleeHolders.Count >= EffectiveMaxMelee)
                return false;
            if (_elapsed - _lastMeleeGrantTime < MeleeStaggerSeconds)
                return false;

            _meleeHolders[ownerId] = _elapsed + MathF.Max(0.25f, leaseSeconds);
            _lastMeleeGrantTime = _elapsed;
            return true;
        }
        else
        {
            PruneExpired(_rangedHolders);
            if (_rangedHolders.ContainsKey(ownerId))
            {
                _rangedHolders[ownerId] = MathF.Max(_rangedHolders[ownerId], _elapsed + leaseSeconds);
                return true;
            }
            if (_rangedHolders.Count >= MaxRangedTokens)
                return false;
            if (_elapsed - _lastRangedGrantTime < RangedStaggerSeconds)
                return false;

            _rangedHolders[ownerId] = _elapsed + MathF.Max(0.25f, leaseSeconds);
            _lastRangedGrantTime = _elapsed;
            return true;
        }
    }

    public void Release(ulong ownerId, AttackTokenKind kind)
    {
        if (kind == AttackTokenKind.Melee)
            _meleeHolders.Remove(ownerId);
        else
            _rangedHolders.Remove(ownerId);
    }

    public void ReleaseAll(ulong ownerId)
    {
        _meleeHolders.Remove(ownerId);
        _rangedHolders.Remove(ownerId);
    }

    private void PruneExpired(Dictionary<ulong, float> holders)
    {
        if (holders.Count == 0) return;

        List<ulong> expired = null;
        foreach (var kv in holders)
        {
            if (_elapsed >= kv.Value)
            {
                expired ??= new List<ulong>(2);
                expired.Add(kv.Key);
            }
        }
        if (expired != null)
        {
            foreach (ulong id in expired)
                holders.Remove(id);
        }
    }
}
