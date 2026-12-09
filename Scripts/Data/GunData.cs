using System;
using Godot;

namespace EmberDown.Data;

[GlobalClass]
public partial class GunData : Resource
{
    [Export] public string Id { get; set; } = "pistol";
    [Export] public string DisplayName { get; set; } = "9mm 手枪";
    [Export] public string Description { get; set; } = "稳定可靠的制式手枪，无限备弹。";
    [Export] public int UnlockCost { get; set; } = 0;
    [Export] public bool IsAutomatic { get; set; } = false;
    [Export] public int BaseDamage { get; set; } = 14;
    [Export] public int DamagePerLevel { get; set; } = 4;
    [Export] public float FireRate { get; set; } = 4.2f;
    [Export] public int MagazineSize { get; set; } = 12;
    [Export] public int MaxReserveAmmo { get; set; } = -1; // -1 = 无限备弹
    [Export] public int ReservePerLevel { get; set; } = 0;
    [Export] public float ReloadTime { get; set; } = 1.0f;
    [Export] public float BulletSpeed { get; set; } = 520f;
    [Export] public float SpreadDegrees { get; set; } = 2.5f;
    [Export] public float KnockbackForce { get; set; } = 55f;
    [Export] public float CameraShake { get; set; } = 1.8f;
    [Export] public float CritChance { get; set; } = 0.20f;
    [Export] public float CritMultiplier { get; set; } = 1.5f;
    [Export] public int UpgradeBaseCost { get; set; } = 55;
    [Export] public int UpgradeCostStep { get; set; } = 50;
    [Export] public string ShootSfxName { get; set; } = "pistol";
    [Export] public string ReloadSfxName { get; set; } = "reload_pistol";

    public int GetDamage(int level) => BaseDamage + Math.Max(0, level - 1) * DamagePerLevel;

    public int GetMaxReserve(int level)
    {
        if (MaxReserveAmmo < 0) return -1;
        return MaxReserveAmmo + Math.Max(0, level - 1) * ReservePerLevel;
    }

    public int GetUpgradeCost(int currentLevel) => UpgradeBaseCost + Math.Max(0, currentLevel - 1) * UpgradeCostStep;
}
