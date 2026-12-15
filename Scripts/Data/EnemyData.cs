using Godot;

namespace EmberDown.Data;

public enum EnemyAiType
{
    MeleeChase,
    RangedKite,
    EliteCharger,
    FastPouncer,
    BellGuard,
    VolatileCage,
    WhipFlayer,
    CoffinKingBoss
}

[GlobalClass]
public partial class EnemyData : Resource
{
    [Export] public string Id { get; set; } = "zombie_melee";
    [Export] public string DisplayName { get; set; } = "焦炭僵尸";
    [Export] public EnemyAiType AiType { get; set; } = EnemyAiType.MeleeChase;
    [Export] public int BaseMaxHp { get; set; } = 42;
    [Export] public int BaseDamage { get; set; } = 10;
    [Export] public float MoveSpeed { get; set; } = 58f;
    [Export] public float AttackRange { get; set; } = 28f;
    [Export] public float AttackCooldown { get; set; } = 1.25f;
    [Export] public float ProjectileSpeed { get; set; } = 210f;
    [Export] public int CoinDropMin { get; set; } = 6;
    [Export] public int CoinDropMax { get; set; } = 12;
    [Export] public float HealthDropChance { get; set; } = 0.14f;
    [Export] public float AmmoDropChance { get; set; } = 0.28f;
    [Export] public bool IsBoss { get; set; } = false;
    [Export] public float VisualScale { get; set; } = 1.6f;
}
