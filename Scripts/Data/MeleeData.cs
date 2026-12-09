using System;
using Godot;

namespace EmberDown.Data;

[GlobalClass]
public partial class MeleeData : Resource
{
    [Export] public string Id { get; set; } = "knife";
    [Export] public string DisplayName { get; set; } = "战术小刀";
    [Export] public string Description { get; set; } = "零消耗近战武器，高击退防贴脸。";
    [Export] public int BaseDamage { get; set; } = 20;
    [Export] public int DamagePerLevel { get; set; } = 6;
    [Export] public float Cooldown { get; set; } = 0.32f;
    [Export] public float RangeX { get; set; } = 42f;
    [Export] public float DepthToleranceY { get; set; } = 22f;
    [Export] public float KnockbackForce { get; set; } = 210f;
    [Export] public float CritChance { get; set; } = 0.35f;
    [Export] public float CritMultiplier { get; set; } = 1.6f;
    [Export] public int UpgradeBaseCost { get; set; } = 50;
    [Export] public int UpgradeCostStep { get; set; } = 45;

    public int GetDamage(int level) => BaseDamage + Math.Max(0, level - 1) * DamagePerLevel;
    public int GetUpgradeCost(int currentLevel) => UpgradeBaseCost + Math.Max(0, currentLevel - 1) * UpgradeCostStep;
}
